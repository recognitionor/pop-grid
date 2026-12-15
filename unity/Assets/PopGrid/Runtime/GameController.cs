using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    // 입력과 화면 전환만 담당한다. 모든 판정은 Core에 위임한다.
    public sealed partial class GameController : MonoBehaviour
    {
        public BoardView view;
        public FxView fx;
        public Material glassMaterial;
        public string remoteBase = "https://pop-grid.pages.dev/levels";
        public bool checkRemote = true;

        enum Mode { Puzzle, Rescue, Versus, Online }
        enum Panel { None, Stages, Settings, Guide, Result, Effects, Home, Together, Matching, Records, Rank, Goals, StageRank, Shop, Map }
        Mode mode, tab;
        Panel panel;
        int index, page;
        readonly LevelRepository repo = new LevelRepository();
        readonly Stack<Board> hist = new Stack<Board>();
        readonly VersusGame match = new VersusGame();
        AiLevel ai;
        LevelDef def;
        Board board;
        Camera cam;
        Transform bg;
        List<int> hint;
        int hintStep, pressCell = -1, earned;
        bool done, restarted, showNumbers;
        float resultAt, aiAt, tapAt = -5, panelAt;
        PondAudio sound;
        bool Versus => mode == Mode.Versus;
        bool Cpu => Versus && ai != AiLevel.Off && match.Turn == 2;
        bool Quiet => view.reducedMotion;
        List<LevelDef> Pack(Mode m) => m == Mode.Rescue ? repo.Rescue : repo.Journey;
        List<LevelDef> Levels => Pack(mode);

        void Awake()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            repo.Load();
            sound = new PondAudio(gameObject);
            effects = Skins.Sanitize(EffectChoice.Load(), Progress.Total());
            showNumbers = PlayerPrefs.GetInt("pg.numbers", 1) != 0;
            view.reducedMotion = PlayerPrefs.GetInt("pg.quiet", 0) != 0;
            ai = (AiLevel)Mathf.Clamp(PlayerPrefs.GetInt("pg.ai", 2), 0, 3);
            var obj = new GameObject("Pond");
            obj.AddComponent<MeshFilter>().sharedMesh = BoardView.SharedQuad;
            glassMaterial = Instantiate(glassMaterial);
            obj.AddComponent<MeshRenderer>().sharedMaterial = glassMaterial;
            bg = obj.transform;
            bg.position = new Vector3(0,0,10);
            InitHud();
            InitOnline();
            index = FirstOpen(mode);
            LoadLevel();
            Open(Panel.Home);
            if (checkRemote) StartCoroutine(repo.CheckRemote(remoteBase, (ok, message) => {
                if (ok) Debug.Log(message);
            }));
        }

        int FirstOpen(Mode m)
        {
            var levels = Pack(m);
            return Mathf.Max(0, levels.FindIndex(d => Progress.Stars(d.id) == 0));
        }

        public void LoadLevel()
        {
            CancelPress();
            Open(Panel.None);
            done = false;
            earned = 0;
            hist.Clear(); moves.Clear(); clearInfo = null; newGoals.Clear(); newSkins.Clear(); firstTapAt = -1; nineFinish = false; improved = 0;
            ClearHint();
            fx.StopAll();
            sound.Stop();
            tapAt = -5;
            if (Versus)
            {
                match.Start();
                board = match.B;
                def = null;
                aiAt = Time.time + .9f;
            }
            else if (Online)
            {
                board = new Board(VersusGame.Size);   // 서버가 판을 보내 줌
                def = null;
            }
            else
            {
                index = Mathf.Clamp(index, 0, Levels.Count - 1);
                def = Levels[index];
                board = def.ToBoard();
            }
            view.Bind(board, def?.T);
            Fit();
            if (!Quiet && mode == Mode.Puzzle && def.IsRescue) fx.PlayBossIntro(Time.time, def.T);
        }

        void Update()
        {
            float now = Time.time;
            if (Screen.safeArea != safe || Screen.width != width || Screen.height != height)
            {
                CancelPress();
                Fit();
            }
            if (Online) UpdateOnline();
            if (view.gameObject.activeSelf == FullScreenPanel) view.gameObject.SetActive(!FullScreenPanel);
            if (done && panel == Panel.None && now >= resultAt) Open(Panel.Result);
            if (!done && panel == Panel.None && Cpu && now >= aiAt) Tap(match.AiMove(ai));
            HandleInput();
            if (panel == Panel.Effects) UpdateDemo(now);
            glassMaterial.SetFloat("_T", Quiet ? 0 : now);
            glassMaterial.SetFloat("_Motion", Quiet ? 0 : 1);
            view.Evaluate(now);
            fx.Evaluate(now);
        }

        void CancelPress()
        {
            dragging = false;
            pinch = 0;
            pressCell = -1;
            pressed = default;
            view.SetPreview(-1);
        }

        void OnDestroy()
        {
            if (bg) { Destroy(bg.gameObject); Destroy(glassMaterial); }
            leaves?.Dispose();
            sound?.Dispose();
        }

        void OnApplicationFocus(bool focus) { if (!focus && view) CancelPress(); }

        void HandleInput()
        {
            if (panel == Panel.Map && MapInput()) return;
            if (panel == Panel.Rank && Input.GetKeyDown(KeyCode.Escape)) { Open(Panel.Home); return; }
            if (panel == Panel.Home && Input.GetMouseButtonDown(0) && Time.time - introAt < 1.6f) introAt -= 5;   // 오프닝 건너뛰기
            if (Input.GetKeyDown(KeyCode.Escape) && !done && !FullScreenPanel)
            {
                Open(panel == Panel.None || panel == Panel.Effects ? Panel.Settings : Panel.None);
                return;
            }
            if (done && panel == Panel.None) return;
            if (Input.touchCount > 1 || (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Canceled))
            {
                CancelPress();
                return;
            }
            var point = Input.mousePosition;
            var pos = new Vector2(point.x, height-point.y);
            int cell = view.CellAt(cam.ScreenToWorldPoint(point));
            if (Input.GetMouseButtonDown(0))
            {
                CancelPress();
                pressed = Hit(pos);
                if (panel == Panel.Effects && demo.CanTap(cell))
                    pressCell = cell;
                else if (pressed.action == Action.None && panel == Panel.None && !Cpu && board.CanTap(cell))
                    pressCell = cell;
            }
            if (pressCell >= 0 && panel == Panel.None) view.SetPreview(cell == pressCell ? cell : -1);
            if (!Input.GetMouseButtonUp(0)) return;
            var button = pressed;
            bool play = pressCell >= 0 && cell == pressCell;
            CancelPress();
            if (play && panel == Panel.Effects) PlayDemo(cell, true);
            else if (play) Tap(cell);
            else if (button.action != Action.None && button.rect.Contains(pos)) Activate(button);
        }

        public void Tap(int i)
        {
            if (OnlineTap(i)) return;
            if (done || panel != Panel.None || !board.CanTap(i)) return;
            bool goal = !Versus && def.IsRescue && board.GoalTap(i, def.T);
            if (hint != null)
            {
                if (hint[hintStep] == i && ++hintStep < hint.Count) view.SetHint(hint[hintStep]);
                else ClearHint();
            }
            if (!Versus) { hist.Push(board.Clone()); moves.Add(i); if (firstTapAt < 0) firstTapAt = Time.time; }
            var changes = Versus ? match.Play(i) : board.Tap(i);
            tapAt = Time.time;
            float impact = PlayTap(i, changes, effects.Shot, true);
            aiAt = impact + .85f;
            done = Versus ? match.Over : def.IsRescue ? goal : board.Cleared();
            if (!done) return;
            resultAt = impact + (Quiet ? .15f : .62f);
            if (!Versus)
            {
                earned = def.Stars(hist.Count);
                int before = Progress.Total(), starsBefore = Progress.Stars(def.id), nineBefore = Progress.NineCount;
                Progress.Record(def.id, earned);
                newSkins = Skins.NewlyUnlocked(before, Progress.Total());
                if (newSkins.Count > 0) skinBadge = true;
                // 마지막 탭에 9칸이 한꺼번에 터지면 '한 방 마무리' (안쪽 칸에서만 가능)
                nineFinish = !def.IsRescue && changes.FindAll(c => c.Popped).Count == 9;
                int prev = Progress.RecordMoves(def.id, hist.Count, nineFinish);
                improved = prev > hist.Count ? prev - hist.Count : 0;
                // 보상 이슬: 새로 딴 별, 보스 첫 격파, 그 판 첫 9칸 마무리 (+ 도전 과제는 CheckGoals에서)
                int dewBefore = Wallet.Dew;
                Wallet.AddDew(Wallet.ClearReward(starsBefore, Mathf.Max(starsBefore, earned), def.IsRescue, Progress.NineCount > nineBefore));
                CheckGoals();
                dewEarned = Wallet.Dew - dewBefore;
                SubmitClear();
                if (!Quiet) resultAt = nineFinish
                    ? fx.PlayNineFinish(impact, changes)
                    : fx.PlayClear(impact + .32f, effects.Clear, earned);
            }
            sound.Finish(resultAt - tapAt);
        }

        void ClearHint()
        {
            hint = null;
            hintStep = 0;
            restarted = false;
            view.SetHint(-1);
        }

        void Restore(Board b)
        {
            System.Array.Copy(b.V, board.V, b.Count);
            System.Array.Copy(b.Ice, board.Ice, b.Count);
            ClearHint();
            view.Snap();
            fx.StopAll();
            sound.Stop();
        }

        void Hint()
        {
            if (hint != null) { ClearHint(); return; }
            // 힌트는 개수제: 한 판에서 한 번 쓰면 그 판에서는 다시 봐도 차감하지 않음. 없으면 이슬로 사는 창
            if (!hintPaid.Contains(def.id))
            {
                if (!Wallet.UseHint()) { Open(Panel.Shop); return; }
                hintPaid.Add(def.id);
            }
            List<int> sol = null;
            if (hist.Count > 0)
            {
                int depth = Solver.HintDepth(board.N, def.IsRescue);
                sol = def.IsRescue ? Solver.SolveRescue(board, def.T, depth) : Solver.Solve(board, depth);
                if (sol == null)
                {
                    hist.Clear(); moves.Clear();
                    Restore(def.ToBoard());
                    restarted = true;
                }
            }
            hint = sol ?? new List<int>(def.sol);
            hintStep = 0;
            view.SetHint(hint[0]);
        }

        void Open(Panel next)
        {
            CancelPress();
            fx.StopBossIntro();
            buttons.Clear();
            if (panel == Panel.Map && next != Panel.Map) { leaves?.Dispose(); leaves = null; }
            bool wasDemo = panel == Panel.Effects;
            // 홈에서 연 메뉴는 닫으면 홈으로. 게임 화면/결과/매칭으로 가면 초기화
            if (panel == Panel.Home && next != Panel.Home) cameFromHome = true;
            else if (next == Panel.None || next == Panel.Result || next == Panel.Home || next == Panel.Matching) cameFromHome = false;
            panel = next;
            panelAt = Time.time;
            if (wasDemo) EndDemo();
            if (next == Panel.Effects) BeginDemo();
            if (next == Panel.Stages)
            {
                tab = Mode.Puzzle;
                page = (mode == Mode.Puzzle ? index : FirstOpen(tab)) / 11;
            }
            Fit();
        }

        void Activate(HitBox hit)
        {
            int value = hit.value;
            switch (hit.action)
            {
                case Action.Undo: if (hist.Count > 0) { Restore(hist.Pop()); moves.RemoveAt(moves.Count - 1); } break;
                case Action.Retry: LoadLevel(); break;
                case Action.Hint: Hint(); break;
                case Action.Stages: Open(Panel.Stages); break;
                case Action.Settings: Open(Panel.Settings); break;
                case Action.Guide: Open(Panel.Guide); break;
                case Action.Close: Open(cameFromHome ? Panel.Home : done ? Panel.Result : Panel.None); break;
                case Action.Home:
                    if (Online && !done)
                    {
                        if (Time.time - leaveAskAt < 2.5f) LeaveOnline();
                        else { leaveAskAt = lockMsgAt = Time.time; lockMsg = "한 번 더 누르면 나가요, 남은 수는 자동으로 둬요"; }
                    }
                    else if (Online) LeaveOnline();
                    else { CancelPress(); fx.StopAll(); Open(Panel.Home); }
                    break;
                case Action.Play: mode = Mode.Puzzle; index = FirstOpen(mode); LoadLevel(); break;
                case Action.PlayRescue: mode = Mode.Rescue; index = FirstOpen(mode); LoadLevel(); break;
                case Action.Together: Open(Panel.Together); break;
                case Action.Rank: ShowRank(null); break;
                case Action.RetryRank: ShowRank(rankTown); break;
                case Action.LocalRank:
                    if (MyTown == null) OpenMap();
                    else ShowRank(MyTown);
                    break;
                case Action.Map: OpenMap(); break;
                case Action.MapBack: case Action.MyTown: case Action.TownList: case Action.Province: case Action.TownPage:
                case Action.PickTown: case Action.Zoom: case Action.TownRank: case Action.SaveTown:
                    MapAction(hit.action, value); break;
                case Action.RankTab: rankTab = value; break;
                case Action.StageRank: stageTab = 0; Open(Panel.StageRank); if (def != null) StartCoroutine(net.FetchStage(def.id)); break;
                case Action.StageTab: stageTab = value; break;
                case Action.Goals: goalBadge = false; CheckGoals(); Open(Panel.Goals); break;
                case Action.Online: case Action.Rematch: StartOnline(); break;
                case Action.CancelSearch: LeaveOnline(); break;
                case Action.Records: Open(Panel.Records); StartCoroutine(net.Refresh()); break;
                case Action.Next: index++; LoadLevel(); break;
                case Action.BuyHint: if (Wallet.BuyHint()) { Open(Panel.None); Hint(); } break;
                case Action.Frog:
                    if (Time.time - frogAt > 2) frogTaps = 0;
                    frogAt = Time.time;
                    if (++frogTaps >= 7) { frogTaps = 0; Wallet.Master = !Wallet.Master; lockMsg = Wallet.Master ? "테스트 모드 켜짐: 모든 스테이지가 열려요" : "테스트 모드 꺼짐"; lockMsgAt = Time.time; }
                    return;
                case Action.Tab:
                    if (value == (int)Mode.Versus) { Open(Panel.Together); break; }
                    tab = (Mode)value;
                    page = tab == Mode.Versus ? 0 : (mode == tab ? index : FirstOpen(tab))/10;
                    break;
                case Action.Page: page += value; break;
                case Action.Level: if (!Wallet.Unlocked(repo.Journey, value, Progress.Stars)) break; mode = Mode.Puzzle; index = value; LoadLevel(); break;
                case Action.Ai:
                    ai = (AiLevel)value;
                    PlayerPrefs.SetInt("pg.ai", value);
                    mode = Mode.Versus;
                    LoadLevel();
                    break;
                case Action.Effects: skinBadge = false; Open(Panel.Effects); break;
                case Action.EffectTab:
                    demoClear = value == 1;
                    if (Quiet) ResetDemo();
                    else PlayDemo(4, false);
                    break;
                case Action.ChooseFx:
                    if (!Skins.Unlocked(demoClear, value, Progress.Total()))
                    {
                        lockMsg = $"별 {Skins.Need(demoClear, value)}개를 모으면 열려요 (지금 {Progress.Total()}개)";
                        lockMsgAt = Time.time;
                        return;
                    }
                    if (demoClear) draft.Clear = (ClearFx)value;
                    else draft.Shot = (ShotFx)value;
                    PlayDemo(4, true);
                    return;
                case Action.ApplyFx:
                    effects = draft;
                    effects.Save();
                    Open(cameFromHome ? Panel.Home : Panel.None);
                    break;
                case Action.Sound: sound.Enabled = !sound.Enabled; break;
                case Action.Music: sound.MusicEnabled = !sound.MusicEnabled; PlayerPrefs.Save(); break;
                case Action.Numbers:
                    showNumbers = !showNumbers;
                    PlayerPrefs.SetInt("pg.numbers", showNumbers ? 1 : 0);
                    break;
                case Action.Motion:
                    view.reducedMotion = !Quiet;
                    PlayerPrefs.SetInt("pg.quiet", Quiet ? 1 : 0);
                    if (Quiet) { fx.StopAll(); view.Snap(); }
                    break;
            }
            if (hit.action == Action.Sound || hit.action == Action.Numbers ||
                hit.action == Action.Motion || hit.action == Action.Ai) PlayerPrefs.Save();
            sound.Click();
        }
    }
}
