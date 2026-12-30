using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 패시브 스킬이 올려 주는 능력치. 새 능력치를 더하려면 맨 뒤에 적고, 그 값을 쓰는 스크립트에서 PassiveLoadout.Bonus를 더한다.
    /// 맨 뒤에 적는 이유: 에셋에는 이름이 아니라 순서 번호가 저장되어서, 중간에 끼우면 이미 만든 스킬의 능력치가 바뀐다.
    /// </summary>
    public enum PassiveStat
    {
        MaxHP, // 최대 체력. PlayerCharacter가 더한다
        MaxSP, // 최대 SP. PlayerCharacter가 더한다
        SpRegen, // 1초에 회복하는 SP. PlayerCharacter가 더한다
        AttackPower, // 공격력. PlayerCharacter가 더한다
        CriticalChance, // 치명타 확률(%). WeightHitter가 더한다
        MoveSpeed, // 걷기와 달리기 속도(%). PlayerController2D가 곱한다
    }

    /// <summary>
    /// 패시브 스킬 하나의 설정(Assets/Data/Passives). 상점(PassiveShop)에서 사면 버튼을 누르지 않아도 늘 능력치를 올려 준다.
    /// 여러 번 사서 단계를 올릴 수 있고, 산 단계는 PassiveLoadout이 기억한다. 에셋에는 플레이 중에 변하는 값을 두지 않는다.
    /// 액티브 스킬(MaceSkill)처럼 스킬마다 클래스를 만들지 않은 이유: 패시브는 "어떤 능력치를 얼마나"만 다르므로 숫자만 바꾼 에셋이면 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/패시브 스킬", fileName = "Passive")]
    public class PassiveSkill : ScriptableObject
    {
        [SerializeField] private string displayName = "패시브"; // 상점 카드에 보이는 이름
        [Tooltip("상점 카드에 보일 그림. 비우면 올려 주는 능력치 이름이 나온다")]
        [SerializeField] private Sprite icon; // 그림이 준비되면 에셋마다 넣는다
        [Tooltip("상점에 보이는 한 줄 설명. 올라가는 숫자는 자동으로 붙는다")]
        [SerializeField] private string description = ""; // 숫자를 여기 적지 않아야 amount를 바꿨을 때 설명이 틀리지 않는다
        [Tooltip("올려 줄 능력치")]
        [SerializeField] private PassiveStat stat = PassiveStat.MaxHP; // 어디에 더할지
        [Tooltip("한 단계마다 오르는 양. 치명타 확률과 이동 속도는 % 단위")]
        [SerializeField, Min(0f)] private float amount = 10f; // 단계마다 같은 양이 오른다
        [Tooltip("살 수 있는 횟수. 1이면 한 번만 산다")]
        [SerializeField, Range(1, 5)] private int maxLevel = 3; // 카드의 동그라미가 다섯 개까지 들어간다
        [Tooltip("1단계 가격(골드). 2단계는 두 배, 3단계는 세 배")]
        [SerializeField, Min(1)] private int price = 20; // 단계가 오를수록 비싸야 한 가지만 계속 사지 않는다

        public string DisplayName => displayName; // PassiveShop이 읽는다
        public Sprite Icon => icon; // PassiveShop이 읽는다
        public string Description => description; // PassiveShop이 읽는다
        public PassiveStat Stat => stat; // PassiveLoadout이 능력치별로 모을 때 읽는다
        public float Amount => amount; // PassiveLoadout이 단계와 곱한다
        public int MaxLevel => maxLevel; // 더 살 수 있는지 볼 때 PassiveLoadout과 PassiveShop이 읽는다

        #region PriceAt - 다음 단계의 가격
        /// <summary>
        /// 지금 level단계일 때 다음 단계를 사는 가격. 1단계 가격 x 다음 단계 번호다. PassiveShop이 가격표와 구매에 쓴다.
        /// </summary>
        public int PriceAt(int level) => price * (level + 1);
        #endregion

        #region StatName / AmountText - 화면에 보일 글
        /// <summary>
        /// 능력치의 한글 이름. 카드와 설명에 쓴다. PassiveShop이 호출한다.
        /// 에셋마다 적지 않고 여기 둔 이유: 같은 능력치를 올리는 스킬이 여러 개여도 이름이 똑같이 나온다.
        /// </summary>
        public string StatName
        {
            get
            {
                switch (stat)
                {
                    case PassiveStat.MaxHP: return "최대 HP";
                    case PassiveStat.MaxSP: return "최대 SP";
                    case PassiveStat.SpRegen: return "SP 회복";
                    case PassiveStat.AttackPower: return "공격력";
                    case PassiveStat.CriticalChance: return "치명타 확률";
                    default: return "이동 속도";
                }
            }
        }

        /// <summary>
        /// level단계에서 오르는 양을 "+20", "+10%"처럼 적는다. PassiveShop이 지금 단계와 다음 단계를 나란히 보여 줄 때 호출한다.
        /// </summary>
        public string AmountText(int level)
        {
            bool percent = stat == PassiveStat.CriticalChance || stat == PassiveStat.MoveSpeed; // % 단위인 능력치인지
            return $"+{amount * level:0.##}{(percent ? "%" : "")}";
        }
        #endregion
    }
}
