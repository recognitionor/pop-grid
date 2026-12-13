// 물방울 시안용 플레이 화면: 판 비우기 / ★ 구출 (고정 스테이지), 되돌리기·처음부터·힌트·숫자 보기.
// 입력: 누르고 있으면 미리보기(터질 칸이 떨림) → 같은 칸에서 떼면 두기, 다른 곳에서 떼면 취소.
// HUD는 시안 단계라 IMGUI(영문)로 둠. 정식 UI·한글 폰트는 다음 단계.
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed class GameController : MonoBehaviour
    {
        public BoardView view;
        public FxView fx;
        ShotFx shotFx; ClearFx clearFx;
        public Material glassMaterial;
        public string remoteBase = "https://pop-grid.pages.dev/levels";
        public bool checkRemote = true;

        readonly LevelRepository repo = new LevelRepository();
        bool rescue; int index;
        LevelDef def; Board board; readonly Stack<Board> hist = new Stack<Board>();
        bool done; string msg = ""; List<int> hint; int hintStep;
        int pressCell = -1; Camera cam; Transform bg;
        string remoteMsg = "";

        List<LevelDef> Levels => rescue ? repo.Rescue : repo.Puzzle;

        void Awake()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            repo.Load();
            shotFx = (ShotFx)Mathf.Clamp(PlayerPrefs.GetInt("pg.shotfx", 0), 0, 3); clearFx = (ClearFx)Mathf.Clamp(PlayerPrefs.GetInt("pg.clearfx", 0), 0, 2);
            index = FirstOpen();
            // 배경 사각형 (CreatePrimitive는 충돌체를 붙이는데 WebGL 빌드에서 물리 모듈이 빠질 수 있어 직접 만듦)
            var bgGo = new GameObject("Background");
            bgGo.AddComponent<MeshFilter>().sharedMesh = BoardView.SharedQuad;
            bgGo.AddComponent<MeshRenderer>().sharedMaterial = glassMaterial;
            bg = bgGo.transform;
            bg.position = new Vector3(0, 0, 10);
            LoadLevel();
            if (checkRemote) StartCoroutine(repo.CheckRemote(remoteBase, (ok, m) => remoteMsg = ok ? m + " (restart to apply)" : ""));
        }

        int FirstOpen() { for (int k = 0; k < Levels.Count; k++) if (Progress.Stars(Levels[k].id) == 0) return k; return 0; }

        public void LoadLevel()
        {
            index = Mathf.Clamp(index, 0, Levels.Count - 1);
            def = Levels[index];
            board = def.ToBoard(); hist.Clear(); done = false; hint = null; view.SetHint(-1); if (fx) fx.StopAll();
            view.Bind(board, def.IsRescue ? def.T : null);
            msg = (def.intro ?? "") == "" ? "" : "NEW";
            Fit();
        }

        void Fit()
        {
            // 세로 화면: 판 너비 + 여백이 화면 너비에 맞게, 판은 화면 가운데보다 약간 위
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float wantW = board.N + 1.0f;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(wantW / aspect * .5f, board.N * .5f + 2.2f);
            view.transform.position = new Vector3(0, cam.orthographicSize * .08f, 0);
            float h = cam.orthographicSize * 2, w = h * aspect;
            bg.localScale = new Vector3(w, h, 1);
            glassMaterial.SetFloat("_Aspect", aspect);
        }

        void Update()
        {
            float now = Time.time;
            glassMaterial.SetFloat("_T", now);
            if (Screen.width != lastW || Screen.height != lastH) { lastW = Screen.width; lastH = Screen.height; Fit(); }
            HandleInput();
            view.Evaluate(now);
            if (fx) fx.Evaluate(now);
        }
        int lastW, lastH;

        void HandleInput()
        {
            if (done) return;
            Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition);
            // HUD 영역(위 14%, 아래 20%)은 판 입력에서 제외
            float y = Input.mousePosition.y / Screen.height;
            bool inHud = y > .86f || y < .27f;
            if (Input.GetMouseButtonDown(0) && !inHud) { pressCell = view.CellAt(w); if (!board.CanTap(pressCell)) pressCell = -1; view.SetPreview(pressCell); }
            if (Input.GetMouseButton(0) && pressCell >= 0) view.SetPreview(view.CellAt(w) == pressCell ? pressCell : -1);
            if (Input.GetMouseButtonUp(0) && pressCell >= 0)
            {
                int c = view.CellAt(w); view.SetPreview(-1);
                if (c == pressCell) Tap(c);
                pressCell = -1;
            }
        }

        public void Tap(int i)
        {
            if (done || !board.CanTap(i)) return;
            bool goal = def.IsRescue && board.GoalTap(i, def.T);
            if (hint != null) { if (hintStep < hint.Count && hint[hintStep] == i) { hintStep++; view.SetHint(hintStep < hint.Count ? hint[hintStep] : -1); } else { hint = null; view.SetHint(-1); } }
            hist.Push(board.Clone());
            var ch = board.Tap(i);
            float lead = fx ? fx.PlayShot(i, Time.time, shotFx) : 0;   // 물 쏘기 연출 → 물이 닿는 순간부터 물방울 변화
            view.Play(ch, Time.time + lead);
            if (goal || (!def.IsRescue && board.Cleared()))
            {
                done = true; int st = def.Stars(hist.Count);
                Progress.Record(def.id, st);
                if (fx) fx.PlayClear(Time.time + lead + 0.75f, clearFx, st);
                clearAt = Time.time + lead + 0.75f; clearStars = st;
                msg = $"CLEAR  {Stars(st)}  in {hist.Count}";
            }
        }

        void Undo() { if (hist.Count == 0 || done) return; var b = hist.Pop(); CopyInto(b); view.Snap(); if (fx) fx.StopAll(); hint = null; view.SetHint(-1); }
        void Reset() { if (hist.Count == 0) return; var b = def.ToBoard(); hist.Clear(); done = false; CopyInto(b); view.Snap(); if (fx) fx.StopAll(); hint = null; view.SetHint(-1); msg = ""; }
        void CopyInto(Board b) { System.Array.Copy(b.V, board.V, b.V.Length); System.Array.Copy(b.Ice, board.Ice, b.Ice.Length); }

        void Hint()
        {
            if (done) return;
            List<int> sol = null;
            if (hist.Count > 0) sol = def.IsRescue ? Solver.SolveRescue(board, def.T, Solver.HintDepth(board.N, true)) : Solver.Solve(board, Solver.HintDepth(board.N, false));
            if (sol == null) { if (hist.Count > 0) Reset(); sol = new List<int>(def.sol); }
            hint = sol; hintStep = 0; view.SetHint(sol.Count > 0 ? sol[0] : -1);
        }

        static string Stars(int n) => new string('*', n) + new string('.', 3 - n);

        // ---------- HUD (시안) ----------
        GUIStyle big, small, btn, banner; float clearAt = -99; int clearStars;
        void ClearBanner(float W)
        {   // 클리어 글자: 튀어나왔다가 살짝 흔들림
            float t = Time.time - clearAt; if (t < 0 || (!done && t > 2.5f)) return;
            if (banner == null) { banner = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; }
            float u = Mathf.Clamp01(t / 0.35f), s;
            s = Mathf.Max(0.01f, (1 + 2.70158f * Mathf.Pow(u - 1, 3) + 1.70158f * Mathf.Pow(u - 1, 2))) * (1 + 0.03f * Mathf.Sin(t * 5));
            var m = GUI.matrix; var r = new Rect(0, 96, W, 70); var c = r.center;
            GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, Mathf.Sin(t * 3) * 3), new Vector3(s, s, 1)) * Matrix4x4.Translate(-c);
            banner.normal.textColor = new Color(.10f, .30f, .55f); GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), "CLEAR!", banner);
            banner.normal.textColor = new Color(1f, .85f, .25f); GUI.Label(r, "CLEAR!", banner);
            GUI.matrix = m;
        }
        void OnGUI()
        {
            float s = Screen.width / 420f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float W = 420, H = Screen.height / s;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft }; big.normal.textColor = new Color(.13f, .25f, .14f);
                small = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true }; small.normal.textColor = new Color(.20f, .34f, .22f);
                btn = new GUIStyle(GUI.skin.button) { fontSize = 16, fontStyle = FontStyle.Bold };
            }
            GUI.Label(new Rect(16, 14, W - 32, 30), $"{(rescue ? "RESCUE" : "STAGE")} {index + 1}/{Levels.Count}   ch.{def.chapter}", big);
            string goalTxt = def.IsRescue ? $"pop the {def.T.Length} gold-ringed drops together" : "clear every drop";
            GUI.Label(new Rect(16, 44, W - 32, 22), $"moves {hist.Count}   3* <= {def.par}   2* <= {(def.next > 0 ? def.next.ToString() : "any")}   best {Stars(Progress.Stars(def.id))}", small);
            GUI.Label(new Rect(16, 64, W - 32, 22), done ? msg : goalTxt, small);
            ClearBanner(W);
            if (remoteMsg != "") GUI.Label(new Rect(16, 84, W - 32, 22), "levels: " + remoteMsg, small);

            float by = H - 206, bw = (W - 32 - 18) / 4f;
            // 연출 고르기 (검토용): 물 쏘기 4종, 클리어 3종, 클리어 미리보기
            if (GUI.Button(new Rect(16, by, bw * 2 + 6, 48), "SHOT: " + FxView.ShotNames[(int)shotFx] + " >", btn)) { shotFx = (ShotFx)(((int)shotFx + 1) % 4); PlayerPrefs.SetInt("pg.shotfx", (int)shotFx); }
            if (GUI.Button(new Rect(16 + (bw + 6) * 2, by, bw + 22, 48), FxView.ClearNames[(int)clearFx] + " >", btn)) { clearFx = (ClearFx)(((int)clearFx + 1) % 3); PlayerPrefs.SetInt("pg.clearfx", (int)clearFx); }
            if (GUI.Button(new Rect(16 + (bw + 6) * 3 + 22, by, bw - 22, 48), "TEST", btn) && fx) { fx.PlayClear(Time.time, clearFx, 3); clearAt = Time.time; }
            by += 56;
            if (GUI.Button(new Rect(16, by, bw, 48), "UNDO", btn)) Undo();
            if (GUI.Button(new Rect(16 + (bw + 6), by, bw, 48), "RESET", btn)) Reset();
            if (GUI.Button(new Rect(16 + (bw + 6) * 2, by, bw, 48), "HINT", btn)) Hint();
            if (GUI.Button(new Rect(16 + (bw + 6) * 3, by, bw, 48), view.showNumbers ? "123 on" : "123 off", btn)) view.showNumbers = !view.showNumbers;
            by += 56;
            if (GUI.Button(new Rect(16, by, bw, 48), "< PREV", btn)) { index--; LoadLevel(); }
            if (GUI.Button(new Rect(16 + (bw + 6), by, bw, 48), "NEXT >", btn)) { index++; LoadLevel(); }
            if (GUI.Button(new Rect(16 + (bw + 6) * 2, by, bw * 2 + 6, 48), rescue ? "MODE: RESCUE" : "MODE: CLEAR", btn)) { rescue = !rescue; index = FirstOpen(); LoadLevel(); }
            GUI.Label(new Rect(16, H - 40, W - 32, 22), $"data {repo.DataVersion} ({(repo.Source == "내장" ? "bundled" : "remote cache")})   hold = preview, release = tap", small);
        }
    }
}
