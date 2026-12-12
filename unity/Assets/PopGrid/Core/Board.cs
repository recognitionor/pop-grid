// 터지는 격자 규칙 엔진 (design/RULES.md). Unity 의존성 없음.
// 기준 구현: public/index.html 의 <script id="engine">. design/golden.json 으로 결과가 같은지 테스트함.
using System;
using System.Collections.Generic;

namespace PopGrid
{
    /// <summary>탭 한 번에 값이 바뀐 칸 하나. 화면 연출은 이 목록만 보고 재생한다.</summary>
    public struct CellChange
    {
        public int Cell;        // 칸 번호 (행 * N + 열)
        public int From, To;    // 이전 값, 새 값
        public bool Popped;     // 3을 넘어서 터졌나 (To = 0)
        public bool IceBroken;  // 터지면서 얼음이 사라졌나
        public int Ring;        // 누른 칸과의 거리: 0 = 누른 칸, 1 = 상하좌우, 2 = 대각선
        public int Add;         // 더해진 값 (+3 / +2 / +1)
    }

    public sealed class Board
    {
        // 누른 칸 기준 (행 변화, 열 변화, 더하는 값). 순서도 엔진과 같게 유지 (터진 칸 목록 순서).
        static readonly int[,] Off = { { 0, 0, 3 }, { -1, 0, 2 }, { 1, 0, 2 }, { 0, -1, 2 }, { 0, 1, 2 }, { -1, -1, 1 }, { -1, 1, 1 }, { 1, -1, 1 }, { 1, 1, 1 } };

        public readonly int N;
        public readonly int[] V, Ice, Wall, Own;   // Own: 대전용 땅 주인 (0 중립, 1 분홍, 2 민트)

        public Board(int n)
        {
            N = n; V = new int[n * n]; Ice = new int[n * n]; Wall = new int[n * n]; Own = new int[n * n];
        }
        public Board(int n, int[] v, int[] ice, int[] wall) : this(n)
        {
            Array.Copy(v, V, n * n);
            if (ice != null) Array.Copy(ice, Ice, n * n);
            if (wall != null) Array.Copy(wall, Wall, n * n);
        }
        public int Count => N * N;

        public Board Clone()
        {
            var b = new Board(N);
            Array.Copy(V, b.V, V.Length); Array.Copy(Ice, b.Ice, Ice.Length); Array.Copy(Wall, b.Wall, Wall.Length); Array.Copy(Own, b.Own, Own.Length);
            return b;
        }

        /// <summary>칸 i를 눌렀을 때 영향받는 칸 (판 안, 벽 포함). 순서는 Off 순서.</summary>
        public IEnumerable<(int cell, int add, int ring)> Targets(int i)
        {
            int r = i / N, c = i % N;
            for (int k = 0; k < 9; k++)
            {
                int rr = r + Off[k, 0], cc = c + Off[k, 1];
                if (rr < 0 || rr >= N || cc < 0 || cc >= N) continue;
                yield return (rr * N + cc, Off[k, 2], k == 0 ? 0 : k < 5 ? 1 : 2);
            }
        }

        public bool CanTap(int i) => i >= 0 && i < Count && Wall[i] == 0;

        /// <summary>탭: 누른 칸 +3, 상하좌우 +2, 대각선 +1. 3을 넘으면 0이 되고 얼음도 사라짐. 연쇄 없음.</summary>
        public List<CellChange> Tap(int i)
        {
            var ch = new List<CellChange>(9);
            foreach (var (t, a, ring) in Targets(i))
            {
                if (Wall[t] != 0) continue;
                int from = V[t], nv = from + a;
                var e = new CellChange { Cell = t, From = from, Ring = ring, Add = a };
                if (nv > 3) { V[t] = 0; e.Popped = true; e.IceBroken = Ice[t] != 0; Ice[t] = 0; e.To = 0; }
                else { V[t] = nv; e.To = nv; }
                ch.Add(e);
            }
            return ch;
        }

        public bool Cleared()
        {
            for (int k = 0; k < V.Length; k++) if (V[k] != 0 || Ice[k] != 0) return false;
            return true;
        }

        /// <summary>★ 구출 성공 탭: 이 탭으로 터지는 칸 집합이 T와 정확히 같음.</summary>
        public bool GoalTap(int i, int[] T)
        {
            if (Wall[i] != 0) return false;
            int c = 0;
            foreach (var (t, a, _) in Targets(i))
            {
                if (Wall[t] != 0) continue;
                if (V[t] + a > 3) { if (Array.IndexOf(T, t) < 0) return false; c++; }
            }
            return c == T.Length;
        }

        /// <summary>대전 탭: 터진 칸은 p의 땅. last(20번째 수)면 상대 땅이 터질 때 중립이 됨.</summary>
        public List<CellChange> VsTap(int i, int p, bool last)
        {
            var ch = Tap(i);
            foreach (var e in ch)
            {
                if (!e.Popped) continue;
                if (last && Own[e.Cell] == 3 - p) Own[e.Cell] = 0; else Own[e.Cell] = p;
            }
            return ch;
        }

        public int CountOwn(int p) { int n = 0; foreach (var o in Own) if (o == p) n++; return n; }
    }
}
