// 홈(오프닝) · 같이 하기 · 온라인 매칭/대전 · 전적 화면. 그리기 부품(Shell/Pill/Title/Text)은 PondHud와 같은 것을 씀.
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed partial class GameController
    {
        OnlineService net;
        MatchClient mc;
        int mySeat = 1, onlineTurn, onlineLeft;
        double onlineDeadline;
        PlayerInfo[] onlinePlayers;
        FinalInfo onlineFinal;
        bool pendingMove, cameFromHome;
        float introAt, matchedAt = -1, leaveAskAt = -9, lockMsgAt = -9;
        string lockMsg = "";
        List<string> newSkins = new List<string>();
        bool skinBadge;

        bool Online => mode == Mode.Online;
        // 홈에서 연 메뉴(같이 하기·전적·설정·놀이 방법)는 홈 화면 위에 띄움
        bool HomeBehind => cameFromHome && (panel == Panel.Together || panel == Panel.Records || panel == Panel.Settings || panel == Panel.Guide || panel == Panel.Rank || panel == Panel.Goals || panel == Panel.Stages);
        bool FullScreenPanel => panel == Panel.Home || panel == Panel.Matching || panel == Panel.Map || HomeBehind;
        static readonly string[] Practice = { "쉬움", "보통", "어려움" };

        void InitOnline()
        {
            towns = PondMap.Load();
            net = new OnlineService();
            mc = new MatchClient(net);
            StartCoroutine(net.Refresh(ok => { if (ok) StartCoroutine(net.FetchRank(() => CheckGoals())); }));
            introAt = Time.time;
        }

        // ---------- 온라인 흐름 ----------
        void StartOnline()
        {
            mode = Mode.Online;
            LoadLevel();
            onlineFinal = null; onlinePlayers = null; pendingMove = false; matchedAt = -1; mySeat = 1; onlineTurn = 0; onlineLeft = VersusGame.TotalMoves;
            Open(Panel.Matching);
            if (net.Ready) mc.Search();
            else StartCoroutine(net.Refresh(ok => { if (ok && panel == Panel.Matching) mc.Search(); }));
        }

        void LeaveOnline()
        {
            mc.Stop();
            mode = Mode.Puzzle;
            index = FirstOpen(mode);
            LoadLevel();
            Open(Panel.Home);
        }

        void UpdateOnline()
        {
            mc.Update();
            if (mc.State == MatchClient.Phase.Matched || mc.State == MatchClient.Phase.Playing) { if (matchedAt < 0) { matchedAt = Time.time; sound.Match(); } }
            while (mc.Inbox.Count > 0)
            {
                var m = mc.Inbox.Dequeue();
                if (m.type == "state" || m.type == "waiting" || m.type == "ended") ApplySnapshot(m);
                else if (m.type == "move") ApplyMove(m);
                else if (m.type == "end") FinishOnline(new FinalInfo { result = m.result, me = m.me, them = m.them, delta = m.delta, rating = m.rating });
                else if (m.type == "reject") pendingMove = false;
            }
            // 상대를 보여 준 뒤 대전 화면으로
            if (panel == Panel.Matching && mc.State == MatchClient.Phase.Playing && Time.time - matchedAt > 1.6f) Open(Panel.None);
        }

        void ApplySnapshot(ServerMsg m)
        {
            mySeat = m.you > 0 ? m.you : mySeat;
            if (m.players != null && m.players.Length == 2) onlinePlayers = m.players;
            if (m.v != null && m.v.Length == board.Count) { System.Array.Copy(m.v, board.V, board.Count); System.Array.Copy(m.own, board.Own, board.Count); }
            onlineTurn = m.turn; onlineLeft = m.left; onlineDeadline = m.deadline; pendingMove = false;
            view.Snap();
            if (m.type == "ended" && m.final != null) FinishOnline(m.final);
        }

        void ApplyMove(ServerMsg m)
        {
            bool last = m.left == 0;
            var changes = board.VsTap(m.cell, m.by, last);   // 연출용 변화 목록 (판정은 서버 값으로 덮어씀)
            if (m.v != null) { System.Array.Copy(m.v, board.V, board.Count); System.Array.Copy(m.own, board.Own, board.Count); }
            bool nowMine = m.turn == mySeat && onlineTurn != mySeat;
            onlineTurn = m.turn; onlineLeft = m.left; onlineDeadline = m.deadline; pendingMove = false;
            if (nowMine && m.left > 0) sound.Turn();
            tapAt = Time.time;
            PlayTap(m.cell, changes, m.by == mySeat ? effects.Shot : ShotFx.Ripple, true);
        }

        void FinishOnline(FinalInfo f)
        {
            if (done && onlineFinal != null) return;
            onlineFinal = f; done = true;
            resultAt = Time.time + (Quiet ? .2f : 1.1f);
            sound.Outcome(f.result, resultAt - Time.time);
            StartCoroutine(net.Refresh(ok => { if (ok) { CheckGoals(); StartCoroutine(net.FetchRank()); } }));
        }

        bool OnlineTap(int i)
        {
            if (!Online) return false;
            if (!done && onlineTurn == mySeat && !pendingMove && onlineLeft > 0 && board.CanTap(i)) { mc.Send(i); pendingMove = true; }
            return true;
        }

        string SeatName(int seat) => onlinePlayers != null && seat >= 1 && seat <= 2 ? onlinePlayers[seat - 1].nick : "";
        Color SeatColor(int seat) => seat == 1 ? BoardView.Pink : BoardView.Mint;

        // ---------- 그리기 ----------
        void BigButton(Action a, string text, string sub, float y, Color color, int value = 0, bool badge = false)
        {
            float dy = Button(a, Center, y, 316, 62, value);
            Shell(Center, y + dy, 312, 56, color, 28);
            Text(text, Center, y + dy - (sub != null ? 8 : 0), 25, Ink);
            if (sub != null) Text(sub, Center, y + dy + 15, 15, Teal);
            if (badge) { Fill(Center + 132, y + dy - 22, 46, 24, Coral, 12); Text("NEW", Center + 132, y + dy - 22, 14, White); }
        }

        void HalfButton(Action a, string text, int side, float y, Color color, bool badge)
        {
            float x = Center + side * 80, dy = Button(a, x, y, 154, 62);
            Shell(x, y + dy, 150, 56, color, 28);
            Text(text, x, y + dy, 23, Ink, 150);
            if (badge) { Fill(x + 52, y + dy - 22, 46, 24, Coral, 12); Text("NEW", x + 52, y + dy - 22, 14, White); }
        }

        void HomeScreen()
        {
            float t = Time.time - introAt, ex = H - 746;
            bool intro = !Quiet && t < 1.6f;
            Round(Action.Settings, gear, 371, 47 + ex * .1f);
            // 제목: 위에서 통통 떨어짐
            float u = Quiet ? 1 : Mathf.Clamp01(t / .55f);
            float drop = (1 - (1 + 2.70158f * Mathf.Pow(u - 1, 3) + 1.70158f * Mathf.Pow(u - 1, 2))) * 140;
            // 배치: 제목은 위, 메뉴 버튼은 엄지가 닿는 아래쪽, 개구리는 그 사이 남는 공간에 맞춰 크게
            float ty = 112 + ex * .20f;
            float menuTop = H - 58 - 210;
            float py = menuTop - 80;
            Title("물방울 연못", Center, ty - drop, 50);
            Text("누르면 퐁! 넘치면 팡! 숫자 퍼즐", Center, ty + 47, 18, Ink);
            // 오프닝: 물방울이 떨어져 연못에 퐁
            if (intro)
                for (int k = 0; k < 7; k++)
                {
                    float tk = t - .12f * k; if (tk < 0 || tk > .9f) continue;
                    float x = 70 + 47 * k, y = Mathf.Lerp(-30, py - 40 + 25 * Mathf.Sin(k * 2.3f), tk * tk / .81f);
                    Fill(x, y, 18, 22, Blue); Fill(x - 3, y - 4, 6, 7, White);
                }
            // 개구리: 아래에서 폴짝 (제목과 내 정보 사이 공간에 맞춤)
            float gapTop = ty + 70, gapBottom = py - 54;
            float fsize = Mathf.Clamp((gapBottom - gapTop) * .92f, 130, 230);
            float fu = Quiet ? 1 : Mathf.Clamp01((t - .35f) / .5f);
            float hop = Mathf.Sin(fu * Mathf.PI) * 40 + (1 - fu) * 60;
            float bob = Quiet ? 0 : Mathf.Sin(Time.time * 2.4f) * 3;
            Pic(frog, Center, (gapTop + gapBottom) * .5f - hop + bob, fsize, new Color(1, 1, 1, Mathf.Clamp01(fu * 3)));
            // 내 정보
            Shell(Center, py - 5, 340, 82, Paper, 26);
            int total = Progress.Total();
            string tn = TitleName(), nk = net.Ready && net.Nick != "" ? net.Nick : "새 친구";
            Text(tn != "" ? $"{tn} {nk}" : nk, 161, py - 26, tn != "" ? 15 : 19, Ink, 232);
            Text($"이슬 {Wallet.Dew}   힌트 {Wallet.Hints}   " + (net.Profile != null ? $"점수 {net.Rating}" : net.Error != "" ? "오프라인" : "연결 중..."), 161, py - 3, 15, Teal, 232);
            float dyTown = Button(Action.Map, 161, py + 16, 222, 40);
            Fill(161, py + 19 + dyTown, 191, 24, C(0xc1ecad));
            Text("내 동네   " + (MyTown?.name ?? "고르기") + "  >", 161, py + 19 + dyTown, 15, Ink, 190);
            Button(Action.Frog, Center, (gapTop + gapBottom) * .5f, fsize * .8f, fsize * .8f);   // 개구리 7번 = 테스트 모드
            if (Wallet.Master) { Fill(60, ty - 52, 84, 24, Coral, 12); Text("테스트 모드", 60, ty - 52, 13, White); }
            if (Time.time - lockMsgAt < 2.2f) { Fill(Center, gapTop + 4, 330, 32, Ink, 16); Text(lockMsg, Center, gapTop + 4, 15, White); }
            Pic(star, 300, py, 34, White);
            Text(total.ToString(), 342, py - 7, 22, Ink, 70);
            Text($"/ {repo.Journey.Count * 3}", 342, py + 15, 13, Teal, 70);
            // 메뉴
            float by = menuTop;
            int stage = FirstOpen(Mode.Puzzle);
            {   // 이어하기 + 스테이지 목록
                float dy = Button(Action.Play, Center - 42, by, 232, 62);
                Shell(Center - 42, by + dy, 228, 56, Lime, 28);
                Text(total == 0 ? "퍼즐 시작" : "퍼즐 이어하기", Center - 42, by + dy - 8, 25, Ink, 228);
                Text(StageName(stage), Center - 42, by + dy + 15, 15, Teal, 228);
                float d2 = Button(Action.Stages, Center + 118, by, 80, 62);
                Shell(Center + 118, by + d2, 76, 56, Paper, 28);
                Text("목록", Center + 118, by + d2, 21, Ink, 76);
            }
            HalfButton(Action.Rank, "랭킹", -1, by + 70, Blue, false);
            HalfButton(Action.Goals, "도전 과제", 1, by + 70, C(0xbfe6a0), goalBadge);
            BigButton(Action.Together, "같이 하기", "온라인 대전, 연습, 둘이서", by + 140, Gold);
            int next = Skins.NextGoal(total);
            BigButton(Action.Effects, "효과 스킨", next < 0 ? "모두 모았어요!" : $"다음 스킨까지 별 {next - total}개", by + 210, C(0xffd1dc), 0, skinBadge);
        }

        void Together(float y)
        {
            Pill(Action.Online, "온라인 대전", Center, y - 116, 300, Gold, 0, 23);
            Text(net.Profile != null ? $"실력이 비슷한 상대와 겨뤄요 (내 점수 {net.Rating})" : "실력이 비슷한 상대와 겨뤄요", Center, y - 80, 15, Teal);
            Text("연습해보기 (점수는 그대로예요)", Center, y - 36, 18, Ink);
            for (int k = 1; k <= 3; k++) Pill(Action.Ai, Practice[k - 1], 100 + 110 * (k - 1), y + 4, 95, Versus && (int)ai == k ? Gold : C(0x94dfce), k);
            Pill(Action.Ai, "둘이서 하기 (한 기기)", Center, y + 62, 250, Versus && ai == 0 ? Gold : Lime, 0, 18);
            Pill(Action.Records, "전적 보기", Center, y + 116, 170, Blue, 0, 18);
        }

        void Records(float y)
        {
            var p = net.Profile;
            if (p == null) { Text(net.Error != "" ? net.Error : "불러오는 중...", Center, y - 60, 20, Teal); return; }
            string[] lab = { "승", "패", "무" }; int[] num = { p.w, p.l, p.d }; Color[] col = { Lime, Coral, C(0xd7eee3) };
            for (int k = 0; k < 3; k++)
            {
                float x = 105 + 105 * k;
                Shell(x, y - 118, 88, 52, col[k], 20);
                Text($"{lab[k]} {num[k]}", x, y - 118, 22, Ink);
            }
            Text($"대전 점수 {p.rating}   /   {p.nick}", Center, y - 76, 17, Teal);
            var list = p.recent ?? new RecentGame[0];
            if (list.Length == 0) Text("아직 대전 기록이 없어요", Center, y, 18, Teal);
            for (int k = 0; k < Mathf.Min(5, list.Length); k++)
            {
                var r = list[k]; float ry = y - 34 + 38 * k;
                Fill(Center, ry, 330, 33, k % 2 == 0 ? new Color(1, 1, 1, .7f) : new Color(.85f, .95f, .9f, .7f), 12);
                Color rc = r.result == "win" ? Lime : r.result == "lose" ? Coral : C(0xd7eee3);
                Fill(66, ry, 34, 25, rc, 9); Text(r.result == "win" ? "승" : r.result == "lose" ? "패" : "무", 66, ry, 16, Ink);
                Text(r.opp, 168, ry, 15, Ink, 160);
                Text($"{r.me} : {r.them}", 282, ry, 16, Ink, 70);
                Text((r.delta > 0 ? "+" : "") + r.delta, 345, ry, 16, r.delta >= 0 ? Teal : C(0xc0392b), 50);
            }
        }

        void MatchingScreen()
        {
            float y = H * .5f - 20, t = Time.time;
            Shell(Center, y, 352, 400, Paper);
            var st = mc.State;
            if (st == MatchClient.Phase.Failed || (!net.Ready && net.Error != ""))
            {
                Pic(frog, Center, y - 120, 120, White);
                Text(mc.FailReason != "" ? mc.FailReason : net.Error, Center, y - 20, 22, Ink);
                Text("인터넷 연결을 확인해 주세요", Center, y + 16, 16, Teal);
                Pill(Action.Online, "다시 찾기", Center, y + 90, 200, Gold);
                Pill(Action.Home, "홈으로", Center, y + 146, 160, Paper);
                return;
            }
            if (st == MatchClient.Phase.Searching || st == MatchClient.Phase.Idle)
            {
                float hop = Quiet ? 0 : Mathf.Abs(Mathf.Sin(t * 4)) * 22;
                Pic(frog, Center, y - 110 - hop, 128, White);
                int dots = 1 + (int)(t * 2.5f) % 3;
                Text("상대를 찾고 있어요" + new string('.', dots), Center, y + 6, 24, Ink);
                int sec = Mathf.FloorToInt(t - mc.SearchStart);
                Text($"{sec / 60}:{sec % 60:00}", Center, y + 42, 18, Teal);
                Pill(Action.CancelSearch, "그만 찾기", Center, y + 140, 180, Paper);
                return;
            }
            // 찾았어요: 나 vs 상대 카드
            float u = Quiet ? 1 : Mathf.Clamp01((t - matchedAt) / .4f);
            Text("상대를 찾았어요!", Center, y - 150, 26, Ink);
            float s = 1 + 2.70158f * Mathf.Pow(u - 1, 3) + 1.70158f * Mathf.Pow(u - 1, 2);
            Shell(Center - 88, y - 40, 150 * s, 130 * s, BoardView.Pink, 26);
            Shell(Center + 88, y - 40, 150 * s, 130 * s, BoardView.Mint, 26);
            Text("나", Center - 88, y - 78, 18, Ink); Text(net.Nick, Center - 88, y - 44, 17, Ink, 145); Text($"점수 {net.Rating}", Center - 88, y - 12, 15, Teal);
            Text("상대", Center + 88, y - 78, 18, Ink); Text(mc.Opp?.nick ?? "", Center + 88, y - 44, 17, Ink, 145); Text($"점수 {mc.Opp?.rating ?? 0}", Center + 88, y - 12, 15, Teal);
            Title("VS", Center, y - 40, 34);
            Text("각자 10수, 땅을 많이 모으면 승리!", Center, y + 70, 17, Teal);
            Text(st == MatchClient.Phase.Playing ? "곧 시작해요" : "연결하는 중...", Center, y + 110, 18, Ink);
        }

        /// <summary>온라인 대전 중 미션 카드 자리: 나/상대 땅, 차례, 남은 시간</summary>
        void OnlineCard(float y)
        {
            int me = mySeat, op = 3 - mySeat;
            Fill(170, y - 13, 104, 31, SeatColor(me)); Text($"나  {board.CountOwn(me)}", 170, y - 13, 19, Ink);
            Fill(282, y - 13, 112, 31, SeatColor(op)); Text($"{Short(SeatName(op))}  {board.CountOwn(op)}", 282, y - 13, 16, Ink, 112);
            Text($"{onlineLeft}수", 357, y - 13, 17, Ink);
            if (done) { Text("대전 종료", 248, y + 17, 20, Ink); return; }
            bool mine = onlineTurn == mySeat;
            float left = Mathf.Max(0, mc.SecondsUntil(onlineDeadline));
            string who = mine ? (pendingMove ? "보내는 중..." : "내 차례!") : "상대가 생각 중이에요";
            Text(who, 222, y + 17, 20, mine ? Teal : Ink);
            Fill(337, y + 17, 46, 24, left <= 5 && mine ? Coral : C(0xd8f3df), 12);
            Text($"{Mathf.CeilToInt(left)}초", 337, y + 17, 15, Ink);
        }
        static string Short(string s) { if (string.IsNullOrEmpty(s)) return "상대"; var p = s.Split(' '); return p.Length >= 2 ? p[1] : s; }

        void OnlineResult(float y)
        {
            var f = onlineFinal ?? new FinalInfo { result = "draw" };
            Text(f.result == "win" ? "승리!" : f.result == "lose" ? "아쉬워요!" : "무승부!", Center, y - 95, 36, Ink);
            Text($"나  {f.me}   :   {f.them}  {Short(SeatName(3 - mySeat))}", Center, y - 38, 25, Teal);
            Text($"대전 점수 {f.rating}  (" + (f.delta >= 0 ? "+" : "") + f.delta + ")", Center, y + 8, 21, f.delta >= 0 ? Ink : C(0xc0392b));
            Text(SeatName(3 - mySeat), Center, y + 40, 15, Teal);
        }

        void ToastLine(float y)
        {
            if (Time.time - lockMsgAt < 2.2f) { Fill(Center, y, 320, 34, Ink, 16); Text(lockMsg, Center, y, 16, White); }
        }
    }
}
