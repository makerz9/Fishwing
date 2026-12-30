using Fishwing.Weapon;
using UnityEngine;

namespace Fishwing.Data
{
    /// <summary>
    /// 플레이어 한 종류의 기본 스탯(표 1000번대: 피아, 원양, 부부). CSV 한 줄이 에셋 하나가 된다.
    /// 시작할 때 정해져 있고 플레이 중에 변하지 않는 값만 둔다. 지금 체력, 지금 SP, 지금 경험치는 여기 넣지 않는다.
    /// 이유: 에셋은 플레이 중에 바꾼 값이 에디터에 그대로 남아서, 다음 플레이가 깎인 체력으로 시작하게 된다.
    /// CsvDataImporter가 Apply로 값을 채운다. 플레이어의 PlayerStats 칸에 넣으면 PlayerController2D(이동 속도, 점프)와 PlayerArmAim(휘두르는 힘)이 읽는다. 체력, SP, 달리는 속도는 PlayerCharacter를 통해 쓰인다. 공격력은 DamageCalculator가 무기 데미지에 더한다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/데이터/플레이어", fileName = "Player")]
    public class PlayerData : ScriptableObject
    {
        [SerializeField] private int id; // 표의 번호. 다시 가져올 때 같은 에셋을 찾는 기준
        [SerializeField] private string displayName; // 화면에 보일 이름. Object.name(에셋 이름)과 헷갈리지 않게 이름을 다르게 지었다
        [SerializeField, TextArea(2, 6)] private string flavorText; // 화면에 보여 줄 소개 글. 캐릭터 선택 화면에서 쓸 예정

        [Header("그림")]
        [Tooltip("화면 왼쪽 아래에 나오는 초상화. CSV에는 없으므로 여기에 직접 끌어다 넣는다. 비우면 이름이 나온다")]
        [SerializeField] private Sprite portrait; // 표에는 글자만 적을 수 있어서 Apply가 건드리지 않는다

        [Header("기본 스킬")]
        [Tooltip("처음에 넣어 둘 스킬. 좌클릭, 우클릭, Shift, R 순서. 비운 칸은 빈 칸으로 시작한다. CSV에는 없으므로 여기에 직접 끌어다 넣는다")]
        [SerializeField] private MaceSkill[] startSkills = new MaceSkill[SkillLoadout.KeyNames.Length]; // 캐릭터마다 다른 스킬로 시작할 수 있게. 표에는 글자만 적을 수 있어서 Apply가 건드리지 않는다

        [Header("체력과 스테미나")]
        [SerializeField] private float maxHP = 100f; // 최대 체력
        [Tooltip("스테미나 최대치. 달리기와 스킬에 쓴다")]
        [SerializeField] private float maxSP = 100f; // 달리기와 스킬을 끝없이 쓰지 못하게
        [Tooltip("1초에 회복하는 체력")]
        [SerializeField] private float hpRegen = 0f; // 0이면 저절로 회복하지 않는다
        [Tooltip("1초에 회복하는 SP. 안 쓴 지 1초가 지나면 차기 시작한다")]
        [SerializeField] private float spRegen = 10f; // SP가 바닥난 뒤 다시 움직일 수 있기까지의 시간을 정한다

        [Header("공격")]
        [Tooltip("무기 데미지에 더하는 값")]
        [SerializeField] private float attackPower = 0f; // 데미지 = (attackPower + 무기 데미지) x 배율 x 치명타
        [Tooltip("휘두르는 힘. 클수록 쉽고 빠르게 휘두른다. 200 = 지금 조작감")]
        [SerializeField] private float swingForce = 200f; // PlayerArmAim의 tipAcceleration(200)과 같은 값. 200의 몇 배인지가 팔 힘이 된다. FishingLine의 swingForce(줄을 펴는 힘, 180)와는 다른 값이다

        [Header("움직임")]
        [Tooltip("걷는 속도(유닛/초)")]
        [SerializeField] private float moveSpeed = 9.6f; // PlayerController2D의 지금 값과 같다
        [Tooltip("달리는 속도(유닛/초)")]
        [SerializeField] private float runSpeed = 13f; // 달리는 동안 SP를 쓴다
        [Tooltip("뛰어오르는 순간의 속도(유닛/초). 12.8 = 지금 점프")]
        [SerializeField] private float jumpPower = 12.8f; // PlayerController2D의 JumpVelocity(높이 3.2)와 같은 값. 표의 값(8~15)이 높이로는 너무 커서 속도로 본다

        // 아래는 다른 스크립트가 읽는 값. 밖에서 고칠 수 없게 읽기만 열어 둔다
        public int Id => id;
        public string DisplayName => displayName;
        public Sprite Portrait => portrait;
        public MaceSkill[] StartSkills => startSkills; // PlayerCharacter.Awake가 SkillLoadout.Begin에 넘긴다
        public string FlavorText => flavorText;
        public float MaxHP => maxHP;
        public float MaxSP => maxSP;
        public float HpRegen => hpRegen;
        public float SpRegen => spRegen;
        public float AttackPower => attackPower;
        public float SwingForce => swingForce;
        public float MoveSpeed => moveSpeed;
        public float RunSpeed => runSpeed;
        public float JumpPower => jumpPower;

        #region Apply - 표 한 줄을 값으로 옮기기
        /// <summary>
        /// CSV 한 줄의 값을 이 에셋에 넣는다. 에디터에서 CsvDataImporter만 호출한다. 플레이 중에는 부르지 않는다.
        /// 지금 값을 같이 넘기는 이유: 빈칸이면 그 값이 그대로 남는다.
        /// </summary>
        public void Apply(CsvRow row)
        {
            id = row.GetInt("id", id);
            displayName = row.GetText("name");
            flavorText = row.GetText("flavorText");
            maxHP = row.GetFloat("maxHP", maxHP);
            maxSP = row.GetFloat("maxSP", maxSP);
            hpRegen = row.GetFloat("hpRegen", hpRegen);
            spRegen = row.GetFloat("spRegen", spRegen);
            attackPower = row.GetFloat("attackPower", attackPower);
            swingForce = row.GetFloat("SwingForce", swingForce);
            moveSpeed = row.GetFloat("moveSpeed", moveSpeed);
            runSpeed = row.GetFloat("runSpeed", runSpeed);
            jumpPower = row.GetFloat("jumpPower", jumpPower);
        }
        #endregion
    }
}
