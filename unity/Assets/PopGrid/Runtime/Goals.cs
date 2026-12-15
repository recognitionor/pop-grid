// 도전 과제(성취) · 랭킹 화면 · 최다 수 기록 표시
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public sealed partial class GameController
    {
        struct Goal { public string name, desc; public int have, need; public bool Done => have >= need; }
        readonly List<int> moves = new List<int>();
        ClearInfo clearInfo;
        List<string> newGoals = new List<string>();
        bool goalBadge;
        int rankTab, stageTab, improved;
        float firstTapAt = -1;
        bool nineFinish;
        int dewEarned, frogTaps; float frogAt;
        readonly HashSet<string> hintPaid = new HashSet<string>();
        static readonly string[] RankTabs = { "대전", "별", "번개왕", "물장구왕" };
        static readonly string[] StageTabs = { "번개왕", "물장구왕" };

        List<Goal> Goals()
        {
            int clears = 0, perfect = 0, boss = 0;
            foreach (var d in repo.Journey)
            {
                int s = Progress.Stars(d.id);
                if (s > 0) { clears++; if (d.IsRescue) boss++; }
                if (s == 3) perfect++;
            }
            int stars = Progress.Total(), wins = net.Profile?.w ?? 0, slow = net.Rank?.myTrollCount ?? 0;
            return new List<Goal>
            {
                new Goal { name = "첫 물방울", desc = "스테이지 1개 완료", have = clears, need = 1 },
                new Goal { name = "별 수집가", desc = "별 50개 모으기", have = stars, need = 50 },
                new Goal { name = "보스 사냥꾼", desc = "보스 5번 격파", have = boss, need = 5 },
                new Goal { name = "완벽주의자", desc = "별 3개로 30판 완료", have = perfect, need = 30 },
                new Goal { name = "첫 승리", desc = "온라인 대전 1승", have = wins, need = 1 },
                new Goal { name = "물장구왕", desc = "최다 수 기록 1개 보유", have = slow, need = 1 },
                new Goal { name = "별 부자", desc = "별 200개 모으기", have = stars, need = 200 },
                new Goal { name = "대전 고수", desc = "온라인 대전 10승", have = wins, need = 10 },
                new Goal { name = "연못의 왕", desc = "보스 20번 격파", have = boss, need = 20 },
                new Goal { name = "연못의 마술사", desc = "9칸 한 방 마무리", have = Progress.NineCount, need = 1 },
                new Goal { name = "한 방 장인", desc = "9칸 한 방 마무리 10판", have = Progress.NineCount, need = 10 },
            };
        }

        /// <summary>새로 달성한 과제를 찾아 저장. 가장 높은 달성 과제 이름이 칭호.</summary>
        void CheckGoals()
        {
            var g = Goals(); int mask = PlayerPrefs.GetInt("pg.goals", 0), now = mask;
            for (int i = 0; i < g.Count; i++)
                if (g[i].Done && (mask & (1 << i)) == 0) { now |= 1 << i; newGoals.Add(g[i].name); goalBadge = true; Wallet.AddDew(Wallet.DewGoal); }
            if (now != mask) { PlayerPrefs.SetInt("pg.goals", now); PlayerPrefs.Save(); }
        }
        string TitleName()
        {
            var g = Goals(); int mask = PlayerPrefs.GetInt("pg.goals", 0); string t = "";
            for (int i = 0; i < g.Count; i++) if ((mask & (1 << i)) != 0) t = g[i].name;
            return t;
        }

        string StageName(int i)
        {
            var list = repo.Journey; int boss = 0;
            for (int k = 0; k < i && k < list.Count; k++) if (list[k].IsRescue) boss++;
            return i < list.Count && list[i].IsRescue ? $"보스 {boss + 1}" : $"스테이지 {i - boss + 1}";
        }

        void SubmitClear()
        {
            clearInfo = null;
            if (!net.Ready || def == null) return;
            int ms = Mathf.RoundToInt((Time.time - firstTapAt) * 1000);
            StartCoroutine(net.SubmitClear(def.id, moves.ToArray(), ms, r =>
            {
                clearInfo = r;
                StartCoroutine(net.FetchRank(() => CheckGoals()));
            }));
        }

        void GoalsPanel(float y)
        {
            var g = Goals(); int mask = PlayerPrefs.GetInt("pg.goals", 0);
            for (int i = 0; i < g.Count; i++)
            {
                float ry = y - 136 + 26 * i; bool done = (mask & (1 << i)) != 0 || g[i].Done;
                Fill(Center, ry, 336, 23, done ? new Color(.52f, .84f, .27f, .45f) : new Color(.85f, .93f, .9f, .8f), 10);
                Text(g[i].name, 104, ry, 16, Ink, 130);
                Text(g[i].desc, 226, ry, 13, Teal, 150);
                Text(done ? "달성!" : $"{Mathf.Min(g[i].have, g[i].need)}/{g[i].need}", 340, ry, 14, done ? Ink : Teal, 70);
            }
        }

        void RankPanel(float y)
        {
            bool local = rankTown != null;
            bool mine = local && rankTown == MyTown;
            var idle = C(0xd7eee3);
            Pill(Action.Rank, "전국", 90, y - 187, 90, local ? idle : Gold, 0, 18);
            Pill(Action.LocalRank, "내 동네", 201, y - 187, 112, mine ? Gold : idle, 0, 18);
            Pill(Action.Map, "지역 지도", 321, y - 187, 106, local && !mine ? Gold : Blue, 0, 17);
            for (int k = 0; k < 4; k++) Pill(Action.RankTab, RankTabs[k], 87 + 82 * k, y - 131, 76, rankTab == k ? Gold : idle, k, 16);
            Text(rankTown?.name ?? "전국", Center, y - 90, 17, Ink);
            var r = local ? net.LocalRank : net.Rank;
            bool loading = local ? net.LoadingLocal : net.LoadingRank;
            if (loading || r == null)
            {
                Text(loading ? "불러오는 중..." : "순위를 불러오지 못했어요", Center, y + 14, 18, Teal);
                if (!loading) Pill(Action.RetryRank, "다시 시도", Center, y + 74, 144, Blue, 0, 17);
                return;
            }
            var rows = rankTab == 0 ? r.rating : rankTab == 1 ? r.stars : rankTab == 2 ? r.fast : r.troll;
            string unit = rankTab == 0 ? "점" : rankTab == 1 ? "개" : "판";
            Text(rankTab == 0 ? "온라인 대전 점수" : rankTab == 1 ? "퍼즐에서 모은 별" : rankTab == 2 ? "스테이지 번개왕 1위를 차지한 판 수" : "스테이지 물장구왕 1위를 차지한 판 수", Center, y - 67, 14, Teal);
            if (rows == null || rows.Length == 0) Text("아직 기록이 없어요. 첫 주인공이 되어 보세요!", Center, y, 16, Teal);
            else for (int k = 0; k < rows.Length && k < 7; k++)
            {
                var e = rows[k]; float ry = y - 36 + 28 * k;
                Fill(Center, ry, 336, 25, e.me ? Gold : k % 2 == 0 ? new Color(1, 1, 1, .7f) : new Color(.85f, .95f, .9f, .7f), 9);
                Text((k + 1).ToString(), 58, ry, 15, Ink, 30);
                Text(e.nick, 150, ry, 14, Ink, 150);
                Text(e.extra ?? "", 262, ry, 12, Teal, 90);
                Text($"{e.value}{unit}", 344, ry, 15, Ink, 70);
            }
            int my = rankTab == 0 ? r.myRating : rankTab == 1 ? r.myStars : rankTab == 2 ? r.myFast : r.myTroll;
            Text(local && !mine ? "이 동네 친구들의 순위예요" : my > 0 ? $"내 순위 {my}위" : rankTab == 0 ? "온라인 대전을 하면 순위에 올라요" : rankTab == 1 ? "퍼즐을 깨면 순위에 올라요" : rankTab == 2 ? "스테이지에서 가장 적은 수로 빨리 깨 보세요" : "연못에서 실컷 물장구치며 깨 보세요", Center, y + 165, 14, Ink);
        }

        /// <summary>결과 화면 아래 알림 띠들 (새 스킨, 과제 달성, 최다 수 기록)</summary>
        void ResultBanners(float y)
        {
            float by = y + 205;
            void Banner(Action a, string text, Color c)
            {
                float dy = Button(a, Center, by, 336, 48);
                Shell(Center, by + dy, 330, 40, c, 20);
                Text(text, Center, by + dy, 16, Ink, 320);
                by += 50;
            }
            int shown = 0;
            void Add(Action a, string text, Color c) { if (shown++ < 5) Banner(a, text, c); }
            if (dewEarned > 0) Add(Action.None, $"이슬 +{dewEarned}  (모은 이슬 {Wallet.Dew}개)", White);
            if (nineFinish) Add(Action.Goals, "9칸 한 방 마무리!  연못의 마술사  >", Gold);
            if (improved > 0) Add(Action.StageRank, $"내 최고 기록 갱신!  지난번보다 {improved}수 줄였어요  >", C(0xbfe6a0));
            if (clearInfo != null && clearInfo.ok)
                Add(Action.StageRank, clearInfo.isNew && clearInfo.mine && hist.Count > def.par ? $"물장구왕 등극!  {clearInfo.moves}수로 이 판 최다 수  >"
                    : $"이 판 번개왕 순위 {clearInfo.bestRank}위  /  물장구왕 {clearInfo.moves}수  >", C(0xcfe8ff));
            if (newGoals.Count > 0) Add(Action.Goals, "도전 과제 달성!  " + Brief(newGoals) + "  >", Gold);
            if (newSkins.Count > 0) Add(Action.Effects, "새 효과 획득!  " + Brief(newSkins) + "  >", C(0xffd1dc));
        }

        // 알림 띠에 들어갈 만큼만: 첫 이름 + '외 N개'
        static string Brief(List<string> names) => names.Count <= 1 ? string.Join("", names) : $"{names[0]} 외 {names.Count - 1}개";

        void ShopPanel(float y)
        {
            Pic(bulb, Center, y - 96, 86, White);
            Text("힌트가 없어요", Center, y - 28, 24, Ink);
            Text($"이슬 {Wallet.HintPrice}개로 힌트 1개를 살 수 있어요", Center, y + 6, 17, Teal);
            Text($"내 이슬 {Wallet.Dew}개", Center, y + 36, 19, Ink);
            if (Wallet.CanBuyHint) Pill(Action.BuyHint, $"힌트 사기 (이슬 {Wallet.HintPrice}개)", Center, y + 92, 260, Gold);
            else Text("별, 보스 격파, 도전 과제로 이슬을 모아요", Center, y + 92, 16, Teal);
        }

        void StageRankPanel(float y)
        {
            for (int k = 0; k < 2; k++) Pill(Action.StageTab, StageTabs[k], 128 + 164 * k, y - 128, 148, stageTab == k ? Gold : C(0xd7eee3), k, 18);
            Text(stageTab == 0 ? "가장 적은 수로, 같으면 더 빨리 깬 순서" : "가장 많은 수를 써서 깬 순서", Center, y - 92, 14, Teal);
            var r = net.Stage;
            if (r == null || def == null || r.level != def.id) { Text("불러오는 중...", Center, y, 18, Teal); return; }
            var rows = stageTab == 0 ? r.best : r.most;
            if (rows == null || rows.Length == 0) Text("아직 기록이 없어요. 첫 주인공이 되어 보세요!", Center, y, 16, Teal);
            else for (int k = 0; k < rows.Length && k < 7; k++)
            {
                var e = rows[k]; float ry = y - 62 + 28 * k;
                Fill(Center, ry, 336, 25, e.me ? Gold : k % 2 == 0 ? new Color(1, 1, 1, .7f) : new Color(.85f, .95f, .9f, .7f), 9);
                Text((k + 1).ToString(), 58, ry, 15, Ink, 30);
                Text(e.nick, 150, ry, 14, Ink, 150);
                Text(e.extra ?? "", 268, ry, 13, Teal, 80);
                Text($"{e.value}수", 344, ry, 15, Ink, 70);
            }
            int my = stageTab == 0 ? r.myBest : r.myMost;
            Text(my > 0 ? $"내 순위 {my}위" : "이 판을 깨면 순위에 올라요", Center, y + 138, 14, Ink);
        }
    }
}
