using System;
using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 미션의 종류. 무엇을 셀지 정한다. 실제로 세는 곳은 RunRecord이고, MissionTracker가 종류에 맞는 숫자를 읽는다.
    /// 에셋에는 번호로 저장되므로 순서를 바꾸지 말고 뒤에 덧붙인다.
    /// </summary>
    public enum MissionType
    {
        Kill, // 처치: 쓰러뜨린 수
        Hook, // 낚기: 힘겨루기에 이겨 낚은 수
        Take, // 잡기: 쓰러뜨린 수 + 낚은 수. 한 마리는 둘 중 하나로만 세어진다
        EarnGold, // 돈 모으기: 이 전투에서 번 돈. 마을에서 가져온 돈은 세지 않는다
        Sell, // 팔기: C로 판 수
        Combo, // 콤보: 이 전투에서 가장 높았던 콤보
        NoFall, // 물에 한 번도 안 빠지기. amount를 쓰지 않는다
        HealthLeft, // 깨는 순간 체력이 amount% 이상 남아 있기
    }

    /// <summary>
    /// 해역의 미션 하나. 별 하나를 받는 조건이다. SeaChart의 Stages > Missions에 메인, 서브 1, 서브 2 순서로 들어간다.
    /// 글자만 적지 않고 종류와 숫자를 나눈 이유: 지도와 전투가 같은 값을 읽으므로, 에셋에서 숫자만 바꾸면 안내 글과 판정이 같이 바뀐다.
    /// </summary>
    [Serializable]
    public class StageMission
    {
        [Tooltip("지도와 전투 화면에 보일 글. {n}은 아래의 Amount로 바뀐다")]
        [SerializeField] private string text = "물고기 {n}마리 처치"; // 물고기 이름의 조사나 단위가 달라서 코드로 만들지 않고 직접 적는다
        [Tooltip("무엇을 셀지")]
        [SerializeField] private MissionType type = MissionType.Kill;
        [Tooltip("목표 숫자. 마리, 원, 콤보, %. 물에 안 빠지기(NoFall)에서는 쓰지 않는다")]
        [SerializeField, Min(1)] private int amount = 10;
        [Tooltip("이 물고기만 센다. 여러 개 넣으면 그중 아무거나 센다. 비우면 모든 물고기")]
        [SerializeField] private FishWeaponData[] fish = new FishWeaponData[0]; // 번호 대신 에셋을 넣으면 Inspector에서 끌어다 바꿀 수 있다

        public MissionType Type => type;
        public int Amount => amount;
        public FishWeaponData[] Fish => fish;
        public string Text => text.Replace("{n}", amount.ToString()); // 보여 줄 글. SeaMap, MissionTracker, StageClearScreen이 읽는다
        public bool IsCondition => type == MissionType.NoFall || type == MissionType.HealthLeft; // 숫자를 채우는 것이 아니라 끝까지 지켜야 하는 미션인지
        public int Goal => IsCondition ? 1 : amount; // 진행도가 이 값에 닿으면 이룬 것. 지키는 미션은 지키는 중이면 1, 아니면 0이다
    }
}
