using System.Collections.Generic;
using Fishwing.Combat;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 괴물고기 청새치. 물속에서 플레이어와 먼 자리로 헤엄쳐 가 조준하고, 높이 튀어 올라 위에서 플레이어를 덮친 뒤 그대로 물로 들어간다.
    /// 튀어 오른 동안 찌에 맞으면 떨어져서 땅 위에서 퍼덕이며 플레이어 쪽으로 튀어 다닌다. 물에 빠지면 다시 물속으로 돌아간다.
    /// 물속에서는 맞지 않는다. 몸이 닿으면 플레이어가 맞는다(PlayerHurt). 체력이 다 떨어지면 사라졌다가 물속에서 다시 나온다.
    /// 그림은 자식 Visual의 SpriteRenderer에 넣는다. 크기와 충돌체는 시작할 때 그림에 맞춰 정한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public class MarlinEnemy : MonoBehaviour, IHittable
    {
        private enum State { Swim, Aim, Leap, Ground, Dead }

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
        [SerializeField] private float swimSpeed = 7f; // 걷는 플레이어(9.6)보다 조금 느리게. 따돌릴 수도 있게

        [Header("조준과 도약")]
        [Tooltip("도약을 시작하는, 플레이어와의 최소 가로 거리(유닛). 이보다 가까우면 바로 밑에서 솟아 거의 수직으로 떨어진다")]
        [SerializeField] private float pounceMinDistance = 2f; // 가까이 있어도 바로 덮치게. 0이면 발밑에서 솟아 머리 위로 떨어진다
        [Tooltip("플레이어가 이 가로 거리(유닛) 안이면 그 자리(발판 밑이어도)에서 바로 솟아 덮친다. 밖이면 발판 바깥 물로 가서 멀리서 덮친다")]
        [SerializeField] private float closeRange = 6f; // 화면 가로(19.2)의 3분의 1쯤
        [Tooltip("쉬는 시간이 끝나고 이 시간(초)이 지나도 자리를 못 잡으면 있는 자리에서 바로 덮친다")]
        [SerializeField] private float maxChaseTime = 1.5f; // 헤엄(7)이 플레이어(9.6)보다 느려 자리를 영영 못 잡을 수 있다
        [Tooltip("켜면 위에 발판이 없는 물에서만 솟아오른다. 끄면 발판 밑에서도 뚫고 나온다")]
        [SerializeField] private bool launchOutsidePlatform = true;
        [Tooltip("물 표면에 올라와 떨면서 조준하는 시간(초). 플레이어가 피할 신호")]
        [SerializeField] private float aimTime = 0.55f;
        [Tooltip("도약 사이 쉬는 시간(초) (최소, 최대)")]
        [SerializeField] private Vector2 leapCooldown = new Vector2(1.2f, 2.4f);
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
        [SerializeField] private int maxHp = 3;
        [Tooltip("한 번 맞은 뒤 다시 맞을 때까지 시간(초)")]
        [SerializeField] private float hitGap = 0.2f; // HitDummy와 같게
        [Tooltip("맞아서 떨어질 때 받은 힘에 곱하는 값")]
        [SerializeField] private float knockScale = 0.8f; // 허수아비보다 무거워 덜 날아가게
        [Tooltip("도약에 꿰뚫린 플레이어가 밀려나는 속도(유닛/초)")]
        [SerializeField] private float leapKnock = 12f;
        [Tooltip("땅에서 부딪힌 플레이어가 밀려나는 속도 (가로, 세로)(유닛/초)")]
        [SerializeField] private Vector2 groundKnock = new Vector2(8f, 6f);
        [Tooltip("쓰러진 뒤 물속에서 다시 나오기까지 시간(초)")]
        [SerializeField] private float respawnDelay = 3f;
        [SerializeField] private Color flashColor = new Color(1f, 0.55f, 0.55f); // 맞은 순간 색

        private const float FlashTime = 0.12f; // 맞은 색이 남는 시간(초)
        private const float DieTime = 0.35f; // 쓰러져 사라지는 시간(초)
        private const float GroundCheck = 0.08f; // 발밑으로 이만큼까지 땅을 찾는다(유닛)
        private const float TouchDistance = 0.05f; // 플레이어와 이보다 가까우면 닿은 것(유닛)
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
        private int hp; // 남은 체력
        private int side = 1; // 플레이어의 어느 쪽에서 도약할지(1 오른쪽, -1 왼쪽)
        private int facing = 1; // 그림이 보는 쪽(1 오른쪽, -1 왼쪽)
        private bool ignoringTerrain; // 지형을 뚫고 지나가는 중인지
        private Vector2 aimStart; // 조준을 시작한 자리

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
        /// 플레이어와 허수아비와는 몸끼리 부딪히지 않게 하고, 뚫고 지나갈 지형을 모은 뒤 물속에서 시작한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 몸이 부딪히면 꿰뚫지 못하고 플레이어를 밀어 버린다. 닿았는지는 거리로 따로 잰다.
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
                else if (c.GetComponent<HitDummy>() != null) Physics2D.IgnoreCollision(body, c); // 허수아비에 걸려 도약이 꺾이지 않게
            }
            Respawn(rb.position.x);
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
            }
            if (state == State.Leap || state == State.Ground) TouchPlayer();
        }
        #endregion

        #region SwimStep - 물속에서 자리 잡기
        /// <summary>
        /// 가까운 솟아오를 자리(LaunchX)로 헤엄쳐 가고, 쉬는 시간이 끝났으면 조준을 시작한다. FixedUpdate가 호출한다.
        /// 플레이어가 closeRange 안이면 자리를 찾지 않고 그 자리에서 바로 솟는다. maxChaseTime이 지나도 마찬가지.
        /// 이유: 헤엄(7)이 플레이어(9.6)보다 느려서 정해진 자리를 맞추게 하면 플레이어가 움직이는 동안 공격하지 못한다.
        /// </summary>
        private void SwimStep(float dt)
        {
            cooldown -= dt;
            if (player == null) return;
            float targetX = LaunchX(player.position.x);
            Vector2 next = Vector2.MoveTowards(rb.position, new Vector2(targetX, SwimY), swimSpeed * dt);
            if (Mathf.Abs(next.x - rb.position.x) > 0.001f) facing = next.x > rb.position.x ? 1 : -1;
            rb.MovePosition(next);
            SetPose(0f);

            float dx = Mathf.Abs(next.x - player.position.x); // 플레이어와의 가로 거리
            bool closeReady = dx >= pounceMinDistance && dx < closeRange; // 가까우면 그 자리(발판 밑이어도)에서 바로 덮친다
            bool farReady = Mathf.Abs(next.x - targetX) < 1f; // 멀면 발판 바깥 자리에 닿자마자 덮친다
            bool waitedTooLong = cooldown < -maxChaseTime && dx >= pounceMinDistance;
            if (cooldown <= 0f && Mathf.Abs(next.y - SwimY) < 0.3f && (closeReady || farReady || waitedTooLong)) Enter(State.Aim);
        }
        #endregion

        #region LaunchX - 솟아오를 자리 고르기
        /// <summary>
        /// 플레이어 양옆에서 pounceMinDistance 이상 떨어지고 위에 발판이 없는 물 위 x를 하나씩 찾아, 지금 청새치와 가까운 쪽을 고른다. SwimStep이 호출한다.
        /// 이유: 멀리 헤엄쳐 간 뒤에야 공격하면 어색하다. 가까운 물에서 바로 솟아야 쉬지 않고 덤빈다.
        /// 발판 밑에서 뚫고 나오면 어디서 올지 안 보이므로 발판 끝 바깥까지는 간다(launchOutsidePlatform).
        /// </summary>
        private float LaunchX(float px)
        {
            float best = Mathf.Clamp(px, swimRangeX.x, swimRangeX.y); // 양쪽 다 없으면 발판 밑에서라도
            float bestGap = float.MaxValue;
            for (int dir = -1; dir <= 1; dir += 2)
            {
                float x = px + dir * pounceMinDistance;
                while (launchOutsidePlatform && IsCovered(x) && x >= swimRangeX.x && x <= swimRangeX.y)
                    x += dir * 0.5f; // 발판 끝을 지날 때까지 바깥으로
                if (x < swimRangeX.x || x > swimRangeX.y) continue; // 이쪽은 벽까지 빈 물이 없다
                float gap = Mathf.Abs(x - rb.position.x);
                if (gap < bestGap)
                {
                    bestGap = gap;
                    best = x;
                }
            }
            return best;
        }

        /// <summary>
        /// x 바로 위(물 표면에서 5유닛 안)에 지형이 덮여 있는지. LaunchX가 호출한다.
        /// </summary>
        private bool IsCovered(float x)
        {
            foreach (var c in terrain)
            {
                if (c == null) continue;
                Bounds b = c.bounds;
                bool above = b.min.y > surfaceY - 0.5f && b.min.y < surfaceY + 5f; // 물에 닿거나 물 바로 위에 있는 것만
                if (above && x > b.min.x - 0.5f && x < b.max.x + 0.5f) return true; // 몸 반쯤 여유
            }
            return false;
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
            Vector2 target = player != null ? (Vector2)player.position : from + new Vector2(facing * closeRange, 2f);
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
        /// 줄어들며 흐려지다 숨고, respawnDelay가 지나면 물속에서 다시 나온다. FixedUpdate가 호출한다.
        /// 이유: 아직 적 스폰 웨이브가 없어서, 계속 시험해 볼 수 있게 혼자 다시 나온다.
        /// </summary>
        private void DeadStep()
        {
            float t = Mathf.Clamp01(stateTime / DieTime);
            if (visual != null) visual.localScale = visualScale * (1f - t);
            if (sprite != null) sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
            if (stateTime >= DieTime + respawnDelay)
                Respawn(Random.Range(swimRangeX.x, swimRangeX.y));
        }
        #endregion

        #region TryHit - 맞기
        /// <summary>
        /// 물 밖에 있을 때만 맞는다. 체력이 줄고 launch 쪽으로 날아가 떨어진다. 체력이 다 떨어지면 쓰러진다. WeightHitter가 호출한다.
        /// 이유: 도약 중에 맞받아치면 떨어뜨려 땅에서 때릴 기회가 생긴다. 물속에서도 맞으면 위에서 휘두르기만 하면 되어 재미가 없다.
        /// </summary>
        public bool TryHit(Vector2 launch)
        {
            if (!CanBeHit || sinceHit < hitGap) return false;
            sinceHit = 0f;
            hp--;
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
        /// 이유: 들어간 쪽에서 다음 도약을 해야 계속 같은 방향에서만 오지 않는다.
        /// </summary>
        private void BackToWater()
        {
            if (player != null) side = rb.position.x >= player.position.x ? 1 : -1;
            cooldown = Random.Range(leapCooldown.x, leapCooldown.y);
            Enter(State.Swim);
        }
        #endregion

        #region Respawn - 물속에서 다시 나오기
        /// <summary>
        /// 체력을 채우고 x 위치의 물속에서 헤엄치기부터 다시 시작한다. Start와 DeadStep이 호출한다.
        /// 이유: 쓰러질 때 바꾼 크기와 색을 되돌려야 다음 판이 처음과 같다.
        /// </summary>
        private void Respawn(float x)
        {
            hp = maxHp;
            if (visual != null) visual.localScale = visualScale;
            if (sprite != null) sprite.color = baseColor;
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
