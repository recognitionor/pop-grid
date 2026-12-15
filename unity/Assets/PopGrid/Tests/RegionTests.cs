using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PopGrid.Tests
{
    public class RegionTests
    {
        [Test]
        public void AllMarkersPickTheirOwnDistrict()
        {
            var map = PondMap.Load();
            byte[] mask = map.LoadMask();
            Assert.That(map.regions.Length, Is.EqualTo(167));
            Assert.That(mask.Length, Is.EqualTo(map.width * map.height));
            var keys = new HashSet<string>();
            foreach (var t in map.regions)
            {
                Assert.That(keys.Add(t.key), Is.True, t.name);
                Assert.That(map.Pick(mask, t.Point), Is.SameAs(t), t.name);
                Assert.That(map.Find(t.key), Is.SameAs(t), t.name);
            }
            Assert.That(map.Pick(mask, Vector2.zero), Is.Null);
            Assert.That(map.Pick(mask, new Vector2(-.1f, 100)), Is.Null);
            Assert.That(map.Pick(mask, new Vector2(map.width, map.height)), Is.Null);
            Assert.That(map.Find(""), Is.Null);
            Assert.That(map.Find("11000").name, Is.EqualTo("서울특별시"));
            Assert.That(Resources.Load<Shader>("Map/LeavesMap"), Is.Not.Null);
        }

        [Test]
        public void ProvincePickerIncludesEveryTownExactlyOnce()
        {
            var map = PondMap.Load();
            var provinces = map.Provinces();
            Assert.That(provinces.Count, Is.EqualTo(17));
            var keys = new HashSet<string>();
            foreach (var prov in provinces)
            {
                var choices = map.InProvince(prov);
                Assert.That(choices, Is.Not.Empty);
                foreach (var t in choices)
                {
                    Assert.That(t.prov, Is.EqualTo(prov));
                    Assert.That(keys.Add(t.key), Is.True, t.name);
                }
            }
            Assert.That(keys.Count, Is.EqualTo(map.regions.Length));
            Assert.That(map.InProvince("경기").Count, Is.EqualTo(31));
            Assert.That(map.InProvince("경기").Exists(t => t.name == "경기 광주시"));
            Assert.That(map.InProvince("광주")[0].name, Is.EqualTo("광주광역시"));
        }

        [Test]
        public void ProfileAndSparseRegionTotalsUseStringKeys()
        {
            var map = PondMap.Load();
            var profile = JsonUtility.FromJson<OnlineProfile>("{\"region\":\"11000\"}");
            var data = JsonUtility.FromJson<RegionData>("{\"my\":\"11000\",\"list\":[{\"key\":\"11000\",\"players\":12,\"stars\":340,\"top\":\"졸린 올챙이 204\"}]}");
            Assert.That(map.Find(data.my), Is.SameAs(map.Find(profile.region)));
            var row = data.list[0];
            Assert.That(row.key, Is.EqualTo(profile.region));
            Assert.That(row.players, Is.EqualTo(12));
            Assert.That(row.stars, Is.EqualTo(340));
            Assert.That(row.top, Is.EqualTo("졸린 올챙이 204"));
        }
    }
}
