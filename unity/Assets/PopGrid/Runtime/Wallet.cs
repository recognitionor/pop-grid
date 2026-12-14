// 보상 재화 "이슬"과 힌트 개수, 스테이지 잠금 규칙, 테스트용 마스터 모드. 기기에 저장(PlayerPrefs).
using System.Collections.Generic;
using UnityEngine;

namespace PopGrid
{
    public static class Wallet
    {
        public const int HintPrice = 10, StartHints = 3;
        public const int DewPerStar = 1, DewBoss = 5, DewNine = 3, DewGoal = 10;

        public static int Dew => PlayerPrefs.GetInt("pg.dew", 0);
        public static int Hints => PlayerPrefs.GetInt("pg.hints", StartHints);
        /// <summary>테스트용: 켜면 모든 스테이지가 열림 (홈에서 개구리를 7번 누르면 바뀜)</summary>
        public static bool Master
        {
            get => PlayerPrefs.GetInt("pg.master", 0) != 0;
            set { PlayerPrefs.SetInt("pg.master", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void AddDew(int n) { if (n <= 0) return; PlayerPrefs.SetInt("pg.dew", Dew + n); PlayerPrefs.Save(); }
        public static bool CanBuyHint => Dew >= HintPrice;
        public static bool BuyHint()
        {
            if (!CanBuyHint) return false;
            PlayerPrefs.SetInt("pg.dew", Dew - HintPrice); PlayerPrefs.SetInt("pg.hints", Hints + 1); PlayerPrefs.Save();
            return true;
        }
        public static bool UseHint()
        {
            if (Hints <= 0) return false;
            PlayerPrefs.SetInt("pg.hints", Hints - 1); PlayerPrefs.Save();
            return true;
        }

        /// <summary>클리어 보상 이슬: 새로 딴 별마다 1, 보스 첫 격파 5, 그 판 첫 9칸 한 방 마무리 3</summary>
        public static int ClearReward(int starsBefore, int starsNow, bool boss, bool firstNine)
            => Mathf.Max(0, starsNow - starsBefore) * DewPerStar + (boss && starsBefore == 0 ? DewBoss : 0) + (firstNine ? DewNine : 0);

        /// <summary>n번째 판이 열려 있나: 앞의 일반 판을 모두 깼으면 열림. 보스는 안 깨도 지나갈 수 있음.</summary>
        public static bool Unlocked(IReadOnlyList<LevelDef> journey, int n, System.Func<string, int> stars)
        {
            if (Master) return true;
            for (int k = 0; k < n && k < journey.Count; k++)
                if (!journey[k].IsRescue && stars(journey[k].id) == 0) return false;
            return true;
        }
    }
}
