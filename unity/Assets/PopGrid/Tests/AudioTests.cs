// 합성한 소리가 실제로 소리가 나는지(무음·찢어짐 아님), 배경음악 길이가 박자에 맞는지
using NUnit.Framework;
using UnityEngine;

namespace PopGrid.Tests
{
    public class AudioTests
    {
        [Test]
        public void Clips_AreAudibleAndNotClipped()
        {
            var go = new GameObject("audio-test");
            try
            {
                var a = new PondAudio(go);
                var music = go.GetComponents<AudioSource>()[^1].clip;
                Assert.That(music.name, Is.EqualTo("music"), "받아 온 배경음악을 써야 함");
                Assert.That(music.length, Is.EqualTo(96f).Within(.01f), "44마디(110bpm) 반복 길이");
                foreach (var n in new[] { "tap", "grow", "pop", "ice", "click", "clear", "lose" }) Assert.That(Resources.Load<AudioClip>("Pond/Audio/" + n), Is.Not.Null, n);
                var f = typeof(PondAudio).GetField("clips", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var list = (System.Collections.Generic.List<AudioClip>)f.GetValue(a);
                Assert.That(list.Count, Is.GreaterThanOrEqualTo(20));
                foreach (var c in list)
                {
                    var d = new float[c.samples]; c.GetData(d, 0);
                    float peak = 0; double sum = 0;
                    foreach (var x in d) { Assert.That(float.IsNaN(x), Is.False, c.name); peak = Mathf.Max(peak, Mathf.Abs(x)); sum += x * x; }
                    Assert.That(peak, Is.InRange(.03f, 1f), c.name + " 최대 음량");
                    Assert.That(System.Math.Sqrt(sum / d.Length), Is.GreaterThan(.002), c.name + " 평균 음량");
                }
                a.Dispose();
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
