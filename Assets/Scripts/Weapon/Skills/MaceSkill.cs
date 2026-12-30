using Fishwing.Data;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 스킬이 자세를 계산할 때 받는 정보. MaceSkillSlots가 매 프레임 채워 넘긴다. 각도는 어깨 기준(도, 오른쪽 0, 위 90)이다.
    /// </summary>
    public struct SkillContext
    {
        public float Time; // 스킬을 시작한 뒤 지난 시간(초). 찌가 무거우면 천천히 흐른다
        public float StartAngle; // 시작할 때 낚싯대 끝 각도. 여기서부터 자연스럽게 이어지게
        public Vector2 StartPlace; // 시작할 때 찌 위치(어깨 기준). 준비 동작 동안 여기서부터 천천히 끌어온다
        public float AimAngle; // 마우스 각도. StrikeStart부터는 고정된다
        public float Side; // 마우스가 있는 쪽(1 = 오른쪽, -1 = 왼쪽)
        public float LandedAt; // 찌가 바닥에 박힌 시간(초). 아직이면 음수
        public float Reach; // 어깨에서 낚싯대 끝까지 거리(유닛)
        public float Rope; // 평소 줄 길이(유닛)
    }

    /// <summary>
    /// 스킬이 정한 이번 프레임의 자세. MaceSkillSlots가 PlayerArmAim(팔)과 FishingLine(찌)에 나눠 전달한다.
    /// </summary>
    public struct SkillPose
    {
        public float ArmAngle; // 낚싯대 끝 각도(도)
        public float Lunge; // 팔을 앞으로 내민 거리(유닛). 음수면 뒤로 당긴 것
        public bool DriveWeight; // 찌를 WeightPlace로 끌고 갈지. false면 찌는 중력과 줄에 맡긴다
        public Vector2 WeightPlace; // 찌가 있어야 할 자리(어깨 기준)
        public float ExtraRope; // 줄을 더 풀어 준 길이(유닛)
    }

    /// <summary>
    /// 철퇴 스킬 하나의 공통 설정. 찌르기(StabSkill), 내려찍기(SlamSkill), 좌우 흔들기(SweepSkill), 올려치기(UppercutSkill), 연속 찌르기(FlurrySkill)가 상속한다.
    /// 대쉬(DashSkill)처럼 찌를 움직이지 않고 누르는 순간 끝나는 스킬도 IsInstant를 켜서 같은 칸에 넣는다.
    /// 달리기(RunSkill)처럼 누르고 있는 동안 이어지는 스킬은 IsHeld를 켠다. 어느 스킬이든 물고기를 들었는지와 상관없이 똑같이 나간다.
    /// 에셋(ScriptableObject)이라 SkillCatalog에 넣으면 서점과 출항 창에 나오고, 플레이 중에 고친 값도 플레이를 꺼도 남는다.
    /// 이름, 설명, 가격, SP, 재사용 시간, 힘과 데미지 배율은 스킬 표(CSV)에서 가져온다(Apply). 그림, 잔상 색, 움직임 수치는 스킬마다 항목이 달라서 에셋에서 바로 맞춘다.
    /// 여러 찌가 같은 에셋을 같이 쓰므로 진행 상태는 저장하지 않는다. 자세는 시간만으로 계산하고 상태는 MaceSkillSlots가 갖는다.
    /// </summary>
    public abstract class MaceSkill : ScriptableObject
    {
        [Header("표(CSV)에서 가져오는 값. 여기서 고치면 다음에 가져올 때 표의 값으로 돌아간다")]
        [Tooltip("표의 번호(4000번대). 같은 번호의 줄이 이 에셋에 들어온다")]
        [SerializeField] private int id; // 표를 다시 가져올 때 같은 에셋을 찾는 기준
        [SerializeField] private string displayName = "스킬"; // 스킬 칸에 아이콘이 없을 때 대신 보이는 이름
        [Tooltip("서점과 출항 창에 보이는 한 줄 설명")]
        [SerializeField] private string description = ""; // 사기 전에 어떤 스킬인지 알 수 있게
        [Tooltip("서점에서 파는 가격(골드). 0이면 누구나 처음부터 배운 스킬")]
        [SerializeField, Min(0)] private int price = 0; // 가격을 스킬 에셋에 두어야 스킬을 만들 때 한곳에서 다 정할 수 있다
        [Tooltip("스킬이 끝난 뒤 다시 쓸 수 있을 때까지 시간(초)")]
        [SerializeField] private float cooldown = 0.3f; // 강한 스킬만 계속 쓰는 것을 막는다
        [Tooltip("쓸 때마다 드는 SP. 달리기처럼 꾹 누르는 스킬은 1초에 드는 SP. 0이면 공짜")]
        [SerializeField, Min(0f)] private float spCost = 15f; // 스킬만 계속 쓰지 않고 휘두르기와 섞어 쓰게
        [Tooltip("적을 날려 보내는 힘 배율. 1 = 휘두르기와 같음. 데미지는 바뀌지 않는다")]
        [SerializeField, Min(0f)] private float hitPower = 1f; // 스킬마다 날려 보내는 세기를 다르게
        [Tooltip("데미지 배율(%). 100 = 같은 속도로 휘둘렀을 때와 같음, 200 = 두 배, 50 = 절반")]
        [SerializeField, Min(0f)] private float damageMultiplier = 100f; // 표에 적은 그대로 % 단위로 둔다(무기의 criticalMultiplier와 같게). 속도만으로 데미지가 정해지면 스킬마다 세기를 다르게 맞출 수 없다

        [Header("에셋에서 바로 맞추는 값")]
        [Tooltip("스킬 칸에 보일 그림. 비우면 이름이 나온다")]
        [SerializeField] private Sprite icon; // 그림이 준비되면 스킬 에셋마다 넣는다
        [Tooltip("스킬 동안 찌의 최고 속도(유닛/초)")]
        [SerializeField] private float maxWeightSpeed = 85f; // 눈으로 따라갈 수 없을 만큼 빨라지는 것을 막는다
        [Tooltip("찌를 정해진 길로 끌고 가는 최대 힘(유닛/초^2). 작으면 찌가 길에서 벗어나 늘어진다")]
        [SerializeField] private float weightForce = 3000f; // 빠르게 원을 도는 찌를 붙잡으려면 이만큼 커야 한다(80^2 / 4.7 = 약 1400)
        [SerializeField] private Color trailColor = Color.white; // 스킬 동안의 잔상 색. 무슨 스킬인지 눈으로 구분되게

        public int Id => id; // CsvDataImporter가 표의 줄과 짝을 맞출 때 읽는다
        public string DisplayName => displayName; // GameHud의 스킬 칸이 읽는다
        public string Description => description; // BookShop과 SkillBoard가 읽는다
        public int Price => price; // SkillLoadout이 처음부터 배운 스킬인지 볼 때, BookShop이 팔 때 읽는다
        public Sprite Icon => icon; // GameHud의 스킬 칸이 읽는다
        public float Cooldown => cooldown; // MaceSkillSlots가 재사용 시간을 셀 때 읽는다
        public float SpCost => spCost; // MaceSkillSlots가 스킬을 시작할 때 이만큼 SP를 쓴다
        public float HitPower => hitPower; // WeightHitter에 전달된다
        public float DamageMultiplier => damageMultiplier / 100f; // 곱하기 좋게 1 = 100%로 바꿔서 준다. MaceSkillSlots가 스킬 동안 WeightHitter.SkillDamage에 넣는다
        public float MaxWeightSpeed => maxWeightSpeed; // FishingLine의 속도 상한으로 전달된다
        public float WeightForce => weightForce; // FishingLine이 찌를 끌고 가는 힘으로 전달된다
        public Color TrailColor => trailColor; // FishingLine의 잔상 색으로 전달된다
        public abstract float StrikeStart { get; } // 준비가 끝나고 때리기 시작하는 시간(초). 이때 조준이 고정된다
        public virtual float ShockRadius => 0f; // 바닥에 박힐 때 주변을 때리는 반경(유닛). 0이면 충격파 없음

        public virtual bool IsHeld => false; // 누르고 있는 동안 이어지는 스킬인지(달리기). 켜지면 MaceSkillSlots는 건너뛰고 PlayerCharacter가 처리한다
        public string CostText => IsHeld ? $"누르는 동안 1초에 SP {spCost:0}" : $"SP {spCost:0}   재사용 {cooldown:0.##}초"; // 서점과 출항 창의 설명에 쓰는 비용. 두 창의 글이 다르지 않게 여기서 만든다
        public bool CanAfford(float sp) => IsHeld ? sp > 0f : sp >= spCost; // 지금 SP로 쓸 수 있는지. 꾹 누르는 스킬은 조금만 남아도 쓸 수 있다. GameHud가 칸을 흐리게 할지 볼 때 읽는다

        public virtual bool IsInstant => false; // 누르는 순간 효과가 끝나는 스킬인지. 켜지면 MaceSkillSlots가 Evaluate 대신 Use를 부른다

        #region Apply - 표 한 줄을 값으로 옮기기
        /// <summary>
        /// 스킬 표 한 줄의 값을 이 에셋에 넣는다. 에디터에서 CsvDataImporter만 호출한다. 플레이 중에는 부르지 않는다.
        /// 지금 값을 같이 넘기는 이유: 빈칸이면 그 값이 그대로 남는다. 이름과 설명도 비어 있으면 그대로 둔다.
        /// 가격 같은 숫자를 0 아래로 내려가지 않게 막는 이유: Inspector의 Min은 손으로 적을 때만 막아 준다.
        /// </summary>
        public void Apply(CsvRow row)
        {
            id = row.GetInt("id", id);
            string newName = row.GetText("name"); // 표의 이름
            if (newName != "") displayName = newName;
            string about = row.GetText("description"); // 표의 설명
            if (about != "") description = about;
            price = Mathf.Max(0, row.GetInt("price", price));
            cooldown = Mathf.Max(0f, row.GetFloat("cooldown", cooldown));
            spCost = Mathf.Max(0f, row.GetFloat("spCost", spCost));
            hitPower = Mathf.Max(0f, row.GetFloat("hitPower", hitPower));
            damageMultiplier = Mathf.Max(0f, row.GetFloat("damageMultiplier", damageMultiplier));
            if (damageMultiplier > 0f && damageMultiplier < 10f) row.Warn("damageMultiplier", $"{damageMultiplier}%로 읽었습니다. 데미지가 거의 안 나옵니다. 기본은 100입니다"); // 1을 100%로 알고 적는 실수를 잡으려고
        }
        #endregion

        #region CanUse / Use - 누르는 순간 끝나는 스킬
        /// <summary>
        /// 지금 쓸 수 있는지. IsInstant인 스킬만 쓴다. MaceSkillSlots가 SP를 쓰기 전에 확인한다.
        /// 이유: 맞고 밀려나는 중처럼 효과가 나지 않을 때 SP만 빠지는 일을 막는다.
        /// </summary>
        public virtual bool CanUse(PlayerController2D player) => true;

        /// <summary>
        /// 효과를 한 번 낸다. IsInstant인 스킬만 쓴다. SP를 쓴 직후 MaceSkillSlots가 호출한다.
        /// </summary>
        public virtual void Use(PlayerController2D player) { }
        #endregion

        #region Evaluate - 이번 순간의 자세 계산
        /// <summary>
        /// 지난 시간에 맞는 팔과 찌의 자세를 정한다. MaceSkillSlots가 매 프레임 호출하며, 스킬이 끝나면 false를 돌려준다.
        /// 이유: 자세를 시간의 함수로만 만들면 프레임 속도가 달라도 같은 동작이 나오고, 스킬을 새로 만들 때 이 함수만 쓰면 된다.
        /// </summary>
        public abstract bool Evaluate(in SkillContext c, out SkillPose pose);
        #endregion

        #region Polar - 각도와 거리로 위치 만들기
        /// <summary>
        /// 각도(도)와 거리로 위치를 만든다. 스킬들이 낚싯대 끝과 찌 자리를 계산할 때 쓴다.
        /// 이유: 휘두르는 동작은 모두 어깨를 중심으로 도는 원이라 x, y보다 각도로 다루는 편이 쉽다.
        /// </summary>
        protected static Vector2 Polar(float angle, float distance)
        {
            float rad = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * distance;
        }
        #endregion

        #region OverTop - 머리 위로 지나가는 각도로 바꾸기
        /// <summary>
        /// 각도를 -90 ~ 270 사이로 바꾼다. 내려찍기와 좌우 흔들기가 시작 각도에 쓴다.
        /// 이유: 이 범위에서는 숫자를 그대로 이으면 항상 머리 위로 돈다. 가까운 쪽으로 돌리면 팔이 바닥 밑으로 지나갈 수 있다.
        /// </summary>
        protected static float OverTop(float angle) => Mathf.Repeat(angle + 90f, 360f) - 90f;
        #endregion

        #region Swing - 휘두르는 자세 만들기
        /// <summary>
        /// 팔 각도와 조금 전 팔 각도로 자세를 만든다. 내려찍기와 좌우 흔들기가 쓴다.
        /// 준비 동작(StrikeStart 전)에는 찌가 있던 자리에서 머리 위로 돌아 끌려온다. 바로 끌면 누르자마자 찌가 발사된다.
        /// 줄은 조금 전 팔 방향(lateAngle)으로 뻗는다. 이유: 찌가 팔보다 늦게 따라와야 막대기가 아니라 철퇴처럼 보인다.
        /// </summary>
        protected SkillPose Swing(in SkillContext c, float armAngle, float lateAngle)
        {
            Vector2 place = Polar(armAngle, c.Reach) + Polar(lateAngle, c.Rope * 0.98f); // 줄 길이에 딱 맞추면 줄 제한과 부딪혀 떨린다
            float ready = Mathf.SmoothStep(0f, 1f, c.Time / StrikeStart); // 준비 자세에 다가간 정도(0~1)
            if (ready < 1f)
            {
                float from = OverTop(Mathf.Atan2(c.StartPlace.y, c.StartPlace.x) * Mathf.Rad2Deg); // 찌가 있던 각도
                float to = OverTop(Mathf.Atan2(place.y, place.x) * Mathf.Rad2Deg); // 가야 할 각도
                place = Polar(Mathf.Lerp(from, to, ready), Mathf.Lerp(c.StartPlace.magnitude, place.magnitude, ready));
            }
            return new SkillPose
            {
                ArmAngle = armAngle,
                DriveWeight = true,
                WeightPlace = place,
            };
        }
        #endregion
    }
}
