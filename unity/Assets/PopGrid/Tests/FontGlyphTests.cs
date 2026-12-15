// 화면 문구의 모든 글자가 주아체에 있는지 (없는 글자는 화면에서 빈칸이 됨: 예) · … ›)
// Unity의 Font.HasCharacter는 동적 폰트에서 없는 글자도 true를 돌려줘서 쓸 수 없음 → 폰트 파일의 cmap을 직접 읽음.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace PopGrid.Tests
{
    public class FontGlyphTests
    {
        static HashSet<int> Cmap(string path)
        {
            var d = File.ReadAllBytes(path);
            int U16(int o) => (d[o] << 8) | d[o + 1];
            long U32(int o) => ((long)d[o] << 24) | ((long)d[o + 1] << 16) | ((long)d[o + 2] << 8) | d[o + 3];
            int n = U16(4), cmap = -1;
            for (int i = 0; i < n; i++) { int r = 12 + 16 * i; if (d[r] == 'c' && d[r + 1] == 'm' && d[r + 2] == 'a' && d[r + 3] == 'p') cmap = (int)U32(r + 8); }
            var codes = new HashSet<int>();
            int nt = U16(cmap + 2);
            for (int i = 0; i < nt; i++)
            {
                int o = cmap + (int)U32(cmap + 4 + 8 * i + 4), fmt = U16(o);
                if (fmt == 4)
                {
                    int seg = U16(o + 6) / 2;
                    for (int k = 0; k < seg; k++) { int e = U16(o + 14 + 2 * k), s = U16(o + 16 + 2 * seg + 2 * k); for (int c = s; c <= e && c < 0xFFFF; c++) codes.Add(c); }
                }
                else if (fmt == 12)
                {
                    long ng = U32(o + 12);
                    for (int g = 0; g < ng; g++) { long s = U32(o + 16 + 12 * g), e = U32(o + 20 + 12 * g); for (long c = s; c <= e; c++) codes.Add((int)c); }
                }
            }
            return codes;
        }

        [Test]
        public void RegionNamesRenderInJua()
        {
            var codes = Cmap(Path.Combine(Application.dataPath, "PopGrid", "Resources", "Pond", "Jua.ttf"));
            var map = PondMap.Load();
            foreach (var town in map.regions)
                foreach (char ch in town.name + town.label + town.prov)
                    Assert.That(codes.Contains(ch), Is.True, $"{town.name} '{ch}' U+{(int)ch:X4}");
        }

        [Test]
        public void AllUiStringsRenderInJua()
        {
            var codes = Cmap(Path.Combine(Application.dataPath, "PopGrid", "Resources", "Pond", "Jua.ttf"));
            Assert.That(codes.Contains('물'), "검사기 확인: 있는 글자");
            Assert.That(codes.Contains('·'), Is.False, "검사기 확인: 주아체에 없는 가운뎃점은 없다고 나와야 함");
            var dir = Path.Combine(Application.dataPath, "PopGrid", "Runtime");
            var missing = new List<string>();
            foreach (var f in Directory.GetFiles(dir, "*.cs"))
            {
                int ln = 0;
                foreach (var raw in File.ReadLines(f))
                {
                    ln++;
                    if (raw.TrimStart().StartsWith("//")) continue;
                    foreach (Match m in Regex.Matches(raw, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                        foreach (char ch in m.Groups[1].Value)
                            if (ch > 127 && !codes.Contains(ch)) missing.Add($"{Path.GetFileName(f)}:{ln} '{ch}' U+{(int)ch:X4}");
                }
            }
            Assert.That(missing, Is.Empty, string.Join("\n", missing.Distinct().Take(20)));
        }
    }
}
