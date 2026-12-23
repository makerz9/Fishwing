using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 몸통과 따로 달린 팔(armPivot)을 마우스 쪽으로 돌린다. 낚싯대는 팔의 자식이라 팔과 함께 돈다.
    /// - 어깨(armPivot)를 축으로 마우스를 향해 회전한다.
    /// - 마우스 위치로 바로 가지 않고 회전 속도(angularVelocity)를 가진다. 가속(turnAcceleration)해서 출발하고,
    ///   최고 속도(maxTurnSpeed)를 넘지 않으며, 목표에 가까워지면 느려진다(followStrength). 그래서 팔이 무게감 있게 따라온다.
    /// - 마우스가 몸 왼쪽에 있으면 팔을 위아래로 뒤집어 낚싯대가 거꾸로 보이지 않게 한다. 낚싯대 끝이 순간이동하지 않게 짧은 시간에 걸쳐 뒤집는다.
    /// - 지금 회전 속도(AngularSpeed)를 공개해 나중에 휘두르는 속도 기반 공격력 배율에 쓴다.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [DefaultExecutionOrder(1100)] // CameraFollow2D(1000)가 카메라를 옮긴 뒤에 마우스 월드 좌표를 계산하려고
    public class PlayerArmAim : MonoBehaviour
    {
        [SerializeField] private Transform armPivot; // 어깨 위치의 회전축. 팔 그림과 낚싯대가 이 아래에 붙는다
        [SerializeField] private Camera aimCamera; // 마우스 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main
        [Tooltip("팔이 1초에 돌 수 있는 최대 각도. 작을수록 무겁게 느껴진다")]
        [SerializeField] private float maxTurnSpeed = 300f; // 휘두르기 최고 속도 (도/초)
        [Tooltip("팔 회전 속도가 1초에 바뀔 수 있는 양. 작을수록 출발과 멈춤이 둔하다")]
        [SerializeField] private float turnAcceleration = 1200f; // 휘두르기 시작/멈춤의 묵직함 (도/초^2)
        [Tooltip("목표 각도와의 차이에 곱해 원하는 속도를 정한다. 작을수록 목표 근처에서 일찍 느려진다")]
        [SerializeField] private float followStrength = 6f; // 마우스에 다가갈 때 감속 정도 (1/초)
        [SerializeField] private bool flipWhenAimingLeft = true; // 왼쪽을 볼 때 팔을 뒤집어 낚싯대가 뒤집혀 보이지 않게 한다
        [Tooltip("좌우로 뒤집는 속도. 1초에 scale이 바뀌는 양 (2 = 뒤집기 전체가 1초)")]
        [SerializeField] private float flipSpeed = 12f; // 한 번에 뒤집으면 낚싯대 끝이 순간이동해 줄 끝 추가 튕기므로 천천히 뒤집는다

        private PlayerInputReader input; // 마우스 화면 좌표를 읽어 오는 곳
        private float currentAngle; // 지금 팔 각도(도, 0 = 오른쪽, 반시계 방향이 +)
        private float angularVelocity; // 지금 팔 회전 속도(도/초, 부호 있음). 가속도로만 바뀌어 팔에 관성이 생긴다

        public float AimAngle => currentAngle; // 지금 팔 각도. 낚시(찌 던지기) 방향 등에 쓸 수 있다
        public float AngularSpeed => Mathf.Abs(angularVelocity); // 지금 팔 회전 속도(도/초, 부호 없음). 공격력 속도 배율에 쓸 예정
        public Vector2 AimDirection => new Vector2(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad)); // 팔이 가리키는 방향(길이 1)

        #region Awake - 컴포넌트 준비
        /// <summary>
        /// 입력 컴포넌트와 카메라를 찾고, 시작 각도를 지금 팔 각도로 맞춘다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 시작 각도를 맞춰 두지 않으면 첫 프레임에 0도에서 마우스 쪽으로 도는 속도가 생겨 휘두른 것처럼 잡힌다.
        /// </summary>
        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;
            if (armPivot == null)
            {
                Debug.LogError($"{name}: PlayerArmAim에 armPivot(어깨)이 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }
            currentAngle = armPivot.eulerAngles.z;
        }
        #endregion

        #region LateUpdate - 팔 회전
        /// <summary>
        /// 마우스 월드 좌표를 구해 그쪽으로 팔을 돌린다. Unity가 매 프레임, 카메라 이동 뒤에 호출한다.
        /// FishingLine은 이 뒤(실행 순서 1200)에 낚싯대 끝 위치를 읽어 줄을 그린다.
        /// 이유: 카메라가 움직이기 전에 계산하면 마우스 월드 좌표가 한 프레임 늦어 팔이 미세하게 떨린다.
        /// DeltaAngle로 차이를 구해 -180/180 경계를 넘을 때도 짧은 쪽으로 돈다.
        /// 속도를 바로 바꾸지 않고 가속도만큼만 바꿔, 마우스를 확 움직여도 팔이 천천히 출발하고 지나치지 않게 멈춘다.
        /// </summary>
        private void LateUpdate()
        {
            if (aimCamera == null) return;

            Vector3 screen = input.AimScreenPosition;
            screen.z = armPivot.position.z - aimCamera.transform.position.z; // 카메라에서 팔까지 거리
            Vector2 mouseWorld = aimCamera.ScreenToWorldPoint(screen);
            Vector2 toMouse = mouseWorld - (Vector2)armPivot.position;
            if (toMouse.sqrMagnitude < 0.0001f) return; // 마우스가 어깨 위에 있으면 방향이 없으므로 그대로 둔다

            float targetAngle = Mathf.Atan2(toMouse.y, toMouse.x) * Mathf.Rad2Deg;
            float dt = Time.deltaTime;
            float desired = Mathf.Clamp(Mathf.DeltaAngle(currentAngle, targetAngle) * followStrength, -maxTurnSpeed, maxTurnSpeed);
            angularVelocity = Mathf.MoveTowards(angularVelocity, desired, turnAcceleration * dt);
            currentAngle = Mathf.Repeat(currentAngle + angularVelocity * dt + 180f, 360f) - 180f;

            armPivot.rotation = Quaternion.Euler(0f, 0f, currentAngle);

            if (flipWhenAimingLeft)
            {
                bool left = Mathf.Abs(Mathf.DeltaAngle(currentAngle, 0f)) > 90f;
                Vector3 s = armPivot.localScale;
                s.y = Mathf.MoveTowards(s.y, left ? -1f : 1f, flipSpeed * Time.deltaTime);
                armPivot.localScale = s;
            }
        }
        #endregion
    }
}
