using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 해역마다 받은 별의 기록. 메인 미션 1개와 서브 미션 2개, 모두 3개다.
    /// 전투가 끝나면 미션 쪽에서 Record(StageLoader.StageId, 메인, 서브1, 서브2)를 부르고, 지도(SeaMap, SeaChart)가 Has와 Count로 읽는다.
    /// 로그라이크라서 컴퓨터에 저장하지 않는다. static이라 마을과 전투를 오가도 남고, 게임을 끄거나 다시 시작하면(NewRun) 사라진다(ItemBag과 같은 방식).
    /// 개수가 아니라 별마다 받았는지를 적는 이유: 개수만 적으면 같은 미션을 두 번 깼을 때 별이 두 개로 세어진다.
    /// </summary>
    public static class StageStars
    {
        public const int PerStage = 3; // 해역 하나의 별 수. 0번 = 메인, 1번과 2번 = 서브
        private static readonly Dictionary<int, int> stars = new Dictionary<int, int>(); // 해역 번호마다 받은 별의 비트 묶음. 별이 없는 해역은 들어 있지 않다

        /// <summary>별이 바뀐 순간 알림. SeaMap이 지도가 켜져 있는 동안만 구독해, 열려 있는 지도의 별과 잠금을 바로 새로 그린다</summary>
        public static event Action Changed; // 별을 적는 쪽(미션, DemoKeys)이 지도를 몰라도 되게

        #region Reset - 게임을 시작할 때 비우기
        /// <summary>
        /// 모든 해역의 별을 지운다. Unity가 첫 씬을 읽기 전에, NewRun이 다시 시작할 때 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다(ItemBag과 같은 이유).
        /// Changed를 부르지 않는 이유: 두 경우 모두 바로 씬이 새로 열려서 다시 그릴 지도가 없다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => stars.Clear();
        #endregion

        #region Record - 이번 전투의 별 적기
        /// <summary>
        /// 이번 전투에서 이룬 별을 전에 받은 별에 합치고, 새로 받은 별의 수를 돌려준다. 해역을 깼을 때 미션 쪽에서 호출한다.
        /// 숫자 하나의 비트 세 칸에 적는다(메인 = 1, 서브1 = 2, 서브2 = 4). 이유: | 로 합치면 예전에 받은 별은 이번에 못 이뤄도 그대로 남는다.
        /// 번호가 0이면 적지 않는다. 지도를 거치지 않고 전투 씬을 바로 플레이한 경우다.
        /// </summary>
        public static int Record(int stageId, bool main, bool sub1, bool sub2)
        {
            if (stageId == 0) return 0;
            int before = Count(stageId); // 합치기 전의 별 수
            int earned = (main ? 1 : 0) | (sub1 ? 2 : 0) | (sub2 ? 4 : 0); // 이번 전투의 별
            stars[stageId] = Load(stageId) | earned;
            Changed?.Invoke();
            return Count(stageId) - before;
        }
        #endregion

        #region Has / Count - 기록 읽기
        /// <summary>
        /// index번째 별(0 = 메인, 1과 2 = 서브)을 받았는지. SeaMap이 별을 밝게 그릴지 정할 때 호출한다.
        /// </summary>
        public static bool Has(int stageId, int index) => (Load(stageId) & (1 << index)) != 0;

        /// <summary>
        /// 이 해역에서 받은 별의 수(0~3). SeaChart가 합을 구할 때 호출한다.
        /// </summary>
        public static int Count(int stageId)
        {
            int count = 0; // 받은 별
            for (int i = 0; i < PerStage; i++)
                if (Has(stageId, i)) count++;
            return count;
        }

        /// <summary>적어 둔 비트 묶음. 기록이 없으면 0이다. 위의 함수들이 호출한다</summary>
        private static int Load(int stageId) => stars.TryGetValue(stageId, out int bits) ? bits : 0;
        #endregion

        #region Clear - 기록 지우기
        /// <summary>
        /// 이 해역의 별을 모두 지운다. 시험할 때 SeaStarsMenu가 호출한다.
        /// </summary>
        public static void Clear(int stageId)
        {
            stars.Remove(stageId);
            Changed?.Invoke();
        }
        #endregion
    }
}
