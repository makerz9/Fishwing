using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.Item;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 무기가 한 번 부딪친 기록. WeightHitter가 만들어 Struck으로 알리고, FishingCatch(내구도)와 FishTraits(충격파, 부풀기)가 읽는다.
    /// </summary>
    public readonly struct Strike
    {
        public readonly Vector2 Position; // 부딪친 자리(월드). 충격파의 중심이 된다
        public readonly float Speed; // 그때 찌의 속도(유닛/초). 충격파가 날 만큼 빨랐는지 본다
        public readonly float Multiplier; // 그때의 데미지 배율. 충격파와 폭발이 이 값을 몇 배로 키운다
        public readonly bool Direct; // 몸으로 직접 때렸는지. 내려찍기의 바닥 충격파로 맞힌 것이면 false

        #region 생성자 - 기록 담기
        /// <summary>
        /// 부딪친 순간의 값을 담는다. WeightHitter만 부른다. readonly라서 받은 쪽이 바꿀 수 없다.
        /// 이유: FishTraits는 그 프레임의 검사가 다 끝난 뒤에 처리하므로, 그때까지 값이 남아 있어야 한다.
        /// </summary>
        public Strike(Vector2 position, float speed, float multiplier, bool direct)
        {
            Position = position;
            Speed = speed;
            Multiplier = multiplier;
            Direct = direct;
        }
        #endregion
    }

    /// <summary>
    /// 찌와 든 물고기의 몸이 지나간 길에 있는 대상(IHittable: 허수아비, 괴물고기)을 때린다. 휘두르기와 스킬이 같이 쓴다.
    /// 몸 판정: 물고기를 들면 찌에서 머리 끝까지 원을 줄지어 놓고 원마다 지나간 길을 검사한다(SweepBody). 빈 찌는 찌만 검사한다. 바닥과 벽에 부딪히는 것은 여전히 찌만이다(FishingLine).
    /// 빠를수록 세게 날리고, 스킬은 MaceSkillSlots가 Power로 힘을 더한다. 맞는 순간의 연출은 HitFeedback에 부탁한다.
    /// 속도 배율: 빠르게 때릴수록 배율(SpeedMultiplier)이 커진다. 살살 스치면 50%, 제대로 휘두르면 100%, 가장 빠르면 200%다. 공격력, 무기 데미지, 치명타까지 합친 최종 데미지는 DamageCalculator가 계산한다. 맞힌 자리에 DamageNumbers로 보여 준다.
    /// 줄 길이 보정: 줄이 길면 맞히기 어려운 대신, 데미지를 계산할 때 찌가 실제보다 빠른 것으로 친다(LengthSpeedBonus). 찌의 움직임은 그대로다.
    /// 콤보: 이어서 때리면 ComboCounter가 데미지 배율과 공중콤보 데미지를 더해 준다. 모든 공격이 지나는 Hit에서만 적용해서 두 번 곱해지지 않는다.
    /// 무기 데이터: 물고기를 낚으면 FishingCatch가 그 물고기의 표를 Weapon에 넣는다. 때릴 때마다 Struck으로 알려서 FishingCatch가 내구도를 깎고, FishTraits가 계열 특성과 능력을 낸다. 능력으로 달라지는 데미지는 BonusDamage와 DamageRatio로 받는다.
    /// 문지르기 반감: 스킬 없이 바닥에 닿은 채 끌리는 찌(FishingLine.IsDragged)는 배율에 dragMultiplier를 곱한다. 바닥에 대고 왔다 갔다 하기보다 휘두르거나 스킬을 쓰게 하려고.
    /// </summary>
    [RequireComponent(typeof(FishingLine), typeof(CircleCollider2D))]
    [DefaultExecutionOrder(1300)] // FishingLine(1200)이 찌를 옮긴 뒤에 지나간 길을 검사하려고
    public class WeightHitter : MonoBehaviour
    {
        [Tooltip("찌가 이 속도(유닛/초)보다 느리면 때리지 않는다")]
        [SerializeField] private float minHitSpeed = 14f; // 걷거나(9.6) 찌를 끌고 다니다 스친 것은 공격이 아니다
        [Tooltip("이 속도(유닛/초)에서 가장 세게 날린다")]
        [SerializeField] private float fullHitSpeed = 65f; // 스킬로 휘두른 찌가 내는 속도. 빠르게 휘두를수록 보상이 있게
        [Tooltip("약하게 맞았을 때와 세게 맞았을 때 날아가는 속도(유닛/초)")]
        [SerializeField] private Vector2 launchSpeed = new Vector2(6f, 18f); // x = 약, y = 강
        [Tooltip("그림보다 판정을 넓히는 거리(유닛)")]
        [SerializeField] private float extraRadius = 0.2f; // 보기에 스친 것도 맞게 해야 답답하지 않다

        [Header("든 물고기의 몸 판정")]
        [Tooltip("몸 판정의 길이 배율. 1 = 주둥이 끝까지, 0 = 몸 판정 없이 찌만")]
        [SerializeField, Range(0f, 2f)] private float bodyLengthRatio = 1.25f; // 플레이어에게 유리한 판정이라 그림보다 조금 멀리 닿게 한다
        [Tooltip("몸 판정의 굵기 배율. 1 = 적일 때의 몸통 굵기 + 위의 Extra Radius")]
        [SerializeField, Range(0f, 3f)] private float bodyWidthRatio = 1.25f; // 길이처럼 널널하게. 길이와 따로 조절해야 얇고 긴 물고기도 맞출 수 있다
        [Tooltip("켜면 때리는 판정을 원으로 그린다. 빨강 = 지금 닿으면 맞음, 노랑 = 느리거나 준비 동작이라 안 맞음. Game 화면에서는 Gizmos 버튼을 켜야 보인다")]
        [SerializeField] private bool showHitArea = true; // 판정은 눈에 안 보여서, 그림과 맞는지 확인하며 조절하려고

        [Header("데미지")]
        [Tooltip("무기 데이터(Assets/02.Data/ScriptableData/Fish_Enemy). 물고기를 낚으면 그 물고기의 데이터로 바뀌고, 놓으면 여기 넣어 둔 값으로 돌아온다. 비우면 Base Damage를 쓰고 치명타는 없다")]
        [SerializeField] private FishWeaponData weapon; // 데미지와 치명타를 읽는 표. 평소에는 비워 두면 된다
        [Tooltip("무기 데이터 칸이 비어 있을 때 쓰는 무기 데미지")]
        [SerializeField] private float baseDamage = 10f; // 데이터 없이도 때리는 것을 시험할 수 있게
        // 아래 배율 두 값은 이름을 새로 지었다. 옛 이름(topSpeedMultiplier)의 값 400%가 저장된 씬에 남아 있어서, 같은 이름을 쓰면 코드의 기본값이 무시되기 때문이다
        [Tooltip("때릴 수 있는 가장 느린 속도(Min Hit Speed)로 때렸을 때 배율. 0.5 = 50%")]
        [SerializeField, Range(0f, 1f)] private float slowDamageMultiplier = 0.5f; // 살살 스치기만 해도 기본 데미지가 다 나오면 휘두를 이유가 없다
        [Tooltip("이 속도(유닛/초)에서 100%가 된다. 클수록 세게 휘둘러야 기본 데미지가 나온다")]
        [SerializeField] private float normalDamageSpeed = 30f; // 기본 줄 길이(2)로 시원하게 휘둘렀을 때의 속도쯤. 천천히 휘두르면 21쯤이다
        [Tooltip("가장 빠르게 때렸을 때 배율. 2 = 200%")]
        [SerializeField, Min(1f)] private float fastDamageMultiplier = 2f; // 빠르게 휘두른 보상. 400%일 때는 무기나 캐릭터보다 속도가 데미지를 거의 다 정했다
        [Tooltip("이 속도(유닛/초)에서 최대 배율이 된다. 작을수록 살살 휘둘러도 최대가 된다")]
        [SerializeField] private float topDamageSpeed = 85f; // 스킬의 최고 속도. 짧은 줄로 그냥 휘두르면(최고 약 49) 135%쯤까지라서 휘두르기도 스킬도 빠른 만큼 차이가 난다

        [Tooltip("줄이 가장 길 때 데미지 계산에 쓰는 속도를 몇 배로 칠지. 1.6 = 160%, 1 = 보정 없음")]
        [SerializeField, Min(1f)] private float longLineSpeedBonus = 1.6f; // 긴 줄은 맞히기 어렵고 빠르게 휘두르면 찌가 손을 못 따라와서, 그만큼 보상한다

        [Tooltip("찌를 바닥에 문지르며 때렸을 때 속도 배율에 곱하는 값. 0.5 = 절반, 1 = 반감 없음")]
        [SerializeField, Range(0f, 1f)] private float dragMultiplier = 0.5f; // 문지르기만 해도 크게 휘두른 것만큼 아파서 다른 행동을 할 이유가 없었다

        [Header("맞는 연출")]
        [Tooltip("약하게 때려도 이만큼은 센 것처럼 멈칫하고 흔들린다(0~1). 0 = 약하면 거의 안 느껴짐")]
        [SerializeField, Range(0f, 1f)] private float minHitFeel = 0.35f; // 0이면 약한 타격은 0.02초(한 프레임)만 멈춰서 맞힌 느낌이 없었다

        private const float MaxPath = 6f; // 한 프레임에 이보다 멀리 갔으면 순간이동으로 보고 때리지 않는다(유닛)
        private const float MinLift = 0.35f; // 맞은 대상이 위로 뜨는 최소 비율. 바닥에 눌리지 않고 날아가 보이게
        private const float MinRadius = 0.05f; // 몸 판정 원의 최소 반지름(유닛). 0이면 원을 끝없이 놓아야 한다
        private const float ShockLaunch = 14f; // 충격파 한가운데에서 튀어 오르는 속도(유닛/초)

        private static readonly Color AirRingColor = new Color(0.5f, 0.9f, 1f); // 공중콤보로 맞혔을 때 충격 고리 색. 흰색과 구분되게 하늘색

        private FishingLine line; // 찌 속도를 읽는 곳
        private IAttackable attacker; // 찌를 휘두르는 캐릭터(피아, 원양, 부부). 공격력을 읽는다. 안 붙어 있으면 null
        private ComboCounter combo; // 이어서 때린 횟수를 세고 보너스를 주는 곳
        private CircleCollider2D circle; // 찌 크기를 읽는 곳
        private LineRenderer lineRenderer; // 충격 표시가 빌려 쓸 재질을 가진 줄
        private ContactFilter2D filter; // 트리거까지 찾는 조건. 적의 맞는 판정(EnemyBase의 hurtbox)이 트리거다
        private readonly RaycastHit2D[] hits = new RaycastHit2D[16]; // 길 검사 결과 재사용 배열
        private readonly Collider2D[] near = new Collider2D[16]; // 충격파 검사 결과 재사용 배열
        private Vector2 lastPosition; // 지난 프레임 찌 위치. 지금 위치까지가 지나간 길이다
        private Vector2 lastFacing; // 지난 프레임에 머리가 향하던 방향. 몸이 돌면서 지나간 자리를 구한다
        private float heldReach; // 든 물고기의 붙는 점에서 머리 끝까지 거리(유닛). 0이면 빈 찌
        private float heldRadius; // 든 물고기 몸통 굵기의 절반(유닛)
        private float lastSpeed; // 지난 프레임 찌 속도(유닛/초). 바닥에 박히면 속도가 0이 되므로 충격파는 박히기 직전 속도를 쓴다

        public float Power { get; set; } = 1f; // 때리는 힘 배율. MaceSkillSlots가 스킬 동안 바꾸고, 준비 동작에는 0(때리지 않음)으로 둔다

        public float SkillDamage { get; set; } = 1f; // 지금 쓰는 스킬의 데미지 배율. MaceSkillSlots가 스킬 동안만 바꾼다. DamageRatio는 복어가 쓰고 있어서, 서로 덮어쓰지 않게 따로 둔다

        public float MinHitSpeed => minHitSpeed; // 공격으로 치는 가장 느린 속도. FishTraits가 귀상어가 지형에 부딪쳤는지 볼 때 같은 기준을 쓴다
        public float BonusDamage { get; set; } // 무기 데미지에 더하는 값. 부푼 복어의 데미지를 FishTraits가 넣는다
        public float DamageRatio { get; set; } = 1f; // 데미지 배율에 한 번 더 곱하는 값. 다 부푼 복어가 터질 때 FishTraits가 5로 올린다

        public event System.Action<Strike> Struck; // 무기가 한 번 부딪쳤다고 알림. FishingCatch가 내구도를 깎고 FishTraits가 특성을 낸다. 여기서 직접 깎지 않는 이유: 어떤 물고기를 들었는지는 FishingCatch만 안다

        public FishWeaponData Weapon { get => weapon; set => weapon = value; } // 들고 있는 무기의 데이터. 무기를 바꾸는 쪽이 넣는다. null이면 baseDamage를 쓴다

        private float BobberRadius => circle.radius * Mathf.Abs(transform.lossyScale.x) + extraRadius; // 찌 판정 반지름
        private float BodyHitRadius => Mathf.Max(MinRadius, (heldRadius + extraRadius) * bodyWidthRatio); // 몸 판정 원의 반지름. 여유까지 합쳐 곱해야 배율만큼 정확히 커진다
        private float BodyHitReach => Mathf.Max(0f, heldReach * bodyLengthRatio - heldRadius * bodyWidthRatio); // 찌에서 마지막 원의 가운데까지. 원의 굵기만큼 덜 가야 원 끝이 주둥이 끝에 온다
        private int BodyCircleCount => Mathf.CeilToInt(BodyHitReach / BodyHitRadius); // 몸에 놓을 원의 수. 간격이 반지름보다 넓지 않아 사이로 빠지는 틈이 없다. 빈 찌는 0

        public float LengthSpeedBonus => Mathf.Lerp(1f, longLineSpeedBonus, line.LengthRatio); // 지금 줄 길이의 속도 보정(1부터). 데미지 계산과 MaceSkillSlots의 안내 글자가 읽는다

        #region Awake - 준비
        /// <summary>
        /// 같은 찌의 컴포넌트를 찾고 검사 조건을 만든다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 매 프레임 찾지 않게 한 번만 찾아 둔다.
        /// </summary>
        private void Awake()
        {
            line = GetComponent<FishingLine>();
            circle = GetComponent<CircleCollider2D>();
            if (!TryGetComponent(out combo)) combo = gameObject.AddComponent<ComboCounter>(); // 씬에 안 붙였어도 콤보가 되게. 값을 저장하려면 직접 붙인다
            lineRenderer = GetComponent<LineRenderer>();
            filter = new ContactFilter2D { useTriggers = true }; // 때릴 수 없는 트리거(물 등)는 Hit이 IHittable로 거른다
        }
        #endregion

        #region Start - 휘두르는 캐릭터 찾기
        /// <summary>
        /// 팔이 붙은 플레이어에서 공격력을 읽을 캐릭터를 찾는다. Unity가 이 컴포넌트가 켜진 뒤 첫 프레임 전에 호출한다.
        /// 이유: 팔(line.Arm)은 FishingLine의 Awake가 끝나야 알 수 있어서 Awake가 아니라 Start에서 찾는다.
        /// </summary>
        private void Start()
        {
            if (line.Arm != null) attacker = line.Arm.GetComponent<IAttackable>();
        }
        #endregion

        #region OnEnable - 길 시작점 맞추기
        /// <summary>
        /// 다시 켜질 때 지금 위치와 방향부터 길을 잰다. FishingCatch가 물고기를 낚아 무기를 켤 때 불린다.
        /// 이유: 꺼져 있던 동안 움직인 거리를 한 프레임에 지나간 길로 보면 엉뚱한 대상을 때린다.
        /// </summary>
        private void OnEnable()
        {
            lastPosition = transform.position;
            lastFacing = line.Facing;
        }
        #endregion

        #region SetHeldBody - 든 물고기의 몸 크기 받기
        /// <summary>
        /// 붙는 점에서 머리 끝까지의 길이와 몸통 굵기의 절반을 받는다. FishingCatch가 물고기를 붙이거나 놓을 때 호출한다. 빈 찌는 (0, 0)이다.
        /// 이유: 물고기의 충돌체는 무기가 될 때 꺼지고(EnemyBase.BecomeWeapon), 켜 두어도 빠르면 대상을 건너뛴다. 그래서 크기만 받아 여기서 직접 훑는다.
        /// </summary>
        public void SetHeldBody(float headReach, float bodyRadius)
        {
            heldReach = headReach;
            heldRadius = bodyRadius;
        }
        #endregion

        #region LateUpdate - 지나간 길 검사
        /// <summary>
        /// 지난 프레임 위치에서 지금 위치까지 찌와 든 물고기의 몸(SweepBody)으로 훑어 닿은 대상을 때린다. Unity가 매 프레임 호출한다.
        /// 때릴 수 있는지와 데미지는 몸의 어디에 맞든 찌의 속도로 정한다. 이유: 주둥이는 찌보다 훨씬 빨라서, 주둥이 속도로 재면 살짝만 돌려도 공격이 되고 데미지도 전부 다시 맞춰야 한다.
        /// 같은 대상을 연달아 때리지 않는 것은 대상의 TryHit이 막는다.
        /// 이유: 빠른 찌는 한 프레임에 1유닛 넘게 움직여서, 지금 위치만 보면 대상을 건너뛴다.
        /// 바닥에 문지르는 중이면 배율을 dragMultiplier만큼 줄인다. 속도가 아니라 마지막 배율을 줄여야 빠르게 문질러도 정확히 절반이 된다.
        /// </summary>
        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            Vector2 from = lastPosition;
            Vector2 path = (Vector2)transform.position - from; // 이번 프레임에 지나간 길
            lastPosition = transform.position;
            Vector2 fromFacing = lastFacing; // 지난 프레임에 머리가 향하던 방향
            lastFacing = line.Facing;
            float speed = line.Speed;
            lastSpeed = speed;
            if (Power <= 0f || speed < minHitSpeed || path.magnitude > MaxPath) return;

            float strength = Mathf.InverseLerp(minHitSpeed, fullHitSpeed, speed); // 맞는 세기(0~1)
            Vector2 dir = line.WeightVelocity / speed; // 찌가 날아가는 방향
            dir.y = Mathf.Max(dir.y, MinLift);
            Vector2 launch = dir.normalized * (Mathf.Lerp(launchSpeed.x, launchSpeed.y, strength) * Power);
            float multiplier = SpeedMultiplier(speed) * DamageRatio * SkillDamage; // 이번 프레임의 데미지 배율
            if (line.IsDragged) multiplier *= dragMultiplier; // 충격파(Shockwave)는 이 줄을 거치지 않아 내려찍기는 줄지 않는다
            float feel = strength * Mathf.Max(1f, Power); // 맞는 연출의 세기
            Sweep(from, transform.position, BobberRadius, launch, feel, multiplier);
            SweepBody(from, fromFacing, launch, feel, multiplier);
        }
        #endregion

        #region SweepBody - 든 물고기의 몸으로 훑기
        /// <summary>
        /// 찌에서 머리 끝까지 줄지어 놓은 원을 하나씩, 지난 프레임 자리에서 지금 자리까지 훑는다. LateUpdate가 찌를 훑은 뒤 호출한다. 빈 찌면 원이 0개라 아무것도 하지 않는다.
        /// 이유: 휘두르면 몸이 이동하면서 돌기도 해서 주둥이가 찌보다 훨씬 멀리 움직인다. 캡슐 하나를 옮기는 검사(CapsuleCast)는 도는 것을 계산하지 못하지만,
        /// 원으로 나누면 원마다 자기가 지나간 길을 훑으므로 도는 것까지 저절로 들어간다.
        /// </summary>
        private void SweepBody(Vector2 from, Vector2 fromFacing, Vector2 launch, float feel, float multiplier)
        {
            int count = BodyCircleCount;
            for (int i = 1; i <= count; i++)
            {
                float along = BodyHitReach * i / count; // 찌에서 이 원까지 거리. 0번 자리는 찌가 이미 훑었다
                Sweep(from + fromFacing * along, (Vector2)transform.position + lastFacing * along, BodyHitRadius, launch, feel, multiplier);
            }
        }
        #endregion

        #region Sweep - 원 하나로 훑기
        /// <summary>
        /// 반지름 radius인 원을 from에서 to까지 옮기며 닿은 대상을 모두 때리고, 맞을 때마다 Struck을 알린다. LateUpdate(찌)와 SweepBody(몸)가 호출한다.
        /// 여러 원이 같은 대상에 닿아도 한 번만 맞고 한 번만 닳는다. 이유: 대상의 TryHit이 방금 맞았으면(hitGap) false를 돌려준다.
        /// </summary>
        private void Sweep(Vector2 from, Vector2 to, float radius, Vector2 launch, float feel, float multiplier)
        {
            Vector2 path = to - from; // 이 원이 지나간 길
            int count = Physics2D.CircleCast(from, radius, path.normalized, filter, hits, path.magnitude);
            for (int i = 0; i < count; i++)
                if (Hit(hits[i].collider, launch, feel, multiplier)) Struck?.Invoke(new Strike(hits[i].collider.bounds.center, lastSpeed, multiplier, true)); // 직접 때린 대상마다 한 번씩 닳는다
        }
        #endregion

        #region SpeedMultiplier - 속도 배율
        /// <summary>
        /// 찌 속도에 줄 길이 보정(LengthSpeedBonus)을 곱한 뒤 데미지 배율로 바꾼다. LateUpdate와 Shockwave가 호출한다.
        /// 보정한 속도가 minHitSpeed면 slowDamageMultiplier(50%), normalDamageSpeed면 100%, topDamageSpeed부터 fastDamageMultiplier(200%)다. 그 사이는 고르게 커진다.
        /// 100%를 기준으로 두 구간으로 나눈 이유: 느릴 때 깎는 정도와 빠를 때 더하는 정도를 따로 조절할 수 있다. 한 구간이면 하나를 바꿀 때 100%가 되는 속도까지 바뀐다.
        /// 최대에 닿는 속도를 스킬의 최고 속도에 맞춰, 그 아래에서는 언제나 더 빠를수록 더 아프다.
        /// 보정을 배율이 아니라 속도에 곱하는 이유: 빠르게 휘두를수록 보정의 이득도 커지고, 최대 배율(fastDamageMultiplier)은 넘지 않는다.
        /// 때릴 수 있는지(minHitSpeed)와 날리는 힘은 실제 속도로 정한다. 긴 줄을 끌고 다니다 스친 것이 공격이 되면 안 되기 때문이다.
        /// </summary>
        private float SpeedMultiplier(float speed)
        {
            float felt = speed * LengthSpeedBonus; // 줄 길이 보정까지 더한, 데미지 계산용 속도
            return felt < normalDamageSpeed
                ? Mathf.Lerp(slowDamageMultiplier, 1f, Mathf.InverseLerp(minHitSpeed, normalDamageSpeed, felt)) // 느린 구간: 50% ~ 100%
                : Mathf.Lerp(1f, fastDamageMultiplier, Mathf.InverseLerp(normalDamageSpeed, topDamageSpeed, felt)); // 빠른 구간: 100% ~ 200%
        }
        #endregion

        #region Shockwave - 바닥 충격파
        /// <summary>
        /// 박힌 자리 주변의 대상을 바깥 위쪽으로 튕겨 올리고 화면을 흔든다. 내려찍기 때 MaceSkillSlots가 호출한다.
        /// 여럿이 맞아도 무기는 한 번만 부딪친 것으로 알린다(Struck). 이유: 몸이 닿은 것은 바닥 한 번뿐이라, 맞은 수만큼 닳으면 많이 맞힌 플레이어가 손해를 본다.
        /// 가까울수록 세고 데미지도 크다(끝에서는 절반). 배율은 박히기 직전 속도(lastSpeed)로 정한다. 이유: 아무도 맞지 않아도 바닥을 친 반응은 있어야 무거워 보이므로 연출은 항상 낸다.
        /// </summary>
        public void Shockwave(Vector2 center, float radius, Color color)
        {
            float multiplier = SpeedMultiplier(lastSpeed) * DamageRatio * SkillDamage; // 한가운데의 배율
            ShockAt(center, radius, multiplier, 0.5f, color);
        }
        #endregion

        #region ShockAt - 배율을 정해 충격파 내기
        /// <summary>
        /// Burst로 주변을 때리고, 하나라도 맞았으면 부딪쳤다고 한 번 알린다. Shockwave와, 귀상어가 지형에 부딪쳤을 때 FishTraits가 호출한다.
        /// 이유: 귀상어의 충격파는 속도와 상관없이 데미지가 일정해서, 속도로 배율을 구하는 Shockwave와 나눠야 한다.
        /// </summary>
        public void ShockAt(Vector2 center, float radius, float multiplier, float edgeDamage, Color color)
        {
            if (Burst(center, radius, multiplier, edgeDamage, color)) Struck?.Invoke(new Strike(center, lastSpeed, multiplier, false));
        }
        #endregion

        #region Burst - 둥글게 터지기
        /// <summary>
        /// center에서 radius 안의 대상을 모두 때리고 튕겨 올린다. 하나라도 맞았으면 true. ShockAt과 FishTraits(둔기 충격파, 복어 폭발)가 호출한다.
        /// edgeDamage는 가장자리에서 남는 데미지 비율이다(1 = 어디서 맞아도 같음). 날아가는 힘은 언제나 끝에서 절반이 된다.
        /// 이 컴포넌트가 꺼져 있으면(빈 찌) 연출만 낸다. 이유: Unity는 꺼진 컴포넌트의 LateUpdate만 멈추고, 밖에서 부른 함수는 그대로 실행한다.
        /// Struck을 알리지 않는 이유: 충격파가 또 충격파를 부르거나 무기가 두 번 닳는 것을 막는다. 알릴지는 부르는 쪽이 정한다.
        /// 방금 직접 맞은 대상은 hitGap 때문에 저절로 빠지므로 같은 공격에 두 번 맞지 않는다.
        /// 상점에서 산 아이템(ItemStat.Shock)은 여기서 반경에 곱한다. 이유: 모든 충격파와 복어 폭발이 여기를 지나서, 맞는 범위와 보이는 고리가 언제나 같이 커진다.
        /// </summary>
        public bool Burst(Vector2 center, float radius, float multiplier, float edgeDamage, Color color)
        {
            radius *= 1f + ItemBag.Bonus(ItemStat.Shock) / 100f;
            if (HitFeedback.Instance != null) HitFeedback.Instance.Play(center, 1.2f, radius, color, lineRenderer.sharedMaterial);
            if (!isActiveAndEnabled) return false; // 빈 찌로 내려찍었을 때. 바닥을 친 연출만 내고 아무도 때리지 않는다
            int count = Physics2D.OverlapCircle(center, radius, filter, near);
            bool struck = false; // 여기에 하나라도 맞았는지
            for (int i = 0; i < count; i++)
            {
                Vector2 away = (Vector2)near[i].bounds.center - center; // 충격파 중심에서 대상까지
                float far = Mathf.Clamp01(away.magnitude / Mathf.Max(0.01f, radius)); // 중심에서 먼 정도(0~1)
                float strength = 1f - 0.5f * far; // 날리는 힘. 끝에서도 절반은 남긴다
                struck |= Hit(near[i], new Vector2(Mathf.Sign(away.x) * 0.4f, 1f) * (ShockLaunch * strength), strength, multiplier * Mathf.Lerp(1f, edgeDamage, far));
            }
            return struck;
        }
        #endregion

        #region Hit - 대상 하나 때리기
        /// <summary>
        /// 충돌체가 때릴 수 있는 대상이면 날려 보내고, DamageCalculator가 계산한 데미지를 준 뒤 연출(HitFeedback, HitSparks)과 숫자를 낸다. 정말 맞았으면 true를 돌려준다. Sweep과 Burst가 호출한다.
        /// 대상마다 따로 계산하므로 한 번에 여럿을 때리면 치명타도 저마다 따로 난다.
        /// 콤보 배율(comboRatio)과 공중콤보 데미지는 여기서 더하고, 맞은 뒤에 콤보를 올린다(Register). 공중에서 맞은 횟수는 TryHit이 늘리므로 그 전에 읽어 둔다.
        /// 이유: 맞았는지는 대상이 정하고(TryHit), 정말 맞았을 때만 멈칫해야 헛친 것과 구분된다.
        /// </summary>
        private bool Hit(Collider2D other, Vector2 launch, float strength, float multiplier)
        {
            if (!other.TryGetComponent(out IHittable target)) return false;
            launch = combo.Launch(launch); // 세 번째 콤보부터 높이 띄운다
            float comboRatio = combo.NextDamageRatio; // 이번 타격의 콤보 배율
            int airHits = target.LaunchHits; // 이번이 몇 번째 공중콤보인지. 0이면 공중콤보가 아니다
            DamageResult damage = DamageCalculator.Swing(attacker, weapon, baseDamage, multiplier * comboRatio, BonusDamage, combo.AirDamage(airHits), ItemBag.Bonus(ItemStat.CriticalChance)); // 이번에 줄 데미지와 치명타 여부
            if (!target.TryHit(launch, damage.Amount)) return false;
            combo.Register(airHits);
            DamageNumbers.Show(other.bounds.center, damage.Amount, multiplier, Mathf.InverseLerp(1f, fastDamageMultiplier, multiplier), damage.IsCritical, comboRatio, airHits);
            float feel = Mathf.Max(minHitFeel, strength); // 연출의 세기. 날아가는 힘과 데미지에는 쓰지 않는다
            if (HitFeedback.Instance != null)
                HitFeedback.Instance.Play(other.bounds.center, feel, 0.6f + feel * 0.6f, airHits > 0 ? AirRingColor : Color.white, lineRenderer.sharedMaterial, combo.Heat);
            HitSparks.Show(other.bounds.center, launch, feel, combo.Heat, damage.IsCritical, lineRenderer.sharedMaterial);
            return true;
        }
        #endregion

        #region OnDrawGizmos - 판정 그리기
        /// <summary>
        /// 플레이 중에 찌와 몸 판정을 원으로 그린다. Unity가 Scene 화면을 그릴 때(Game 화면은 Gizmos를 켰을 때) 호출한다. 빌드에는 나오지 않는다.
        /// 이유: 실제 검사(LateUpdate, SweepBody)와 같은 값으로 그려야 보이는 것과 맞는 것이 다르지 않다. 때리지 않는 빈 찌(꺼진 상태)는 그리지 않는다.
        /// </summary>
        private void OnDrawGizmos()
        {
            if (!showHitArea || !Application.isPlaying || !isActiveAndEnabled || line == null) return;
            Gizmos.color = Power > 0f && line.Speed >= minHitSpeed ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, BobberRadius);
            int count = BodyCircleCount;
            for (int i = 1; i <= count; i++)
                Gizmos.DrawWireSphere((Vector2)transform.position + line.Facing * (BodyHitReach * i / count), BodyHitRadius);
        }
        #endregion
    }
}
