using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 낚싯대 끝, 줄, 줄 끝에 매달린 무거운 찌(나중에 물고기)의 물리. 모든 물고기 무기가 같이 쓴다.
    /// - 낚싯대 끝: 팔이 정해진 힘(PlayerArmAim.PullForce) 안에서 목표로 당긴다. 줄이 팽팽하면 찌의 무게가 끝을 되당겨서,
    ///   세게 휘두르면 찌가 버티며 천천히 끌려오고 살짝 움직이면 찌도 살짝만 움직인다.
    /// - 찌: 중력과 관성으로 움직이고 줄 길이보다 멀어지지 못한다.
    /// - 휘두르기(ApplySwing): 마우스로 빠르게 휘두를 때만, 줄이 낚싯대 방향으로 펴져 살짝 뒤처지며 함께 돌게 돕는다.
    ///   이 힘이 없으면 찌가 축 처져 끌려오기만 한다. 목표 속도가 낚싯대가 도는 속도에 맞춰져 있고 힘에도 한계가 있어서,
    ///   살짝 움직이거나 걸을 때는 켜지지 않고, 켜져도 휘두른 것보다 빠르게 튀어 나가지 않는다.
    /// - 줄 그림: 낚싯대 끝과 찌 사이를 잇는 가벼운 점들이다. 출렁이기만 하고 찌에는 힘을 주지 않는다.
    /// - 바닥과 벽: 찌만 부딪힌다. 위에서 세게 떨어지면 메이스처럼 박힌다.
    /// 플레이어의 자식이 아니라 씬 최상위에 둔다. 위치를 이 스크립트가 직접 정하기 때문이다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(LineRenderer))]
    [DefaultExecutionOrder(1200)] // PlayerArmAim(1100)이 목표를 정한 뒤에 계산하려고
    public class FishingLine : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Transform rodTip; // 낚싯대 끝. 부모에서 PlayerArmAim을 찾는 데 쓴다
        [SerializeField] private Collider2D[] ignoreColliders; // 플레이어 몸 충돌체. collideWithPlayer가 꺼져 있으면 찌가 통과한다
        [Tooltip("켜면 찌가 플레이어 몸과 부딪힌다. 끄면 그냥 통과한다")]
        [SerializeField] private bool collideWithPlayer = false; // 나중에 자기 피격 기능에서 켤 수 있다

        [Header("잔상")]
        [Tooltip("추 뒤에 잔상을 남겨 빠르게 휘둘러도 궤적이 보이게 한다")]
        [SerializeField] private bool showTrail = true; // 빠른 스윙을 눈으로 읽기 쉽게
        [SerializeField] private float trailTime = 0.15f; // 잔상이 남는 시간(초)
        [SerializeField] private float trailWidth = 0.35f; // 잔상 시작 굵기(유닛). 끝으로 갈수록 0
        [SerializeField] private Color trailColor = new Color(1f, 1f, 1f, 0.6f); // 잔상 색. 끝으로 갈수록 투명
        [Tooltip("추가 이 속도(유닛/초)보다 빠를 때만 잔상을 남긴다")]
        [SerializeField] private float trailMinSpeed = 12f; // 가만히 흔들릴 때는 잔상을 안 남기려고

        [Header("방향")]
        [Tooltip("켜면 찌(추)가 움직이는 방향을 바라본다(그림의 오른쪽 = 앞). 느릴 때는 줄이 당기는 반대쪽(매달린 방향)을 본다")]
        [SerializeField] private bool faceMoveDirection = true; // 나중에 물고기가 달리면 머리가 날아가는 쪽을 향하게
        [Tooltip("이 속도(유닛/초)보다 빠르면 움직이는 방향을, 느리면 매달린 방향을 본다")]
        [SerializeField] private float faceMinSpeed = 3f; // 거의 멈춘 상태에서 속도 방향이 흔들려 빙글빙글 돌지 않게
        [Tooltip("찌가 1초에 돌 수 있는 최대 각도. 작으면 빠르게 날 때 방향이 늦게 따라온다")]
        [SerializeField] private float faceTurnRate = 3600f; // 900은 빠른 스윙에서 50도쯤 뒤처져서, 거의 바로 따라가되 한 프레임에 확 꺾이지는 않게
        [Tooltip("그림의 앞이 오른쪽(+X)이 아닐 때 더할 각도(도). 앞이 아래(-Y)를 보게 그려졌으면 90")]
        [SerializeField] private float faceAngleOffset = 90f; // 지금 붙인 물고기 그림은 머리가 아래(-Y)를 향하도록 놓여 있다

        [Header("줄")]
        [SerializeField] private float ropeLength = 2f; // 줄 전체 길이(유닛). 낚싯대를 들면 찌가 바닥에서 떨어질 만큼 짧아야 손을 따라 움직인다(3.6일 때는 늘 바닥에 끌렸다). 물고기 데이터가 생기면 물고기마다 바꾼다
        [SerializeField, Range(2, 40)] private int segmentCount = 14; // 줄 그림의 마디 수. 많을수록 부드럽게 휜다

        [Header("무게와 움직임")]
        [SerializeField] private float gravity = 30f; // 중력 가속도(유닛/초^2). 클수록 찌가 빨리 떨어진다
        [Tooltip("우클릭 중 찌의 최고 속도(유닛/초). 평소에는 PlayerArmAim의 Normal Swing Ratio배")]
        [SerializeField] private float attackMaxWeightSpeed = 65f; // 눈으로 따라갈 수 없을 만큼 빨라지는 것을 막는다
        [Tooltip("찌의 공기 저항(1/초). 클수록 흔들림이 빨리 멈춘다")]
        [SerializeField] private float swingDrag = 1.2f; // 진자처럼 오래 흔들리지 않고 묵직하게 가라앉게
        [Tooltip("낚싯대 끝의 무게(찌 = 1). 클수록 줄이 팽팽해지는 순간 찌가 툭 채인다")]
        [SerializeField, Range(0.05f, 1f)] private float tipMass = 0.2f; // 가벼워야 줄을 당기는 순간 찌가 튀지 않고 묵직하게 끌려온다
        [Tooltip("낚싯대 끝이 목표를 따라가는 단단함. 클수록 마우스에 바짝 붙는다")]
        [SerializeField] private float tipStiffness = 400f; // 찌를 매달고도 낚싯대가 크게 처지지 않을 만큼
        [Tooltip("낚싯대 끝의 출렁임을 줄이는 정도")]
        [SerializeField] private float tipDamping = 34f; // 찌를 매단 채 멈출 때 거의 출렁이지 않게
        [Tooltip("켜면 찌가 바닥에 떨어질 때 미끄러지지 않고 그 자리에 박힌다(메이스처럼)")]
        [SerializeField] private bool plantOnLand = true; // 무거운 찌가 바닥을 치면 그대로 멈춰야 묵직해 보인다
        [Tooltip("바닥에 놓인 찌를 끌 때의 마찰(중력에 곱함)")]
        [SerializeField] private float dragFriction = 0.6f; // 끌고 다닐 때 무게가 느껴지게
        [SerializeField] private LayerMask groundMask = ~0; // 찌가 부딪힐 레이어

        [Header("휘두르기")]
        [Tooltip("휘두를 때 줄을 낚싯대 방향으로 펴 주는 최대 힘(유닛/초^2). 클수록 쭉 펴져 세게 돌고, 0이면 축 처져 끌려온다")]
        [SerializeField] private float swingForce = 180f; // 무거운 찌를 원으로 돌리려면 중력(30)보다 훨씬 커야 한다
        [Tooltip("휘두를 때 찌가 낚싯대보다 뒤처지는 각도(도). 클수록 묵직하게 늦게 따라온다")]
        [SerializeField, Range(0f, 90f)] private float swingLag = 30f; // 막대기처럼 뻣뻣하지 않게
        [Tooltip("낚싯대 끝이 이 속도(유닛/초)보다 느리면 휘두르기로 보지 않는다")]
        [SerializeField] private float swingStartSpeed = 6f; // 천천히 들거나 당길 때는 순수한 무게만 느껴지게
        [Tooltip("낚싯대 끝이 이 속도(유닛/초)보다 빠르면 펴 주는 힘을 모두 쓴다")]
        [SerializeField] private float swingFullSpeed = 13f; // 그 사이는 서서히 켜진다
        [Tooltip("낚싯대가 한 방향으로 이만큼(도) 돌기 전에는 휘두르기로 보지 않는다")]
        [SerializeField] private float swingStartAngle = 25f; // 빠르더라도 살짝 튕긴 것으로는 찌가 솟구치지 않게
        [Tooltip("낚싯대가 한 방향으로 이만큼(도) 돌면 펴 주는 힘을 모두 쓴다")]
        [SerializeField] private float swingFullAngle = 65f; // 크게 휘두를수록 세게
        [Tooltip("휘두르기를 멈춘 뒤 펴 주는 힘이 사라지는 시간(초)")]
        [SerializeField] private float swingFadeTime = 0.12f; // 휘두른 끝에서 찌가 뚝 떨어지지 않고 마저 날아가게

        private const float SwingFollow = 14f; // 찌가 펴진 위치로 다가가는 빠르기(1/초)
        private const float StepTime = 1f / 240f; // 계산 한 번의 시간(초). 잘게 나눠야 빠르게 휘둘러도 안정적이다
        private const int MaxStepsPerFrame = 16; // 프레임이 크게 끊겼을 때 계산이 몰리지 않게 막는 상한
        private const int SolverIterations = 6; // 줄 길이와 낚싯대가 도는 원을 번갈아 맞추는 횟수
        private const float PullBackSpeed = 25f; // 어딘가 걸려 멀어진 찌를 줄 길이까지 끌어오는 최고 속도(유닛/초). 한 번에 당기면 발사된다
        private const float PlantSpeed = 4f; // 이보다 빠르게 떨어지면 박힌다(유닛/초). 살짝 닿은 것은 끌 수 있어야 한다
        private const float SkinWidth = 0.005f; // 찌를 면에서 띄우는 거리(유닛). 다음 검사가 면 속에서 시작하지 않게
        private const float RopeDrag = 3f; // 줄 그림이 출렁임을 멈추는 정도(1/초)
        private const float GroundedMemory = 0.1f; // 바닥에 닿은 것을 기억하는 시간(초). 찌 방향이 바닥에서 떨리지 않게

        private Rigidbody2D rb; // 찌의 물리 본체(Kinematic). 나중에 공격 판정에 쓴다
        private CircleCollider2D weightCollider; // 찌 충돌체. 반지름을 CircleCast에 쓴다
        private LineRenderer line; // 눈에 보이는 줄
        private TrailRenderer trail; // 찌 잔상
        private Fishwing.Player.PlayerArmAim armAim; // 낚싯대 끝의 목표와 팔 힘을 주고, 팔 그림을 맞춰 주는 곳
        private ContactFilter2D groundFilter; // 트리거와 다른 레이어를 거르는 조건
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 충돌 검사 결과 재사용 배열
        private bool appliedCollideWithPlayer; // 마지막으로 적용한 collideWithPlayer. 바뀌면 다시 적용하려고

        private Vector2[] points; // 줄 그림의 점. 0번 = 낚싯대 끝, 마지막 = 찌
        private Vector2[] prevPoints; // 줄 그림 점의 직전 위치. 차이가 곧 속도가 된다
        private Vector2 tipOffset; // 낚싯대 끝 위치(어깨 기준). 걸을 때 몸과 함께 움직이도록 어깨 기준으로 둔다
        private Vector2 tipVelocity; // 어깨에 대한 낚싯대 끝 속도(유닛/초)
        private Vector2 weightPosition; // 찌 위치
        private Vector2 weightVelocity; // 찌 속도(유닛/초)
        private Vector2 lastShoulder; // 지난 계산 때 어깨 위치. 사이를 잘게 나눠 따라가려고 기억한다
        private Vector2 lastTarget; // 지난 계산 때 목표 위치. 같은 이유로 기억한다
        private float swingAmount; // 지금 휘두르기 정도(0~1)
        private float sweptAngle; // 한 방향으로 빠르게 돈 각도(라디안, 부호 있음). 방향이 바뀌거나 느려지면 0부터 다시 잰다
        private float swingTurn; // 마지막으로 휘두를 때 낚싯대가 돈 속도(라디안/초, 반시계 +)
        private float accumulator; // 아직 계산하지 않고 남은 시간
        private float groundedTimer; // 바닥에 닿은 뒤 남은 시간(초). 0보다 크면 바닥에 놓인 것으로 본다
        private bool initialized; // 줄을 처음 늘어뜨렸는지

        public Rigidbody2D Body => rb; // 찌의 물리. 공격 판정에서 읽을 예정
        public Vector2 WeightVelocity => weightVelocity; // 찌 속도(유닛/초). 휘두르는 속도 배율용
        public float Speed => weightVelocity.magnitude; // 찌 속력. 공격력 계산에서 읽을 예정

        #region Awake - 준비
        /// <summary>
        /// 컴포넌트를 찾고 충돌 무시와 잔상을 설정한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 위치를 직접 계산하므로 Rigidbody2D는 Kinematic으로 둔다. 충돌체를 트리거로 두지 않으면 플레이어가 찌를 발판으로 보고 밟고 선다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            weightCollider = GetComponent<CircleCollider2D>();
            weightCollider.isTrigger = true;
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.None; // 위치를 매 프레임 직접 넣으므로 보간이 필요 없다
            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(groundMask);
            SetupTrail();

            if (rodTip != null) armAim = rodTip.GetComponentInParent<Fishwing.Player.PlayerArmAim>();
            if (armAim == null)
            {
                Debug.LogError($"{name}: FishingLine의 rodTip(낚싯대 끝)이 PlayerArmAim이 붙은 플레이어 아래에 있어야 합니다.", this);
                enabled = false;
                return;
            }
            // 플레이어 몸, 팔, 낚싯대의 충돌체는 모두 통과하도록 자동으로 넣는다
            var list = new System.Collections.Generic.List<Collider2D>(armAim.GetComponentsInChildren<Collider2D>(true));
            if (ignoreColliders != null)
                foreach (var c in ignoreColliders) if (c != null && !list.Contains(c)) list.Add(c);
            list.Remove(weightCollider);
            ignoreColliders = list.ToArray();
            ApplyPlayerCollision();
        }
        #endregion

        #region ResetRope - 처음 상태로 늘어뜨리기
        /// <summary>
        /// 낚싯대 끝을 목표에 놓고 찌와 줄을 그 아래로 늘어뜨린다. 시작할 때와 리스폰처럼 어깨가 순간이동했을 때 LateUpdate가 호출한다.
        /// 이유: 순간이동 거리를 속도로 계산하면 찌가 엄청난 속도로 날아가므로 처음부터 다시 놓는다.
        /// </summary>
        private void ResetRope(Vector2 shoulder)
        {
            tipOffset = lastTarget = armAim.TargetOffset;
            tipVelocity = weightVelocity = Vector2.zero;
            lastShoulder = shoulder;
            accumulator = swingAmount = swingTurn = sweptAngle = 0f;

            points = new Vector2[segmentCount + 1];
            prevPoints = new Vector2[segmentCount + 1];
            Vector2 tip = shoulder + tipOffset;
            for (int i = 0; i <= segmentCount; i++)
                points[i] = prevPoints[i] = tip + Vector2.down * (ropeLength * i / segmentCount);
            weightPosition = tip;
            MoveWeight(Vector2.down * ropeLength); // 바닥이 가까우면 바닥 위에 놓이게 충돌을 보며 내린다
            weightVelocity = Vector2.zero;
            line.positionCount = segmentCount + 1;
            if (trail != null) trail.Clear(); // 순간이동한 자국이 잔상으로 남지 않게
            initialized = true;
        }
        #endregion

        #region LateUpdate - 계산과 그리기
        /// <summary>
        /// 이번 프레임 시간을 StepTime으로 나눠 Simulate를 돌리고, 팔 그림과 찌와 줄을 그 결과에 맞춘다. PlayerArmAim 다음에 매 프레임 호출된다.
        /// 이유: 어깨와 목표가 프레임 사이에 움직인 거리를 단계마다 조금씩 나눠 줘야 프레임 속도가 달라도 같은 힘이 전달된다.
        /// </summary>
        private void LateUpdate()
        {
            if (appliedCollideWithPlayer != collideWithPlayer) ApplyPlayerCollision(); // 플레이 중 Inspector에서 바꾼 경우

            Vector2 shoulder = armAim.ShoulderPosition;
            if (!initialized || points.Length != segmentCount + 1 || (shoulder - lastShoulder).sqrMagnitude > ropeLength * ropeLength)
                ResetRope(shoulder);

            accumulator += Time.deltaTime;
            int steps = Mathf.Min(Mathf.FloorToInt(accumulator / StepTime), MaxStepsPerFrame);
            accumulator = steps == MaxStepsPerFrame ? 0f : accumulator - steps * StepTime;
            groundedTimer -= Time.deltaTime;

            Vector2 target = armAim.TargetOffset;
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                Vector2 shoulderStep = (shoulder - lastShoulder) / steps; // 한 단계에 어깨가 움직인 거리
                Simulate(lastShoulder + shoulderStep * s, shoulderStep / StepTime, Vector2.Lerp(lastTarget, target, t), (target - lastTarget) / (steps * StepTime));
            }
            if (steps > 0)
            {
                lastShoulder = shoulder; // 계산한 단계가 없으면 움직임을 다음 프레임으로 넘긴다
                lastTarget = target;
            }

            armAim.PoseTo(tipOffset);
            rb.position = weightPosition;
            transform.position = weightPosition;
            int last = points.Length - 1;
            points[0] = shoulder + tipOffset;
            points[last] = weightPosition;
            FaceDirection(last);
            for (int i = 0; i <= last; i++) line.SetPosition(i, points[i]);

            if (trail != null)
            {
                trail.enabled = showTrail;
                trail.emitting = showTrail && Speed > trailMinSpeed;
                trail.time = trailTime;
                trail.widthMultiplier = trailWidth;
            }
        }
        #endregion

        #region Simulate - 한 단계 계산
        /// <summary>
        /// 한 단계 동안 팔이 낚싯대 끝을 당기고, 팽팽한 줄을 통해 끝과 찌가 서로 당기게 한다. LateUpdate가 여러 번 호출한다.
        /// 이유: 끝의 위치를 그대로 정해 버리면 줄이 찌를 무한한 힘으로 끌어 조금만 움직여도 튀어 나간다.
        /// 끝에도 무게를 주고 팔 힘에 한계를 두면, 찌가 무거운 만큼 끝이 버티지 못하고 늦게 따라온다.
        /// 줄은 당기기만 하고 밀지 않으므로, 두 물체가 멀어지는 속도만 없앤다(무게 비율대로 나눠서).
        /// </summary>
        private void Simulate(Vector2 shoulder, Vector2 shoulderVelocity, Vector2 target, Vector2 targetVelocity)
        {
            float dt = StepTime;
            // 1) 팔이 당기는 힘 (스프링 + 감쇠, 최대 힘 제한)
            //    감쇠는 목표와의 속도 차이에 건다. 그냥 속도에 걸면 빨리 휘두를수록 브레이크가 되어 낚싯대가 마우스를 못 따라온다.
            Vector2 pull = (target - tipOffset) * tipStiffness + (targetVelocity - tipVelocity) * tipDamping;
            tipVelocity += Vector2.ClampMagnitude(pull, armAim.PullForce) * (dt / tipMass);

            // 2) 찌: 중력과 공기 저항, 최고 속도
            ApplySwing(shoulder, shoulderVelocity);
            weightVelocity += Vector2.down * (gravity * (1f - swingAmount) * dt); // 휘두르는 동안에는 처지지 않게
            weightVelocity *= Mathf.Clamp01(1f - swingDrag * dt);

            // 3) 줄 길이와 낚싯대가 도는 원 맞추기
            Vector2 toWeight = weightPosition - (shoulder + tipOffset);
            float distance = toWeight.magnitude;
            Vector2 ropeDir = distance > 0.0001f ? toWeight / distance : Vector2.down; // 끝에서 찌로 향하는 방향
            bool taut = distance >= ropeLength - 0.001f;
            for (int i = 0; i < SolverIterations; i++)
            {
                KeepOnCircle();
                if (!taut) break;
                float apart = Vector2.Dot(weightVelocity - shoulderVelocity - tipVelocity, ropeDir); // 멀어지는 속도
                if (apart <= 0f) break;
                float impulse = apart / (1f + 1f / tipMass); // 찌 무게 1, 끝 무게 tipMass로 나눠 갖는 힘
                weightVelocity -= ropeDir * impulse;
                tipVelocity += ropeDir * (impulse / tipMass);
            }
            float cap = attackMaxWeightSpeed * Mathf.Lerp(armAim.NormalSpeedRatio, 1f, armAim.PowerAmount);
            weightVelocity = Vector2.ClampMagnitude(weightVelocity, cap);

            // 4) 위치 옮기기
            tipOffset += tipVelocity * dt;
            tipOffset = tipOffset.sqrMagnitude > 0.0001f ? tipOffset.normalized * armAim.Reach : target; // 항상 어깨를 도는 원 위에 둔다
            MoveWeight(weightVelocity * dt);

            // 5) 남은 어긋남은 위치만 끌어온다. 속도에 더하지 않아야 걸렸다 풀릴 때 발사되지 않는다
            toWeight = weightPosition - (shoulder + tipOffset);
            distance = toWeight.magnitude;
            if (distance > ropeLength)
            {
                Vector2 kept = weightVelocity; // 끌려온 거리나 그때 닿은 면이 속도를 바꾸지 않게 보관한다
                MoveWeight(toWeight * (-Mathf.Min(distance - ropeLength, PullBackSpeed * dt) / distance));
                weightVelocity = kept;
            }
            SimulateRope(shoulder + tipOffset);
        }
        #endregion

        #region ApplySwing - 휘두를 때 줄 펴기
        /// <summary>
        /// 낚싯대 끝이 어깨를 중심으로 빠르게 돌면, 찌를 낚싯대 방향으로 펴진 자리(swingLag만큼 뒤)로 밀어 함께 돌게 한다. Simulate가 단계마다 호출한다.
        /// 찌의 목표 속도는 그 자리가 원을 그리며 도는 속도다. 낚싯대보다 앞서 나갈 만큼 밀지 않으므로 살짝 움직였을 때 발사되지 않는다.
        /// 이유: 줄은 당기기만 할 수 있어서, 낚싯대 끝만 빨리 움직이면 찌는 지름길로 축 처져 끌려온다. 실제로는 낚싯대가 휘었다 펴지며 이 힘을 준다.
        /// 휘두르는지는 낚싯대 끝 속도와 마우스 속도(PlayerArmAim.SwingSpeed) 중 작은 쪽으로 본다. 찌에 끌려 끝이 움직인 것은 휘두르기가 아니다.
        /// 빠르더라도 조금만 돌았으면(sweptAngle) 약하게 건다. 살짝 튕긴 것과 크게 휘두른 것을 구분하기 위해서다.
        /// 휘두르는 방향으로는 밀기만 하고 붙잡지 않아서, 낚싯대가 멈춰도 찌는 관성으로 마저 날아간다.
        /// </summary>
        private void ApplySwing(Vector2 shoulder, Vector2 shoulderVelocity)
        {
            float reach = Mathf.Max(0.1f, tipOffset.magnitude); // 어깨에서 낚싯대 끝까지
            Vector2 outward = tipOffset / reach; // 낚싯대가 뻗은 방향
            float around = outward.x * tipVelocity.y - outward.y * tipVelocity.x; // 어깨를 도는 속도(유닛/초, 반시계 +)
            float want = Mathf.InverseLerp(swingStartSpeed, swingFullSpeed, Mathf.Min(Mathf.Abs(around), armAim.SwingSpeed));
            if (want <= 0f || around * sweptAngle < 0f) sweptAngle = 0f;
            else sweptAngle += around / reach * StepTime;
            want *= Mathf.InverseLerp(swingStartAngle, swingFullAngle, Mathf.Abs(sweptAngle) * Mathf.Rad2Deg);
            if (want > 0f) swingTurn = around / reach;
            swingAmount = Mathf.Max(want, swingAmount - StepTime / Mathf.Max(0.01f, swingFadeTime));
            if (swingAmount <= 0f) return;

            float turnSign = Mathf.Sign(swingTurn);
            float lag = -turnSign * swingLag * Mathf.Deg2Rad; // 도는 방향의 반대쪽으로 뒤처진다
            Vector2 lineDir = new Vector2(outward.x * Mathf.Cos(lag) - outward.y * Mathf.Sin(lag),
                                          outward.x * Mathf.Sin(lag) + outward.y * Mathf.Cos(lag));
            Vector2 place = tipOffset + lineDir * ropeLength; // 찌가 있어야 할 자리(어깨 기준)
            Vector2 placeVelocity = new Vector2(-place.y, place.x) * swingTurn; // 그 자리가 원을 그리는 속도
            Vector2 toPlace = place - (weightPosition - shoulder);
            Vector2 change = placeVelocity + toPlace * SwingFollow - (weightVelocity - shoulderVelocity); // 바꿔야 할 속도

            Vector2 fromShoulder = weightPosition - shoulder;
            Vector2 forward = new Vector2(-fromShoulder.y, fromShoulder.x).normalized * turnSign; // 휘두르는 방향
            float along = Vector2.Dot(change, forward);
            if (along < 0f) change -= forward * along; // 앞서가는 찌를 붙잡지 않는다
            weightVelocity += Vector2.ClampMagnitude(change, swingForce * swingAmount * StepTime);
        }
        #endregion

        #region KeepOnCircle - 낚싯대 끝을 원 위에 두기
        /// <summary>
        /// 낚싯대 끝의 속도에서 어깨 쪽이나 바깥쪽 성분을 없앤다. Simulate가 줄을 맞출 때마다 호출한다.
        /// 이유: 팔과 낚싯대가 한 덩어리라 끝은 어깨를 도는 방향으로만 움직일 수 있다. 바깥으로 당기는 찌의 힘은 몸이 버틴다.
        /// </summary>
        private void KeepOnCircle()
        {
            if (tipOffset.sqrMagnitude < 0.0001f) return;
            Vector2 outward = tipOffset.normalized; // 어깨에서 멀어지는 방향
            tipVelocity -= outward * Vector2.Dot(tipVelocity, outward);
        }
        #endregion

        #region MoveWeight - 찌 옮기기와 충돌
        /// <summary>
        /// 찌를 move만큼 옮기되 바닥이나 벽에 닿으면 멈추고, 남은 거리는 면을 따라 미끄러뜨린다. Simulate와 ResetRope가 호출한다.
        /// 이유: 빠르면 한 단계에도 꽤 멀리 가므로 경로 전체를 원으로 훑어야(CircleCast) 얇은 발판을 뚫지 않는다.
        /// 위에서 세게 떨어지면 그 자리에 박고(plantOnLand), 살짝 닿았거나 끌리는 중이면 마찰만 준다.
        /// 모서리에서는 면이 둘이므로 최대 3번까지 나눠 미끄러진다.
        /// </summary>
        private void MoveWeight(Vector2 move)
        {
            float radius = weightCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            for (int pass = 0; pass < 3; pass++)
            {
                float distance = move.magnitude;
                if (distance < 0.000001f) return;
                Vector2 dir = move / distance;
                int found = -1; // 처음 막는 면의 번호
                int count = Physics2D.CircleCast(weightPosition, radius, dir, groundFilter, hits, distance + SkinWidth);
                for (int i = 0; i < count && found < 0; i++)
                {
                    Collider2D other = hits[i].collider;
                    if (other == weightCollider || (!collideWithPlayer && IsIgnored(other))) continue;
                    if (Vector2.Dot(hits[i].normal, dir) < -0.0001f) found = i; // 멀어지는 중인 면은 막지 않는다
                }
                if (found < 0)
                {
                    weightPosition += move;
                    return;
                }

                Vector2 normal = hits[found].normal;
                Vector2 stop = hits[found].centroid + normal * SkinWidth; // 면에 닿아 멈추는 위치
                Vector2 rest = weightPosition + move - stop; // 아직 못 간 거리
                weightPosition = stop;
                move = rest - normal * Vector2.Dot(rest, normal);

                float into = -Vector2.Dot(weightVelocity, normal); // 면으로 파고드는 속도
                if (into > 0f) weightVelocity += normal * into;
                if (normal.y > 0.7f)
                {
                    groundedTimer = GroundedMemory;
                    if (plantOnLand && into > PlantSpeed)
                    {
                        weightVelocity = Vector2.zero;
                        return;
                    }
                    weightVelocity = Vector2.MoveTowards(weightVelocity, Vector2.zero, dragFriction * gravity * StepTime);
                }
            }
        }
        #endregion

        #region SimulateRope - 줄 그림 출렁이기
        /// <summary>
        /// 낚싯대 끝과 찌 사이의 점들을 중력과 관성으로 움직이고 마디 길이를 맞춘다. Simulate가 마지막에 호출한다.
        /// 이유: 양 끝은 이미 정해져 있고 가운데 점만 움직이므로, 줄이 아무리 출렁여도 찌를 튕기지 않는다.
        /// 느슨한 마디는 밀지 않고 당기기만 해서 자연스럽게 처진다.
        /// </summary>
        private void SimulateRope(Vector2 tip)
        {
            int last = points.Length - 1;
            points[0] = tip;
            points[last] = weightPosition;
            Vector2 fall = Vector2.down * (gravity * StepTime * StepTime); // 한 단계에 중력으로 내려가는 거리
            for (int i = 1; i < last; i++)
            {
                Vector2 velocity = (points[i] - prevPoints[i]) * (1f - RopeDrag * StepTime);
                prevPoints[i] = points[i];
                points[i] += velocity + fall;
            }
            float segment = Mathf.Max(ropeLength, (weightPosition - tip).magnitude) / last; // 마디 하나의 길이
            for (int iter = 0; iter < 12; iter++)
            {
                for (int i = 0; i < last; i++)
                {
                    Vector2 delta = points[i + 1] - points[i];
                    float dist = delta.magnitude;
                    if (dist <= segment) continue;
                    Vector2 fix = delta * ((dist - segment) / dist); // 넘친 길이
                    if (i == 0) points[1] -= fix;
                    else if (i + 1 == last) points[i] += fix;
                    else { points[i] += fix * 0.5f; points[i + 1] -= fix * 0.5f; }
                }
            }
        }
        #endregion

        #region FaceDirection - 찌 방향
        /// <summary>
        /// 찌(추)를 움직이는 방향으로 돌린다. LateUpdate가 위치를 정한 뒤 호출한다.
        /// 빠를 때는 속도 방향, 느릴 때는 바로 앞 줄 마디에서 찌로 향하는 방향(매달린 방향)을 본다.
        /// 이유: 속도가 거의 0이면 방향이 매 프레임 튀어서 찌가 제자리에서 빙글빙글 돈다. 그때는 줄 방향을 보는 게 자연스럽다.
        /// 회전은 faceTurnSpeed로 제한해 툭툭 꺾이지 않게 한다. 충돌체가 원이라 돌려도 바닥 충돌에는 영향이 없다.
        /// </summary>
        private void FaceDirection(int last)
        {
            if (!faceMoveDirection || last < 1) return;
            // 바닥에 놓여 거의 멈춰 있으면 방향을 그대로 둔다. 줄 방향은 계속 바뀌어서, 따라가면 땅에 박힌 찌가 빙글빙글 돈다.
            if (groundedTimer > 0f && Speed <= faceMinSpeed) return;
            Vector2 dir = Speed > faceMinSpeed ? weightVelocity : points[last] - points[last - 1];
            if (dir.sqrMagnitude < 0.000001f) return;
            float target = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + faceAngleOffset;
            float angle = Mathf.MoveTowardsAngle(transform.eulerAngles.z, target, faceTurnRate * Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            rb.rotation = angle;
        }
        #endregion

        #region SetupTrail - 잔상 만들기
        /// <summary>
        /// 추에 TrailRenderer를 붙이고(없으면 새로 만든다) 색과 굵기를 설정한다. Awake가 호출한다.
        /// 이유: 씬을 다시 만들지 않아도 잔상이 생기게 코드에서 붙인다. 재질은 줄(LineRenderer)과 같은 것을 써서 분홍색으로 깨지지 않는다.
        /// 켜기/끄기와 시간, 굵기는 LateUpdate가 매 프레임 반영해 플레이 중 Inspector에서 바꿀 수 있다.
        /// </summary>
        private void SetupTrail()
        {
            trail = GetComponent<TrailRenderer>();
            if (trail == null) trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = line.sharedMaterial;
            trail.time = trailTime;
            trail.widthMultiplier = trailWidth;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.minVertexDistance = 0.05f;
            trail.sortingOrder = line.sortingOrder;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(trailColor, 0f), new GradientColorKey(trailColor, 1f) },
                new[] { new GradientAlphaKey(trailColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.emitting = false;
        }
        #endregion

        #region ApplyPlayerCollision - 플레이어 충돌 켜고 끄기
        /// <summary>
        /// collideWithPlayer 값에 맞춰 추 충돌체와 플레이어 충돌체 사이 물리 충돌을 켜거나 끈다. Awake와, 값이 바뀌었을 때 LateUpdate가 호출한다.
        /// 이유: 추는 Kinematic이라 위치를 옮기기만 해도 플레이어(Dynamic)를 밀어낸다. 휘두를 때 추가 몸을 지나가며 플레이어가 튕기는 것을 막는다.
        /// MoveWeight의 CircleCast도 같은 값으로 플레이어를 무시할지 정한다.
        /// </summary>
        private void ApplyPlayerCollision()
        {
            appliedCollideWithPlayer = collideWithPlayer;
            if (ignoreColliders == null || weightCollider == null) return;
            foreach (var other in ignoreColliders)
                if (other != null) Physics2D.IgnoreCollision(weightCollider, other, !collideWithPlayer);
        }
        #endregion

        #region IsIgnored - 무시할 충돌체인지
        /// <summary>
        /// ignoreColliders에 들어 있는 충돌체인지 확인한다. MoveWeight가 호출한다.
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
        /// 다음 계산부터 반영된다.
        /// 이유: 값을 직접 열지 않고 함수로만 바꾸게 해 어디서 바꾸는지 찾기 쉽게 한다.
        /// </summary>
        public void SetLineLength(float length) => ropeLength = Mathf.Max(0.1f, length);
        #endregion
    }
}
