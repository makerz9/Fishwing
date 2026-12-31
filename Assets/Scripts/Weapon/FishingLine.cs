using Fishwing.Stages;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 줄과 줄 끝에 매달린 무거운 찌(나중에 물고기)의 물리. 모든 물고기 무기가 같이 쓴다.
    /// - 낚싯대 끝: PlayerArmAim이 정한 위치를 그대로 쓴다. 찌는 팔을 끌어당기지 못하고, 무게(weight)만큼 팔을 느리게 할 뿐이다.
    /// - 찌: 중력과 관성으로 움직이고 줄 길이보다 멀어지지 못한다.
    /// - 휘두르기(ApplySwing): 마우스로 빠르게 휘두를 때만, 줄이 낚싯대 방향으로 펴져 살짝 뒤처지며 함께 돌게 돕는다.
    ///   이 힘이 없으면 찌가 축 처져 끌려오기만 한다. 목표 속도가 낚싯대가 도는 속도에 맞춰져 있고 힘에도 한계가 있어서,
    ///   살짝 움직이거나 걸을 때는 켜지지 않고, 켜져도 휘두른 것보다 빠르게 튀어 나가지 않는다.
    /// - 줄 길이(UpdateLength): 마우스 스크롤로 minLength~maxLength 사이에서 바꾼다. 스킬을 쓰는 동안에는 멈췄다가 끝나면 이어서 바뀐다.
    /// - 스킬(DriveWeight): 스킬을 쓰는 동안에는 MaceSkillSlots가 정한 자리로 찌를 끌고 간다. 이때 휘두르기는 쉰다.
    /// - 휘둘러 날아가는 중(IsSwungFast, UpdateSwungFast): 휘두르거나 스킬을 쓴 찌가 trailMinSpeed보다 빠른 동안이다. 빈 찌는 이때만 잔상이 나오고, FishingCatch가 이 값을 읽어 이때만 물고기를 낚는다.
    /// - 낚시(Pin): 낚시 힘겨루기 동안 FishingCatch가 찌를 물고기 자리에 붙잡아 둔다. 줄은 팽팽하게 떨린다.
    /// - 방향(FaceDirection): 빈 찌는 움직이는 방향이나 매달린 방향을 본다. 든 물고기(SetHeldFish)는 평소에 아래로 매달려 흔들리고, 칼 계열은 휘두르거나 스킬을 쓸 때 플레이어 바깥쪽을 본다.
    /// - 잔상: 빈 찌는 찌에서 가늘게 나온다(trail). 물고기를 들면 찌 대신 물고기 몸 가운데에서 그 물고기 크기만큼 넓게 나온다(fishTrail, UpdateTrails).
    /// - 줄 그림: 낚싯대 끝과 찌 사이를 잇는 가벼운 점들이다. 출렁이기만 하고 찌에는 힘을 주지 않는다.
    /// - 움직이는 배(RideFloor): 갑판에 놓인 찌는 배에 실려 가고, 배가 밀고 들어오면 밖으로 밀려난다.
    /// - 바닥과 벽: 찌만 부딪힌다. 위에서 세게 떨어지면 메이스처럼 박힌다.
    /// 플레이어의 자식이 아니라 씬 최상위에 둔다. 위치를 이 스크립트가 직접 정하기 때문이다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(LineRenderer))]
    [DefaultExecutionOrder(1200)] // PlayerArmAim(1100)이 팔을 돌린 뒤에 계산하려고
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
        [SerializeField] private float trailWidth = 0.35f; // 빈 찌의 잔상 시작 굵기(유닛). 끝으로 갈수록 0
        [Tooltip("물고기를 들었을 때 잔상 크기. 1 = 물고기가 쓸고 지나간 폭과 똑같음, 0.5 = 절반")]
        [SerializeField, Range(0f, 2f)] private float fishTrailRatio = 1f; // 폭은 물고기마다 저절로 정해지고, 이 값은 전체를 한꺼번에 키우거나 줄일 때 쓴다
        [SerializeField] private Color trailColor = new Color(1f, 1f, 1f, 0.6f); // 잔상 색. 끝으로 갈수록 투명
        [Tooltip("추가 이 속도(유닛/초)보다 빠를 때만 잔상을 남긴다. 빈 찌는 휘두르거나 스킬을 써서 잔상이 나올 때만 물고기를 낚으므로, 올리면 더 세게 휘둘러야 낚인다")]
        [SerializeField] private float trailMinSpeed = 12f; // 가만히 흔들릴 때는 잔상을 안 남기려고

        [Header("방향")]
        [Tooltip("켜면 찌(추)가 움직이는 방향을 바라본다(그림의 오른쪽 = 앞). 느릴 때는 줄이 당기는 반대쪽(매달린 방향)을 본다")]
        [SerializeField] private bool faceMoveDirection = true; // 나중에 물고기가 달리면 머리가 날아가는 쪽을 향하게
        [Tooltip("이 속도(유닛/초)보다 빠르면 움직이는 방향을, 느리면 매달린 방향을 본다")]
        [SerializeField] private float faceMinSpeed = 3f; // 거의 멈춘 상태에서 속도 방향이 흔들려 빙글빙글 돌지 않게
        [Tooltip("찌가 보는 방향을 따라잡는 시간(초). 크면 부드럽지만 늦게 따라오고, 작으면 빠르지만 끊겨 보인다")]
        [SerializeField, Range(0.01f, 0.3f)] private float faceSmoothTime = 0.05f; // 방향이 확 바뀌어도 서서히 돌기 시작해 서서히 멈추게
        [Tooltip("찌가 1초에 돌 수 있는 최대 각도")]
        [SerializeField] private float faceMaxTurn = 1800f; // 예전 3600은 한 프레임(1/60초)에 60도씩 꺾여 끊겨 보였다
        [Tooltip("그림의 앞이 오른쪽(+X)이 아닐 때 더할 각도(도). 앞이 아래(-Y)를 보게 그려졌으면 90")]
        [SerializeField] private float faceAngleOffset = 90f; // 지금 붙인 물고기 그림은 머리가 아래(-Y)를 향하도록 놓여 있다
        [Tooltip("물고기를 들고 공격하지 않을 때 매달린 채 흔들리는 최대 각도(도). 0이면 늘 똑바로 아래를 본다")]
        [SerializeField, Range(0f, 90f)] private float hangMaxTilt = 60f; // 줄이 옆이나 위로 날려도 머리가 위로 들리지 않게
        [Tooltip("매달린 물고기가 흔들림을 따라가는 시간(초). 크면 묵직하고 느리게 흔들린다")]
        [SerializeField, Range(0.01f, 0.5f)] private float hangSmoothTime = 0.15f; // 맞거나 줄이 튈 때 파르르 떨지 않게

        [Header("줄")]
        [SerializeField] private float ropeLength = 2f; // 원하는 줄 길이(유닛). 스크롤이 이 값을 바꾸고 실제 길이(currentLength)가 따라간다. 낚싯대를 들면 찌가 바닥에서 떨어질 만큼 짧아야 손을 따라 움직인다(3.6일 때는 늘 바닥에 끌렸다). 물고기 데이터가 생기면 물고기마다 바꾼다
        [Tooltip("스크롤로 줄일 수 있는 가장 짧은 줄 길이(유닛)")]
        [SerializeField] private float minLength = 1f; // 더 짧으면 찌가 낚싯대 끝에 붙어 휘두르는 맛이 없다
        [Tooltip("스크롤로 늘릴 수 있는 가장 긴 줄 길이(유닛)")]
        [SerializeField] private float maxLength = 5f; // 더 길면 찌르기가 화면 밖까지 나간다
        [Tooltip("스크롤 한 칸에 바뀌는 줄 길이(유닛). 음수면 스크롤 방향이 반대가 된다")]
        [SerializeField] private float scrollStep = 0.5f; // 위로 굴리면 길어진다. 1에서 5까지 여덟 칸
        [Tooltip("줄이 실제로 풀리고 감기는 속도(유닛/초)")]
        [SerializeField] private float reelSpeed = 10f; // 한 번에 바꾸면 찌가 순간이동한 것처럼 툭 끌려온다
        [SerializeField, Range(2, 40)] private int segmentCount = 14; // 줄 그림의 마디 수. 많을수록 부드럽게 휜다

        [Header("무게와 움직임")]
        [SerializeField] private float gravity = 30f; // 중력 가속도(유닛/초^2). 클수록 찌가 빨리 떨어진다
        [Tooltip("휘두를 때 찌의 최고 속도(유닛/초). 실제로는 여기에 PlayerArmAim의 Normal Swing Ratio를 곱한다. 스킬은 스킬 에셋의 값을 쓴다")]
        [SerializeField] private float attackMaxWeightSpeed = 65f; // 눈으로 따라갈 수 없을 만큼 빨라지는 것을 막는다
        [Tooltip("찌의 공기 저항(1/초). 클수록 흔들림이 빨리 멈춘다")]
        [SerializeField] private float swingDrag = 1.2f; // 진자처럼 오래 흔들리지 않고 묵직하게 가라앉게
        [Tooltip("찌 무게. 무거울수록 팔이 느리게 돌고 천천히 빨라진다. 1 = 기본. 물고기를 들면 그 물고기의 무게가 여기에 곱해진다")]
        [SerializeField, Range(0.2f, 5f)] private float weight = 1f; // 빈 찌의 무게이자 모든 물고기에 곱하는 값. 전체를 한꺼번에 무겁게 하거나 가볍게 할 때 쓴다
        [Tooltip("줄이 팽팽해질 때 찌를 당기는 최대 힘(유닛/초^2). 작을수록 채일 때 부드럽게 끌려온다")]
        [SerializeField] private float linePull = 400f; // 느슨하던 줄이 펴지는 순간 찌가 툭 튀지 않게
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

        private const float TeleportDistance = 2f; // 어깨가 한 프레임에 이보다 멀리 가면(유닛) 리스폰으로 보고 줄을 다시 늘어뜨린다. 줄 길이로 재면 줄이 짧을 때 잘못 걸린다
        private const float DriveFollow = 30f; // 스킬이 정한 자리로 찌가 다가가는 빠르기(1/초)
        private const float SwingFollow = 14f; // 찌가 펴진 위치로 다가가는 빠르기(1/초)
        private const float TurnSmoothTime = 0.03f; // 낚싯대가 도는 속도를 평균 내는 시간(초). 프레임이 높으면 한 프레임만 느려져도 휘두르기가 끊겨 보이는 것을 막는다
        private const float SkillTrailWidth = 2.5f; // 스킬 동안 빈 찌의 잔상이 굵어지는 배율
        private const float StepTime = 1f / 240f; // 계산 한 번의 시간(초). 잘게 나눠야 빠르게 휘둘러도 안정적이다
        private const int MaxStepsPerFrame = 16; // 프레임이 크게 끊겼을 때 계산이 몰리지 않게 막는 상한
        private const float PullBackSpeed = 40f; // 어딘가 걸려 멀어진 찌를 줄 길이까지 끌어오는 최고 속도(유닛/초). 한 번에 당기면 발사된다
        private const float PlantSpeed = 4f; // 이보다 빠르게 떨어지면 박힌다(유닛/초). 살짝 닿은 것은 끌 수 있어야 한다
        private const float SkinWidth = 0.005f; // 찌를 면에서 띄우는 거리(유닛). 다음 검사가 면 속에서 시작하지 않게
        private const float MinOutward = 0.5f; // 찌가 어깨에 이보다 가까우면(유닛) 바깥쪽이 어디인지 흔들리므로 보던 방향을 유지한다
        private const float SwingFacing = 0.5f; // 휘두르기 정도(swingAmount)가 이보다 크면 휘두르는 중으로 보고 바깥쪽을 본다. 낚싯대를 조금 움직인 것은 공격이 아니다
        private const float OutwardMemory = 0.15f; // 공격이 끝난 뒤에도 바깥쪽을 보는 시간(초). 좌우로 흔들 때 잠깐씩 풀려 덜컥거리지 않게
        private const float SideSwitch = 0.6f; // 낚싯대 끝이 어깨 반대쪽으로 이만큼(유닛) 넘어가야 눕는 쪽을 바꾼다. 낚싯대를 위로 들고 있을 때 뒤집히지 않게
        private const float MinHang = 0.3f; // 찌가 낚싯대 끝에 이보다 가까우면(유닛) 줄의 기울기를 재지 않고 똑바로 매달린 것으로 본다
        private const float HeadRadius = 0.05f; // 머리 밑 바닥을 찾는 원의 반지름(유닛)
        private const float RopeDrag = 3f; // 줄 그림이 출렁임을 멈추는 정도(1/초)
        private const float DragMemory = 0.03f; // 바닥에서 떨어진 뒤에도 문지르는 것으로 보는 시간(초). 끌다가 한두 프레임 살짝 떠도 끊기지 않게. 길면 바닥에서 퍼 올리는 휘두르기까지 문지르기가 된다
        private const float GroundedMemory = 0.1f; // 바닥에 닿은 것을 기억하는 시간(초). 찌 방향이 바닥에서 떨리지 않게

        private Rigidbody2D rb; // 찌의 물리 본체(Kinematic). 나중에 공격 판정에 쓴다
        private CircleCollider2D weightCollider; // 찌 충돌체. 반지름을 CircleCast에 쓴다
        private LineRenderer line; // 눈에 보이는 줄
        private TrailRenderer trail; // 빈 찌의 잔상
        private TrailRenderer fishTrail; // 든 물고기의 잔상. 물고기 몸 가운데를 따라다니는 별도 오브젝트에 붙어 있다
        private Vector2 lastCenter; // 지난 프레임 물고기 몸 가운데. 지금 자리와 비교해 몸이 움직인 방향을 구한다
        private bool hasLastCenter; // lastCenter를 믿어도 되는지. 막 낚았거나 순간이동했으면 false
        private Fishwing.Player.PlayerArmAim armAim; // 낚싯대 끝 위치와 휘두르는 속도를 알려 주는 곳. 찌 무게를 여기에 넣어 준다
        private Fishwing.Player.PlayerInputReader input; // 마우스 스크롤을 읽어 오는 곳
        private ContactFilter2D groundFilter; // 트리거와 다른 레이어를 거르는 조건
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 충돌 검사 결과 재사용 배열
        private readonly Collider2D[] touching = new Collider2D[8]; // 찌와 겹친 충돌체 결과 재사용 배열
        private bool appliedCollideWithPlayer; // 마지막으로 적용한 collideWithPlayer. 바뀌면 다시 적용하려고

        private Vector2[] points; // 줄 그림의 점. 0번 = 낚싯대 끝, 마지막 = 찌
        private Vector2[] prevPoints; // 줄 그림 점의 직전 위치. 차이가 곧 속도가 된다
        private Vector2 tipOffset; // 낚싯대 끝 위치(어깨 기준). 걸을 때 몸과 함께 움직이도록 어깨 기준으로 둔다
        private Vector2 tipVelocity; // 어깨에 대한 낚싯대 끝 속도(유닛/초)
        private Vector2 weightPosition; // 찌 위치
        private Vector2 weightVelocity; // 찌 속도(유닛/초)
        private Vector2 lastShoulder; // 지난 계산 때 어깨 위치. 사이를 잘게 나눠 따라가려고 기억한다
        private Vector2 lastTip; // 지난 계산 때 낚싯대 끝 위치(어깨 기준). 같은 이유로 기억한다
        private float swingAmount; // 지금 휘두르기 정도(0~1)
        private float smoothAround; // 짧게 평균 낸 낚싯대 끝이 도는 속도(유닛/초, 반시계 +)
        private float sweptAngle; // 한 방향으로 빠르게 돈 각도(라디안, 부호 있음). 방향이 바뀌거나 느려지면 0부터 다시 잰다
        private float swingTurn; // 마지막으로 휘두를 때 낚싯대가 돈 속도(라디안/초, 반시계 +)
        private bool driven; // 이번 프레임에 스킬이 찌를 끌고 가는지. DriveWeight가 켜고 LateUpdate가 끈다
        private bool hasLastPlace; // 지난 프레임에도 끌고 갔는지. 아니면 자리의 속도를 알 수 없어 0으로 본다
        private Vector2 drivePlace; // 스킬이 정한 찌 자리(어깨 기준)
        private Vector2 lastPlace; // 지난 계산 때 찌 자리. 사이를 잘게 나눠 따라가려고 기억한다
        private Vector2 stepPlace; // 이번 단계의 찌 자리
        private Vector2 placeVelocity; // 찌 자리가 움직이는 속도(유닛/초)
        private float currentLength; // 지금 실제 줄 길이(유닛). ropeLength까지 reelSpeed로 따라간다
        private float extraRope; // 스킬이 더 풀어 준 줄 길이(유닛)
        private float stepReach; // 이번 단계의 어깨에서 낚싯대 끝까지 거리. 찌르기가 팔을 내밀 때 바뀐다
        private MaceSkill driveSkill; // 지금 찌를 끌고 가는 스킬. 힘, 최고 속도, 잔상 색을 읽는다
        private float accumulator; // 아직 계산하지 않고 남은 시간
        private float groundedTimer; // 바닥에 닿은 뒤 남은 시간(초). 0보다 크면 바닥에 놓인 것으로 본다
        private Rigidbody2D floorBody; // 찌가 마지막으로 놓인 배. 움직이지 않는 땅이면 null
        private Vector2 floorLast; // 지난번에 본 그 배의 자리. 지금 자리와의 차이만큼 찌를 실어 간다
        private bool initialized; // 줄을 처음 늘어뜨렸는지
        private bool swingFlight; // 빨라진 뒤로 한 번이라도 휘둘렀는지. 느려지면 꺼진다. 휘두르기가 끝나고 관성으로 날아가는 동안을 이어 준다
        private bool swungFast; // 이번 프레임에 찌가 휘둘러져 빠르게 날아갔는지. UpdateSwungFast가 정한다
        private bool pinned; // 이번 프레임에 낚시가 찌를 붙잡아 두는지. Pin이 켜고 LateUpdate가 끈다
        private Vector2 pinPosition; // 붙잡힌 찌 자리(월드)
        private bool heldOutward; // 든 물고기가 공격할 때 바깥쪽을 보는지
        private float heldReach; // 든 물고기의 붙는 점에서 머리 끝까지 거리(유닛). 0이면 빈 찌
        private float heldRadius; // 든 물고기 몸통 굵기의 절반(유닛). 잔상의 폭을 정할 때 쓴다
        private float heldWeight = 1f; // 든 물고기의 무게 배율. 빈 찌는 1이라 예전과 같다
        private float swingBoost = 1f; // 휘두르는 힘과 찌의 최고 속도에 곱하는 값. 채찍 계열만 1보다 크다
        private float heldSide = 1f; // 든 물고기가 바닥에 누울 때 머리가 갈 쪽(1 오른쪽, -1 왼쪽). 낚싯대가 있는 쪽을 따라간다
        private float outwardLeft; // 바깥쪽을 볼 남은 시간(초)
        private float faceTurnSpeed; // 지금 찌가 도는 속도(도/초). SmoothDampAngle이 이어서 쓴다
        private float pinShake; // 팽팽한 줄이 떨리는 폭(유닛)

        public event System.Action<Vector2> Landed; // 찌가 바닥에 세게 박힌 순간 위치와 함께 알림. MaceSkillSlots가 내려찍기에 쓴다
        public event System.Action<Vector2, float, float> Bumped; // 찌가 지형(바닥, 벽, 천장)에 부딪친 자리, 그때 속도, 면으로 파고든 속도(유닛/초). FishTraits가 귀상어의 충격파에 쓴다. Landed와 달리 박히지 않아도 알린다
        public Fishwing.Player.PlayerArmAim Arm => armAim; // 이 찌를 휘두르는 팔. MaceSkillSlots가 읽는다
        public float RopeLength => currentLength; // 지금 줄 길이. 스킬이 찌 자리를 정할 때 읽는다
        public float LengthRatio => Mathf.InverseLerp(minLength, maxLength, currentLength); // 줄 길이 비율(가장 짧으면 0, 가장 길면 1). WeightHitter가 속도 보정에 읽는다
        public bool IsDragged => driveSkill == null && groundedTimer > GroundedMemory - DragMemory; // 스킬 없이 바닥에 닿아 끌리는 중인지. WeightHitter가 데미지를 반감할 때 읽는다
        private float TotalWeight => weight * heldWeight; // 팔에 알려 줄 무게. 찌 무게에 든 물고기의 무게를 곱한다
        private float CurrentRope => currentLength + extraRope; // 지금 줄 길이. 찌르기 때는 더 길다
        public Rigidbody2D Body => rb; // 찌의 물리. 공격 판정에서 읽을 예정
        public Vector2 WeightVelocity => weightVelocity; // 찌 속도(유닛/초). 휘두르는 속도 배율용
        public float Speed => weightVelocity.magnitude; // 찌 속력. 공격력 계산에서 읽을 예정
        public bool IsSwungFast => swungFast; // 휘두르거나 스킬을 쓴 찌가 잔상이 나올 만큼 빠른지. FishingCatch가 낚을 수 있는지 볼 때 읽는다
        public Vector2 Facing => Quaternion.Euler(0f, 0f, transform.eulerAngles.z - faceAngleOffset) * Vector2.right; // 지금 찌가 보는 방향. 든 물고기의 머리 쪽이다. WeightHitter가 몸 판정을 놓을 때 읽는다
        public Vector2 HeldCenter => (Vector2)transform.position + Facing * (heldReach * 0.5f); // 든 물고기의 몸 가운데(월드). 빈 찌면 찌 자리. 잔상, 내려찍기 충격파(MaceSkillSlots), 부서지는 연출(FishingCatch)이 여기서 나온다
        public float FaceAngleOffset => faceAngleOffset; // 찌 그림의 앞 방향 보정(도). 낚은 물고기를 찌 앞 방향에 맞춰 붙일 때 FishingCatch가 읽는다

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
            input = armAim.GetComponent<Fishwing.Player.PlayerInputReader>();
            if (!TryGetComponent(out FishingCatch _)) gameObject.AddComponent<FishingCatch>(); // 씬에 아직 안 붙였어도 낚시가 되게. 값을 저장하려면 메뉴로 붙인다
            currentLength = Mathf.Clamp(ropeLength, minLength, maxLength);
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
        /// 찌와 줄을 낚싯대 끝에서 아래로 늘어뜨린다. 시작할 때와 리스폰처럼 어깨가 순간이동했을 때 LateUpdate가 호출한다.
        /// 이유: 순간이동 거리를 속도로 계산하면 찌가 엄청난 속도로 날아가므로 처음부터 다시 놓는다.
        /// </summary>
        private void ResetRope(Vector2 shoulder)
        {
            tipOffset = lastTip = armAim.TipOffset;
            tipVelocity = weightVelocity = Vector2.zero;
            lastShoulder = shoulder;
            accumulator = swingAmount = swingTurn = sweptAngle = smoothAround = 0f;
            floorBody = null; // 아직 어느 배에도 놓이지 않았다

            points = new Vector2[segmentCount + 1];
            prevPoints = new Vector2[segmentCount + 1];
            Vector2 tip = shoulder + tipOffset;
            for (int i = 0; i <= segmentCount; i++)
                points[i] = prevPoints[i] = tip + Vector2.down * (currentLength * i / segmentCount);
            weightPosition = tip;
            MoveWeight(Vector2.down * currentLength); // 바닥이 가까우면 바닥 위에 놓이게 충돌을 보며 내린다
            weightVelocity = Vector2.zero;
            line.positionCount = segmentCount + 1;
            if (trail != null) trail.Clear(); // 순간이동한 자국이 잔상으로 남지 않게
            if (fishTrail != null) fishTrail.Clear();
            hasLastCenter = false;
            initialized = true;
        }
        #endregion

        #region LateUpdate - 계산과 그리기
        /// <summary>
        /// 이번 프레임 시간을 StepTime으로 나눠 Simulate를 돌리고, 찌와 줄을 그 결과에 맞춘다. PlayerArmAim 다음에 매 프레임 호출된다.
        /// 이유: 어깨와 낚싯대 끝이 프레임 사이에 움직인 거리를 단계마다 조금씩 나눠 줘야 프레임 속도가 달라도 같은 힘이 전달된다.
        /// </summary>
        private void LateUpdate()
        {
            if (appliedCollideWithPlayer != collideWithPlayer) ApplyPlayerCollision(); // 플레이 중 Inspector에서 바꾼 경우
            UpdateLength();

            Vector2 shoulder = armAim.ShoulderPosition;
            if (!initialized || points.Length != segmentCount + 1 || (shoulder - lastShoulder).sqrMagnitude > TeleportDistance * TeleportDistance)
                ResetRope(shoulder);

            if (pinned)
            {
                HoldPinned(shoulder);
                pinned = false;
                driven = false;
                swingFlight = swungFast = false; // 붙잡힌 찌는 멈춰 있다
                return;
            }

            RideFloor();
            bool wasFast = Speed > trailMinSpeed; // 움직이기 전에 빨랐는지. UpdateSwungFast에 넘긴다
            accumulator += Time.deltaTime;
            int steps = Mathf.Min(Mathf.FloorToInt(accumulator / StepTime), MaxStepsPerFrame);
            accumulator = steps == MaxStepsPerFrame ? 0f : accumulator - steps * StepTime;
            groundedTimer -= Time.deltaTime;

            armAim.CarryWeight = TotalWeight;
            Vector2 tipNow = armAim.TipOffset; // 이번 프레임 낚싯대 끝(어깨 기준)
            if (!driven) driveSkill = null;
            if (!hasLastPlace) lastPlace = drivePlace;
            if (steps > 0) placeVelocity = (drivePlace - lastPlace) / (steps * StepTime);
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                stepReach = Mathf.Lerp(lastTip.magnitude, tipNow.magnitude, t);
                stepPlace = Vector2.Lerp(lastPlace, drivePlace, t);
                Vector2 shoulderStep = (shoulder - lastShoulder) / steps; // 한 단계에 어깨가 움직인 거리
                Simulate(lastShoulder + shoulderStep * s, shoulderStep / StepTime, Vector2.Lerp(lastTip, tipNow, t), (tipNow - lastTip) / (steps * StepTime));
            }
            if (steps > 0)
            {
                lastShoulder = shoulder; // 계산한 단계가 없으면 움직임을 다음 프레임으로 넘긴다
                lastTip = tipNow;
                lastPlace = drivePlace;
                hasLastPlace = driven;
            }

            bool isFast = Speed > trailMinSpeed; // 지금 빠른지. 잔상을 켜는 기준
            UpdateSwungFast(wasFast, isFast);

            rb.position = weightPosition;
            transform.position = weightPosition;
            int last = points.Length - 1;
            points[0] = shoulder + tipNow; // 남은 시간이 있어도 그리는 시작점은 지금 낚싯대 끝에 맞춘다
            points[last] = weightPosition;
            FaceDirection(last);
            for (int i = 0; i <= last; i++) line.SetPosition(i, points[i]);

            UpdateTrails(isFast);
            if (!driven) extraRope = Mathf.MoveTowards(extraRope, 0f, PullBackSpeed * Time.deltaTime); // 찌르기가 끊겨도 줄은 원래 길이로
            driven = false;
        }
        #endregion

        #region UpdateTrails - 잔상 위치와 크기
        /// <summary>
        /// 빈 찌면 찌의 잔상을, 물고기를 들었으면 물고기의 잔상을 켜고 색과 굵기를 정한다. LateUpdate가 찌의 위치와 방향을 모두 정한 뒤 호출한다.
        /// 잔상을 둘로 나눈 이유: TrailRenderer는 자기 오브젝트가 지나간 자리에만 그린다. 찌에 붙은 것 하나로는 물고기 몸 가운데에서 나오게 할 수 없고,
        /// 하나를 옮겨 쓰면 낚거나 놓는 순간 찌와 물고기 사이가 잔상으로 이어진다.
        /// 물고기의 잔상은 스킬에도 굵어지지 않고 색만 바뀐다. 이유: 크기는 언제나 지금 든 물고기의 크기여야 한다.
        /// </summary>
        private void UpdateTrails(bool isFast)
        {
            if (trail == null || fishTrail == null) return;
            bool holding = heldReach > 0f; // 물고기를 들었는지
            bool skill = driveSkill != null; // 스킬을 쓰는 중인지
            Color color = skill ? driveSkill.TrailColor : trailColor; // 무슨 스킬인지 색으로 구분되게

            trail.emitting = showTrail && isFast && !holding && swungFast; // 빈 찌는 낚을 수 있을 때만 나온다
            trail.widthMultiplier = trailWidth * (skill ? SkillTrailWidth : 1f); // 스킬을 쓴 것이 눈에 보이게 굵어진다
            ApplyTrailLook(trail, color);

            Vector2 center = HeldCenter; // 지금 물고기 몸 가운데. 빈 찌면 찌 자리
            Vector2 moved = center - lastCenter; // 이번 프레임에 몸이 움직인 거리와 방향
            fishTrail.transform.position = center;
            if (holding && hasLastCenter && moved.sqrMagnitude > 0.000001f) fishTrail.widthMultiplier = SweptWidth(moved.normalized) * fishTrailRatio; // 멈칫하는 동안(HitFeedback)에는 움직이지 않으므로 폭을 그대로 둔다
            fishTrail.emitting = showTrail && isFast && holding && hasLastCenter;
            ApplyTrailLook(fishTrail, color);
            lastCenter = center;
            hasLastCenter = holding;
        }
        #endregion

        #region SweptWidth - 물고기가 쓸고 지나가는 폭
        /// <summary>
        /// 든 물고기가 dir(길이 1) 방향으로 움직일 때 지나간 자리의 폭(유닛)을 돌려준다. UpdateTrails가 물고기 잔상의 굵기로 쓴다.
        /// 몸을 옆으로 휘두르면 몸길이, 찌르기처럼 머리 쪽으로 나아가면 몸통 굵기가 되고, 비스듬하면 그 사이가 된다.
        /// 이유: 잔상은 움직이는 방향에 수직으로 굵어진다. 늘 몸길이로 두면 찌를 때 물고기보다 훨씬 뚱뚱한 잔상이 나온다.
        /// </summary>
        private float SweptWidth(Vector2 dir)
        {
            Vector2 facing = Facing; // 머리가 향하는 방향
            float side = Mathf.Abs(facing.x * dir.y - facing.y * dir.x); // 몸을 옆으로 움직이는 정도(외적의 크기. 0 = 머리 쪽으로, 1 = 완전히 옆으로)
            float thickness = heldRadius * 2f; // 몸통 굵기
            return thickness + Mathf.Max(0f, heldReach - thickness) * side;
        }
        #endregion

        #region ApplyTrailLook - 잔상 색과 시간
        /// <summary>
        /// 잔상 하나에 켜기/끄기, 남는 시간, 색을 넣는다. UpdateTrails가 두 잔상에 매 프레임 호출한다.
        /// 이유: 플레이 중에 Inspector에서 바꾼 값이 바로 보이게 하고, 두 잔상이 같은 규칙을 쓰게 한다.
        /// </summary>
        private void ApplyTrailLook(TrailRenderer target, Color color)
        {
            target.enabled = showTrail;
            target.time = trailTime;
            target.startColor = color;
            target.endColor = new Color(color.r, color.g, color.b, 0f); // 끝으로 갈수록 투명
        }
        #endregion

        #region UpdateSwungFast - 휘둘러 날아가는 중인지
        /// <summary>
        /// 찌가 빠르고, 빨라진 뒤로 휘두르기(swingAmount)나 스킬(driveSkill)이 한 번이라도 있었으면 swungFast를 켠다. LateUpdate가 계산 뒤에 호출하고, 잔상과 FishingCatch(낚시)가 읽는다.
        /// 이유: 속도만 보면 걷거나 점프하다 찌가 출렁여도 기준을 넘는다. 반대로 휘두르는 순간만 보면 관성으로 마저 날아가는 찌가 빠지므로, 느려질 때까지 이어 준다.
        /// 스킬도 넣는 이유: 빈 찌의 스킬은 데미지가 없어서, 맞혀도 낚이지 않으면 헛친 것처럼 느껴진다.
        /// 움직이기 전에 빨랐던 것(wasFast)도 인정한다. 이유: 바닥에 박힌 프레임은 끝난 속도가 0이라, 바닥 근처의 물고기를 맞혀도 놓치게 된다.
        /// </summary>
        private void UpdateSwungFast(bool wasFast, bool isFast)
        {
            bool moved = wasFast || isFast; // 이번 프레임에 빠르게 움직인 적이 있는지
            if (moved && (swingAmount > 0f || driveSkill != null)) swingFlight = true;
            swungFast = moved && swingFlight;
            if (!isFast) swingFlight = false; // 느려졌으면 다음에는 다시 휘둘러야 한다
        }
        #endregion

        #region Pin - 낚시 중 찌 붙잡기
        /// <summary>
        /// 이번 프레임에 찌를 position에 붙잡아 두고 줄을 shake 폭으로 떨게 한다. FishingCatch가 힘겨루기 동안 매 프레임 호출한다.
        /// 이유: 매 프레임 불러야만 유지되게 하면, 낚시가 어떻게 끝나든 다음 프레임에 저절로 원래 물리로 돌아온다.
        /// </summary>
        public void Pin(Vector2 position, float shake)
        {
            pinned = true;
            pinPosition = position;
            pinShake = shake;
        }
        #endregion

        #region HoldPinned - 붙잡힌 찌와 팽팽한 줄
        /// <summary>
        /// 찌를 붙잡힌 자리에 두고, 낚싯대 끝에서 찌까지 줄을 곧게 긋되 가운데가 떨리게 그린다. Pin이 켜진 프레임에 LateUpdate가 호출한다.
        /// 계산에 쓰는 지난 위치와 속도도 지금 값으로 맞춰 둔다. 이유: 풀려난 순간 쌓인 움직임이 한꺼번에 들어가 찌가 튀지 않게.
        /// </summary>
        private void HoldPinned(Vector2 shoulder)
        {
            armAim.CarryWeight = TotalWeight;
            Vector2 tipNow = armAim.TipOffset;
            Vector2 tip = shoulder + tipNow;
            weightPosition = pinPosition;
            weightVelocity = Vector2.zero;
            lastShoulder = shoulder;
            lastTip = tipOffset = tipNow;
            accumulator = swingAmount = sweptAngle = smoothAround = 0f;
            hasLastPlace = false;
            extraRope = 0f;
            floorBody = null; // 붙잡혀 있는 동안 배가 움직인 거리를 풀려날 때 한꺼번에 옮기지 않게
            rb.position = weightPosition;
            transform.position = weightPosition;

            Vector2 along = pinPosition - tip;
            Vector2 side = along.sqrMagnitude > 0.0001f ? new Vector2(-along.y, along.x).normalized : Vector2.right; // 줄에 수직인 방향
            float wave = Mathf.Sin(Time.time * 55f) * pinShake; // 팽팽한 줄이 빠르게 떨린다
            int last = points.Length - 1;
            for (int i = 0; i <= last; i++)
            {
                float t = (float)i / last;
                points[i] = prevPoints[i] = Vector2.Lerp(tip, pinPosition, t) + side * (wave * Mathf.Sin(Mathf.PI * t));
                line.SetPosition(i, points[i]);
            }
            if (trail != null) trail.emitting = false;
        }
        #endregion

        #region UpdateLength - 스크롤로 줄 길이 바꾸기
        /// <summary>
        /// 스크롤한 만큼 원하는 길이(ropeLength)를 바꾸고, 실제 길이를 reelSpeed로 따라가게 한다. LateUpdate가 계산 전에 매 프레임 호출한다.
        /// 스크롤 값은 PlayerInputReader.LineScroll에서 읽고, 바뀐 길이는 휘두르기와 다음 스킬(MaceSkillSlots)에 그대로 쓰인다.
        /// 이유: 스킬은 시작할 때의 줄 길이로 길을 정하므로, 도중에 줄이 바뀌면 찌가 길에서 벗어나 튄다. 그래서 굴린 것은 기억만 하고 끝난 뒤에 바꾼다.
        /// </summary>
        private void UpdateLength()
        {
            float scroll = input.LineScroll; // 이번 프레임에 굴린 칸 수(위 +)
            if (scroll != 0f) SetLineLength(ropeLength + scroll * scrollStep);
            if (driven) return;
            float goal = Mathf.Clamp(ropeLength, minLength, maxLength); // Inspector에서 범위 밖 값을 넣은 경우도 막는다
            currentLength = Mathf.MoveTowards(currentLength, goal, reelSpeed * Time.deltaTime);
        }
        #endregion

        #region Simulate - 한 단계 계산
        /// <summary>
        /// 한 단계 동안 찌를 중력과 관성으로 움직이고, 줄이 팽팽하면 낚싯대 끝에서 더 멀어지지 못하게 한다. LateUpdate가 여러 번 호출한다.
        /// 낚싯대 끝(tip)은 PlayerArmAim이 정한 대로만 움직인다. 이유: 찌가 끝을 되당기면 팔이 찌에 끌려다녀 조준이 흔들린다.
        /// 줄은 당기기만 하고 밀지 않으므로 멀어지는 속도만 없앤다. 한 번에 다 없애면 찌가 툭 채이므로 linePull만큼씩 나눠 없앤다.
        /// </summary>
        private void Simulate(Vector2 shoulder, Vector2 shoulderVelocity, Vector2 tip, Vector2 tipMove)
        {
            float dt = StepTime;
            tipOffset = tip.sqrMagnitude > 0.0001f ? tip.normalized * stepReach : tip; // 두 프레임 사이를 직선이 아니라 원을 따라 잇는다
            tipVelocity = tipMove;

            // 1) 찌: 휘두르는 힘, 중력, 공기 저항
            if (driveSkill != null)
            {
                ApplyDrive(shoulder, shoulderVelocity);
            }
            else
            {
                ApplySwing(shoulder, shoulderVelocity);
                weightVelocity += Vector2.down * (gravity * (1f - swingAmount) * dt); // 휘두르는 동안에는 처지지 않게
            }
            weightVelocity *= Mathf.Clamp01(1f - swingDrag * dt);

            // 2) 팽팽한 줄: 낚싯대 끝에서 멀어지는 속도를 없앤다
            Vector2 toWeight = weightPosition - (shoulder + tipOffset);
            float distance = toWeight.magnitude;
            if (distance >= CurrentRope - 0.001f)
            {
                Vector2 ropeDir = toWeight / distance; // 낚싯대 끝에서 찌로 향하는 방향
                float apart = Vector2.Dot(weightVelocity - shoulderVelocity - tipVelocity, ropeDir); // 멀어지는 속도
                if (apart > 0f) weightVelocity -= ropeDir * Mathf.Min(apart, linePull * dt);
            }
            float cap = attackMaxWeightSpeed * armAim.NormalSpeedRatio; // 휘두르기의 속도 상한
            cap *= swingBoost; // 가벼운 채찍은 더 빨라질 수 있다. 스킬은 정해진 길을 따라가므로 바꾸지 않는다
            if (driveSkill != null) cap = driveSkill.MaxWeightSpeed;
            weightVelocity = Vector2.ClampMagnitude(weightVelocity, cap);
            MoveWeight(weightVelocity * dt);

            // 3) 남은 어긋남은 위치만 끌어온다. 속도에 더하지 않아야 걸렸다 풀릴 때 발사되지 않는다
            toWeight = weightPosition - (shoulder + tipOffset);
            distance = toWeight.magnitude;
            if (distance > CurrentRope)
            {
                Vector2 kept = weightVelocity; // 끌려온 거리나 그때 닿은 면이 속도를 바꾸지 않게 보관한다
                MoveWeight(toWeight * (-Mathf.Min(distance - CurrentRope, PullBackSpeed * dt) / distance));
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
        /// 휘두르는지는 낚싯대 끝 속도와 마우스 속도(PlayerArmAim.SwingSpeed) 중 작은 쪽으로 본다. 걸어서 조준점이 바뀐 것은 휘두르기가 아니다.
        /// 빠르더라도 조금만 돌았으면(sweptAngle) 약하게 건다. 살짝 튕긴 것과 크게 휘두른 것을 구분하기 위해서다.
        /// 휘두르는 방향으로는 밀기만 하고 붙잡지 않아서, 낚싯대가 멈춰도 찌는 관성으로 마저 날아간다.
        /// </summary>
        private void ApplySwing(Vector2 shoulder, Vector2 shoulderVelocity)
        {
            float reach = Mathf.Max(0.1f, tipOffset.magnitude); // 어깨에서 낚싯대 끝까지
            Vector2 outward = tipOffset / reach; // 낚싯대가 뻗은 방향
            float aroundNow = outward.x * tipVelocity.y - outward.y * tipVelocity.x; // 이번 단계에 어깨를 도는 속도(유닛/초, 반시계 +)
            smoothAround = Mathf.Lerp(aroundNow, smoothAround, Mathf.Exp(-StepTime / TurnSmoothTime));
            float around = smoothAround;
            float want = Mathf.InverseLerp(swingStartSpeed, swingFullSpeed, Mathf.Min(Mathf.Abs(around), armAim.SwingSpeed) / armAim.WeightSpeedRatio); // 무거워서 느린 만큼 기준도 낮춘다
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
            Vector2 place = tipOffset + lineDir * currentLength; // 찌가 있어야 할 자리(어깨 기준)
            Vector2 placeVelocity = new Vector2(-place.y, place.x) * swingTurn; // 그 자리가 원을 그리는 속도
            Vector2 toPlace = place - (weightPosition - shoulder);
            Vector2 change = placeVelocity + toPlace * SwingFollow - (weightVelocity - shoulderVelocity); // 바꿔야 할 속도

            Vector2 fromShoulder = weightPosition - shoulder;
            Vector2 forward = new Vector2(-fromShoulder.y, fromShoulder.x).normalized * turnSign; // 휘두르는 방향
            float along = Vector2.Dot(change, forward);
            if (along < 0f) change -= forward * along; // 앞서가는 찌를 붙잡지 않는다
            weightVelocity += Vector2.ClampMagnitude(change, swingForce * swingBoost * swingAmount * StepTime);
        }
        #endregion

        #region DriveWeight - 스킬이 찌 움직이기
        /// <summary>
        /// 이번 프레임에 찌가 있어야 할 자리와 줄 길이를 정한다. MaceSkillSlots가 스킬 동안 매 프레임 호출한다.
        /// pose.DriveWeight가 false면 줄 길이만 바꾸고 찌는 중력에 맡긴다(내려찍기로 박힌 뒤).
        /// 이유: 매 프레임 불러야만 유지되게 하면, 스킬이 끝났을 때 되돌리는 코드를 따로 부르지 않아도 된다.
        /// </summary>
        public void DriveWeight(in SkillPose pose, MaceSkill skill)
        {
            extraRope = pose.ExtraRope;
            if (!pose.DriveWeight) return;
            driven = true;
            drivePlace = pose.WeightPlace;
            driveSkill = skill;
        }
        #endregion

        #region ApplyDrive - 스킬 자리로 끌고 가기
        /// <summary>
        /// 찌를 스킬이 정한 자리로 끌고 간다. 스킬 동안 Simulate가 단계마다 ApplySwing 대신 호출한다.
        /// 자리가 움직이는 속도에 맞추고 남은 거리만큼 더 다가간다. 위치를 바로 옮기지 않아서 벽과 바닥에는 그대로 막힌다.
        /// 휘두르기 상태는 지운다. 이유: 남아 있으면 스킬이 끝난 순간 예전 휘두르기 힘이 이어져 찌가 튄다.
        /// </summary>
        private void ApplyDrive(Vector2 shoulder, Vector2 shoulderVelocity)
        {
            swingAmount = sweptAngle = smoothAround = 0f;
            Vector2 toPlace = stepPlace - (weightPosition - shoulder); // 남은 거리
            Vector2 change = placeVelocity + toPlace * DriveFollow - (weightVelocity - shoulderVelocity); // 바꿔야 할 속도
            weightVelocity += Vector2.ClampMagnitude(change, driveSkill.WeightForce * StepTime);
        }
        #endregion

        #region MoveWeight - 찌 옮기기와 충돌
        /// <summary>
        /// 찌를 move만큼 옮기되 바닥이나 벽에 닿으면 멈추고, 남은 거리는 면을 따라 미끄러뜨린다. Simulate와 ResetRope가 호출한다.
        /// 이유: 빠르면 한 단계에도 꽤 멀리 가므로 경로 전체를 원으로 훑어야(CircleCast) 얇은 발판을 뚫지 않는다.
        /// 위에서 세게 떨어지면 그 자리에 박고(plantOnLand), 살짝 닿았거나 끌리는 중이면 마찰만 준다.
        /// 허수아비나 적처럼 움직이는 물체(Dynamic)는 막지 않고 지나간다. 그쪽은 WeightHitter가 때린다.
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
                    if (IsTarget(other)) continue;
                    if (other.usedByEffector) continue; // 아래에서 뛰어 올라가는 발판(큰 배의 선반과 해치). 막으면 플레이어만 올라가고 찌가 밑에 걸린다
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
                if (into > 0f)
                {
                    float speed = weightVelocity.magnitude; // 막히기 직전 속도
                    weightVelocity += normal * into;
                    Bumped?.Invoke(stop, speed, into);
                }
                if (normal.y > 0.7f)
                {
                    groundedTimer = GroundedMemory;
                    floorBody = hits[found].collider.attachedRigidbody; // 배면 다음 프레임에 RideFloor가 실어 간다
                    if (floorBody != null) floorLast = floorBody.position;
                    bool canPlant = driveSkill == null || driveSkill.ShockRadius > 0f; // 찌르기나 흔들기는 바닥에 닿아도 박히지 않고 미끄러진다
                    if (plantOnLand && canPlant && into > PlantSpeed)
                    {
                        weightVelocity = Vector2.zero;
                        Landed?.Invoke(weightPosition);
                        return;
                    }
                    weightVelocity = Vector2.MoveTowards(weightVelocity, Vector2.zero, dragFriction * gravity * StepTime);
                }
            }
        }
        #endregion

        #region RideFloor - 움직이는 배에 실려 가기
        /// <summary>
        /// 찌가 배(BoatFloat) 위에 놓여 있으면 배가 움직인 만큼 같이 옮기고, 배가 찌를 파고들었으면 가장 가까운 면 밖으로 밀어낸다. LateUpdate가 찌를 계산하기 전에 호출한다.
        /// 이유: 찌는 자기가 움직일 때만 충돌을 본다(MoveWeight). 배가 떠올라 찌를 파고들면 찌는 이미 겹친 채로 시작해 어느 쪽으로도 빠져나오지 못하고 갑판에 박힌다.
        /// 위치만 옮기고 속도는 바꾸지 않는다. 이유: 배가 흔들린 것이 휘두른 속도로 계산되어 데미지가 달라지면 안 된다.
        /// 면을 bounds(네모 범위)로 찾는 이유: 배의 충돌체는 모두 기울지 않은 네모라서 이것으로 정확하고 가볍다.
        /// </summary>
        private void RideFloor()
        {
            if (floorBody != null)
            {
                if (groundedTimer > 0f) weightPosition += floorBody.position - floorLast;
                floorLast = floorBody.position;
            }

            float radius = weightCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            int count = Physics2D.OverlapCircle(weightPosition, radius, groundFilter, touching);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = touching[i];
                if (other.usedByEffector || other.attachedRigidbody == null || !BoatFloat.IsGround(other)) continue; // 움직이는 배의 단단한 부분만
                Bounds box = other.bounds;
                float up = box.max.y + radius - weightPosition.y; // 윗면 밖으로 나가는 데 필요한 거리
                float left = weightPosition.x - (box.min.x - radius); // 왼쪽 옆면 밖까지
                float right = box.max.x + radius - weightPosition.x; // 오른쪽 옆면 밖까지
                if (up <= left && up <= right) weightPosition.y += up + SkinWidth;
                else if (left < right) weightPosition.x -= left + SkinWidth;
                else weightPosition.x += right + SkinWidth;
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
            float segment = Mathf.Max(currentLength, (weightPosition - tip).magnitude) / last; // 마디 하나의 길이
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

        #region SetHeldFish - 든 물고기에 맞추기
        /// <summary>
        /// 든 물고기가 공격할 때 바깥쪽을 보는지, 머리까지의 길이, 몸통 굵기의 절반, 무게 배율을 받는다. FishingCatch가 물고기를 붙이거나 놓을 때 호출한다.
        /// 이유: 방향과 무게는 찌가 처리하지만 값은 물고기마다 다르다. 빈 찌는 (false, 0, 0, 1)이다.
        /// 무게를 weight에 덮어쓰지 않고 따로 두는 이유: 놓았을 때 Inspector에서 맞춰 둔 찌 무게로 그대로 돌아가야 한다.
        /// </summary>
        public void SetHeldFish(bool pointOutward, float headReach, float bodyRadius, float weightRatio)
        {
            heldWeight = Mathf.Max(0.1f, weightRatio); // 표에 0을 적어도 팔 속도 계산이 망가지지 않게
            heldOutward = pointOutward;
            SetHeldSize(headReach, bodyRadius);
            outwardLeft = 0f;
            hasLastCenter = false; // 앞에 들었던 물고기의 자리와 이어지지 않게
        }
        #endregion

        #region SetHeldSize, SetSwingBoost - 계열 특성과 능력 반영
        /// <summary>
        /// 든 물고기의 머리까지 길이와 몸통 굵기의 절반만 바꾼다. SetHeldFish와, 복어가 부풀 때 FishTraits가 호출한다. 잔상도 이 크기를 따라간다.
        /// 이유: SetHeldFish를 다시 부르면 바깥쪽을 보던 시간까지 지워져 휘두르는 도중에 방향이 풀린다.
        /// </summary>
        public void SetHeldSize(float headReach, float bodyRadius)
        {
            heldReach = headReach;
            heldRadius = bodyRadius;
        }

        /// <summary>
        /// 휘두르는 힘(swingForce)과 찌의 최고 속도에 곱할 값을 정한다. FishTraits가 채찍을 들 때 올리고 놓을 때 1로 되돌린다.
        /// 이유: 무게를 줄이면 팔만 빨라지고 찌를 미는 힘은 그대로라서, 가벼운 물고기도 찌는 똑같은 속도로 돈다. 힘과 제한을 같이 올려야 실제로 빨라진다.
        /// </summary>
        public void SetSwingBoost(float ratio) => swingBoost = Mathf.Max(0.1f, ratio);
        #endregion

        #region FaceDirection - 찌 방향
        /// <summary>
        /// 찌(추)가 볼 방향을 정하고 부드럽게 돌린다. LateUpdate가 위치를 정한 뒤 호출한다. 회전만 바꾸고 크기나 그림은 건드리지 않는다.
        /// - 물고기를 들었을 때: 평소에는 HangAngle대로 아래로 매달려 흔들린다. 칼 계열(heldOutward)은 휘두르거나 스킬을 쓰는 동안 어깨에서 찌로 향하는 바깥쪽을 본다.
        /// - 빈 찌: 빠를 때는 움직이는 방향, 느릴 때는 줄에 매달린 방향.
        /// 이유: 늘 바깥쪽을 보면 가만히 있어도 꼿꼿이 서서 어색하고, 찌의 방향을 따라가면 걷거나 맞을 때마다 혼자 빙빙 돈다.
        /// 회전은 SmoothDampAngle로 한다. 일정한 속도로 돌리면 방향이 바뀌는 순간 최고 속도로 확 꺾여 끊겨 보인다. 충돌체가 원이라 돌려도 바닥 충돌에는 영향이 없다.
        /// </summary>
        private void FaceDirection(int last)
        {
            if (!faceMoveDirection || last < 1 || Time.deltaTime <= 0f) return; // 시간이 멈춘 동안(HitFeedback)에는 0으로 나누게 된다
            bool attacking = driveSkill != null || swingAmount > SwingFacing; // 스킬이나 휘두르기
            outwardLeft = attacking ? OutwardMemory : outwardLeft - Time.deltaTime;
            Vector2 outward = weightPosition - lastShoulder;

            bool pointOut = heldOutward && outwardLeft > 0f && outward.sqrMagnitude > MinOutward * MinOutward;
            if (tipOffset.x * heldSide < -SideSwitch) heldSide = -heldSide; // 낚싯대가 확실히 반대쪽으로 넘어갔을 때만 바꾼다

            float angle;
            if (heldReach > 0f && !pointOut) angle = HangAngle();
            else
            {
                Vector2 dir;
                if (pointOut) dir = LimitDip(outward.normalized, Mathf.Sign(outward.x));
                else if (groundedTimer > 0f && Speed <= faceMinSpeed) return; // 바닥에 놓여 거의 멈춘 빈 찌는 보던 방향을 유지한다. 줄 방향은 계속 바뀌어서 따라가면 빙글빙글 돈다
                else dir = Speed > faceMinSpeed ? weightVelocity : points[last] - points[last - 1];
                if (dir.sqrMagnitude < 0.000001f) return;
                float target = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + faceAngleOffset;
                angle = Mathf.SmoothDampAngle(transform.eulerAngles.z, target, ref faceTurnSpeed, faceSmoothTime, faceMaxTurn, Time.deltaTime);
            }
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
            rb.rotation = angle;
        }
        #endregion

        #region HangAngle - 매달려 흔들리기
        /// <summary>
        /// 낚싯대 끝에 매달린 물고기의 이번 프레임 각도를 돌려준다. FaceDirection이 물고기를 들고 공격하지 않을 때 호출한다.
        /// 똑바로 아래를 0도로 놓고, 낚싯대 끝에서 찌로 향하는 줄의 기울기만큼(hangMaxTilt까지) 기운다.
        /// 이유: 각도를 -180~180의 보통 숫자로 다루고 0(아래)을 거쳐서만 움직이므로, 좌우가 바뀌어도 위로 한 바퀴 돌지 않고 늘 아래로 지나간다.
        /// </summary>
        private float HangAngle()
        {
            Vector2 fromTip = weightPosition - (lastShoulder + tipOffset);
            float goal = 0f; // 가야 할 기울기(도). 오른쪽 +, 왼쪽 -
            if (fromTip.sqrMagnitude > MinHang * MinHang) // 찌가 낚싯대 끝에 붙어 있으면 줄 방향이 없는 것과 같다
                goal = Mathf.Clamp(Mathf.Atan2(fromTip.x, -fromTip.y) * Mathf.Rad2Deg, -hangMaxTilt, hangMaxTilt);
            Vector2 dir = new Vector2(Mathf.Sin(goal * Mathf.Deg2Rad), -Mathf.Cos(goal * Mathf.Deg2Rad));
            dir = LimitDip(dir, heldSide);
            goal = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;

            float down = -90f + faceAngleOffset; // 머리가 똑바로 아래를 볼 때 찌의 각도
            float tilt = Mathf.DeltaAngle(down, transform.eulerAngles.z); // 지금 기울기(도)
            return down + Mathf.SmoothDamp(tilt, goal, ref faceTurnSpeed, hangSmoothTime, faceMaxTurn, Time.deltaTime);
        }
        #endregion

        #region LimitDip - 머리가 바닥을 파고들지 않게
        /// <summary>
        /// 볼 방향 dir을, 머리 끝이 바로 아래 바닥에 닿는 기울기까지만 숙이게 고쳐 돌려준다. side는 숙이지 못할 때 누울 쪽(1 오른쪽, -1 왼쪽)이다. FaceDirection과 HangAngle이 호출한다.
        /// 이유: 바닥에 부딪히는 것은 꼬리 쪽의 찌뿐이라, 그대로 두면 긴 몸이 바닥 속에 박힌다. 바닥에 놓이면 저절로 눕게 된다.
        /// </summary>
        private Vector2 LimitDip(Vector2 dir, float side)
        {
            if (heldReach <= 0f) return dir;
            int count = Physics2D.CircleCast(weightPosition, HeadRadius, Vector2.down, groundFilter, hits, heldReach);
            float height = heldReach; // 찌에서 바닥까지 높이
            for (int i = 0; i < count; i++)
                if (BoatFloat.IsGround(hits[i].collider) && !hits[i].collider.usedByEffector) // 물고기나 플레이어가 아니라 지형만. 찌가 지나가는 발판도 뺀다
                    height = Mathf.Min(height, Mathf.Max(0f, weightPosition.y - hits[i].centroid.y));
            float lowest = -height / heldReach; // 숙일 수 있는 가장 낮은 방향의 세로 성분
            return dir.y < lowest ? new Vector2(side * Mathf.Sqrt(1f - lowest * lowest), lowest) : dir;
        }
        #endregion

        #region BodyTouchesTerrain - 든 물고기의 몸이 지형에 닿았는지
        /// <summary>
        /// 찌에서 머리 끝까지 굵기 radius인 몸이 바닥이나 벽에 닿았으면 true를 돌려준다. 귀상어를 들었을 때 FishTraits가 매 프레임 호출한다.
        /// 이유: 지형에 막히는 것은 찌뿐이라 Bumped만 보면, 긴 머리가 벽에 닿아 보여도 아무 일이 없다.
        /// </summary>
        public bool BodyTouchesTerrain(float radius)
        {
            int count = Physics2D.CircleCast(weightPosition, radius, Facing, groundFilter, hits, Mathf.Max(0f, heldReach - radius));
            for (int i = 0; i < count; i++)
            {
                if (BoatFloat.IsGround(hits[i].collider) && !hits[i].collider.usedByEffector) return true; // 물고기나 플레이어가 아니라 지형만. 찌가 지나가는 발판도 뺀다
            }
            return false;
        }
        #endregion

        #region SetupTrail - 잔상 만들기
        /// <summary>
        /// 빈 찌의 잔상은 찌에, 물고기의 잔상은 새로 만든 오브젝트에 붙인다. Awake가 호출한다.
        /// 이유: 씬을 다시 만들지 않아도 잔상이 생기게 코드에서 붙인다. 위치, 색, 굵기는 UpdateTrails가 매 프레임 정한다.
        /// 물고기의 잔상을 찌의 자식으로 두지 않는 이유: 찌는 크기가 작게 줄어 있고 계속 돈다. 자리만 따라가면 되므로 따로 둔다.
        /// </summary>
        private void SetupTrail()
        {
            trail = GetComponent<TrailRenderer>();
            if (trail == null) trail = gameObject.AddComponent<TrailRenderer>();
            InitTrail(trail);
            fishTrail = new GameObject("FishTrail").AddComponent<TrailRenderer>();
            InitTrail(fishTrail);
        }
        #endregion

        #region InitTrail - 잔상 하나 초기 설정
        /// <summary>
        /// 잔상의 재질, 모양, 그리는 순서를 정하고 꺼 둔다. SetupTrail이 두 잔상에 호출한다.
        /// 이유: 재질은 줄(LineRenderer)과 같은 것을 써서 분홍색으로 깨지지 않는다.
        /// </summary>
        private void InitTrail(TrailRenderer target)
        {
            target.sharedMaterial = line.sharedMaterial;
            target.widthMultiplier = trailWidth;
            target.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            target.minVertexDistance = 0.05f;
            target.sortingOrder = line.sortingOrder;
            ApplyTrailLook(target, trailColor);
            target.emitting = false;
        }
        #endregion

        #region OnDestroy - 물고기 잔상 치우기
        /// <summary>
        /// 찌가 사라질 때 따로 만든 물고기 잔상 오브젝트도 없앤다. Unity가 호출한다.
        /// 이유: 찌의 자식이 아니라서 저절로 같이 사라지지 않는다.
        /// </summary>
        private void OnDestroy()
        {
            if (fishTrail != null) Destroy(fishTrail.gameObject);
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

        #region IsTarget - 때리고 지나갈 물체인지
        /// <summary>
        /// 플레이어가 아닌 움직이는 물체(Dynamic Rigidbody2D)인지 확인한다. MoveWeight가 호출한다.
        /// 이유: 지형은 Rigidbody2D가 없거나(보통 땅) Kinematic이라서(움직이는 배) 이것만으로 구분된다. 막히면 한 번에 여럿을 쓸 수 없고, 맞은 대상 위에 찌가 박힌다.
        /// </summary>
        private bool IsTarget(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody; // 이 충돌체를 움직이는 물리. 보통 땅은 null, 배는 Kinematic
            return body != null && body.bodyType == RigidbodyType2D.Dynamic && !IsIgnored(other);
        }
        #endregion

        #region SetLineLength - 줄 길이 바꾸기
        /// <summary>
        /// 원하는 줄 길이를 minLength~maxLength 안에서 바꾼다. UpdateLength(스크롤)가 호출하고, 나중에 물고기 데이터에서도 호출할 예정이다.
        /// 실제 길이는 reelSpeed로 서서히 따라간다.
        /// 이유: 값을 직접 열지 않고 함수로만 바꾸게 해 어디서 바꾸는지 찾기 쉽게 한다.
        /// </summary>
        public void SetLineLength(float length) => ropeLength = Mathf.Clamp(length, minLength, maxLength);
        #endregion
    }
}
