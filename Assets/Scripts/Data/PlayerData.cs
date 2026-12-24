using UnityEngine;

namespace Fishwing.Data
{
    /// <summary>
    /// 플레이어 한 종류의 기본 스탯(표 1000번대: Gun, Saw, Cannon). CSV 한 줄이 에셋 하나가 된다.
    /// 시작할 때 정해져 있고 플레이 중에 변하지 않는 값만 둔다. 지금 체력, 지금 SP, 지금 경험치는 여기 넣지 않는다.
    /// 이유: 에셋은 플레이 중에 바꾼 값이 에디터에 그대로 남아서, 다음 플레이가 깎인 체력으로 시작하게 된다.
    /// CsvDataImporter가 Apply로 값을 채운다. 아직 PlayerController2D와 PlayerArmAim에는 연결하지 않았다(조작감 유지).
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/데이터/플레이어", fileName = "Player")]
    public class PlayerData : ScriptableObject
    {
        [SerializeField] private int id; // 표의 번호. 다시 가져올 때 같은 에셋을 찾는 기준
        [SerializeField] private string displayName; // 화면에 보일 이름. Object.name(에셋 이름)과 헷갈리지 않게 이름을 다르게 지었다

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
        [SerializeField] private float attackPower = 0f; // 데미지 = (attackPower + 무기 데미지) x 배율
        [Tooltip("팔 힘 배율. 1 = 지금 조작감, 클수록 쉽고 빠르게 휘두른다")]
        [SerializeField] private float armPower = 1f; // 1에서 지금과 똑같아야 맞춰 둔 조작감을 기준으로 조절할 수 있다

        [Header("움직임")]
        [Tooltip("걷는 속도(유닛/초)")]
        [SerializeField] private float moveSpeed = 9.6f; // PlayerController2D의 지금 값과 같다
        [Tooltip("달리는 속도(유닛/초)")]
        [SerializeField] private float runSpeed = 13f; // 달리는 동안 SP를 쓴다
        [Tooltip("키를 끝까지 눌렀을 때 점프 높이(유닛)")]
        [SerializeField] private float jumpPower = 3.2f; // PlayerController2D의 maxJumpHeight와 같은 뜻. 힘이 아니라 높이다

        // 아래는 다른 스크립트가 읽는 값. 밖에서 고칠 수 없게 읽기만 열어 둔다
        public int Id => id;
        public string DisplayName => displayName;
        public float MaxHP => maxHP;
        public float MaxSP => maxSP;
        public float HpRegen => hpRegen;
        public float SpRegen => spRegen;
        public float AttackPower => attackPower;
        public float ArmPower => armPower;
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
            maxHP = row.GetFloat("maxHP", maxHP);
            maxSP = row.GetFloat("maxSP", maxSP);
            hpRegen = row.GetFloat("hpRegen", hpRegen);
            spRegen = row.GetFloat("spRegen", spRegen);
            attackPower = row.GetFloat("attackPower", attackPower);
            armPower = row.GetFloat("armPower", armPower);
            moveSpeed = row.GetFloat("moveSpeed", moveSpeed);
            runSpeed = row.GetFloat("runSpeed", runSpeed);
            jumpPower = row.GetFloat("jumpPower", jumpPower);
        }
        #endregion
    }
}
