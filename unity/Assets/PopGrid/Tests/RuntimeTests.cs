// 힌트 탐색 한도, 원격 레벨 업데이트(캐시 교체·검증 실패 시 유지) 테스트
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PopGrid.Tests
{
    public class RuntimeTests
    {
        [Test]
        public void Hint_OffPathOnHardBoard_StaysWithinBudget()
        {
            var repo = new LevelRepository(); repo.LoadBundled();
            var hard = repo.Puzzle.Where(d => d.N == 4 && d.par >= 9).ToList();
            Assert.That(hard.Count, Is.GreaterThan(0));
            foreach (var d in hard.Take(3))
            {
                var b = d.ToBoard();
                int off = Enumerable.Range(0, 16).First(i => b.CanTap(i) && i != d.sol[0]);
                b.Tap(off);   // 정답에서 벗어난 한 수
                var sw = Stopwatch.StartNew();
                var sol = Solver.Solve(b, Solver.HintDepth(4, false));
                sw.Stop();
                Assert.That(Solver.LastNodes, Is.LessThanOrEqualTo(Solver.DefaultBudget + 1), d.id);
                Assert.That(sw.ElapsedMilliseconds, Is.LessThan(1500), d.id + " 시간");
                if (sol != null) { var c = b.Clone(); foreach (var i in sol) c.Tap(i); Assert.That(c.Cleared(), d.id); }
            }
        }

        [Test]
        public void Solver_FindsStoredParOnSmallBoards()
        {
            var repo = new LevelRepository(); repo.LoadBundled();
            foreach (var d in repo.Puzzle.Where(x => x.N == 3))
            {
                var sol = Solver.Solve(d.ToBoard(), d.par);
                Assert.That(sol, Is.Not.Null, d.id); Assert.That(sol.Count, Is.EqualTo(d.par), d.id);
                var b = d.ToBoard(); foreach (var i in sol) b.Tap(i); Assert.That(b.Cleared(), d.id);
            }
        }

        static string CacheDir => Path.Combine(Application.persistentDataPath, "levels");
        static string LevelsSrc => Path.Combine(Application.dataPath, "PopGrid", "Resources", "Levels");

        static string MakeServer(string dataVersion, bool corrupt)
        {
            var dir = Path.Combine(Path.GetTempPath(), "popgrid_remote_" + dataVersion);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(LevelsSrc, "*.json")) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            var m = JsonUtility.FromJson<LevelManifest>(File.ReadAllText(Path.Combine(dir, "manifest.json")));
            m.dataVersion = dataVersion;
            if (corrupt) m.packs[0].sha256 = new string('0', 64);
            File.WriteAllText(Path.Combine(dir, "manifest.json"), JsonUtility.ToJson(m));
            return "file://" + dir;
        }

        [UnityTest]
        public IEnumerator Remote_NewVersionSwapsCache_BadHashKeepsIt()
        {
            if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true);
            try
            {
                var repo = new LevelRepository(); repo.LoadBundled();
                int nP = repo.Puzzle.Count, nR = repo.Rescue.Count;

                bool? ok = null; string m = null;
                yield return repo.CheckRemote(MakeServer("test-2", false), (a, b) => { ok = a; m = b; });
                Assert.That(ok, Is.True, m);
                var r2 = new LevelRepository(); r2.Load();
                Assert.That(r2.Source, Is.EqualTo("원격 캐시")); Assert.That(r2.DataVersion, Is.EqualTo("test-2"));
                Assert.That(r2.Puzzle.Count, Is.EqualTo(nP)); Assert.That(r2.Rescue.Count, Is.EqualTo(nR));

                ok = null;
                yield return r2.CheckRemote(MakeServer("test-2", false), (a, b) => { ok = a; m = b; });
                Assert.That(ok, Is.False, "같은 버전이면 받지 않음"); Assert.That(m, Is.EqualTo("이미 최신"));

                ok = null;
                yield return r2.CheckRemote(MakeServer("test-3", true), (a, b) => { ok = a; m = b; });
                Assert.That(ok, Is.False, "sha256이 틀리면 실패"); StringAssert.Contains("검증 실패", m);
                var r3 = new LevelRepository(); r3.Load();
                Assert.That(r3.DataVersion, Is.EqualTo("test-2"), "검증 실패 시 이전 캐시 유지");
            }
            finally { if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true); }
        }
    }
}
