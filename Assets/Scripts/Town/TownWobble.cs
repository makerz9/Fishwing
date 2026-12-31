using Fishwing.Character;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 때리면 밑동을 중심으로 휘청이다 제자리로 돌아오는 마을 물건(가로등, 의자, 팻말, 덤불). 파라솔은 빙글빙글 돌기도 한다(spin).
    /// 스프링처럼 계산한다: 기운 만큼 되돌리는 힘(stiffness)과 점점 멈추게 하는 힘(damping)만 있으면, 세게 때릴수록 크게 흔들리고 저절로 멈춘다.
    /// 부서지지 않는다. 이유: 가로등이나 팻말이 사라지면 마을의 모습이 바뀐다.
    /// </summary>
    public class TownWobble : TownToy
    {
        [Header("흔들림")]
        [Tooltip("맞았을 때 기우는 빠르기. 때린 세기(6~18)에 곱한다(도/초)")]
        [SerializeField, Min(0f)] private float push = 9f; // 가장 세게 때리면 11도쯤 기운다
        [Tooltip("제자리로 돌아오려는 힘. 클수록 빠르게 떤다")]
        [SerializeField, Min(1f)] private float stiffness = 120f; // 1초에 두 번쯤 흔들린다
        [Tooltip("흔들림이 멈추는 빠르기. 클수록 빨리 멈춘다")]
        [SerializeField, Min(0f)] private float damping = 3.5f; // 1초 남짓 흔들리다 멈춘다
        [Tooltip("맞거나 F로 건드렸을 때 도는 빠르기(도/초). 0이면 돌지 않는다")]
        [SerializeField, Min(0f)] private float spin = 0f; // 파라솔에만 준다

        private const float MaxAngle = 25f; // 아무리 세게 맞아도 이보다 기울지 않는다(도). 땅에 눕지 않게
        private const float UsePush = 12f; // F로 건드렸을 때의 세기. 중간 세기로 때린 것과 같다
        private const float SpinTime = 0.9f; // 도는 속도가 줄어드는 시간(초)

        private Quaternion rest; // 흔들리지 않을 때의 방향
        private float angle; // 지금 기운 각도(도)
        private float speed; // 기우는 속도(도/초)
        private float turn; // 돌아간 각도(도)
        private float turnSpeed; // 도는 속도(도/초)

        #region Awake - 원래 방향 기억하기
        /// <summary>
        /// 맞는 자리를 만들고(TownToy) 원래 방향을 기억한다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();
            rest = transform.localRotation;
        }
        #endregion

        #region OnHit / Use / Shake - 흔들기
        /// <summary>때린 쪽으로 흔든다. TownToy.TryHit이 호출한다</summary>
        protected override void OnHit(Vector2 launch) => Shake(launch.x >= 0f ? launch.magnitude : -launch.magnitude);

        /// <summary>플레이어 반대쪽으로 흔든다. F를 누르면 TownHitArea가 호출한다</summary>
        public override void Use(PlayerCharacter player) => Shake(player.transform.position.x <= Area.transform.position.x ? UsePush : -UsePush);

        /// <summary>
        /// strength만큼 휘청이게 한다. 양수면 오른쪽으로 기운다. OnHit과 Use가 호출한다. 나무(TownTree)는 여기에 열매 떨어뜨리기를 더한다.
        /// 각도가 아니라 속도를 더하는 이유: 흔들리는 중에 또 맞아도 툭 끊기지 않고 이어진다.
        /// </summary>
        protected virtual void Shake(float strength)
        {
            speed -= strength * push; // 화면에서 오른쪽으로 기우는 것은 시계 방향(-)이다
            turnSpeed = Mathf.Sign(strength) * spin;
        }
        #endregion

        #region Update - 스프링 계산
        /// <summary>
        /// 이번 프레임에 기운 각도와 돈 각도를 구해 모델을 돌린다. Unity가 매 프레임 호출한다. 멈춰 있으면 아무것도 하지 않는다.
        /// 시간을 0.02초까지만 세는 이유: 프레임이 길게 끊기면 스프링 계산이 튀어 점점 크게 흔들린다.
        /// </summary>
        protected virtual void Update()
        {
            if (angle == 0f && speed == 0f && turnSpeed == 0f) return;
            float dt = Mathf.Min(Time.deltaTime, 0.02f);
            speed += (-stiffness * angle - damping * speed) * dt;
            angle = Mathf.Clamp(angle + speed * dt, -MaxAngle, MaxAngle);
            if (Mathf.Abs(angle) < 0.05f && Mathf.Abs(speed) < 0.5f) angle = speed = 0f; // 눈에 안 보일 만큼 작아지면 끝낸다
            turn += turnSpeed * dt;
            turnSpeed = Mathf.MoveTowards(turnSpeed, 0f, spin / SpinTime * dt);
            transform.localRotation = Quaternion.Euler(0f, 0f, angle) * Quaternion.Euler(0f, turn, 0f) * rest;
        }
        #endregion
    }
}
