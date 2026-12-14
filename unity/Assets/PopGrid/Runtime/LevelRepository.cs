// 레벨 데이터 읽기 (design/DATA.md)
// 1) 앱에 내장된 Resources/Levels (출시 시점 데이터)  2) 원격에서 받아 캐시한 데이터 (dataVersion이 다를 때만 받음)
// 원격은 manifest.json → 바뀐 팩 다운로드 → sha256 확인 → 전부 성공했을 때만 캐시 교체.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace PopGrid
{
    public sealed class LevelRepository
    {
        public string DataVersion { get; private set; } = "";
        public string Source { get; private set; } = "";      // "내장" 또는 "원격 캐시"
        public List<LevelDef> Puzzle { get; } = new List<LevelDef>();
        public List<LevelDef> Rescue { get; } = new List<LevelDef>();
        /// <summary>진행 순서: 장마다 일반 10판 + 보스(별 구출) 1판. 보스 목록은 Resources/Levels/bosses.json</summary>
        public List<LevelDef> Journey { get; } = new List<LevelDef>();
        [Serializable] class BossList { public string[] bosses; }

        static string CacheDir => Path.Combine(Application.persistentDataPath, "levels");

        /// <summary>캐시가 있고 읽을 수 있으면 캐시, 아니면 내장 데이터.</summary>
        public void Load()
        {
            if (!TryLoadCache()) LoadBundled();
        }

        public void LoadBundled()
        {
            var manifest = Resources.Load<TextAsset>("Levels/manifest");
            var m = JsonUtility.FromJson<LevelManifest>(manifest.text);
            var texts = m.packs.Select(p => Resources.Load<TextAsset>("Levels/" + Path.GetFileNameWithoutExtension(p.file)).text);
            Fill(m, texts); Source = "내장";
        }

        bool TryLoadCache()
        {
            try
            {
                var mp = Path.Combine(CacheDir, "manifest.json");
                if (!File.Exists(mp)) return false;
                var m = JsonUtility.FromJson<LevelManifest>(File.ReadAllText(mp));
                if (m.schemaVersion > LevelSchema.Supported) return false;
                var texts = new List<string>();
                foreach (var p in m.packs)
                {
                    var bytes = File.ReadAllBytes(Path.Combine(CacheDir, p.file));
                    if (Sha256(bytes) != p.sha256) return false;
                    texts.Add(Encoding.UTF8.GetString(bytes));
                }
                Fill(m, texts); Source = "원격 캐시"; return true;
            }
            catch (Exception e) { Debug.LogWarning("레벨 캐시 읽기 실패, 내장 데이터 사용: " + e.Message); return false; }
        }

        void Fill(LevelManifest m, IEnumerable<string> packTexts)
        {
            Puzzle.Clear(); Rescue.Clear();
            foreach (var t in packTexts)
            {
                var pack = JsonUtility.FromJson<LevelPack>(t);
                (pack.mode == "rescue" ? Rescue : Puzzle).AddRange(pack.levels);
            }
            Puzzle.Sort((a, b) => a.stage.CompareTo(b.stage)); Rescue.Sort((a, b) => a.stage.CompareTo(b.stage));
            DataVersion = m.dataVersion;
            Journey.Clear();
            var bl = Resources.Load<TextAsset>("Levels/bosses");
            var bosses = bl ? JsonUtility.FromJson<BossList>(bl.text).bosses : new string[0];
            for (int i = 0; i < Puzzle.Count; i++)
            {
                Journey.Add(Puzzle[i]);
                if (i % 10 == 9 && i / 10 < bosses.Length) { var b = Rescue.Find(d => d.id == bosses[i / 10]); if (b != null) Journey.Add(b); }
            }
        }

        /// <summary>원격 확인. 새 데이터를 받아 캐시에 넣었으면 onDone(true). 다음 Load()부터 적용.</summary>
        public IEnumerator CheckRemote(string baseUrl, Action<bool, string> onDone)
        {
            baseUrl = baseUrl.TrimEnd('/');
            using (var req = UnityWebRequest.Get(baseUrl + "/manifest.json"))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { onDone(false, "목록 받기 실패: " + req.error); yield break; }
                var mText = req.downloadHandler.text;
                LevelManifest m;
                try { m = JsonUtility.FromJson<LevelManifest>(mText); } catch (Exception e) { onDone(false, "목록 형식 오류: " + e.Message); yield break; }
                if (m.schemaVersion > LevelSchema.Supported) { onDone(false, $"앱이 모르는 형식(v{m.schemaVersion})이라 건너뜀"); yield break; }
                if (m.dataVersion == DataVersion) { onDone(false, "이미 최신"); yield break; }

                var got = new Dictionary<string, byte[]>();
                foreach (var p in m.packs)
                {
                    using (var pr = UnityWebRequest.Get(baseUrl + "/" + p.file))
                    {
                        yield return pr.SendWebRequest();
                        if (pr.result != UnityWebRequest.Result.Success) { onDone(false, $"{p.file} 받기 실패"); yield break; }
                        var bytes = pr.downloadHandler.data;
                        if (Sha256(bytes) != p.sha256) { onDone(false, $"{p.file} 검증 실패"); yield break; }
                        got[p.file] = bytes;
                    }
                }
                try
                {
                    // 전부 받은 뒤에만 교체 (일부만 바뀐 상태를 만들지 않음)
                    var tmp = CacheDir + ".tmp";
                    if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                    Directory.CreateDirectory(tmp);
                    foreach (var kv in got) File.WriteAllBytes(Path.Combine(tmp, kv.Key), kv.Value);
                    File.WriteAllText(Path.Combine(tmp, "manifest.json"), mText);
                    if (Directory.Exists(CacheDir)) Directory.Delete(CacheDir, true);
                    Directory.Move(tmp, CacheDir);
                }
                catch (Exception e) { onDone(false, "캐시 저장 실패: " + e.Message); yield break; }
                onDone(true, "새 데이터 " + m.dataVersion);
            }
        }

        public static string Sha256(byte[] b)
        {
            using (var h = SHA256.Create())
            {
                var d = h.ComputeHash(b); var sb = new StringBuilder(64);
                foreach (var x in d) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    /// <summary>진행 저장: 레벨 id 기준 (순서가 바뀌어도 같은 판에 붙음).</summary>
    public static class Progress
    {
        [Serializable] class Data { public List<string> ids = new List<string>(); public List<int> stars = new List<int>(); }
        static Data d;
        static Data D { get { if (d == null) { try { d = JsonUtility.FromJson<Data>(PlayerPrefs.GetString("pg.stars", "")) ?? new Data(); } catch { d = new Data(); } } return d; } }
        public static int Stars(string id) { int k = D.ids.IndexOf(id); return k < 0 ? 0 : D.stars[k]; }
        /// <summary>모든 퍼즐에서 모은 최고 별의 합 (스킨 해금 기준)</summary>
        // 판별 내 최소 수 (개인 최고 기록 알림용), 9칸 한 방 마무리를 해 본 판
        [Serializable] class Best { public List<string> ids = new List<string>(); public List<int> moves = new List<int>(); public List<string> nine = new List<string>(); }
        static Best b;
        static Best B { get { if (b == null) { try { b = JsonUtility.FromJson<Best>(PlayerPrefs.GetString("pg.best", "")) ?? new Best(); } catch { b = new Best(); } } return b; } }
        /// <summary>이번 수를 기록하고 이전 최소 수를 돌려줌 (처음이면 0)</summary>
        public static int RecordMoves(string id, int moves, bool nine)
        {
            int k = B.ids.IndexOf(id), prev = k < 0 ? 0 : B.moves[k];
            if (k < 0) { B.ids.Add(id); B.moves.Add(moves); } else if (moves < prev) B.moves[k] = moves;
            if (nine && !B.nine.Contains(id)) B.nine.Add(id);
            PlayerPrefs.SetString("pg.best", JsonUtility.ToJson(B)); PlayerPrefs.Save();
            return prev;
        }
        public static int NineCount => B.nine.Count;
        public static int Total() { int n = 0; foreach (var x in D.stars) n += x; return n; }
        public static void Record(string id, int stars)
        {
            int k = D.ids.IndexOf(id);
            if (k < 0) { D.ids.Add(id); D.stars.Add(stars); } else if (stars > D.stars[k]) D.stars[k] = stars; else return;
            PlayerPrefs.SetString("pg.stars", JsonUtility.ToJson(D)); PlayerPrefs.Save();
        }
    }
}
