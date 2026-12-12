// 힌트용 탐색 (엔진의 solve / solveM 과 같은 순서로 같은 답을 냄)
using System.Collections.Generic;

namespace PopGrid
{
    public static class Solver
    {
        /// <summary>판 비우기: maxD 수 이내 최단 해 (반복 깊이 증가 탐색). 없으면 null.</summary>
        public static List<int> Solve(Board s, int maxD)
        {
            for (int d = 0; d <= maxD; d++)
            {
                var path = new List<int>();
                if (Dfs(s, d, path)) return path;
            }
            return null;
        }
        static bool Dfs(Board s, int d, List<int> path)
        {
            if (s.Cleared()) return true;
            if (d == 0) return false;
            for (int i = 0; i < s.Count; i++)
            {
                if (s.Wall[i] != 0) continue;
                var c = s.Clone(); c.Tap(i); path.Add(i);
                if (Dfs(c, d - 1, path)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        /// <summary>★ 구출: maxD 수 이내 최단 해 (마지막 수가 GoalTap). 없으면 null.</summary>
        public static List<int> SolveRescue(Board s, int[] T, int maxD)
        {
            for (int d = 1; d <= maxD; d++)
            {
                var path = new List<int>();
                if (DfsM(s, d, T, path)) return path;
            }
            return null;
        }
        static bool DfsM(Board s, int d, int[] T, List<int> path)
        {
            for (int i = 0; i < s.Count; i++) if (s.GoalTap(i, T)) { path.Add(i); return true; }
            if (d <= 1) return false;
            for (int i = 0; i < s.Count; i++)
            {
                if (s.Wall[i] != 0) continue;
                var c = s.Clone(); c.Tap(i); path.Add(i);
                if (DfsM(c, d - 1, T, path)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        /// <summary>힌트 탐색 깊이 제한 (엔진과 같음): 3×3 7수, 4×4 5수, 5×5 4수</summary>
        public static int HintDepth(int n, bool rescue) => rescue ? (n >= 5 ? 4 : 5) : (n >= 5 ? 4 : n == 4 ? 5 : 7);
    }
}
