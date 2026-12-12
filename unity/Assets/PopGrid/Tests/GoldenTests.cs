// 웹 엔진(기준 구현)이 만든 design/golden.json 과 C# 엔진 결과가 같은지 확인.
// 레벨 데이터(Resources/Levels)의 정답·최소 수도 C# 엔진으로 다시 확인.
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PopGrid.Tests
{
    public class GoldenTests
    {
        [Serializable] class BoardIn { public int N; public int[] v, ice, wall, own; }
        [Serializable] class BoardOut { public int[] v, ice, own; }
        [Serializable] class Case { public BoardIn @in; public int tap; public BoardOut @out; public int[] popped; public bool cleared; public int[] T; public bool goalTap; }
        [Serializable] class Battle { public BoardIn @in; public int tap, player; public bool last; public BoardOut @out; public int[] popped; }
        [Serializable] class Golden { public Case[] cases; public Battle[] battle; }

        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        static Golden Load() => JsonUtility.FromJson<Golden>(File.ReadAllText(Path.Combine(Repo, "design", "golden.json")));

        [Test]
        public void Tap_MatchesWebEngine()
        {
            var g = Load();
            Assert.That(g.cases.Length, Is.EqualTo(400));
            int goalCases = 0;
            foreach (var c in g.cases)
            {
                var b = new Board(c.@in.N, c.@in.v, c.@in.ice, c.@in.wall);
                bool? goal = null;
                if (c.T != null && c.T.Length > 0) { goal = b.GoalTap(c.tap, c.T); goalCases++; }
                var ch = b.Tap(c.tap);
                CollectionAssert.AreEqual(c.@out.v, b.V, "값");
                CollectionAssert.AreEqual(c.@out.ice, b.Ice, "얼음");
                CollectionAssert.AreEqual(c.popped, ch.Where(e => e.Popped).Select(e => e.Cell).OrderBy(x => x).ToArray(), "터진 칸");
                Assert.That(b.Cleared(), Is.EqualTo(c.cleared), "클리어");
                if (goal.HasValue) Assert.That(goal.Value, Is.EqualTo(c.goalTap), "★ 판정");
            }
            Assert.That(goalCases, Is.GreaterThan(50));
        }

        [Test]
        public void VersusTap_MatchesWebEngine()
        {
            var g = Load();
            Assert.That(g.battle.Length, Is.EqualTo(120));
            int erased = 0;
            foreach (var c in g.battle)
            {
                var b = new Board(5, c.@in.v, null, null);
                Array.Copy(c.@in.own, b.Own, 25);
                var ch = b.VsTap(c.tap, c.player, c.last);
                CollectionAssert.AreEqual(c.@out.v, b.V, "값");
                CollectionAssert.AreEqual(c.@out.own, b.Own, "땅");
                CollectionAssert.AreEqual(c.popped, ch.Where(e => e.Popped).Select(e => e.Cell).OrderBy(x => x).ToArray());
                if (c.last && ch.Any(e => e.Popped && c.@in.own[e.Cell] == 3 - c.player)) erased++;
            }
            Assert.That(erased, Is.GreaterThan(10), "마지막 수 지우기 케이스가 포함돼야 함");
        }

        static LevelPack[] Packs(string mode) => Resources.LoadAll<TextAsset>("Levels")
            .Where(t => t.name.StartsWith(mode + "-")).OrderBy(t => t.name)
            .Select(t => JsonUtility.FromJson<LevelPack>(t.text)).ToArray();

        [Test]
        public void BundledLevels_SolutionsClearAtLastMove()
        {
            int n = 0;
            foreach (var mode in new[] { "puzzle", "rescue" })
                foreach (var p in Packs(mode))
                    foreach (var d in p.levels)
                    {
                        n++;
                        var b = d.ToBoard();
                        Assert.That(d.sol.Length, Is.EqualTo(d.par), d.id);
                        for (int k = 0; k < d.sol.Length; k++)
                        {
                            bool last = k == d.sol.Length - 1;
                            Assert.That(b.CanTap(d.sol[k]), d.id);
                            if (d.IsRescue) Assert.That(b.GoalTap(d.sol[k], d.T), Is.EqualTo(last), $"{d.id} {k + 1}수째 ★");
                            b.Tap(d.sol[k]);
                            if (!d.IsRescue) Assert.That(b.Cleared(), Is.EqualTo(last), $"{d.id} {k + 1}수째 클리어");
                        }
                    }
            Assert.That(n, Is.GreaterThanOrEqualTo(100));
        }

        [Test]
        public void BundledLevels_NoShorterSolution_SmallBoards()
        {
            // 엔진 탐색은 메모 없이 느리므로, 탐색량이 작은 판만 (3×3 전부, 4×4 par≤6, 5×5 par≤5)
            int n = 0;
            foreach (var mode in new[] { "puzzle", "rescue" })
                foreach (var p in Packs(mode))
                    foreach (var d in p.levels)
                    {
                        int lim = d.N == 3 ? 99 : d.N == 4 ? 6 : 5;
                        if (d.par > lim) continue;
                        n++;
                        var shorter = d.IsRescue ? Solver.SolveRescue(d.ToBoard(), d.T, d.par - 1, int.MaxValue) : Solver.Solve(d.ToBoard(), d.par - 1, int.MaxValue);
                        Assert.That(shorter, Is.Null, $"{d.id}: {d.par - 1}수 이하 해법 있음");
                    }
            Assert.That(n, Is.GreaterThan(30));
        }

        [Test]
        public void Stars_FollowParAndNext()
        {
            var d = new LevelDef { par = 4, next = 6 };
            Assert.That(d.Stars(3), Is.EqualTo(3)); Assert.That(d.Stars(4), Is.EqualTo(3));
            Assert.That(d.Stars(5), Is.EqualTo(2)); Assert.That(d.Stars(6), Is.EqualTo(2)); Assert.That(d.Stars(7), Is.EqualTo(1));
            d.next = -1; Assert.That(d.Stars(99), Is.EqualTo(2));
        }

        [Test]
        public void Ai_LevelsAreOrdered()
        {
            // 컴퓨터끼리 자리 바꿔 60판씩: 어려움 > 보통 > 쉬움 (웹 시뮬레이션: 92~97%)
            double Rate(AiLevel a, AiLevel b, int games, int seed)
            {
                var rng = new System.Random(seed); double w = 0;
                for (int g = 0; g < games; g++)
                    for (int seat = 0; seat < 2; seat++)
                    {
                        var vs = new VersusGame(rng); vs.Start();
                        int aSide = seat == 0 ? vs.Turn : 3 - vs.Turn;
                        while (!vs.Over) vs.Play(vs.AiMove(vs.Turn == aSide ? a : b));
                        int me = vs.B.CountOwn(aSide), op = vs.B.CountOwn(3 - aSide);
                        w += me > op ? 1 : me == op ? .5 : 0;
                    }
                return w / (games * 2);
            }
            Assert.That(Rate(AiLevel.Normal, AiLevel.Easy, 60, 1), Is.GreaterThan(.85));
            Assert.That(Rate(AiLevel.Hard, AiLevel.Normal, 30, 2), Is.GreaterThan(.8));
        }
    }
}
