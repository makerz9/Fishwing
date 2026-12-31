using System;
using Fishwing.Data;
using Fishwing.Item;
using Fishwing.Stages;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 좌우 이동과 가변 높이 점프.
    /// - 점프 키를 짧게 누르면 최대 높이의 1/4, 0.5초(maxHoldTime) 누르면 최대 높이.
    /// - 내려올 때는 약한 중력(fallGravityScale)을 써서 천천히 떨어진다. 최소 점프 높이와는 따로 조절된다.
    /// - 발판에서 떨어진 뒤 coyoteTime(0.08초) 동안은 점프 가능.
    /// - 대쉬(Dash)는 지금 이동 속도에 비례해 짧게 도약한다. 대쉬 스킬(DashSkill)이 부른다.
    /// - 움직이는 배(BoatFloat) 위에서는 배의 속도(floorVelocity)를 더해 배에 실려 간다.
    /// - 물에 빠지면(fallLimitY 아래) 시작 위치로 순간이동하지 않고 그 자리에서 튀어오른다(SplashUp). 체력을 깎는 것은 FellOut을 받은 PlayerCharacter가 한다.
    /// - 땅에 닿기 직전 jumpBufferTime 안에 누른 점프도 착지하면 바로 나간다.
    /// 물리는 FixedUpdate, 입력은 이벤트로 받고, Rigidbody2D 보간(Interpolate)으로 화면 떨림을 막는다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PlayerInputReader))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("이동")]
        [SerializeField] private float moveSpeed = 9.6f; // 최고 이동 속도(유닛/초)
        [Tooltip("달리는 속도(유닛/초). 캐릭터 데이터가 있으면 표의 runSpeed를 쓴다")]
        [SerializeField] private float runSpeed = 13f; // Running이 켜진 동안의 최고 속도
        [SerializeField] private float groundAcceleration = 96f; // 땅에서 최고 속도까지 빨라지는 정도
        [SerializeField] private float groundDeceleration = 120f; // 땅에서 키를 뗐을 때 멈추는 정도
        [SerializeField] private float airAcceleration = 60f; // 공중에서 방향을 바꾸거나 빨라지는 정도 (땅보다 둔하게)
        [SerializeField] private float airDeceleration = 36f; // 공중에서 키를 뗐을 때 느려지는 정도

        [Header("점프")]
        [Tooltip("키를 maxHoldTime 이상 눌렀을 때의 점프 높이(유닛)")]
        [SerializeField] private float maxJumpHeight = 3.2f; // 점프 높이의 기준값. 아래 점프 공식이 모두 이 값을 쓴다
        [Tooltip("이 시간만큼 누르면 최대 높이")]
        [SerializeField] private float maxHoldTime = 0.5f; // 점프 키를 누른 시간이 높이에 반영되는 한계(초)
        [Tooltip("짧게 눌렀을 때 높이 = 최대 높이 x 이 값 (0.25 = 1/4)")]
        [SerializeField, Range(0.1f, 1f)] private float minJumpHeightRatio = 0.25f; // 살짝 눌렀을 때의 낮은 점프 높이를 정한다
        [SerializeField] private float coyoteTime = 0.08f; // 발판 끝에서 조금 늦게 눌러도 점프되게 봐주는 시간(초)
        [SerializeField] private float jumpBufferTime = 0.1f; // 착지 직전에 미리 누른 점프를 기억해 주는 시간(초)
        [SerializeField] private float maxFallSpeed = 12.5f; // 낙하가 너무 빨라지지 않게 막는 최대 속도
        [Tooltip("내려올 때 중력 배율 (1 = 키를 누르고 올라갈 때와 같은 중력). 작을수록 천천히 떨어진다")]
        [SerializeField, Range(0.1f, 4f)] private float fallGravityScale = 1f; // 낙하 느낌을 점프 높이와 따로 조절한다

        [Header("바닥 체크")]
        [SerializeField] private LayerMask groundMask = ~0; // 바닥으로 인정할 레이어 (기본: 전부)
        [SerializeField] private float groundCheckDistance = 0.05f; // 발밑으로 이만큼까지 바닥을 찾는다(유닛)
        [SerializeField, Range(0f, 89f)] private float maxGroundAngle = 50f; // 이보다 가파른 면은 벽으로 보고 착지로 치지 않는다(도)

        [Header("낙사")]
        [Tooltip("이 높이보다 아래로 떨어지면 물에 빠진 것으로 보고 위로 튀어오른다")]
        [SerializeField] private float fallLimitY = -8f; // 물에 빠졌다고 볼 높이
        [Tooltip("물에 빠졌을 때 튀어오르는 높이(유닛). 물에 빠진 자리(Fall Limit Y)부터 잰다")]
        [SerializeField, Min(1f)] private float splashHeight = 9f; // 갑판은 약 4유닛 위에 있다. 넉넉히 넘어야 가장 느린 캐릭터도 맵 끝에서 배까지 갈 시간이 난다

        private Rigidbody2D rb; // 속도를 넣고 바닥을 검사할 물리 본체
        private Collider2D body; // 몸 충돌체. 발바닥 높이를 잴 때 쓴다
        private PlayerInputReader input; // 이동/점프 입력을 읽어 오는 곳
        private PlayerStats stats; // 캐릭터 데이터를 넣는 칸. 없거나 비어 있으면 위의 Inspector 값을 쓴다

        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8]; // 바닥 검사 결과를 담는 재사용 배열 (매번 새로 만들지 않으려고)
        private ContactFilter2D groundFilter; // 바닥 검사에서 트리거와 다른 레이어를 거르는 조건

        private Vector2 spawnPosition; // 리스폰할 때 돌아갈 위치
        private float coyoteTimer; // 남은 점프 유예시간
        private float jumpBufferTimer; // 미리 누른 점프가 유효한 남은 시간
        private float jumpHoldTimer; // 이번 점프에서 키를 누르고 있던 시간
        private bool isJumping; // 키를 누른 채 올라가는 중인지 (약한 중력을 쓸지 결정)
        private float knockbackTimer; // 맞고 밀려나는 남은 시간(초). 이 동안은 좌우 입력과 점프를 받지 않는다
        private Vector2 floorVelocity; // 딛고 선 땅이 움직이는 속도(유닛/초). 배 위가 아니면 0
        private bool splashing; // 물에서 튀어올라 아직 올라가는 중인지. 점프 키를 안 눌러도 끝까지 떠오르게 할 때 쓴다
        private bool dashing; // 대쉬 중인지. 끝나는 순간 속도를 평소 이동 속도로 되돌릴 때 쓴다

        private PlayerData Data => PlayerStats.Read(stats); // 지금 캐릭터 데이터. 없으면 null
        private float MoveSpeed => (Running ? (Data != null ? Data.RunSpeed : runSpeed) : (Data != null ? Data.MoveSpeed : moveSpeed)) + ItemBag.Bonus(ItemStat.MoveSpeed); // 마지막에 상점에서 산 아이템을 더한다. 달리면 달리는 속도, 아니면 걷는 속도. 매번 읽어서 플레이 중에 캐릭터를 바꿔도 바로 적용된다
        private float JumpHeight => (Data != null ? Data.JumpPower * maxHoldTime * 0.5f : maxJumpHeight) + ItemBag.Bonus(ItemStat.JumpPower); // 마지막에 상점에서 산 아이템(유닛)을 더한다. jumpPower는 뛰는 순간의 속도(v0)라서 아래 공식 v0 = 2H/T를 뒤집어 높이로 바꾼다. 12.8이면 3.2

        // 점프 공식 (H = 최대 높이, T = maxHoldTime, r = minJumpHeightRatio)
        // 누르는 동안 중력 gH = 2H/T^2, 초기 속도 v0 = 2H/T  -> T초에 꼭대기 H 도달
        // 올라가다 뗀 뒤 중력 gR = 2H/(r*T^2)                -> 바로 떼면 높이 r*H
        // 낙하 중력 = Inspector 높이로 구한 gH x fallGravityScale (최소 점프 높이 r이나 캐릭터를 바꿔도 낙하 속도는 그대로)
        private float JumpVelocity => 2f * JumpHeight / maxHoldTime; // 점프 순간 위로 주는 속도
        private float HoldGravity => 2f * JumpHeight / (maxHoldTime * maxHoldTime); // 키를 누르고 올라가는 동안의 중력
        private float ReleaseGravity => 2f * JumpHeight / (minJumpHeightRatio * maxHoldTime * maxHoldTime); // 올라가다 키를 뗐을 때의 중력
        private float FallGravity => 2f * maxJumpHeight / (maxHoldTime * maxHoldTime) * fallGravityScale; // 내려올 때의 중력. 캐릭터의 점프 높이를 쓰면 낮게 뛰는 캐릭터가 둥둥 떠서 내려온다

        private const float MaxRise = 0.3f; // 딛고 선 땅보다 이만큼(유닛/초) 넘게 빨리 올라가면 점프한 것으로 본다. 배가 떠오르는 빠르기는 조금씩 변해서 0으로 두면 착지가 깜빡인다

        public bool Running { get; set; } // 달리는 중인지. SP가 있는지 아는 PlayerCharacter가 켜고 끈다. 여기서는 속도만 바꾼다
        public bool IsGrounded { get; private set; } // 땅에 서 있는지. CameraFollow2D가 상하 스크롤 기준을 정할 때 쓴다
        public int FacingDirection { get; private set; } = 1; // 바라보는 방향(1 오른쪽, -1 왼쪽). CameraFollow2D가 앞쪽을 보여줄 때 쓴다
        public Vector2 Velocity => rb.linearVelocity; // 현재 속도를 밖에서 읽는 용도 (아직 쓰는 곳 없음)

        public event Action Jumped; // 점프한 순간 알림. 효과음/애니메이션 연결용 (아직 구독하는 곳 없음)
        public event Action FellOut; // 물에 빠져 튀어오른 순간 알림. PlayerCharacter가 체력을 깎고, FishingCatch가 힘겨루기를 끝낸다
        public event Action Respawned; // 리스폰 알림. CameraFollow2D가 구독해 카메라를 바로 옮긴다

        #region Awake - 컴포넌트와 물리 설정 준비
        /// <summary>
        /// 필요한 컴포넌트를 찾고 물리 설정과 시작 위치를 준비한다.
        /// Unity가 시작할 때 한 번 호출한다. 중력은 FixedUpdate에서 직접 계산하므로 Rigidbody2D 중력은 끈다.
        /// 이유: 엔진 중력은 하나뿐이라 올라갈 때/키를 뗐을 때/내려올 때 중력을 다르게 줄 수 없어서 끄고 직접 계산한다.
        /// 보간(Interpolate)은 물리 틱과 화면 프레임이 어긋나 떨려 보이는 것을, Continuous 충돌은 빠르게 움직일 때 얇은 발판을 뚫는 것을 막는다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            body = GetComponent<Collider2D>();
            input = GetComponent<PlayerInputReader>();
            stats = GetComponent<PlayerStats>();

            rb.gravityScale = 0f; // 중력은 직접 계산
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(groundMask);

            spawnPosition = rb.position;
        }
        #endregion

        #region OnEnable - 점프 입력 구독
        /// <summary>
        /// 점프 입력을 받기 시작한다. PlayerInputReader.JumpPressed 이벤트에 OnJumpPressed를 연결한다.
        /// 이유: 매 프레임 키를 검사하지 않고 이벤트로 받아야 물리 틱 사이에 짧게 누른 입력도 놓치지 않는다.
        /// </summary>
        private void OnEnable() => input.JumpPressed += OnJumpPressed;
        #endregion

        #region OnDisable - 점프 입력 구독 해제
        /// <summary>
        /// 꺼질 때 PlayerInputReader.JumpPressed 연결을 풀어, 꺼진 뒤에 호출되는 것을 막는다.
        /// 이유: OnEnable과 짝을 맞춰야 껐다 켤 때 같은 함수가 두 번 연결되지 않는다.
        /// </summary>
        private void OnDisable() => input.JumpPressed -= OnJumpPressed;
        #endregion

        #region OnJumpPressed - 점프 입력 기억
        /// <summary>
        /// 점프 키를 누른 순간을 기억해 둔다. PlayerInputReader.JumpPressed 이벤트에서 호출된다.
        /// 실제 점프는 물리 타이밍에 맞춰 FixedUpdate가 실행한다.
        /// 이유: 바로 점프하지 않고 시간을 저장하면, 착지 직전에 조금 일찍 누른 점프도 착지하자마자 나간다.
        /// </summary>
        private void OnJumpPressed() => jumpBufferTimer = jumpBufferTime;
        #endregion

        #region FixedUpdate - 이동/점프/중력 계산
        /// <summary>
        /// 이동, 점프, 중력을 계산해 Rigidbody2D 속도에 넣는다. Unity가 물리 틱마다 호출한다.
        /// 입력은 PlayerInputReader(MoveX, JumpHeld)에서 읽고, 착지는 UpdateGrounded로 확인하며, 물에 빠지면 SplashUp을 부른다.
        /// 이유: 물리는 일정한 간격으로 도는 FixedUpdate에서 처리해야 프레임 속도가 달라도 점프 높이와 이동 거리가 같다.
        /// 배 위에서는 배의 속도를 목표 속도와 점프 속도에 더한다. 이유: 더하지 않으면 배만 옆으로 빠져나가고, 배가 내려갈 때와 올라갈 때 점프 높이가 달라진다.
        /// 속도를 한 번에 바꾸지 않고 MoveTowards로 조금씩 바꿔 출발과 정지가 자연스럽다.
        /// </summary>
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 v = rb.linearVelocity;

            UpdateGrounded(v);
            coyoteTimer = IsGrounded ? coyoteTime : coyoteTimer - dt;
            jumpBufferTimer -= dt;

            // 좌우 이동
            float moveX = input.MoveX;
            if (moveX > 0.01f) FacingDirection = 1;
            else if (moveX < -0.01f) FacingDirection = -1;

            float targetX = moveX * MoveSpeed;
            bool accelerating = Mathf.Abs(targetX) > 0.01f;
            float accel = IsGrounded
                ? (accelerating ? groundAcceleration : groundDeceleration)
                : (accelerating ? airAcceleration : airDeceleration);
            bool knocked = knockbackTimer > 0f; // 맞고 밀려나는 중(대쉬 중에도 켜진다)
            if (dashing && !knocked)
            {
                dashing = false;
                v.x = Mathf.Clamp(v.x, -MoveSpeed, MoveSpeed); // 그대로 두면 빠른 캐릭터일수록 대쉬가 끝난 뒤 한참 미끄러진다
            }
            knockbackTimer -= dt;
            if (!knocked) v.x = Mathf.MoveTowards(v.x, targetX + floorVelocity.x, accel * dt);

            // 점프 시작 (코요테 타임 + 입력 버퍼)
            if (!knocked && jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                v.y = JumpVelocity + floorVelocity.y;
                isJumping = true;
                jumpHoldTimer = 0f;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                IsGrounded = false;
                Jumped?.Invoke();
            }

            // 중력: 키를 누르고 올라가는 동안(최대 maxHoldTime)은 약하게, 올라가다 떼면 강하게, 낙하 중에는 따로 정한 값
            float gravity;
            if (isJumping && input.JumpHeld && jumpHoldTimer < maxHoldTime && v.y > 0f)
            {
                gravity = HoldGravity;
                jumpHoldTimer += dt;
            }
            else
            {
                isJumping = false;
                if (v.y <= 0f) splashing = false; // 꼭대기를 지났다
                gravity = v.y > 0f && !knocked && !splashing ? ReleaseGravity : FallGravity; // 밀려 뜨거나 물에서 튀어오를 때는 낙하 중력으로 해야 떠 보인다
            }

            v.y = Mathf.Max(v.y - gravity * dt, -maxFallSpeed);
            rb.linearVelocity = v;

            if (rb.position.y < fallLimitY && v.y <= 0f) SplashUp(); // 이미 튀어오르는 중이면 다시 부르지 않는다
        }
        #endregion

        #region SplashUp - 물에 빠지면 튀어오르기
        /// <summary>
        /// 물에 빠진 자리에서 splashHeight 높이까지 튀어오르고 FellOut을 알린다. fallLimitY 아래로 떨어지면 FixedUpdate가 호출한다.
        /// 속도 공식 v = √(2 x 중력 x 높이). 이유: 속도를 직접 적으면 중력(fallGravityScale)을 바꿀 때마다 높이가 달라진다. 높이를 정하고 속도를 구하면 늘 같은 높이까지 오른다.
        /// Knockback을 쓰지 않은 이유: Knockback은 잠깐 좌우 입력을 막는데, 여기서는 떠오르는 동안 배 쪽으로 움직일 수 있어야 한다.
        /// 알림을 마지막에 보내는 이유: 체력이 0이 되어 Respawn이 불리면 그쪽이 정한 위치와 속도가 남아야 한다.
        /// </summary>
        private void SplashUp()
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Sqrt(2f * FallGravity * splashHeight));
            splashing = true;
            isJumping = false;
            knockbackTimer = 0f; // 맞고 빠졌어도 바로 조작할 수 있게
            FellOut?.Invoke();
        }
        #endregion

        #region UpdateGrounded - 착지 판정
        /// <summary>
        /// 발밑을 검사해 IsGrounded를 갱신한다. FixedUpdate가 맨 먼저 호출한다.
        /// 결과는 점프 가능 여부와 가속도 선택, CameraFollow2D의 상하 스크롤 기준에 쓰인다.
        /// 이유: 충돌 이벤트 대신 콜라이더 모양 그대로 아래로 검사(Cast)해야 발판 모서리에 걸쳐 서도 착지로 인정된다.
        /// 면의 기울기도 확인해 벽을 바닥으로 착각하지 않게 한다.
        /// 올라가는 중인지는 땅의 속도를 빼고 본다. 이유: 떠오르는 배에 서 있으면 몸도 위로 움직여서, 그대로 보면 점프한 줄 알고 다시 뛸 수 없다.
        /// 아래에서 뛰어 올라가는 발판(PlatformEffector2D)은 발이 윗면보다 위에 있을 때만 바닥으로 친다. 이유: 뚫고 올라가는 중에 멈칫하면 그 안에서 한 번 더 점프할 수 있다.
        /// </summary>
        private void UpdateGrounded(Vector2 velocity)
        {
            IsGrounded = false;
            floorVelocity = Vector2.zero;

            float minNormalY = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad);
            float feet = body.bounds.min.y; // 발바닥 높이
            int count = rb.Cast(Vector2.down, groundFilter, groundHits, groundCheckDistance);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = groundHits[i].collider; // 발밑에 있는 것
                if (other.usedByEffector && other.bounds.max.y > feet + groundCheckDistance) continue; // 아직 발판 속이다
                Vector2 floor = BoatFloat.VelocityOf(other); // 이 땅이 움직이는 속도
                if (velocity.y - floor.y > MaxRise) continue; // 올라가는 중에는 착지 판정 안 함 (이중 점프 방지)
                if (groundHits[i].normal.y >= minNormalY)
                {
                    floorVelocity = floor;
                    IsGrounded = true;
                    return;
                }
            }
        }
        #endregion

        #region Respawn - 시작 위치로 되돌리기
        /// <summary>
        /// 시작 위치로 되돌리고 속도와 점프 상태를 초기화한다. 맵을 불러온 StageLoader와, 게임오버 씬을 열 수 없을 때 PlayerCharacter가 호출한다. 물에 빠졌을 때는 SplashUp이 대신한다.
        /// 끝나면 Respawned 이벤트를 보내고, CameraFollow2D가 이를 받아 카메라를 바로 옮긴다.
        /// 이유: rb.position만 바꾸면 화면 위치(transform)는 다음 물리 틱에야 바뀌므로, 둘 다 옮겨 카메라가 옛 위치로 가지 않게 한다.
        /// </summary>
        public void Respawn()
        {
            rb.position = spawnPosition;
            transform.position = spawnPosition;
            rb.linearVelocity = Vector2.zero;
            isJumping = false;
            splashing = false;
            knockbackTimer = 0f;
            dashing = false;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            Respawned?.Invoke();
        }
        #endregion

        #region Knockback - 맞고 밀려나기
        /// <summary>
        /// velocity로 튕겨 나가고 time초 동안 좌우 입력과 점프를 받지 않는다. 괴물고기에게 맞으면 PlayerHurt가 호출한다.
        /// 이유: 속도만 바꾸면 다음 물리 틱에 이동 입력이 바로 되돌려 밀려난 것이 보이지 않는다.
        /// </summary>
        public void Knockback(Vector2 velocity, float time)
        {
            rb.linearVelocity = velocity;
            knockbackTimer = time;
            dashing = false; // 대쉬하다 맞으면 밀려나는 쪽이 이긴다
            isJumping = false;
            splashing = false; // 튀어오르다 맞거나 대쉬하면 새 속도를 따른다
            IsGrounded = false;
            coyoteTimer = 0f;
        }
        #endregion

        #region Leap - 짧게 날아가기
        /// <summary>
        /// velocity로 time초 동안 날아간다. 날치를 들고 휘두르면 FishTraits가 호출한다.
        /// 이유: "속도를 바로 정하고 잠깐 입력을 막는" 것은 밀려나기와 똑같아서 Knockback을 그대로 쓴다. 맞은 것이 아니므로 부르는 쪽에서 구분되게 이름만 나눴다.
        /// </summary>
        public void Leap(Vector2 velocity, float time) => Knockback(velocity, time);
        #endregion

        #region CanDash / Dash - 대쉬
        /// <summary>
        /// 지금 대쉬할 수 있는지. 맞고 밀려나거나 이미 대쉬 중이면 안 된다. DashSkill이 SP를 쓰기 전에 확인한다.
        /// </summary>
        public bool CanDash => knockbackTimer <= 0f;

        /// <summary>
        /// 이동 방향으로 time초 동안 빠르게 도약한다. 이동 키를 누르지 않았으면 바라보는 쪽으로 간다. DashSkill이 호출한다.
        /// 속도 = 이동 속도(MoveSpeed) x power + 지금 그쪽으로 움직이던 속도. hop은 살짝 떠오르는 속도다.
        /// 두 값을 더하는 이유: 이동 속도가 빠른 캐릭터일수록 멀리 가고, 같은 캐릭터라도 서 있을 때보다 달리던 중에 더 멀리 간다.
        /// 지금 속도를 MoveSpeed까지만 더하는 이유: 날치의 비행처럼 이미 빠르게 날아가던 속도까지 더하면 화면 밖으로 튀어 나간다.
        /// 잠깐 입력을 막는 것은 밀려나기와 같아서 Knockback을 그대로 쓴다.
        /// </summary>
        public void Dash(float power, float hop, float time)
        {
            float dir = Mathf.Abs(input.MoveX) > 0.01f ? Mathf.Sign(input.MoveX) : FacingDirection; // 도약할 쪽
            float moving = Mathf.Clamp(rb.linearVelocity.x * dir, 0f, MoveSpeed); // 그쪽으로 이미 움직이던 속도. 반대로 가던 중이면 0
            Knockback(new Vector2(dir * (MoveSpeed * power + moving), hop), time);
            FacingDirection = dir > 0f ? 1 : -1;
            dashing = true; // Knockback이 꺼 두므로 그 뒤에 켠다
        }
        #endregion

        #region SetSpawnPosition - 리스폰 위치 변경
        /// <summary>
        /// 리스폰 위치를 바꾼다. 체크포인트처럼 외부에서 부르는 용도이고, 다음 Respawn부터 적용된다. (아직 호출하는 곳 없음)
        /// 이유: 위치 값을 직접 공개하지 않고 함수로만 바꾸게 해서, 어디서 바꾸는지 찾기 쉽게 한다.
        /// </summary>
        public void SetSpawnPosition(Vector2 position) => spawnPosition = position;
        #endregion
    }
}
