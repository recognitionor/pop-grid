using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace PopGrid
{
    [Serializable]
    public sealed class Town
    {
        public string key, name, label, prov;
        public int x, y;
        public Vector2 Point => new Vector2(x + .5f, y + .5f);
    }

    // Leaves의 한 바이트는 아래 배열의 인덱스 + 1. 물은 0. 원점은 왼쪽 위.
    [Serializable]
    public sealed class PondMap
    {
        public int width, height;
        public Town[] regions;
        public static PondMap Load() => JsonUtility.FromJson<PondMap>(Resources.Load<TextAsset>("Map/Towns").text);

        public byte[] LoadMask()
        {
            using var stream = new MemoryStream(Resources.Load<TextAsset>("Map/Leaves").bytes);
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            var mask = new byte[width * height];
            for (int n = 0; n < mask.Length;)
            {
                int read = gzip.Read(mask, n, mask.Length - n);
                if (read == 0) throw new InvalidDataException();
                n += read;
            }
            return mask;
        }

        public Town Find(string key)
        {
            foreach (var town in regions) if (town.key == key) return town;
            return null;
        }

        public Town Pick(byte[] mask, Vector2 p)
        {
            if (p.x < 0 || p.y < 0 || p.x >= width || p.y >= height) return null;
            int code = mask[(int)p.y * width + (int)p.x];
            return code == 0 ? null : regions[code - 1];
        }

        public List<string> Provinces()
        {
            var result = new List<string>();
            foreach (var town in regions) if (!result.Contains(town.prov)) result.Add(town.prov);
            return result;
        }

        public List<Town> InProvince(string province)
        {
            var result = Array.FindAll(regions, r => r.prov == province);
            Array.Sort(result, (a, b) => string.CompareOrdinal(a.name, b.name));
            return new List<Town>(result);
        }
    }

    // 필터가 지역 번호를 섞지 않도록 R8 텍스처를 점 샘플링. 집계가 바뀔 때만 작은 표를 갱신한다.
    sealed class LeafView : IDisposable
    {
        readonly PondMap map;
        readonly byte[] mask;
        readonly Material leaves, flower;
        readonly Texture2D ids, table;
        readonly Color32[] colors = new Color32[256];
        readonly Dictionary<string, RegionInfo> stats = new Dictionary<string, RegionInfo>();
        RegionData last;

        public LeafView(PondMap map, Material fx)
        {
            this.map = map;
            mask = map.LoadMask();
            ids = new Texture2D(map.width, map.height, TextureFormat.R8, false, true)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            ids.LoadRawTextureData(mask);
            ids.Apply(false, true);
            table = new Texture2D(256, 1, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            leaves = new Material(Resources.Load<Shader>("Map/LeavesMap"));
            leaves.SetTexture("_Towns", table);
            flower = new Material(fx);
            flower.SetFloat("_Shape", 3);
            flower.SetFloat("_P", 1);
            flower.SetColor("_Color", new Color32(255, 247, 225, 255));
            flower.SetColor("_Color2", new Color32(255, 99, 152, 255));
            UpdateTable(null);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(ids);
            UnityEngine.Object.Destroy(table);
            UnityEngine.Object.Destroy(leaves);
            UnityEngine.Object.Destroy(flower);
        }

        public Town Pick(Vector2 point) => map.Pick(mask, point);
        public RegionInfo Stats(Town town) => stats.TryGetValue(town.key, out var info) ? info : null;

        void UpdateTable(RegionData data)
        {
            last = data;
            stats.Clear();
            if (data?.list != null)
                foreach (var row in data.list)
                    if (row?.key != null) stats[row.key] = row;
            for (int i = 0; i < map.regions.Length; i++)
            {
                var town = map.regions[i];
                var info = Stats(town);
                float bloom = info == null ? 0 : .2f + .8f * Mathf.Clamp01(Mathf.Log10(1 + info.stars) / 3);
                colors[i + 1] = new Color(town.Point.x / map.width, town.Point.y / map.height, bloom, 1);
            }
            table.SetPixels32(colors);
            table.Apply(false);
        }

        public void Draw(Rect rect, Vector2 origin, Vector2 span, float zoom, Town home, Town selected, RegionData data)
        {
            if (data != last) UpdateTable(data);
            leaves.SetVector("_View", new Vector4(origin.x / map.width, origin.y / map.height, span.x / map.width, span.y / map.height));
            leaves.SetVector("_Pins", new Vector4(Array.IndexOf(map.regions, home) + 1, Array.IndexOf(map.regions, selected) + 1, zoom, 0));
            Graphics.DrawTexture(rect, ids, leaves);
        }

        public void Flower(Rect rect) => Graphics.DrawTexture(rect, Texture2D.whiteTexture, flower);
    }
}
