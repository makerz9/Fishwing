using System.Collections.Generic;
using Fishwing.Combat;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 괴물고기 청새치. 물속에서 플레이어와 먼 자리로 헤엄쳐 가 조준하고, 높이 튀어 올라 위에서 플레이어를 덮친 뒤 그대로 물로 들어간다.
    /// 튀어 오른 동안 찌에 맞으면 떨어져서 땅 위에서 퍼덕이며 플레이어 쪽으로 튀어 다닌다. 물에 빠지면 다시 물속으로 돌아간다.
    /// 빈 찌에 닿으면 낚인다(IFishable): 힘겨루기 동안 그 자리에 멈춰 퍼덕이고, 실패하면 하던 움직임을 이어 가고, 성공하면 찌에 붙어 무기가 된다.
    /// 물속에서는 맞지 않는다. 몸이 닿으면 플레이어가 맞는다(PlayerHurt). 체력이 다 떨어지면 사라진다. 새 청새치는 SpawnManager가 만든다.
    /// 그림은 자식 Visual의 SpriteRenderer에 넣는다. 크기와 충돌체는 시작할 때 그림에 맞춰 정한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class MarlinEnemy : MonoBehaviour, IHittable, IFishable
    {
        private enum State { Swim, Aim, Leap, Ground, Dead, Hooked, Caught }

        [Header("그림")]
        [Tooltip("그림 속 청새치가 오른쪽을 보면 켠다. 반대로 보이면 끈다")]
        [SerializeField] private bool spriteFacesRight = false; // striped marlin_1은 왼쪽을 본다
        [Tooltip("주둥이 끝부터 꼬리 끝까지 길이(유닛). 그림 크기를 여기에 맞춘다")]
        [SerializeField] private float bodyLength = 2.6f; // 플레이어 키(1.4)의 두 배쯤. 멀리서도 창처럼 보이게

        [Header("물")]
        [Tooltip("물 표면 높이(y). 이보다 아래면 물속")]
        [SerializeField] private float surfaceY = -4.5f;
        [Tooltip("헤엄칠 때 물 표면 아래 깊이(유닛)")]
        [SerializeField] private float swimDepth = 0.8f; // 물 그림이 반투명이라 어렴풋이 보이는 깊이
        [Tooltip("헤엄칠 수 있는 x 범위 (최소, 최대)")]
        [SerializeField] private Vector2 swimRangeX = new Vector2(-18f, 18f);
        [Tooltip("물속을 배회하는 속도(유닛/초)")]
        [SerializeField] private float wanderSpeed = 3.5f; // 느긋하게. 어디로 갈지 보이게
        [Tooltip("배회하다 방향을 바꾸는 간격(초) (최소, 최대)")]
        [SerializeField] private Vector2 wanderTurnTime = new Vector2(1.5f, 3f);

        [Header("조준과 도약")]
        [Tooltip("물 표면에 올라와 떨면서 조준하는 시간(초). 플레이어가 피할 신호")]
        [SerializeField] private float aimTime = 0.55f;
        [Tooltip("공격 주기(초) (최소, 최대). 물에 들어간 뒤 이 시간이 지나면 어디에 있든 바로 조준한다")]
        [SerializeField] private Vector2 attackInterval = new Vector2(3f, 5f); // 자리를 맞추게 하면 플레이어를 따라다니기만 하고 공격하지 않는다
        [Tooltip("도약 중 중력(유닛/초²). 클수록 빠르고 날카롭게 솟았다 떨어진다")]
        [SerializeField] private float leapGravity = 30f;
        [Tooltip("꼭대기가 플레이어보다 높은 거리(유닛). 높을수록 가파르게 내리꽂는다")]
        [SerializeField] private float pounceHeight = 4f; // 플레이어 키(1.4)의 3배쯤. 위에서 덮치는 각도(약 60도)가 나온다

        [Header("땅에서")]
        [Tooltip("땅에서 퍼덕이는 중력(유닛/초²)")]
        [SerializeField] private float groundGravity = 30f;
        [Tooltip("퍼덕이며 튀는 간격(초) (최소, 최대)")]
        [SerializeField] private Vector2 flopInterval = new Vector2(0.45f, 0.85f);
        [Tooltip("퍼덕일 때 튀는 속도 (가로, 세로)(유닛/초)")]
        [SerializeField] private Vector2 flopSpeed = new Vector2(4.5f, 8f);
        [Tooltip("퍼덕일 때 플레이어 반대쪽으로 튈 확률(0~1)")]
        [SerializeField, Range(0f, 1f)] private float flopWrongWay = 0.2f; // 가끔 엉뚱하게 튀어야 살아 있는 물고기 같다

        [Header("체력과 공격")]
        [Tooltip("체력. 맞을 때마다 데미지(기본 10 × 속도 배율)만큼 줄어든다")]
        [SerializeField] private float maxHealth = 55f; // 살살 치면 5번, 빠르게 휘두르면(200%) 3번, 스킬(약 280%)이면 2번에 쓰러진다
        [Tooltip("한 번 맞은 뒤 다시 맞을 때까지 시간(초)")]
        [SerializeField] private float hitGap = 0.2f; // HitDummy와 같게
        [Tooltip("맞아서 떨어질 때 받은 힘에 곱하는 값")]
        [SerializeField] private float knockScale = 0.8f; // 허수아비보다 무거워 덜 날아가게
        [Tooltip("도약에 꿰뚫린 플레이어가 밀려나는 속도(유닛/초)")]
        [SerializeField] private float leapKnock = 12f;
        [Tooltip("땅에서 부딪힌 플레이어가 밀려나는 속도 (가로, 세로)(유닛/초)")]
        [SerializeField] private Vector2 groundKnock = new Vector2(8f, 6f);
        [SerializeField] private Color flashColor = new Color(1f, 0.55f, 0.55f); // 맞은 순간 색

        [Header("낚시")]
        [Tooltip("힘겨루기에서 빨간 바가 차오르는 빠르기 배율. 클수록 낚기 어렵다")]
        [SerializeField] private float fightStrength = 1f; // 다른 물고기가 생기면 물고기마다 다르게
        [Tooltip("낚여서 버둥거리는 각도(도)")]
        [SerializeField] private float struggleAngle = 18f; // 걸려서 몸을 비트는 모습

        [Header("무기로 들었을 때")]
        [Tooltip("찌에 붙는 점. x = 꼬리 끝에서 머리 쪽으로 들어온 정도(0 꼬리 끝, 0.5 가운데, 1 주둥이 끝), y = 그림 기준점에서 위로(유닛)")]
        [SerializeField] private Vector2 gripPoint = new Vector2(0.08f, 0f); // 칼 계열은 꼬리보다 조금 안쪽을 쥔다. 물고기마다 다르게
        [Tooltip("켜면 휘두를 때와 스킬을 쓸 때 칼처럼 플레이어 바깥쪽을 본다. 끄면 늘 찌가 보는 방향을 따른다")]
        [SerializeField] private bool pointsOutward = true; // 청새치는 칼 계열이라 주둥이가 칼끝이다

        private const float FlashTime = 0.12f; // 맞은 색이 남는 시간(초)
        private const float DieTime = 0.35f; // 쓰러져 사라지는 시간(초)
        private const float GroundCheck = 0.08f; // 발밑으로 이만큼까지 땅을 찾는다(유닛)
        private const float TouchDistance = 0.05f; // 플레이어와 이보다 가까우면 닿은 것(유닛)
        private const float MinWander = 4f; // 배회할 때 한 번에 가는 최소 거리(유닛)
        private const float BottomY = -6f; // 이보다 아래로 떨어지면 물속으로 돌려보낸다(맵 바닥)

        private Rigidbody2D rb; // 헤엄, 도약, 퍼덕임 물리
        private CapsuleCollider2D body; // 맞는 판정과 땅을 밟는 충돌체
        private Transform visual; // 그림을 가진 자식. 뒤집기와 기울이기를 여기에 한다
        private SpriteRenderer sprite; // 색과 그리는 순서를 바꿀 그림
        private Color baseColor; // 원래 색
        private Vector3 visualScale; // 그림 크기를 맞춘 scale
        private Transform player; // 노리는 플레이어
        private Collider2D playerCollider; // 닿았는지 잴 플레이어 충돌체
        private PlayerHurt playerHurt; // 맞힐 때 부를 곳
        private readonly List<Collider2D> terrain = new List<Collider2D>(); // 도약 중에 뚫고 지나갈 지형
        private readonly Collider2D[] overlap = new Collider2D[8]; // 지형과 겹쳤는지 검사 결과 재사용 배열
        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8]; // 땅 검사 결과 재사용 배열
        private ContactFilter2D solidFilter; // 트리거를 거르는 조건

        private State state; // 지금 하는 일
        private float stateTime; // 지금 상태가 된 뒤 지난 시간(초)
        private float cooldown; // 다음 도약까지 남은 시간(초)
        private float nextFlop; // 다음 퍼덕임까지 남은 시간(초)
        private float sinceHit = 100f; // 마지막으로 맞은 뒤 지난 시간(초)
        private float hp; // 남은 체력
        private int facing = 1; // 그림이 보는 쪽(1 오른쪽, -1 왼쪽)
        private bool ignoringTerrain; // 지형을 뚫고 지나가는 중인지
        private Vector2 aimStart; // 조준을 시작한 자리
        private float swimTargetX; // 배회하며 지금 가는 x
        private float retargetLeft; // 방향을 바꾸기까지 남은 시간(초)
        private State hookedFrom; // 낚이기 직전 상태. 풀려나면 돌아간다
        private float hookedStateTime; // 낚이기 직전 상태가 된 뒤 지난 시간. 조준이 처음부터 다시 시작하지 않게
        private Vector2 hookedVelocity; // 낚이기 직전 속도. 풀려나면 같은 궤도로 날아가게
        private RigidbodyType2D hookedBodyType; // 낚이기 직전 물리 방식
        private float hookedRotation; // 낚이기 직전 기울기(도)
        private int hookedSorting; // 낚이기 직전 그리는 순서. 물속이었으면 물 뒤로 돌아간다
        private Vector2 hookPosition; // 낚인 자리
        private Vector2 struggleOffset; // 힘겨루기로 끌려온 거리. FishingCatch가 정한다

        private float SwimY => surfaceY - swimDepth;
        private bool CanBeHit => state == State.Leap || state == State.Ground;

        #region Awake - 준비
        /// <summary>
        /// 컴포넌트를 찾고 그림 크기와 충돌체를 그림에 맞춘다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: Inspector에서 그림만 바꿔 끼워도 길이와 판정이 그대로 맞게 실행할 때 계산한다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<CapsuleCollider2D>();
            sprite = GetComponentInChildren<SpriteRenderer>();
            visual = sprite != null && sprite.transform != transform ? sprite.transform : null;
            if (sprite != null) baseColor = sprite.color;
            if (visual != null) visualScale = visual.localScale; // 그림이 없어 FitToSprite가 건너뛰어도 0이 되지 않게
            solidFilter = new ContactFilter2D { useTriggers = false };

            rb.constraints = RigidbodyConstraints2D.FreezeRotation; // 기울기는 코드로 정한다. 부딪혀 마구 돌지 않게
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 빠르게 떨어지다 발판을 뚫지 않게
            FitToSprite();
        }
        #endregion

        #region Start - 플레이어 찾기와 지형 모으기
        /// <summary>
        /// 플레이어, 허수아비, 다른 괴물고기와는 몸끼리 부딪히지 않게 하고, 뚫고 지나갈 지형을 모은 뒤 물속에서 시작한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 몸이 부딪히면 꿰뚫지 못하고 플레이어를 밀어 버린다. 닿았는지는 거리로 따로 잰다.
        /// SpawnManager가 여러 마리를 만들므로 서로도 통과해야 한다. 나중에 태어난 쪽이 먼저 있던 쪽을 모두 무시하면 모든 짝이 처리된다.
        /// 지형 = 리지드바디가 없는 단단한 충돌체(발판, 벽). 레이어를 새로 만들지 않아도 된다.
        /// </summary>
        private void Start()
        {
            var controller = FindAnyObjectByType<PlayerController2D>();
            if (controller != null)
            {
                player = controller.transform;
                playerCollider = controller.GetComponent<Collider2D>();
                playerHurt = controller.GetComponent<PlayerHurt>();
                if (playerCollider != null) Physics2D.IgnoreCollision(body, playerCollider);
            }
            foreach (var c in FindObjectsByType<Collider2D>())
            {
                if (c.attachedRigidbody == null && !c.isTrigger) terrain.Add(c);
                else if (c != body && c.GetComponent<IHittable>() != null) Physics2D.IgnoreCollision(body, c); // 허수아비나 다른 괴물고기에 걸려 도약이 꺾이지 않게
            }
            EnterWater(rb.position.x);
        }
        #endregion

        #region FitToSprite - 그림에 크기 맞추기
        /// <summary>
        /// 그림을 bodyLength 길이로 키우고, 충돌체를 주둥이와 지느러미를 뺀 몸통 크기로 맞춘다. Awake가 호출한다.
        /// 이유: 그림마다 픽셀 크기가 달라도 게임 속 길이가 같아야 도약 거리와 판정이 그대로다.
        /// </summary>
        private void FitToSprite()
        {
            if (sprite == null || sprite.sprite == null || visual == null) return;
            Vector2 size = sprite.sprite.bounds.size; // scale 1일 때 그림 크기(유닛)
            Vector3 now = visual.localScale;
            float scale = bodyLength / Mathf.Max(0.01f, size.x * Mathf.Abs(now.x)); // 가로세로 비율은 그대로 두고 길이만 맞춘다
            visualScale = new Vector3(Mathf.Abs(now.x) * scale, Mathf.Abs(now.y) * scale, 1f);
            visual.localScale = visualScale;
            body.direction = CapsuleDirection2D.Horizontal;
            body.size = new Vector2(bodyLength * 0.8f, Mathf.Max(0.35f, size.y * visualScale.y * 0.45f)); // 주둥이 끝은 빼고, 등지느러미 높이도 빼고
            body.offset = Vector2.zero;
        }
        #endregion

        #region Update - 맞은 색
        /// <summary>
        /// 맞은 색을 원래대로 되돌린다. Unity가 매 프레임 호출한다.
        /// 이유: 색은 물리와 상관없어서 화면 프레임마다 부드럽게 바꾼다.
        /// </summary>
        private void Update()
        {
            sinceHit += Time.deltaTime;
            if (sprite == null || state == State.Dead) return;
            sprite.color = Color.Lerp(flashColor, baseColor, sinceHit / FlashTime);
        }
        #endregion

        #region FixedUpdate - 상태마다 움직이기
        /// <summary>
        /// 지금 상태의 움직임을 계산하고, 몸이 플레이어에 닿았는지 본다. Unity가 물리 틱마다 호출한다.
        /// 이유: 도약 궤적과 퍼덕임이 물리 속도로 움직이므로 물리 틱에 맞춰야 프레임이 달라도 같은 곳에 떨어진다.
        /// </summary>
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            stateTime += dt;
            switch (state)
            {
                case State.Swim: SwimStep(dt); break;
                case State.Aim: AimStep(); break;
                case State.Leap: LeapStep(); break;
                case State.Ground: GroundStep(dt); break;
                case State.Dead: DeadStep(); break;
                case State.Hooked: HookedStep(); break;
            }
            if (state == State.Leap || state == State.Ground) TouchPlayer();
        }
        #endregion

        #region SwimStep - 물속 배회
        /// <summary>
        /// 물속을 이리저리 배회하다가 공격 주기(attackInterval)가 되면 그 자리에서 조준을 시작한다. FixedUpdate가 호출한다.
        /// 이유: 공격 자리를 찾아 쫓아다니게 하면 헤엄이 플레이어보다 느려 공격을 못 하거나 목표가 흔들려 우왕좌왕한다.
        /// 어디서 솟든 Launch가 플레이어를 향해 날아가므로 자리는 상관없다.
        /// </summary>
        private void SwimStep(float dt)
        {
            cooldown -= dt;
            retargetLeft -= dt;
            if (retargetLeft <= 0f || Mathf.Abs(swimTargetX - rb.position.x) < 0.3f) // 다 왔거나 때가 되면 새 방향
            {
                retargetLeft = Random.Range(wanderTurnTime.x, wanderTurnTime.y);
                float x = rb.position.x;
                float dir = Random.value < 0.5f ? -1f : 1f;
                if (x + dir * MinWander > swimRangeX.y || x + dir * MinWander < swimRangeX.x) dir = -dir; // 벽 쪽이면 반대로
                swimTargetX = Mathf.Clamp(x + dir * Random.Range(MinWander, MinWander * 2.5f), swimRangeX.x, swimRangeX.y); // 가까우면 제자리에서 떠는 것처럼 보인다
            }
            Vector2 next = Vector2.MoveTowards(rb.position, new Vector2(swimTargetX, SwimY), wanderSpeed * dt);
            if (Mathf.Abs(swimTargetX - rb.position.x) > 0.3f) facing = swimTargetX > rb.position.x ? 1 : -1;
            rb.MovePosition(next);
            SetPose(0f);
            if (cooldown <= 0f && player != null) Enter(State.Aim);
        }
        #endregion

        #region AimStep - 물 표면에서 떨며 조준
        /// <summary>
        /// 물 표면 바로 아래로 떠오르며 플레이어 쪽으로 머리를 들고 떤다. 시간이 다 되면 도약한다. FixedUpdate가 호출한다.
        /// 이유: 아무 신호 없이 튀어나오면 피할 수 없다. 떨림이 보이면 점프로 피하거나 휘둘러 맞받아칠 준비를 할 수 있다.
        /// </summary>
        private void AimStep()
        {
            float t = Mathf.Clamp01(stateTime / aimTime);
            float shake = Mathf.Sin(stateTime * 70f) * 0.06f * t; // 점점 세게 떤다
            Vector2 pos = Vector2.Lerp(aimStart, new Vector2(aimStart.x, surfaceY - 0.35f), t * (2f - t));
            rb.MovePosition(pos + new Vector2(shake, 0f));
            if (player != null) facing = player.position.x >= pos.x ? 1 : -1;
            SetPose(Mathf.Lerp(0f, 40f, t));
            if (stateTime >= aimTime) Launch();
        }
        #endregion

        #region Launch - 도약
        /// <summary>
        /// 높이 솟아올라, 꼭대기를 지나 내려오는 길에 플레이어를 덮치도록 속도를 정한다. 가까우면 거의 수직으로, 멀면 큰 포물선으로 날아온다. AimStep이 호출한다.
        /// 이유: 위에서 내리꽂아야 극적이고, 오래 날아서 맞받아치기 쉽다. 덮친 뒤에는 그대로 발판을 뚫고 물로 들어간다.
        /// 계산: 꼭대기 높이 = 플레이어 + pounceHeight. 올라가는 속도 = √(2g x 올라갈 높이), 올라가는 시간 = 속도 / g,
        /// 내려오는 시간 = √(2 x 내려올 높이 / g). 가로 속도 = 가로 거리 / (두 시간의 합).
        /// </summary>
        private void Launch()
        {
            Vector2 from = rb.position;
            Vector2 target = player != null ? (Vector2)player.position : from + new Vector2(facing * 6f, 2f);
            float apexY = Mathf.Max(target.y, from.y + 1f) + pounceHeight;
            float vy = Mathf.Sqrt(2f * leapGravity * (apexY - from.y));
            float riseTime = vy / leapGravity;
            float fallTime = Mathf.Sqrt(2f * (apexY - target.y) / leapGravity);
            float vx = (target.x - from.x) / (riseTime + fallTime);
            Enter(State.Leap);
            rb.linearVelocity = new Vector2(vx, vy);
        }
        #endregion

        #region LeapStep - 날아가기
        /// <summary>
        /// 날아가는 방향으로 머리를 돌리고, 물로 떨어지면 다시 헤엄친다. FixedUpdate가 호출한다.
        /// 이유: 속도 방향으로 기울여야 솟구쳤다 꽂히는 모양이 난다.
        /// </summary>
        private void LeapStep()
        {
            Vector2 v = rb.linearVelocity;
            if (Mathf.Abs(v.x) > 0.1f) facing = v.x > 0f ? 1 : -1;
            SetPose(Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg);
            if (v.y < 0f && rb.position.y < surfaceY) BackToWater();
        }
        #endregion

        #region GroundStep - 땅에서 퍼덕이기
        /// <summary>
        /// 땅에 닿아 있으면 때때로 플레이어 쪽으로 튀고, 공중에서는 몸을 비튼다. 물에 빠지면 다시 헤엄친다. FixedUpdate가 호출한다.
        /// 맞아서 지형 속에 겹친 채 떨어졌다면 빠져나온 뒤에야 지형과 부딪히게 한다.
        /// 이유: 겹친 채로 충돌을 켜면 물리가 몸을 튕겨 내 엉뚱한 곳으로 날아간다.
        /// </summary>
        private void GroundStep(float dt)
        {
            if (ignoringTerrain && !OverlapsTerrain()) SetTerrainIgnored(false);
            if (rb.position.y < surfaceY - 0.3f || rb.position.y < BottomY)
            {
                BackToWater();
                return;
            }

            bool grounded = !ignoringTerrain && rb.linearVelocity.y <= 0.1f && OnGround();
            if (grounded)
            {
                rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 30f * dt), rb.linearVelocity.y); // 미끄러지지 않게
                SetPose(0f);
                nextFlop -= dt;
                if (nextFlop <= 0f) Flop();
            }
            else
            {
                SetPose(Mathf.Sin(stateTime * 22f) * 25f); // 공중에서 몸을 비튼다
            }
        }
        #endregion

        #region Flop - 한 번 튀기
        /// <summary>
        /// 플레이어 쪽으로(가끔 반대로) 튀어 오른다. GroundStep이 땅에 닿아 있을 때 호출한다.
        /// 이유: 걸어서 쫓으면 물고기 같지 않다. 튀는 간격과 방향을 조금씩 흔들어 박자를 읽기 어렵게 한다.
        /// </summary>
        private void Flop()
        {
            nextFlop = Random.Range(flopInterval.x, flopInterval.y);
            int dir = player != null && player.position.x < rb.position.x ? -1 : 1;
            if (Random.value < flopWrongWay) dir = -dir;
            facing = dir;
            rb.linearVelocity = new Vector2(dir * flopSpeed.x * Random.Range(0.7f, 1.2f), flopSpeed.y * Random.Range(0.8f, 1.1f));
        }
        #endregion

        #region DeadStep - 쓰러져 사라지기
        /// <summary>
        /// 줄어들며 흐려지다 오브젝트째 사라진다. FixedUpdate가 호출한다.
        /// 이유: 새로 나오는 것은 SpawnManager가 맡는다. 혼자 되살아나면 스폰 간격과 최대 수가 맞지 않는다.
        /// </summary>
        private void DeadStep()
        {
            float t = Mathf.Clamp01(stateTime / DieTime);
            if (visual != null)
            {
                float side = Mathf.Sign(visual.localScale.x); // 보던 쪽을 유지한다. visualScale에는 좌우 반전이 없다
                if (t < 1f) visual.localScale = new Vector3(visualScale.x * side, visualScale.y, 1f) * (1f - t);
            }
            if (sprite != null) sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
            if (stateTime >= DieTime) Destroy(gameObject);
        }
        #endregion

        #region IFishable - 낚이기
        public bool CanBeHooked => state != State.Dead && state != State.Hooked && state != State.Caught;
        public float FightStrength => fightStrength;
        public string DisplayName => "청새치";
        public bool PointsOutward => pointsOutward;
        public float HeadReach => bodyLength * (1f - gripPoint.x);

        /// <summary>
        /// 하던 상태와 속도, 기울기를 기억하고 그 자리에 멈춘다. FishingCatch가 빈 찌가 닿은 순간 호출한다.
        /// 이유: 실패하면 "원래 궤도대로" 이어 가야 하므로 날던 속도까지 그대로 보관한다. 물속에 있었어도 힘겨루기가 보이게 물 앞에 그린다.
        /// </summary>
        public void Hook()
        {
            hookedFrom = state;
            hookedStateTime = stateTime;
            hookedVelocity = rb.linearVelocity;
            hookedBodyType = rb.bodyType;
            hookedRotation = rb.rotation;
            hookedSorting = sprite != null ? sprite.sortingOrder : 0;
            hookPosition = rb.position;
            struggleOffset = Vector2.zero;
            state = State.Hooked;
            stateTime = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.linearVelocity = Vector2.zero;
            if (sprite != null) sprite.sortingOrder = 6;
        }

        /// <summary>
        /// 걸린 자리에서 offset만큼 옮겨진 곳에 있는다. FishingCatch가 힘겨루기 동안 매 프레임 호출한다.
        /// </summary>
        public void Struggle(Vector2 offset) => struggleOffset = offset;

        /// <summary>
        /// 걸린 자리로 돌아가 낚이기 직전 상태와 속도로 이어 간다. FishingCatch가 힘겨루기에 지면 호출한다.
        /// 이유: Enter를 거치면 타이머와 속도가 처음부터 다시 정해져 궤도가 바뀐다. 그래서 기억한 값을 그대로 되돌린다.
        /// </summary>
        public void Escape()
        {
            if (state != State.Hooked) return;
            state = hookedFrom;
            stateTime = hookedStateTime;
            rb.position = hookPosition;
            transform.position = hookPosition;
            rb.bodyType = hookedBodyType;
            rb.linearVelocity = hookedVelocity;
            rb.rotation = hookedRotation;
            if (sprite != null) sprite.sortingOrder = hookedSorting;
        }

        /// <summary>
        /// 몬스터로서의 동작(헤엄, 공격, 맞기, 물리)을 모두 멈추고 holder(찌)에 붙는다. 머리가 찌의 앞 방향을 보게 돌리고, 붙는 점(gripPoint)이 찌 가운데에 오게 옮긴다. FishingCatch가 낚시에 성공하면 호출한다.
        /// 이유: 찌는 크기가 작게 줄어 있으므로 그만큼 키워서 붙여야 원래 크기로 보인다. 이 컴포넌트도 끄므로 SpawnManager는 이 청새치를 계속 센다(놓으면 사라진다).
        /// </summary>
        public void BecomeWeapon(Transform holder, float forwardAngle)
        {
            state = State.Caught;
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
            body.enabled = false;
            transform.SetParent(holder, false);
            Vector3 parentScale = holder.lossyScale;
            transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)), 1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, -forwardAngle); // 찌는 앞 방향에 forwardAngle을 더해 돌므로 빼야 오른쪽(+X)이 앞이 된다
            // 붙는 점을 물고기 기준(오른쪽 = 머리)으로 구한 뒤, 그 점이 찌 자리에 오도록 물고기를 반대로 민다
            float middle = 0f; // 물고기 기준점에서 그림 가운데까지 거리. 그림의 기준점이 가운데가 아닐 때 보정한다
            if (sprite != null && sprite.sprite != null) middle = sprite.sprite.bounds.center.x * Mathf.Abs(visualScale.x) * (spriteFacesRight ? 1f : -1f);
            Vector3 grip = new Vector3(middle + bodyLength * (gripPoint.x - 0.5f), gripPoint.y, 0f);
            transform.localPosition = transform.localRotation * -Vector3.Scale(grip, transform.localScale);
            facing = 1;
            if (visual != null)
            {
                float flip = spriteFacesRight ? 1f : -1f; // 머리가 오른쪽(+X)을 보게
                visual.localScale = new Vector3(Mathf.Abs(visualScale.x) * flip, visualScale.y, 1f);
                visual.localRotation = Quaternion.identity;
            }
            if (sprite != null)
            {
                sprite.color = baseColor;
                var holderSprite = holder.GetComponent<SpriteRenderer>();
                sprite.sortingOrder = holderSprite != null ? holderSprite.sortingOrder : 11;
            }
            enabled = false;
        }
        #endregion

        #region HookedStep - 낚여서 버둥거리기
        /// <summary>
        /// 걸린 자리(+끌려온 거리)에 머물며 몸을 비튼다. FixedUpdate가 호출한다.
        /// 이유: 멈춰 있기만 하면 힘겨루기처럼 보이지 않는다. 점점 빨리 비틀어 버티는 느낌을 낸다.
        /// </summary>
        private void HookedStep()
        {
            rb.MovePosition(hookPosition + struggleOffset);
            float speed = 18f + Mathf.Min(stateTime, 3f) * 4f;
            rb.rotation = hookedRotation + Mathf.Sin(stateTime * speed) * struggleAngle;
        }
        #endregion

        #region TryHit - 맞기
        /// <summary>
        /// 물 밖에 있을 때만 맞는다. 체력이 damage만큼 줄고 launch 쪽으로 날아가 떨어진다. 체력이 다 떨어지면 쓰러진다. WeightHitter가 호출한다.
        /// 이유: 도약 중에 맞받아치면 떨어뜨려 땅에서 때릴 기회가 생긴다. 물속에서도 맞으면 위에서 휘두르기만 하면 되어 재미가 없다.
        /// </summary>
        public bool TryHit(Vector2 launch, float damage)
        {
            if (!CanBeHit || sinceHit < hitGap) return false;
            sinceHit = 0f;
            hp -= damage;
            if (state == State.Leap)
            {
                Enter(State.Ground);
                nextFlop = flopInterval.y; // 떨어진 뒤 잠깐 정신을 못 차린다
            }
            rb.linearVelocity = launch * knockScale;
            if (hp <= 0) Enter(State.Dead);
            return true;
        }
        #endregion

        #region TouchPlayer - 몸으로 들이받기
        /// <summary>
        /// 몸이 플레이어에 닿았으면 PlayerHurt로 밀어낸다. 도약 중이면 날아가는 방향으로, 땅에서는 바깥 위쪽으로. FixedUpdate가 호출한다.
        /// 이유: 몸끼리 충돌은 꺼 두었으므로 충돌체 사이 거리로 닿았는지 잰다.
        /// </summary>
        private void TouchPlayer()
        {
            if (playerHurt == null || playerCollider == null) return;
            if (body.Distance(playerCollider).distance > TouchDistance) return;
            Vector2 knock;
            if (state == State.Leap)
            {
                Vector2 dir = rb.linearVelocity.normalized;
                knock = new Vector2(dir.x, Mathf.Max(dir.y, 0.4f)).normalized * leapKnock;
            }
            else
            {
                float away = player.position.x >= rb.position.x ? 1f : -1f;
                knock = new Vector2(away * groundKnock.x, groundKnock.y);
            }
            playerHurt.TryHurt(knock);
        }
        #endregion

        #region Enter - 상태 바꾸기
        /// <summary>
        /// 새 상태에 맞게 물리 방식, 지형 충돌, 그리는 순서를 바꾼다. 상태를 바꾸는 모든 곳이 호출한다.
        /// 이유: 물속은 코드로 옮기고(Kinematic), 도약과 땅은 중력으로 움직인다(Dynamic). 물속에서는 물 그림 뒤에 그려 잠겨 보이게 한다.
        /// </summary>
        private void Enter(State next)
        {
            state = next;
            stateTime = 0f;
            bool underwater = next == State.Swim || next == State.Aim;
            rb.bodyType = underwater ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
            if (underwater) rb.linearVelocity = Vector2.zero;
            rb.gravityScale = next == State.Ground ? groundGravity / Mathf.Abs(Physics2D.gravity.y)
                : next == State.Dead ? 0f : leapGravity / Mathf.Abs(Physics2D.gravity.y);
            if (next == State.Dead) rb.linearVelocity *= 0.3f;
            body.enabled = next != State.Dead;
            SetTerrainIgnored(next != State.Ground || OverlapsTerrain());
            if (sprite != null) sprite.sortingOrder = underwater ? -2 : 6; // 물(-1) 뒤, 땅(0)과 허수아비(5) 앞
            if (next == State.Aim) aimStart = rb.position;
        }
        #endregion

        #region BackToWater - 물로 돌아가기
        /// <summary>
        /// 물속 헤엄으로 돌아가고 다음 도약까지 쉰다. 도약이 끝나거나 땅에서 물로 떨어지면 호출한다.
        /// 이유: 덮친 뒤 바로 다시 덮치면 피할 틈이 없다.
        /// </summary>
        private void BackToWater()
        {
            cooldown = Random.Range(attackInterval.x, attackInterval.y);
            retargetLeft = 0f; // 물에 들어가자마자 새 방향을 고른다
            Enter(State.Swim);
        }
        #endregion

        #region EnterWater - 물속에서 시작하기
        /// <summary>
        /// 체력을 채우고 x 위치의 물속에서 헤엄치기 시작한다. Start가 호출한다.
        /// 이유: SpawnManager는 대강의 자리만 정한다. 헤엄칠 깊이와 범위는 청새치가 알고 있으므로 여기서 맞춘다.
        /// </summary>
        private void EnterWater(float x)
        {
            hp = maxHealth;
            Vector2 pos = new Vector2(Mathf.Clamp(x, swimRangeX.x, swimRangeX.y), SwimY);
            rb.position = pos;
            transform.position = pos;
            BackToWater();
        }
        #endregion

        #region SetPose - 방향과 기울기
        /// <summary>
        /// 그림을 보는 쪽으로 뒤집고 angle도(위가 +)만큼 머리를 든다. 상태마다 매 물리 틱에 호출한다.
        /// 이유: 몸통(루트)을 돌려야 충돌체도 같이 기울어 꿰뚫는 판정이 그림과 맞는다. 뒤집기는 그림에만 한다.
        /// </summary>
        private void SetPose(float angle)
        {
            rb.rotation = angle * facing;
            if (visual == null) return;
            float flip = (facing > 0) == spriteFacesRight ? 1f : -1f;
            visual.localScale = new Vector3(Mathf.Abs(visual.localScale.x) * flip, visual.localScale.y, 1f);
        }
        #endregion

        #region 지형 검사
        /// <summary>
        /// 지형과 부딪히지 않게 하거나 다시 부딪히게 한다. Enter와 GroundStep이 호출한다.
        /// 이유: 도약할 때 발판 아래 물에서 발판을 뚫고 올라와야 하고, 떨어진 뒤에는 발판 위에 서야 한다.
        /// </summary>
        private void SetTerrainIgnored(bool ignore)
        {
            if (ignoringTerrain == ignore) return;
            ignoringTerrain = ignore;
            foreach (var c in terrain)
                if (c != null) Physics2D.IgnoreCollision(body, c, ignore);
        }

        /// <summary>
        /// 몸이 지형과 겹쳐 있는지. 겹친 채로 충돌을 켜지 않으려고 Enter와 GroundStep이 호출한다.
        /// </summary>
        private bool OverlapsTerrain()
        {
            int count = body.Overlap(solidFilter, overlap);
            for (int i = 0; i < count; i++)
                if (terrain.Contains(overlap[i])) return true;
            return false;
        }

        /// <summary>
        /// 발밑 GroundCheck 안에 위를 보는 지형이 있는지. GroundStep이 퍼덕일 때를 정하려고 호출한다.
        /// </summary>
        private bool OnGround()
        {
            int count = body.Cast(Vector2.down, solidFilter, groundHits, GroundCheck);
            for (int i = 0; i < count; i++)
                if (groundHits[i].normal.y > 0.6f && terrain.Contains(groundHits[i].collider)) return true;
            return false;
        }
        #endregion
    }
}
