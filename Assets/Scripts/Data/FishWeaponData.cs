using UnityEngine;

namespace Fishwing.Data
{
    /// <summary>무기 계열. 표의 type 열에 적은 글자와 이름이 같아야 한다</summary>
    public enum WeaponType
    {
        Blade, // 날카로움: 치명타 확률이 높다
        Mace, // 둔기: 치명타 배율이 높고, 빠르게 치면 충격파가 난다
        Whip, // 채찍: 약하지만 아주 가벼워 빠르다
    }

    /// <summary>물고기마다 다른 능력. 실제 동작은 FishTraits가 한다. 값은 에셋에 번호로 저장되므로 순서를 바꾸지 말고 뒤에 덧붙인다</summary>
    public enum FishAbility
    {
        None, // 능력 없음(고등어, 대구, 장어). 청새치의 치명타 3배는 표의 criticalMultiplier로 충분하다
        Swell, // 복어: 때릴수록 부풀다 폭발한다
        AlwaysShock, // 귀상어: 느리게 때려도 충격파가 난다
        SwingLeap, // 날치: 휘두른 방향으로 짧게 날아간다
    }

    /// <summary>
    /// 물고기 무기 한 종류의 스탯(표 3000번대: 고등어, 대구, 장어, 청새치...). CSV 한 줄이 에셋 하나가 된다.
    /// 플레이 중에 변하지 않는 값만 둔다. 닳은 내구도는 들고 있는 물고기마다 따로 세어야 한다(같은 고등어 두 마리가 에셋 하나를 같이 쓰기 때문).
    /// CsvDataImporter가 Apply로 값을 채운다. 적(EnemyBase)이 damage와 hp를 공격력과 체력으로 읽는다. 무기로는 낚는 순간 FishingCatch가 이 에셋을 WeightHitter의 Weapon에 넣어 DamageCalculator가 데미지와 치명타를 읽고, 무게는 FishingLine에, 내구도는 FishingCatch에 쓰인다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/데이터/물고기 무기", fileName = "FishWeapon")]
    public class FishWeaponData : ScriptableObject
    {
        [SerializeField] private int id; // 표의 번호. 다시 가져올 때 같은 에셋을 찾는 기준
        [SerializeField] private string displayName; // 화면에 보일 이름. Object.name(에셋 이름)과 헷갈리지 않게 이름을 다르게 지었다
        [SerializeField] private WeaponType type; // 계열. 충격파 같은 계열 특성을 고를 때 쓴다

        [Header("그림")]
        [Tooltip("이 물고기의 그림. 적으로 나올 때와 무기로 들었을 때 같이 쓴다. CSV에는 없으므로 여기에 직접 끌어다 넣는다")]
        [SerializeField] private Sprite image; // 표에는 글자만 적을 수 있어서 Apply가 건드리지 않는다. CSV를 다시 가져와도 그대로 남는다

        [Header("능력")]
        [Tooltip("이 물고기를 무기로 들었을 때의 능력. CSV에는 설명 글만 있으므로 여기에서 직접 고른다")]
        [SerializeField] private FishAbility abilityKind = FishAbility.None; // 표의 [능력] 글은 사람이 읽는 메모라서 코드가 읽을 값을 따로 둔다. image처럼 Apply가 건드리지 않는다

        [Header("공격")]
        [SerializeField] private float damage = 10f; // 속도 배율이 100%일 때 데미지. WeightHitter의 baseDamage 대신 쓰인다
        [Tooltip("치명타 확률(%). 20 = 20%")]
        [SerializeField] private float criticalChance = 10f; // 표에 적은 그대로 % 단위로 둔다
        [Tooltip("치명타 배율(%). 150 = 1.5배")]
        [SerializeField] private float criticalMultiplier = 150f; // 표에 적은 그대로 % 단위로 둔다

        [Header("무게와 내구도")]
        [Tooltip("표에 적은 무게. 클수록 팔이 느려진다")]
        [SerializeField] private float weight = 1f; // 표의 값 그대로다. 휘두를 때 얼마나 느껴질지는 FishingCatch의 weightFeel이 정한다
        [Tooltip("최대 내구도. 0이 되면 부서진다")]
        [SerializeField] private float maxHp = 10f; // 부딪칠 때마다 닳는 내구도의 시작값

        [Header("상점과 메모")]
        [SerializeField] private int cost = 5; // 상점 가격
        [SerializeField] private string concept; // 컨셉 메모(단검, 철퇴...). 게임 계산에는 쓰지 않는다
        [SerializeField, TextArea(2, 6)] private string flavorText; // 화면에 보여 줄 소개 글. 플레이어에게 보이는 글이라 메모(ability)와 나눴다
        [SerializeField, TextArea(2, 6)] private string ability; // 능력 설명 메모. 실제 동작은 위의 abilityKind가 고른다

        // 아래는 다른 스크립트가 읽는 값. 밖에서 고칠 수 없게 읽기만 열어 둔다
        public int Id => id;
        public string DisplayName => displayName;
        public WeaponType Type => type;
        public Sprite Image => image;
        public FishAbility AbilityKind => abilityKind;
        public float Damage => damage;
        public float CriticalChance => criticalChance;
        public float CriticalMultiplier => criticalMultiplier;
        public float Weight => weight;
        public float MaxHp => maxHp;
        public int Cost => cost;
        public string Concept => concept;
        public string FlavorText => flavorText;
        public string Ability => ability;

        #region Apply - 표 한 줄을 값으로 옮기기
        /// <summary>
        /// CSV 한 줄의 값을 이 에셋에 넣는다. 에디터에서 CsvDataImporter만 호출한다. 플레이 중에는 부르지 않는다.
        /// 지금 값을 같이 넘기는 이유: 빈칸이면 그 값이 그대로 남는다. 그림(image)은 표에 없으므로 여기서 다루지 않는다.
        /// </summary>
        public void Apply(CsvRow row)
        {
            id = row.GetInt("id", id);
            displayName = row.GetText("name");
            type = row.GetEnum("type", type);
            damage = row.GetFloat("damage", damage);
            criticalChance = row.GetFloat("criticalChance", criticalChance);
            criticalMultiplier = row.GetFloat("criticalMultiplier", criticalMultiplier);
            weight = row.GetFloat("Weight", weight);
            maxHp = row.GetFloat("hp", maxHp);
            cost = row.GetInt("Cost", cost);
            concept = row.GetText("컨셉");
            flavorText = row.GetText("flavorText");
            ability = row.GetText("능력");
        }
        #endregion
    }
}
