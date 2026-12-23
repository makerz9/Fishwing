using System;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 좌우 이동과 가변 높이 점프.
    /// - 점프 키를 짧게 누르면 최대 높이의 1/4, 0.5초(maxHoldTime) 누르면 최대 높이.
    /// - 내려올 때는 약한 중력(fallGravityScale)을 써서 천천히 떨어진다. 최소 점프 높이와는 따로 조절된다.
    /// - 발판에서 떨어진 뒤 coyoteTime(0.05초) 동안은 점프 가능.
    /// - 땅에 닿기 직전 jumpBufferTime 안에 누른 점프도 착지하면 바로 나간다.
    /// 물리는 FixedUpdate, 입력은 이벤트로 받고, Rigidbody2D 보간(Interpolate)으로 화면 떨림을 막는다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(PlayerInputReader))]
    public class PlayerController2D : MonoBehaviour
    {
        [Header("이동")]
        [SerializeField] private float moveSpeed = 9.6f;
        [SerializeField] private float groundAcceleration = 96f;
        [SerializeField] private float groundDeceleration = 120f;
        [SerializeField] private float airAcceleration = 60f;
        [SerializeField] private float airDeceleration = 36f;

        [Header("점프")]
        [Tooltip("키를 maxHoldTime 이상 눌렀을 때의 점프 높이(유닛)")]
        [SerializeField] private float maxJumpHeight = 3.2f;
        [Tooltip("이 시간만큼 누르면 최대 높이")]
        [SerializeField] private float maxHoldTime = 0.5f;
        [Tooltip("짧게 눌렀을 때 높이 = 최대 높이 x 이 값 (0.25 = 1/4)")]
        [SerializeField, Range(0.1f, 1f)] private float minJumpHeightRatio = 0.25f;
        [SerializeField] private float coyoteTime = 0.05f;
        [SerializeField] private float jumpBufferTime = 0.1f;
        [SerializeField] private float maxFallSpeed = 12.5f;
        [Tooltip("내려올 때 중력 배율 (1 = 키를 누르고 올라갈 때와 같은 중력). 작을수록 천천히 떨어진다")]
        [SerializeField, Range(0.1f, 4f)] private float fallGravityScale = 1f;

        [Header("바닥 체크")]
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private float groundCheckDistance = 0.05f;
        [SerializeField, Range(0f, 89f)] private float maxGroundAngle = 50f;

        [Header("낙사")]
        [Tooltip("이 높이보다 아래로 떨어지면 시작 위치로 돌아간다")]
        [SerializeField] private float fallLimitY = -8f;

        private Rigidbody2D rb;
        private PlayerInputReader input;

        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private ContactFilter2D groundFilter;

        private Vector2 spawnPosition;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private float jumpHoldTimer;
        private bool isJumping;

        // 점프 공식 (H = 최대 높이, T = maxHoldTime, r = minJumpHeightRatio)
        // 누르는 동안 중력 gH = 2H/T^2, 초기 속도 v0 = 2H/T  -> T초에 꼭대기 H 도달
        // 올라가다 뗀 뒤 중력 gR = 2H/(r*T^2)                -> 바로 떼면 높이 r*H
        // 낙하 중력 = gH x fallGravityScale (최소 점프 높이 r을 바꿔도 낙하 속도는 그대로)
        private float JumpVelocity => 2f * maxJumpHeight / maxHoldTime;
        private float HoldGravity => 2f * maxJumpHeight / (maxHoldTime * maxHoldTime);
        private float ReleaseGravity => 2f * maxJumpHeight / (minJumpHeightRatio * maxHoldTime * maxHoldTime);
        private float FallGravity => HoldGravity * fallGravityScale;

        public bool IsGrounded { get; private set; }
        public int FacingDirection { get; private set; } = 1;
        public Vector2 Velocity => rb.linearVelocity;

        public event Action Jumped;
        public event Action Respawned;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            input = GetComponent<PlayerInputReader>();

            rb.gravityScale = 0f; // 중력은 직접 계산
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            groundFilter = new ContactFilter2D { useTriggers = false };
            groundFilter.SetLayerMask(groundMask);

            spawnPosition = rb.position;
        }

        private void OnEnable() => input.JumpPressed += OnJumpPressed;

        private void OnDisable() => input.JumpPressed -= OnJumpPressed;

        private void OnJumpPressed() => jumpBufferTimer = jumpBufferTime;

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

            float targetX = moveX * moveSpeed;
            bool accelerating = Mathf.Abs(targetX) > 0.01f;
            float accel = IsGrounded
                ? (accelerating ? groundAcceleration : groundDeceleration)
                : (accelerating ? airAcceleration : airDeceleration);
            v.x = Mathf.MoveTowards(v.x, targetX, accel * dt);

            // 점프 시작 (코요테 타임 + 입력 버퍼)
            if (jumpBufferTimer > 0f && coyoteTimer > 0f)
            {
                v.y = JumpVelocity;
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
                gravity = v.y > 0f ? ReleaseGravity : FallGravity;
            }

            v.y = Mathf.Max(v.y - gravity * dt, -maxFallSpeed);
            rb.linearVelocity = v;

            if (rb.position.y < fallLimitY) Respawn();
        }

        private void UpdateGrounded(Vector2 velocity)
        {
            IsGrounded = false;
            if (velocity.y > 0.01f) return; // 올라가는 중에는 착지 판정 안 함 (이중 점프 방지)

            float minNormalY = Mathf.Cos(maxGroundAngle * Mathf.Deg2Rad);
            int count = rb.Cast(Vector2.down, groundFilter, groundHits, groundCheckDistance);
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].normal.y >= minNormalY)
                {
                    IsGrounded = true;
                    return;
                }
            }
        }

        public void Respawn()
        {
            rb.position = spawnPosition;
            transform.position = spawnPosition;
            rb.linearVelocity = Vector2.zero;
            isJumping = false;
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            Respawned?.Invoke();
        }

        public void SetSpawnPosition(Vector2 position) => spawnPosition = position;
    }
}
