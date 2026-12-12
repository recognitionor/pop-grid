// 힌트용 탐색 (엔진의 solve / solveM 과 같은 순서로 같은 답을 냄)
// 폰(WebGL)에서는 한 프레임 안에서 돌기 때문에 탐색량 한도(budget)를 둠. 넘으면 null → 호출 쪽에서 "처음 판 + 저장된 정답"으로.
// 탐색 중에는 새 Board를 만들지 않고 값 배열을 깊이별로 재사용 (가비지 없음).
using System.Collections.Generic;

namespace PopGrid
{
    public static class Solver
    {
        public const int DefaultBudget = 150000;
        public static int LastNodes { get; private set; }

        sealed class Ctx
        {
            public int N, nc, budget, nodes; public int[] wall; public int[][] tv, ti, tc, ta; public int[] T;
            public bool Over => nodes > budget;
        }

        static Ctx Make(Board s, int maxD, int budget, int[] T)
        {
            var c = new Ctx { N = s.N, nc = s.Count, budget = budget, wall = s.Wall, T = T };
            c.tv = new int[maxD + 2][]; c.ti = new int[maxD + 2][];
            for (int k = 0; k < maxD + 2; k++) { c.tv[k] = new int[c.nc]; c.ti[k] = new int[c.nc]; }
            c.tc = new int[c.nc][]; c.ta = new int[c.nc][];
            for (int i = 0; i < c.nc; i++)
            {
                var cells = new List<int>(); var adds = new List<int>();
                foreach (var (t, a, _) in s.Targets(i)) { if (s.Wall[t] != 0) continue; cells.Add(t); adds.Add(a); }
                c.tc[i] = cells.ToArray(); c.ta[i] = adds.ToArray();
            }
            System.Array.Copy(s.V, c.tv[0], c.nc); System.Array.Copy(s.Ice, c.ti[0], c.nc);
            return c;
        }

        static void TapInto(Ctx c, int from, int i)
        {
            System.Array.Copy(c.tv[from], c.tv[from + 1], c.nc); System.Array.Copy(c.ti[from], c.ti[from + 1], c.nc);
            var v = c.tv[from + 1]; var ice = c.ti[from + 1]; var tc = c.tc[i]; var ta = c.ta[i];
            for (int k = 0; k < tc.Length; k++) { int t = tc[k], nv = v[t] + ta[k]; if (nv > 3) { v[t] = 0; ice[t] = 0; } else v[t] = nv; }
        }
        static bool Clear(Ctx c, int lv) { var v = c.tv[lv]; var ice = c.ti[lv]; for (int k = 0; k < c.nc; k++) if (v[k] != 0 || ice[k] != 0) return false; return true; }
        static bool Goal(Ctx c, int lv, int i)
        {
            if (c.wall[i] != 0) return false;
            var v = c.tv[lv]; var tc = c.tc[i]; var ta = c.ta[i]; int n = 0;
            for (int k = 0; k < tc.Length; k++) if (v[tc[k]] + ta[k] > 3) { if (System.Array.IndexOf(c.T, tc[k]) < 0) return false; n++; }
            return n == c.T.Length;
        }

        /// <summary>판 비우기: maxD 수 이내 최단 해. 없거나 탐색량을 넘으면 null.</summary>
        public static List<int> Solve(Board s, int maxD, int budget = DefaultBudget)
        {
            var c = Make(s, maxD, budget, null); var path = new List<int>();
            try
            {
                for (int d = 0; d <= maxD; d++) { path.Clear(); if (Dfs(c, 0, d, path)) return path; if (c.Over) return null; }
                return null;
            }
            finally { LastNodes = c.nodes; }
        }
        static bool Dfs(Ctx c, int lv, int d, List<int> path)
        {
            if (Clear(c, lv)) return true;
            if (d == 0 || ++c.nodes > c.budget) return false;
            for (int i = 0; i < c.nc; i++)
            {
                if (c.wall[i] != 0) continue;
                TapInto(c, lv, i); path.Add(i);
                if (Dfs(c, lv + 1, d - 1, path)) return true;
                path.RemoveAt(path.Count - 1);
                if (c.Over) return false;
            }
            return false;
        }

        /// <summary>★ 구출: maxD 수 이내 최단 해 (마지막 수가 GoalTap). 없거나 탐색량을 넘으면 null.</summary>
        public static List<int> SolveRescue(Board s, int[] T, int maxD, int budget = DefaultBudget)
        {
            var c = Make(s, maxD, budget, T); var path = new List<int>();
            try
            {
                for (int d = 1; d <= maxD; d++) { path.Clear(); if (DfsM(c, 0, d, path)) return path; if (c.Over) return null; }
                return null;
            }
            finally { LastNodes = c.nodes; }
        }
        static bool DfsM(Ctx c, int lv, int d, List<int> path)
        {
            for (int i = 0; i < c.nc; i++) if (Goal(c, lv, i)) { path.Add(i); return true; }
            if (d <= 1 || ++c.nodes > c.budget) return false;
            for (int i = 0; i < c.nc; i++)
            {
                if (c.wall[i] != 0) continue;
                TapInto(c, lv, i); path.Add(i);
                if (DfsM(c, lv + 1, d - 1, path)) return true;
                path.RemoveAt(path.Count - 1);
                if (c.Over) return false;
            }
            return false;
        }

        /// <summary>힌트 탐색 깊이 제한 (엔진과 같음): 3×3 7수, 4×4 5수, 5×5 4수</summary>
        public static int HintDepth(int n, bool rescue) => rescue ? (n >= 5 ? 4 : 5) : (n >= 5 ? 4 : n == 4 ? 5 : 7);
    }
}
