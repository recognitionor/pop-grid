// 스킨 해금 계산, 서버 메시지 해석, 점수 표시
using NUnit.Framework;
using UnityEngine;

namespace PopGrid.Tests
{
    public class OnlineSkinTests
    {
        [Test]
        public void Skins_DefaultsFree_ThresholdsAscendAndCoverAll()
        {
            Assert.That(Skins.Unlocked(false, (int)ShotFx.Ripple, 0), "물결은 처음부터");
            Assert.That(Skins.Unlocked(true, (int)ClearFx.Bloom, 0), "꽃 피우기는 처음부터");
            Assert.That(Skins.ShotList.Count, Is.EqualTo(FxView.ShotNames.Length), "모든 탭 효과에 기준이 있어야 함");
            Assert.That(Skins.ClearList.Count, Is.EqualTo(FxView.ClearNames.Length));
            foreach (var e in Skins.ShotList) Assert.That(e.stars, Is.InRange(0, 900));
            foreach (var e in Skins.ClearList) Assert.That(e.stars, Is.InRange(0, 900));
        }

        [Test]
        public void Skins_NewlyUnlocked_OnlyCrossedThresholds()
        {
            int a = Skins.Need(false, (int)ShotFx.Spray);
            var got = Skins.NewlyUnlocked(a - 1, a);
            Assert.That(got, Does.Contain(FxView.ShotNames[(int)ShotFx.Spray]));
            Assert.That(Skins.NewlyUnlocked(a, a), Is.Empty, "별이 안 늘면 없음");
            Assert.That(Skins.NewlyUnlocked(0, 900).Count, Is.EqualTo(Skins.ShotList.Count + Skins.ClearList.Count - 2), "기본 2개 빼고 전부");
            Assert.That(Skins.NextGoal(0), Is.GreaterThan(0));
            Assert.That(Skins.NextGoal(900), Is.EqualTo(-1));
        }

        [Test]
        public void Skins_SanitizeLockedChoice()
        {
            var c = new EffectChoice { Shot = ShotFx.Bubbles, Clear = ClearFx.Rainbow };
            var s = Skins.Sanitize(c, 0);
            Assert.That(s.Shot, Is.EqualTo(ShotFx.Ripple)); Assert.That(s.Clear, Is.EqualTo(ClearFx.Bloom));
            Assert.That(Skins.Sanitize(c, 900).Shot, Is.EqualTo(ShotFx.Bubbles));
        }

        [Test]
        public void Journey_TenStagesThenBoss()
        {
            var repo = new LevelRepository(); repo.LoadBundled();
            Assert.That(repo.Journey.Count, Is.EqualTo(220));
            var ids = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < repo.Journey.Count; i++)
            {
                Assert.That(repo.Journey[i].IsRescue, Is.EqualTo(i % 11 == 10), "11번째마다 보스: " + i);
                Assert.That(ids.Add(repo.Journey[i].id), "중복 없음");
            }
            Assert.That(repo.Journey[10].T.Length, Is.EqualTo(1), "첫 보스는 별 1칸");
            var c = JsonUtility.FromJson<ClearInfo>("{\"ok\":true,\"stars\":3,\"total\":9,\"moves\":37,\"nick\":\"졸린 올챙이 204\",\"mine\":true,\"isNew\":true}");
            Assert.That(c.ok && c.mine && c.isNew && c.moves == 37);
            var r = JsonUtility.FromJson<RankData>("{\"rating\":[],\"stars\":[{\"nick\":\"a\",\"value\":3,\"extra\":\"\",\"me\":true}],\"troll\":[],\"myStars\":1,\"myTrollCount\":2}");
            Assert.That(r.stars[0].me && r.myStars == 1 && r.myTrollCount == 2);
        }

