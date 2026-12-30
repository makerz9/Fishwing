using UnityEngine;

namespace Fishwing.Data
{
    /// <summary>
    /// 아이템이 올려 주는 능력치. 표의 stat 열에 적은 글자와 이름이 같아야 한다.
    /// 새 능력치는 맨 뒤에 적고, 그 값을 쓰는 스크립트에서 ItemBag.Bonus를 더한다. 이유: 에셋에는 이름이 아니라 순서 번호가 저장되어서, 중간에 끼우면 이미 만든 아이템의 능력치가 바뀐다.
    /// </summary>
    public enum ItemStat
    {
        MaxHP, // 최대 체력. PlayerCharacter가 더한다
        MaxSP, // 최대 SP. PlayerCharacter가 더한다
        SpRegen, // 1초에 회복하는 SP. PlayerCharacter가 더한다
        AttackPower, // 공격력. PlayerCharacter가 더한다
        CriticalChance, // 치명타 확률(%). WeightHitter가 더한다
        MoveSpeed, // 걷기와 달리기 속도(유닛/초). PlayerController2D가 더한다. 대쉬 거리도 같이 늘어난다
        ArmPower, // 팔 힘(캐릭터 표의 SwingForce). PlayerArmAim이 더한다
        Shield, // 보호막의 양. 한동안 맞지 않으면 PlayerCharacter가 채운다
        HealOnHurt, // 맞을 때마다 회복하는 체력. PlayerCharacter가 회복한다
        JumpPower, // 점프 높이(유닛). PlayerController2D가 더한다. 캐릭터 표의 jumpPower는 속도라서 단위가 다르다
        DamageReduce, // 한 번 맞을 때 줄어드는 피해. PlayerCharacter가 뺀다
        Combo, // 콤보가 이어지는 시간(초). ComboCounter가 더한다
        Shock, // 충격파 반경(%). WeightHitter가 곱한다
    }

    /// <summary>
    /// 아이템의 등급. 표의 tier 열에 적은 글자와 이름이 같아야 한다. 높은 등급일수록 상점에 드물게 나온다(ItemCatalog.Pick).
    /// </summary>
    public enum ItemTier
    {
        Common, // 일반
        Rare, // 희귀
        Legendary, // 전설
    }

    /// <summary>
    /// 아이템 한 종류(표 5000번대). CSV 한 줄이 에셋 하나가 된다. 마을의 상점(ItemShop)에서 사고, 가지고 있기만 하면 늘 효과가 난다.
    /// 같은 아이템을 여러 개 모으면 개수만큼 효과가 쌓인다. 몇 개 가졌는지는 여기 두지 않고 ItemBag이 센다. 이유: 에셋은 플레이 중에 바꾼 값이 에디터에 남는다.
    /// CsvDataImporter가 Apply로 값을 채운다. 아이템마다 클래스를 만들지 않은 이유: "어떤 능력치를 얼마나"만 다르므로 표에 한 줄 더하는 것으로 끝난다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/데이터/아이템", fileName = "Item")]
    public class ItemData : ScriptableObject
    {
        [SerializeField] private int id; // 표의 번호. 다시 가져올 때 같은 에셋을 찾는 기준
        [SerializeField] private string displayName; // 상점 카드에 보이는 이름

        [Header("그림")]
        [Tooltip("상점 카드에 보일 그림. CSV에는 없으므로 여기에 직접 끌어다 넣는다. 비우면 능력치 이름이 나온다")]
        [SerializeField] private Sprite icon; // 표에는 글자만 적을 수 있어서 Apply가 건드리지 않는다

        [Header("등급")]
        [Tooltip("높은 등급일수록 상점에 드물게 나온다")]
        [SerializeField] private ItemTier tier = ItemTier.Common; // 나올 확률은 등급마다 ItemCatalog에 있다

        [Header("효과")]
        [Tooltip("올려 줄 능력치")]
        [SerializeField] private ItemStat stat = ItemStat.MaxHP; // 어디에 더할지
        [Tooltip("하나마다 오르는 양. 치명타 확률과 충격파 범위는 % 단위")]
        [SerializeField] private float amount = 10f; // 두 개면 두 배, 세 개면 세 배가 된다

