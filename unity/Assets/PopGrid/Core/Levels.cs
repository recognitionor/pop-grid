// 레벨 데이터 모델 (design/DATA.md). 필드 이름은 JSON과 같음 (JsonUtility로 읽음).
using System;

namespace PopGrid
{
    [Serializable]
    public class LevelDef
    {
        public string id;
        public int stage, chapter;
        public string chapterName;
        public int N;
        public int[] v, ice, wall, T, sol;
        public int par, next;
        public string intro;

        public bool IsRescue => T != null && T.Length > 0;
        public Board ToBoard() => new Board(N, v, ice, wall);

        /// <summary>별: par 이내 3개, next 이내 2개 (next = -1이면 par 초과는 모두 2개), 그 외 1개.</summary>
        public int Stars(int used) => used <= par ? 3 : next <= 0 ? 2 : used <= next ? 2 : 1;
    }

    [Serializable]
    public class LevelPack
    {
        public int schemaVersion;
        public string dataVersion;
        public string mode;          // "puzzle" | "rescue"
        public LevelDef[] levels;
    }

    [Serializable]
    public class PackInfo
    {
        public string mode, file, sha256;
        public int first, last, count, bytes;
    }

    [Serializable]
    public class LevelManifest
    {
        public int schemaVersion;
        public string dataVersion;
        public PackInfo[] packs;
    }

    public static class LevelSchema
    {
        /// <summary>이 앱이 읽을 수 있는 가장 높은 schemaVersion. 원격 데이터가 이보다 높으면 내장 데이터를 씀.</summary>
        public const int Supported = 1;
    }
}
