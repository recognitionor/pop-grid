// 2인 대전 (땅따먹기) 규칙 + 컴퓨터 3단계. design/RULES.md 4절.
using System;

namespace PopGrid
{
    public enum AiLevel { Off = 0, Easy = 1, Normal = 2, Hard = 3 }

    public sealed class VersusGame
    {
        public const int Size = 5, TotalMoves = 20;
        public Board B { get; private set; }
        public int Turn { get; private set; }     // 1 분홍, 2 민트
        public int Left { get; private set; }     // 남은 수 (1이면 마지막 수)
        public int First { get; private set; }
        public bool Over => Left == 0;
        public bool IsLastMove => Left == 1;
        readonly Random rng;

        public VersusGame(Random rng = null) { this.rng = rng ?? new Random(); First = 2; }

        /// <summary>새 판: 값 0~2 무작위, 선공은 판마다 교대.</summary>
        public void Start()
        {
            B = new Board(Size);
            for (int i = 0; i < B.Count; i++) B.V[i] = rng.Next(3);
            First = 3 - First; Turn = First; Left = TotalMoves;
        }

        public System.Collections.Generic.List<CellChange> Play(int i)
        {
            var ch = B.VsTap(i, Turn, IsLastMove);
            Left--; Turn = 3 - Turn;
            return ch;
        }

        // ---------- 컴퓨터 ----------
        static int Diff(Board s, int p) { int d = 0; foreach (var o in s.Own) d += (o == p ? 1 : 0) - (o == 3 - p ? 1 : 0); return d; }

        /// <summary>지금 차례(p = Turn)를 위한 수. left = 남은 수.</summary>
        public int AiMove(AiLevel lv) => AiMove(B, Turn, Left, lv, rng);

        public static int AiMove(Board s, int p, int left, AiLevel lv, Random rng)
        {
            bool last = left == 1;
            if (lv == AiLevel.Easy && rng.NextDouble() < .4) return rng.Next(25);
            double best = -1e9; int bi = 0;
            for (int i = 0; i < s.Count; i++)
            {
                var c = s.Clone(); c.VsTap(i, p, last);
                double d = Diff(c, p), sc = d;
                if (lv == AiLevel.Normal)
                {
                    double worst = 0;
                    if (left > 1)
                    {
                        bool l2 = left == 2;
                        for (int j = 0; j < s.Count; j++)
                        {
                            var c2 = c.Clone(); c2.VsTap(j, 3 - p, l2);
                            double loss = d - Diff(c2, p); if (loss > worst) worst = loss;
                        }
                    }
                    sc = d - .7 * worst;
                }
                else if (lv == AiLevel.Hard) sc = AB(c, left - 1, 2, 3 - p, p, -999, 999);
                sc += rng.NextDouble() * .1;
                if (sc > best) { best = sc; bi = i; }
            }
            return bi;
        }

        /// <summary>알파베타 미니맥스. q = 둘 사람, left = 남은 수(1이면 마지막 수 규칙).</summary>
        static int AB(Board s, int left, int d, int q, int p, int a, int b)
        {
            if (d == 0 || left == 0) return Diff(s, p);
            bool me = q == p; int best = me ? -999 : 999;
            for (int i = 0; i < s.Count; i++)
            {
                var c = s.Clone(); c.VsTap(i, q, left == 1);
                int v = AB(c, left - 1, d - 1, 3 - q, p, a, b);
                if (me) { if (v > best) best = v; if (best > a) a = best; }
                else { if (v < best) best = v; if (best < b) b = best; }
                if (a >= b) break;
            }
            return best;
        }
    }
}