        [Header("상점")]
        [Tooltip("상점 가격(골드)")]
        [SerializeField] private int price = 20; // 몇 개를 가졌든 같은 값이다
        [SerializeField, TextArea(1, 3)] private string pickupText; // 얻은 순간 보이는 짧은 글
        [SerializeField, TextArea(2, 6)] private string description; // 상점에서 골랐을 때 보이는 설명. 글 속의 숫자는 amount와 따로라서 amount를 바꾸면 같이 고친다
        [SerializeField, TextArea(2, 6)] private string flavorText; // 분위기를 살리는 글. 비어 있으면 상점에 아무것도 나오지 않는다

        // 아래는 다른 스크립트가 읽는 값. 밖에서 고칠 수 없게 읽기만 열어 둔다
        public int Id => id;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public ItemTier Tier => tier;
        public ItemStat Stat => stat;
        public float Amount => amount;
        public int Price => price;
        public string PickupText => pickupText;
        public string Description => description;
        public string FlavorText => flavorText;

        #region Apply - 표 한 줄을 값으로 옮기기
        /// <summary>
        /// CSV 한 줄의 값을 이 에셋에 넣는다. 에디터에서 CsvDataImporter만 호출한다. 플레이 중에는 부르지 않는다.
        /// 지금 값을 같이 넘기는 이유: 빈칸이면 그 값이 그대로 남는다(PlayerData와 같은 방식).
        /// </summary>
        public void Apply(CsvRow row)
        {
            id = row.GetInt("id", id);
            displayName = row.GetText("name");
            tier = row.GetEnum("tier", tier);
            stat = row.GetEnum("stat", stat);
            amount = row.GetFloat("amount", amount);
            price = row.GetInt("price", price);
            pickupText = row.GetText("pickupText");
            description = row.GetText("description");
            flavorText = row.GetText("flavorText");
        }
        #endregion

        #region TierName / StatName / AmountText - 화면에 보일 글
        /// <summary>등급의 한글 이름. ItemShop이 카드와 설명에 쓴다</summary>
        public string TierName => tier == ItemTier.Legendary ? "전설" : tier == ItemTier.Rare ? "희귀" : "일반";

        /// <summary>
        /// 능력치의 한글 이름. ItemShop이 카드와 설명에 쓴다.
        /// 표에 적지 않고 여기 둔 이유: 같은 능력치를 올리는 아이템이 여러 개여도 이름이 똑같이 나온다.
        /// </summary>
        public string StatName
        {
            get
            {
                switch (stat)
                {
                    case ItemStat.MaxHP: return "최대 HP";
                    case ItemStat.MaxSP: return "최대 SP";
                    case ItemStat.SpRegen: return "SP 회복";
                    case ItemStat.AttackPower: return "공격력";
                    case ItemStat.CriticalChance: return "치명타 확률";
                    case ItemStat.ArmPower: return "팔 힘";
                    case ItemStat.Shield: return "보호막";
                    case ItemStat.HealOnHurt: return "맞으면 회복";
                    case ItemStat.JumpPower: return "점프 높이";
                    case ItemStat.DamageReduce: return "받는 피해";
                    case ItemStat.Combo: return "콤보 시간";
                    case ItemStat.Shock: return "충격파 범위";
                    default: return "이동 속도";
                }
            }
        }

        /// <summary>
        /// count개를 가졌을 때 오르는 양을 "+30", "+10%"처럼 적는다. 받는 피해는 줄어드는 것이 좋으므로 "-4"로 적는다. ItemShop이 사기 전과 산 뒤를 나란히 보여 줄 때 호출한다.
        /// </summary>
        public string AmountText(int count)
        {
            string unit = stat == ItemStat.CriticalChance || stat == ItemStat.Shock ? "%" : stat == ItemStat.Combo ? "초" : ""; // 숫자 뒤에 붙일 단위
            string sign = stat == ItemStat.DamageReduce ? "-" : "+"; // 숫자 앞에 붙일 부호
            return $"{sign}{amount * count:0.##}{unit}";
        }
        #endregion
    }
}
