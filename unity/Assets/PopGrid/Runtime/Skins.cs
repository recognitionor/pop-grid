// 효과 스킨: 퍼즐 별을 모으면 해금. 기준은 Resources/Pond/skins.json (코드 수정 없이 조정).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public static class Skins
    {
        [Serializable] public class Entry { public int id, stars; }
        [Serializable] class Table { public Entry[] shot, clear; }
        static Table t;
        static Table T => t ??= Load();
        static Table Load()
        {
            var a = Resources.Load<TextAsset>("Pond/skins");
            return a ? JsonUtility.FromJson<Table>(a.text) : new Table { shot = new[] { new Entry { id = (int)ShotFx.Ripple } }, clear = new[] { new Entry { id = (int)ClearFx.Bloom } } };
        }
        public static IReadOnlyList<Entry> ShotList => T.shot;
        public static IReadOnlyList<Entry> ClearList => T.clear;

        public static int Need(bool clear, int id) { foreach (var e in clear ? T.clear : T.shot) if (e.id == id) return e.stars; return int.MaxValue; }
        public static bool Unlocked(bool clear, int id, int stars) => stars >= Need(clear, id);

        /// <summary>별이 before → after로 늘었을 때 새로 열린 스킨 이름들</summary>
        public static List<string> NewlyUnlocked(int before, int after)
        {
            var o = new List<string>();
            foreach (var e in T.shot) if (e.stars > before && e.stars <= after) o.Add(FxView.ShotNames[e.id]);
            foreach (var e in T.clear) if (e.stars > before && e.stars <= after) o.Add(FxView.ClearNames[e.id]);
            return o;
        }
        /// <summary>다음에 열릴 스킨까지 필요한 별 (없으면 -1)</summary>
        public static int NextGoal(int stars)
        {
            int best = int.MaxValue;
            foreach (var e in T.shot) if (e.stars > stars && e.stars < best) best = e.stars;
            foreach (var e in T.clear) if (e.stars > stars && e.stars < best) best = e.stars;
            return best == int.MaxValue ? -1 : best;
        }
        /// <summary>잠긴 효과를 끼고 있으면 기본으로 되돌림</summary>
        public static EffectChoice Sanitize(EffectChoice c, int stars)
        {
            if (!Unlocked(false, (int)c.Shot, stars)) c.Shot = ShotFx.Ripple;
            if (!Unlocked(true, (int)c.Clear, stars)) c.Clear = ClearFx.Bloom;
            return c;
        }
    }
}