        [Test]
        public void StageLock_And_Wallet()
        {
            var repo = new LevelRepository(); repo.LoadBundled();
            bool master = Wallet.Master; Wallet.Master = false;
            try
            {
                var cleared = new System.Collections.Generic.HashSet<string>();
                System.Func<string, int> stars = id => cleared.Contains(id) ? 3 : 0;
                Assert.That(Wallet.Unlocked(repo.Journey, 0, stars)); Assert.That(Wallet.Unlocked(repo.Journey, 1, stars), Is.False, "1판을 안 깨면 2판은 잠김");
                for (int i = 0; i < 10; i++) cleared.Add(repo.Journey[i].id);
                Assert.That(Wallet.Unlocked(repo.Journey, 10, stars), "보스 열림");
                Assert.That(Wallet.Unlocked(repo.Journey, 11, stars), "보스는 안 깨도 다음 장 첫 판이 열림");
                Assert.That(Wallet.Unlocked(repo.Journey, 12, stars), Is.False);
                Wallet.Master = true; Assert.That(Wallet.Unlocked(repo.Journey, 200, stars), "테스트 모드는 전부 열림");
            }
            finally { Wallet.Master = master; }
            Assert.That(Wallet.ClearReward(0, 3, false, false), Is.EqualTo(3));
            Assert.That(Wallet.ClearReward(2, 3, false, true), Is.EqualTo(1 + Wallet.DewNine));
            Assert.That(Wallet.ClearReward(0, 2, true, false), Is.EqualTo(2 + Wallet.DewBoss));
            Assert.That(Wallet.ClearReward(3, 3, true, false), Is.EqualTo(0), "다시 깨면 보상 없음");
        }

        [Test]
        public void ServerMessages_Parse()
        {
            var st = JsonUtility.FromJson<ServerMsg>("{\"type\":\"state\",\"you\":2,\"players\":[{\"nick\":\"졸린 올챙이 482\",\"rating\":1000},{\"nick\":\"신난 수달 101\",\"rating\":1012}],\"v\":[" + string.Join(",", new int[25]) + "],\"own\":[" + string.Join(",", new int[25]) + "],\"turn\":1,\"left\":20,\"deadline\":1700000020000,\"now\":1700000000000}");
            Assert.That(st.you, Is.EqualTo(2)); Assert.That(st.players[1].nick, Is.EqualTo("신난 수달 101")); Assert.That(st.v.Length, Is.EqualTo(25));
            var mv = JsonUtility.FromJson<ServerMsg>("{\"type\":\"move\",\"by\":1,\"cell\":12,\"auto\":true,\"popped\":[6,12],\"turn\":2,\"left\":19}");
            Assert.That(mv.cell, Is.EqualTo(12)); Assert.That(mv.auto); Assert.That(mv.popped, Is.EqualTo(new[] { 6, 12 }));
            var end = JsonUtility.FromJson<ServerMsg>("{\"type\":\"end\",\"result\":\"win\",\"me\":15,\"them\":7,\"delta\":20,\"rating\":1020}");
            Assert.That(end.result, Is.EqualTo("win")); Assert.That(end.delta, Is.EqualTo(20));
            var ended = JsonUtility.FromJson<ServerMsg>("{\"type\":\"ended\",\"you\":1,\"final\":{\"result\":\"lose\",\"me\":7,\"them\":15,\"delta\":-20,\"rating\":980}}");
            Assert.That(ended.final.result, Is.EqualTo("lose")); Assert.That(ended.final.rating, Is.EqualTo(980));
            var matched = JsonUtility.FromJson<ServerMsg>("{\"type\":\"matched\",\"room\":\"abc\",\"opp\":{\"nick\":\"용감한 거북이 625\",\"rating\":993}}");
            Assert.That(matched.opp.nick, Is.EqualTo("용감한 거북이 625"));
        }

        [Test]
        public void LocalVsTapMatchesServerShape()
        {
            // 온라인에서 연출용으로 로컬 VsTap을 돌린 뒤 서버 값으로 덮어씀 → 같은 판이면 결과가 같아야 함 (골든 테스트가 보장)
            var b = new Board(5); for (int i = 0; i < 25; i++) b.V[i] = i % 3;
            var ch = b.VsTap(12, 1, false);
            Assert.That(ch.Count, Is.EqualTo(9));
        }
    }
}
