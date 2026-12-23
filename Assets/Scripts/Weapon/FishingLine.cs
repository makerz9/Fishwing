using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 낚싯대 끝(rodTip)에 체인처럼 마디가 이어진 줄과, 줄 끝에 매달린 오브젝트(지금은 추, 나중에 물고기).
    /// 모든 물고기 무기가 같이 쓰는 "줄 + 끝 오브젝트" 물리다.
    /// - 줄을 segmentCount개 마디로 나눠 각 점을 직접 시뮬레이션한다(Verlet). 그래서 줄이 휘고 출렁인다.
    /// - 각 점은 "지금 위치 - 이전 위치"를 속도로 기억하므로, 낚싯대를 휘두른 힘이 관성으로 남아 끝이 날아간다.
    /// - 끝 오브젝트는 줄 마디보다 무겁게(weightMass) 계산해 철퇴처럼 묵직하게 끌려온다.
    /// - 줄 마디는 공기 저항(linkDrag)을 크게, 끝 오브젝트는 작게(weightDrag) 줘서 줄은 천천히 따라오고 추는 관성으로 날아간다.
    /// - 휘두르는 동안에는 줄을 "낚싯대에서 이어져 뒤로 살짝 휜 곡선" 모양 쪽으로 부드럽게 당긴다(스윙 가이드).
    ///   빨리 휘두를수록 더 휘고, 휘두르기가 멈추면 guideFadeTime에 걸쳐 힘이 빠져 다시 순수 물리로 매달린다.
    ///   가만히 있거나 걸을 때, 마우스를 살짝(guideMinSwing 미만) 움직일 때는 가이드가 0이라 영향이 없다.
    /// - 마디는 당길 때만 길이를 맞춘다(느슨하면 그냥 처진다). 느슨한 줄을 억지로 펴면 지그재그로 꼬이기 때문이다.
    /// - 필요하면 maxBendAngle/bendStiffness로 꺾임을 더 막을 수 있다. 기본은 꺼 둔다: 추가 바닥에 놓이면 줄이 바닥에 눌려
    ///   스프링처럼 추를 튕겨 내기 때문이다.
    /// - 끝 오브젝트만 바닥/벽과 부딪힌다 (CircleCast). 줄 마디는 충돌하지 않는다.
    /// - LineRenderer로 낚싯대 끝부터 끝 오브젝트까지 모든 점을 이어 그린다.
    /// 플레이어의 자식이 아니라 씬 최상위에 둔다. 위치를 이 스크립트가 직접 정하기 때문이다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(LineRenderer))]
    [DefaultExecutionOrder(1200)] // PlayerArmAim(1100)이 팔을 돌린 뒤에 낚싯대 끝 위치를 읽으려고
    public class FishingLine : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Transform rodTip; // 줄이 시작하는 낚싯대 끝. 플레이어 팔 아래의 RodTip
        [SerializeField] private Collider2D[] ignoreColliders; // 부딪히지 않을 충돌체. 플레이어 몸에 걸려 추가 멈추지 않게 한다

        [Header("줄")]
        [SerializeField] private float lineLength = 3.6f; // 줄 전체 길이(유닛). 물고기 데이터가 생기면 물고기마다 바꾼다
        [SerializeField, Range(2, 40)] private int segmentCount = 14; // 줄 마디 수. 많을수록 부드럽게 휘지만 계산이 늘어난다
        [SerializeField, Range(1, 40)] private int constraintIterations = 12; // 마디 길이를 맞추는 반복 횟수. 적으면 줄이 고무줄처럼 늘어난다

        [Header("무게와 움직임")]
        [SerializeField] private float linkMass = 0.5f; // 줄 마디 하나의 무게. 가벼울수록 줄이 잘 휘고 채찍처럼 움직인다
        [SerializeField] private float weightMass = 2f; // 끝 오브젝트 무게. 무거울수록 관성이 커서 더 멀리 날아가고 늦게 멈춘다
        [SerializeField] private float gravity = 40f; // 중력 가속도(유닛/초^2). 클수록 추가 빨리 처진다
        [SerializeField, Range(0f, 30f)] private float linkDrag = 8f; // 줄 마디의 공기 저항. 클수록 줄이 낚싯대를 천천히 따라온다
        [SerializeField, Range(0f, 30f)] private float weightDrag = 2f; // 끝 오브젝트의 공기 저항. 작을수록 휘두른 힘을 오래 갖고 날아간다

        [Header("휘는 정도")]
        [SerializeField, Range(5f, 180f)] private float maxBendAngle = 180f; // 이웃 마디 사이 최대 꺾임(도). 180 = 제한 없음. 작게 하면 뻣뻣하지만 바닥에서 추가 튈 수 있다
        [SerializeField, Range(0f, 1f)] private float bendStiffness = 0f; // 줄을 곧게 펴려는 힘. 0 = 끔. 크면 바닥에서 추가 튈 수 있다
        [SerializeField, Range(0f, 1f)] private float groundFriction = 0.5f; // 끝 오브젝트가 바닥에 닿았을 때 미끄러지는 속도를 줄이는 비율
        [SerializeField] private LayerMask groundMask = ~0; // 끝 오브젝트가 부딪힐 레이어

        [Header("스윙 가이드 (휘두를 때 줄 모양)")]
        [Tooltip("휘두를 때 줄을 곡선 모양으로 당기는 힘. 클수록 줄이 쭉 펴진 채 따라오고, 0이면 가이드 없음")]
        [SerializeField, Range(0f, 1500f)] private float guideStrength = 200f; // 스윙 중 줄 모양을 잡아 주는 스프링 세기
        [Tooltip("이 회전 속도(도/초) 이상으로 휘두르면 가이드가 100% 걸린다")]
        [SerializeField] private float guideFullSpeed = 250f; // 천천히 움직일 때는 가이드를 약하게 하려고
        [Tooltip("휘두를 때 줄이 뒤로 휘는 최대 각도(도). 줄 전체에 걸쳐 나눠 휜다")]
        [SerializeField, Range(0f, 180f)] private float maxGuideCurve = 70f; // 곡선 휨 정도의 상한
        [Tooltip("회전 속도에 곱해 휨 각도를 정한다(초). 클수록 빨리 휘두를 때 더 많이 휜다")]
        [SerializeField] private float curvePerSpeed = 0.25f; // 휨 = 회전 속도 x 이 값
        [Tooltip("휘두르기를 멈춘 뒤 가이드가 0이 되기까지 걸리는 시간(초)")]
        [SerializeField] private float guideFadeTime = 0.1f; // 멈춘 뒤 추가 바로 떨어지지 않고 자연스럽게 넘어가게
        [Tooltip("한 방향으로 이만큼(도) 넘게 휘둘러야 가이드가 걸리기 시작한다. 마우스를 살짝 움직일 때 추가 혼자 솟구치지 않게")]
        [SerializeField, Range(0f, 180f)] private float guideMinSwing = 45f; // 작은 움직임은 순수 물리로 둔다
        [Tooltip("guideMinSwing을 넘은 뒤 가이드가 100%가 될 때까지 더 휘둘러야 하는 각도(도)")]
        [SerializeField, Range(1f, 180f)] private float guideRampAngle = 45f; // 가이드가 갑자기 켜지지 않고 서서히 걸리게
        private const float SwingResetTime = 0.1f; // 이 시간 이상 거의 안 돌면 누적 각도를 0으로 되돌린다
        private const float CurveFollowTime = 0.06f; // 휨 각도가 목표를 따라가는 시간. 회전 속도가 튀어도 곡선이 떨리지 않게

        private const float StepTime = 1f / 240f; // 시뮬레이션 한 번의 시간. 작게 쪼개야 빠르게 휘둘러도 줄이 끊기거나 튀지 않는다
        private const int MaxStepsPerFrame = 16; // 프레임이 크게 끊겼을 때 계산이 몰리지 않게 막는 상한

        private Rigidbody2D rb; // 끝 오브젝트의 물리 본체(Kinematic). 나중에 공격 판정에서 다른 물체와 닿게 하려고 둔다
        private CircleCollider2D weightCollider; // 끝 오브젝트 충돌체. 반지름을 CircleCast에 쓴다
        private LineRenderer line; // 눈에 보이는 줄

        private Vector2[] points; // 줄의 각 점 위치. 0번 = 낚싯대 끝, 마지막 = 끝 오브젝트
        private Vector2[] prevPoints; // 직전 위치. 지금 위치와의 차이가 곧 속도(관성)가 된다
        private float[] invMass; // 각 점의 1/무게. 0번은 낚싯대에 고정이라 0. 플레이 중 Inspector 값 변경을 반영하려고 매 단계 다시 채운다
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 끝 오브젝트 충돌 검사 결과 재사용 배열
        private ContactFilter2D groundFilter; // 트리거와 다른 레이어를 거르는 조건
        private Vector2[] guide; // 이번 단계 가이드 모양(각 점이 있어야 할 위치)
        private Vector2[] guidePrev; // 직전 단계 가이드 모양. 차이가 곧 가이드가 움직이는 속도가 된다
        private float lastRodAngle; // 지난 프레임 낚싯대 방향(도). 회전 속도 계산용
        private float guideAmount; // 지금 가이드 세기(0~1)
        private float guideCurve; // 지금 휨 각도(도, 부호 있음)
        private float swingAccum; // 지금 방향으로 연속해서 휘두른 각도(도). guideMinSwing과 비교한다
        private float swingIdleTime; // 낚싯대가 거의 안 돈 시간. SwingResetTime을 넘으면 swingAccum을 초기화한다
        private float swingSign = 1f; // 마지막으로 휘두른 방향(+1 반시계, -1 시계). 가이드가 이 방향으로만 밀게 한다
        private Vector2 lastTipPosition; // 지난 프레임 낚싯대 끝 위치. 이번 프레임 사이를 잘게 나눠 따라가려고 기억한다
        private float accumulator; // 아직 계산하지 않고 남은 시간
        private bool initialized; // 줄을 처음 늘어뜨렸는지

        public Rigidbody2D Body => rb; // 끝 오브젝트의 물리. 공격 판정에서 읽을 예정
        public Vector2 WeightVelocity { get; private set; } // 끝 오브젝트 속도(유닛/초). 휘두르는 속도 배율용
        public float Speed => WeightVelocity.magnitude; // 끝 오브젝트 속력. 공격력 계산에서 읽을 예정

        #region Awake - 준비
        /// <summary>
        /// 컴포넌트를 찾고 충돌 무시와 그리기 설정을 한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 위치를 이 스크립트가 직접 계산하므로 Rigidbody2D는 Kinematic으로 두어 엔진 중력이나 충돌에 밀리지 않게 한다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            weightCollider = GetComponent<CircleCollider2D>();
            line = GetComponent<LineRenderer>();

            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.None; // 위치를 매 프레임 직접 넣으므로 보간이 필요 없다

            line.useWorldSpace = true;

            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(groundMask);

            if (rodTip == null)
            {
                Debug.LogError($"{name}: FishingLine에 rodTip(낚싯대 끝)이 연결되지 않았습니다.", this);
                enabled = false;
            }
        }
        #endregion

        #region ResetRope - 줄을 아래로 늘어뜨리기
        /// <summary>
        /// 줄의 모든 점을 낚싯대 끝에서 아래로 곧게 늘어뜨리고 속도를 없앤다.
        /// 처음 시작할 때와, 리스폰처럼 낚싯대 끝이 한 번에 멀리 순간이동했을 때 LateUpdate가 호출한다.
        /// 이유: 순간이동 거리를 속도로 계산하면 줄이 엄청난 속도로 튕겨 나가므로 처음부터 다시 놓는다.
        /// </summary>
        private void ResetRope(Vector2 tip)
        {
            int count = segmentCount + 1;
            points = new Vector2[count];
            prevPoints = new Vector2[count];
            invMass = new float[count];
            float segment = lineLength / segmentCount;
            for (int i = 0; i < count; i++)
            {
                points[i] = prevPoints[i] = tip + Vector2.down * (segment * i);
            }
            line.positionCount = count;
            lastTipPosition = tip;
            lastRodAngle = RodAngle();
            guide = new Vector2[count];
            guidePrev = null; // 첫 단계에서 지금 가이드로 채운다
            guideAmount = 0f;
            guideCurve = 0f;
            swingAccum = 0f;
            swingIdleTime = 0f;
            accumulator = 0f;
            WeightVelocity = Vector2.zero;
            initialized = true;
        }
        #endregion

        #region LateUpdate - 줄 시뮬레이션과 그리기
        /// <summary>
        /// 이번 프레임 시간을 StepTime으로 잘게 나눠 Simulate를 여러 번 돌리고, 끝 오브젝트와 줄을 그 위치로 옮겨 그린다.
        /// PlayerArmAim(1100)이 팔을 돌린 직후(1200) 매 프레임 호출된다.
        /// 이유: 팔은 매 프레임 돌아가므로 같은 타이밍에 계산해야 줄 시작점이 낚싯대 끝과 어긋나지 않는다.
        /// 프레임 사이의 낚싯대 끝 움직임을 단계마다 조금씩 나눠 주면, 빠르게 휘둘러도 그 속도가 줄에 그대로 전달된다.
        /// </summary>
        private void LateUpdate()
        {
            Vector2 tip = rodTip.position;
            if (!initialized || points.Length != segmentCount + 1 ||
                (tip - lastTipPosition).sqrMagnitude > lineLength * lineLength * 4f)
                ResetRope(tip);

            accumulator += Time.deltaTime;
            int steps = Mathf.Min(Mathf.FloorToInt(accumulator / StepTime), MaxStepsPerFrame);
            accumulator = steps == MaxStepsPerFrame ? 0f : accumulator - steps * StepTime;

            int last = points.Length - 1;
            Vector2 weightBefore = points[last];
            float rodAngle = RodAngle();
            float rodTurn = Mathf.DeltaAngle(lastRodAngle, rodAngle);
            float omega = steps > 0 ? rodTurn / (steps * StepTime) : 0f; // 낚싯대 회전 속도(도/초, 부호 있음)
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                Simulate(Vector2.Lerp(lastTipPosition, tip, t), lastRodAngle + rodTurn * t, omega);
            }
            points[0] = tip; // 남은 시간이 있어도 그리는 시작점은 지금 낚싯대 끝에 맞춘다
            if (steps > 0)
            {
                lastTipPosition = tip; // 계산한 단계가 없으면 움직임을 다음 프레임으로 넘긴다
                lastRodAngle = rodAngle;
            }

            if (steps > 0) WeightVelocity = (points[last] - weightBefore) / (steps * StepTime);

            rb.position = points[last];
            transform.position = points[last];

            for (int i = 0; i < points.Length; i++)
                line.SetPosition(i, points[i]);
        }
        #endregion

        #region Simulate - 한 단계 계산
        /// <summary>
        /// 한 단계(StepTime) 동안 각 점을 관성과 중력으로 움직이고, 마디 길이와 꺾임을 맞추고, 끝 오브젝트 충돌을 처리한다. LateUpdate가 여러 번 호출한다.
        /// 이유: Verlet 방식은 속도를 따로 저장하지 않고 이전 위치와의 차이로 관성을 만들어, 마디 길이를 강제로 맞춰도 폭발하지 않고 안정적이다.
        /// 길이를 맞출 때 무게 비율(invMass)로 나눠 움직이므로, 무거운 끝 오브젝트는 덜 끌려가고 가벼운 줄 마디가 더 많이 휜다.
        /// </summary>
        private void Simulate(Vector2 tip, float rodAngle, float omega)
        {
            float dt = StepTime;
            int last = points.Length - 1;
            Vector2 weightStart = points[last];

            UpdateGuide(tip, rodAngle, omega, dt);
            float act = guideAmount;
            float k = guideStrength * act;
            float follow = Mathf.Min(1f, 2f * Mathf.Sqrt(guideStrength) * act * dt); // 가이드 속도에 맞추는 정도 (임계 감쇠)
            Vector2 gravityStep = Vector2.down * (gravity * (1f - 0.8f * act) * dt * dt); // 휘두르는 중에는 덜 처지게

            invMass[0] = 0f; // 낚싯대 끝은 고정
            for (int i = 1; i <= last; i++)
                invMass[i] = 1f / Mathf.Max(0.001f, i == last ? weightMass : linkMass);

            // 1) 관성 + 중력 (줄 마디와 끝 오브젝트의 공기 저항을 다르게)
            for (int i = 1; i <= last; i++)
            {
                float drag = i == last ? weightDrag : linkDrag;
                Vector2 velocity = (points[i] - prevPoints[i]) * Mathf.Clamp01(1f - drag * dt);
                if (act > 0f)
                {
                    Vector2 push = (guide[i] - points[i]) * (k * dt * dt); // 가이드 위치로 당기기
                    push += ((guide[i] - guidePrev[i]) - velocity) * follow; // 가이드와 같은 속도로 맞추기 (떨림 방지)
                    // 한 방향 가이드: 휘두르는 방향(낚싯대 끝을 도는 접선)으로는 밀기만 하고 브레이크는 걸지 않는다.
                    // 낚싯대가 느려지거나 멈출 때 추까지 붙잡으면 관성이 죽어 궤적 끝이 수직으로 뚝 꺾이기 때문이다.
                    Vector2 radial = points[i] - tip;
                    if (radial.sqrMagnitude > 0.000001f)
                    {
                        Vector2 tangent = new Vector2(-radial.y, radial.x).normalized * swingSign;
                        float along = Vector2.Dot(push, tangent);
                        if (along < 0f) push -= tangent * along;
                    }
                    velocity += push;
                }
                prevPoints[i] = points[i];
                points[i] += velocity + gravityStep;
            }
            prevPoints[0] = points[0];
            points[0] = tip;

            // 2) 마디 길이와 꺾임 맞추기
            float segment = lineLength / segmentCount;
            float minSpan = 2f * segment * Mathf.Cos(maxBendAngle * 0.5f * Mathf.Deg2Rad); // 한 칸 건너 점 사이 최소 거리 = 최대 꺾임
            bool bendOn = maxBendAngle < 179.9f || bendStiffness > 0f;
            for (int iter = 0; iter < constraintIterations; iter++)
            {
                if (bendOn) LimitBend(minSpan);
                for (int i = 0; i < last; i++)
                {
                    Vector2 delta = points[i + 1] - points[i];
                    float dist = delta.magnitude;
                    if (dist <= segment) continue; // 느슨한 마디는 밀어내지 않는다 (당길 때만 팽팽)
                    float wSum = invMass[i] + invMass[i + 1];
                    if (wSum <= 0f) continue;
                    Vector2 correction = delta * ((dist - segment) / (dist * wSum));
                    points[i] += correction * invMass[i];
                    points[i + 1] -= correction * invMass[i + 1];
                }
            }

            // 2-1) 그래도 남은 늘어남은 낚싯대 쪽부터 차례로 당겨 없앤다.
            //      무거운 끝과 가벼운 마디가 서로 당기면 반복만으로는 다 못 맞춰, 세게 휘두를 때 줄이 고무줄처럼 늘어나기 때문이다.
            for (int i = 0; i < last; i++)
            {
                Vector2 delta = points[i + 1] - points[i];
                float dist = delta.magnitude;
                if (dist > segment) points[i + 1] = points[i] + delta * (segment / dist);
            }

            // 3) 끝 오브젝트 충돌
            CollideWeight(weightStart, ref points[last], ref prevPoints[last]);
        }
        #endregion

        #region UpdateGuide - 스윙 가이드 모양 계산
        /// <summary>
        /// 낚싯대 회전 속도로 가이드 세기와 휨 각도를 정하고, 낚싯대 끝에서 이어지는 곡선 모양(guide)을 만든다. Simulate가 단계마다 맨 먼저 호출한다.
        /// 이유: 무게와 공기 저항만으로는 줄이 처지거나 접혀서, 실제 낚시처럼 낚싯대에서 쭉 이어져 살짝 뒤처지는 모양이 나오지 않는다.
        /// 휘두를 때만 그 모양 쪽으로 스프링처럼 당기고, 멈추면 서서히 풀어 순수 물리로 돌아간다.
        /// 휨 방향은 회전 반대쪽이라, 줄이 낚싯대보다 늦게 따라오는 것처럼 보인다.
        /// </summary>
        private void UpdateGuide(Vector2 tip, float rodAngle, float omega, float dt)
        {
            // 한 방향으로 얼마나 크게 휘둘렀는지 누적한다. 방향이 바뀌거나 잠깐 멈추면 처음부터 센다.
            if (Mathf.Abs(omega) > 60f)
            {
                float sign = Mathf.Sign(omega);
                if (sign != swingSign) swingAccum = 0f;
                swingSign = sign;
                swingAccum += Mathf.Abs(omega) * dt;
                swingIdleTime = 0f;
            }
            else if ((swingIdleTime += dt) > SwingResetTime)
            {
                swingAccum = 0f;
            }

            float bigSwing = Mathf.Clamp01((swingAccum - guideMinSwing) / guideRampAngle); // 작은 움직임이면 0
            float want = guideFullSpeed > 0f ? Mathf.Min(1f, Mathf.Abs(omega) / guideFullSpeed) * bigSwing : 0f;
            if (guideStrength <= 0f) want = 0f;
            guideAmount = want >= guideAmount
                ? want
                : Mathf.Max(want, guideAmount - dt / Mathf.Max(0.01f, guideFadeTime));

            float targetCurve = Mathf.Clamp(omega * curvePerSpeed, -maxGuideCurve, maxGuideCurve);
            guideCurve += (targetCurve - guideCurve) * Mathf.Min(1f, dt / CurveFollowTime);

            if (guidePrev != null && guidePrev.Length == guide.Length)
                System.Array.Copy(guide, guidePrev, guide.Length); // 지난 단계 모양을 기억해 두고 새로 계산한다

            int n = points.Length - 1;
            float segment = lineLength / segmentCount;
            guide[0] = tip;
            for (int i = 1; i <= n; i++)
            {
                float a = (rodAngle - guideCurve * (i - 0.5f) / n) * Mathf.Deg2Rad;
                guide[i] = guide[i - 1] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * segment;
            }

            if (guidePrev == null || guidePrev.Length != guide.Length)
                guidePrev = (Vector2[])guide.Clone(); // 첫 단계: 지난 모양이 없으니 지금 모양으로 (가이드 속도 0)
        }
        #endregion

        #region RodAngle - 낚싯대 방향
        /// <summary>
        /// 낚싯대가 가리키는 방향(도)을 구한다. RodTip은 Rod의 자식이라 rodTip.right가 곧 낚싯대 방향이다. LateUpdate와 ResetRope가 호출한다.
        /// 이유: 팔이 아니라 낚싯대 방향을 써야 PlayerArmAim의 낚싯대 늦춤(rodLagTime)까지 가이드에 반영된다.
        /// </summary>
        private float RodAngle()
        {
            Vector2 dir = rodTip.right;
            return Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        }
        #endregion

        #region LimitBend - 꺾임 제한
        /// <summary>
        /// 이웃한 두 마디가 maxBendAngle보다 많이 꺾이지 않게 하고, bendStiffness만큼 가운데 점을 펴 준다. Simulate가 반복마다 호출한다.
        /// 이유: 마디 길이만 맞추면 줄이 실처럼 아무 각도로나 접혀 꼬인다. 한 칸 건너 점(i-1, i+1) 사이 거리를 최소값 이상으로 벌리면
        /// 각도를 직접 계산하지 않고도 꺾임이 제한되어 빠르고 안정적이다.
        /// </summary>
        private void LimitBend(float minSpan)
        {
            int last = points.Length - 1;
            for (int i = 1; i < last; i++)
            {
                if (bendStiffness > 0f && invMass[i] > 0f)
                    points[i] += ((points[i - 1] + points[i + 1]) * 0.5f - points[i]) * bendStiffness;

                Vector2 span = points[i + 1] - points[i - 1];
                float dist = span.magnitude;
                if (dist >= minSpan || dist < 0.0001f) continue;
                float wSum = invMass[i - 1] + invMass[i + 1];
                if (wSum <= 0f) continue;
                Vector2 push = span * ((minSpan - dist) / (dist * wSum));
                points[i - 1] -= push * invMass[i - 1];
                points[i + 1] += push * invMass[i + 1];
            }
        }
        #endregion

        #region CollideWeight - 끝 오브젝트 충돌
        /// <summary>
        /// 끝 오브젝트가 이번 단계에 움직인 경로를 원으로 훑어(CircleCast) 바닥이나 벽에 닿으면 그 앞에 멈추게 한다. Simulate가 호출한다.
        /// 이유: 빠르게 휘두르면 한 단계에도 꽤 멀리 가므로 도착 위치만 보면 벽을 뚫는다. 경로를 훑어야 얇은 발판도 막힌다.
        /// 닿은 면 쪽 속도는 없애고 미끄러지는 속도는 groundFriction만큼 줄여, 바닥에 끌릴 때 자연스럽게 멈춘다.
        /// </summary>
        private void CollideWeight(Vector2 from, ref Vector2 pos, ref Vector2 prev)
        {
            Vector2 move = pos - from;
            float distance = move.magnitude;
            if (distance < 0.00001f) return;

            float radius = weightCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            int count = Physics2D.CircleCast(from, radius, move / distance, groundFilter, hits, distance);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = hits[i].collider;
                if (other == weightCollider || IsIgnored(other)) continue;

                Vector2 normal = hits[i].normal;
                Vector2 velocity = pos - prev;
                pos = hits[i].centroid + normal * 0.005f;
                float into = Vector2.Dot(velocity, normal);
                if (into < 0f) velocity -= normal * into;
                velocity *= 1f - groundFriction;
                prev = pos - velocity;
                return;
            }
        }
        #endregion

        #region IsIgnored - 무시할 충돌체인지
        /// <summary>
        /// ignoreColliders에 들어 있는 충돌체인지 확인한다. CollideWeight가 호출한다.
        /// 이유: 플레이어와 같은 레이어를 써도 플레이어 몸에는 추가 걸리지 않게 하려고 목록으로 거른다.
        /// </summary>
        private bool IsIgnored(Collider2D other)
        {
            if (ignoreColliders == null) return false;
            foreach (var c in ignoreColliders)
                if (c == other) return true;
            return false;
        }
        #endregion

        #region SetLineLength - 줄 길이 바꾸기
        /// <summary>
        /// 줄 길이를 바꾼다. 물고기를 낚아 무기가 바뀔 때 물고기 데이터에서 호출할 예정이다. (아직 호출하는 곳 없음)
        /// 다음 Simulate부터 마디 길이에 반영된다.
        /// 이유: 값을 직접 열지 않고 함수로만 바꾸게 해 어디서 바꾸는지 찾기 쉽게 한다.
        /// </summary>
        public void SetLineLength(float length) => lineLength = Mathf.Max(0.1f, length);
        #endregion
    }
}
