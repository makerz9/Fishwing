using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 마우스 쪽으로 낚싯대를 돌릴 목표를 정하고, 정해진 낚싯대 끝 위치에 맞춰 팔 그림을 돌린다.
    /// - 팔은 한 마디이고 낚싯대와 한 덩어리로 어깨에서만 돈다. 그래서 낚싯대 끝은 어깨를 중심으로 한 원(Reach) 위에서만 움직인다.
    ///   팔꿈치가 있을 때는 마우스 거리에 따라 낚싯대가 접혀 휘두르는 궤도가 계속 달라졌다.
    /// - 조준(UpdateTarget): 낚싯대 끝의 속도가 마우스 속도의 followGain배를 넘지 못한다. 살짝 움직이면 살짝만 돈다.
    ///   이 제한이 없으면 마우스가 어깨 근처를 지날 때 방향이 순식간에 바뀌어 찌가 발사된다.
    /// - 힘(PullForce): 팔 힘에는 한계가 있다. 실제로 끝을 움직이고 무거운 찌를 끄는 계산은 FishingLine이 한다.
    /// - 자세(PoseTo): FishingLine이 계산한 낚싯대 끝 위치에 팔을 맞춘다. 그림만 바꾸므로 A/D로 뒤집혀도 찌는 움직이지 않는다.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [DefaultExecutionOrder(1100)] // CameraFollow2D(1000)가 카메라를 옮긴 뒤에 마우스 월드 좌표를 계산하려고
    public class PlayerArmAim : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Transform armPivot; // 어깨 위치의 회전축. 팔 그림과 낚싯대가 이 아래에 붙는다
        [SerializeField] private Transform rod; // 손에 쥔 낚싯대. 아래에 RodTip(낚싯대 끝)이 있다
        [SerializeField] private Camera aimCamera; // 마우스 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main

        [Header("조준")]
        [Tooltip("낚싯대 끝의 최고 속도 = 마우스 속도 x 이 값. 1이면 마우스와 똑같이 움직인다")]
        [SerializeField] private float followGain = 1.2f; // 살짝 움직였을 때 튀어 나가지 않게 하는 핵심 값
        [Tooltip("마우스를 멈췄을 때 낚싯대 끝이 남은 거리를 따라잡는 속도(유닛/초)")]
        [SerializeField] private float settleSpeed = 3f; // 걸어서 조준점이 바뀌었을 때도 천천히 맞춰 간다
        [Tooltip("우클릭 중 낚싯대 끝의 최고 속도(유닛/초). 평소에는 Normal Swing Ratio배")]
        [SerializeField] private float tipTopSpeed = 32f; // 마우스를 아무리 빨리 휘둘러도 무거운 것을 든 것처럼 이보다 빨라지지 않는다
        [Tooltip("마우스가 멈춘 뒤 빠르기를 기억하는 시간(초). 크면 휘두른 뒤 끝까지 따라가고, 작으면 바로 느려진다")]
        [SerializeField] private float swingMemory = 0.15f; // 휘두르다 마우스를 멈춰도 스윙이 중간에 끊기지 않게

        [Header("팔 힘")]
        [Tooltip("우클릭을 누르고 있을 때 팔이 낼 수 있는 최대 힘(찌 무게 1 기준, 유닛/초^2). 작을수록 찌가 무겁게 느껴진다")]
        [SerializeField] private float armStrength = 120f; // 중력이 30이므로 찌를 들고 휘두를 만큼만. 300일 때는 찌가 가볍게 확 딸려 나오고, 80일 때는 휘두르다 팔이 버티지 못했다
        [Tooltip("평소 힘과 낚싯대 끝, 찌의 최고 속도 = 우클릭 값 x 이 비율")]
        [SerializeField, Range(0.1f, 1f)] private float normalSwingRatio = 0.75f; // 평소에도 땅을 칠 만큼은 세게, 공격보다는 약하게
        [Tooltip("평소와 빠른 스윙 사이를 오가는 데 걸리는 시간(초)")]
        [SerializeField] private float powerBlendTime = 0.1f; // 버튼을 누르고 떼는 순간 힘이 툭 튀지 않게

        [Header("팔 그림")]
        [Tooltip("어깨에서 손까지 길이(유닛). 시작할 때 팔 그림을 이 길이로 맞춘다")]
        [SerializeField] private float armLength = 1.05f; // 두 마디였을 때 위팔과 아래팔을 합친 길이
        [Tooltip("팔 방향에서 낚싯대가 위로 꺾인 각도(도)")]
        [SerializeField, Range(0f, 90f)] private float rodTilt = 35f; // 낚싯대를 비스듬히 든 모습. 휘두르는 동안 변하지 않는다

        private const float GripInset = 0.05f; // 낚싯대를 팔 끝에서 이만큼 안쪽에 쥔다(유닛)
        private const float MouseSmoothTime = 0.02f; // 마우스 속도를 평균 내는 시간(초). 프레임이 마우스 신호보다 잦을 때 속도가 튀는 것을 막는다

        private PlayerInputReader input; // 마우스 좌표, 우클릭, A/D를 읽어 오는 곳
        private Vector2 target; // 낚싯대 끝이 가려는 곳(어깨 기준). FishingLine이 이쪽으로 끝을 당긴다
        private Vector2 lastMouseScreen; // 지난 프레임 마우스 화면 좌표(픽셀)
        private bool hasLastMouse; // 첫 프레임에는 이전 좌표가 없어서 속도를 0으로 본다
        private float smoothMouseSpeed; // 짧게 평균 낸 마우스 속도(유닛/초)
        private float recentMouseSpeed; // 최근 마우스 속도의 최고값. swingMemory에 걸쳐 줄어든다
        private float powerAmount; // 지금 빠른 스윙 정도(0 = 평소, 1 = 우클릭)
        private float rodLength = 1.8f; // 손에서 낚싯대 끝까지 길이. 시작할 때 RodTip 위치로 잰다
        private float reach = 2.7f; // 어깨에서 낚싯대 끝까지 거리. 시작할 때 팔 길이, 낚싯대 길이, 꺾인 각도로 계산한다
        private float tipLead; // 팔 방향과 낚싯대 끝 방향 사이 각도(도). 낚싯대가 꺾여 있어서 생긴다
        private float facing = 1f; // 바라보는 방향(1 = 오른쪽, -1 = 왼쪽). A/D를 누를 때만 바뀐다

        public Vector2 ShoulderPosition => armPivot.position; // 어깨 월드 위치. FishingLine이 낚싯대 끝 계산의 기준으로 쓴다
        public Vector2 TargetOffset => target; // 낚싯대 끝이 가려는 곳(어깨 기준). FishingLine이 읽는다
        public float Reach => reach; // 어깨에서 낚싯대 끝까지 거리. FishingLine이 끝을 이 원 위에 둔다
        public float SwingSpeed => Mathf.Min(TopSpeed, recentMouseSpeed * followGain); // 마우스가 요구하는 낚싯대 끝 속도(유닛/초). FishingLine이 휘두르는 중인지 판단할 때 읽는다
        private float TopSpeed => tipTopSpeed * Mathf.Lerp(normalSwingRatio, 1f, powerAmount); // 지금 낚싯대 끝 최고 속도. 평소에는 우클릭보다 느리다
        public float PowerAmount => powerAmount; // 빠른 스윙 정도(0~1). FishingLine이 찌 속도 상한을 고를 때 읽는다
        public float NormalSpeedRatio => normalSwingRatio; // 평소 비율. FishingLine이 찌 속도 상한에 곱한다
        public float PullForce => armStrength * Mathf.Lerp(normalSwingRatio, 1f, powerAmount); // 지금 팔이 낼 수 있는 최대 힘

        #region Awake - 컴포넌트 준비
        /// <summary>
        /// 입력과 카메라를 찾고 팔 길이와 낚싯대 길이를 준비한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 첫 목표를 정면 위로 정해 둬야 FishingLine이 줄을 처음 늘어뜨릴 때 낚싯대 끝 위치가 정해져 있다.
        /// </summary>
        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            if (aimCamera == null) aimCamera = Camera.main;
            if (armPivot == null || rod == null)
            {
                Debug.LogError($"{name}: PlayerArmAim에 armPivot(어깨)이나 rod(낚싯대)가 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }
            BuildSingleArm();
            Transform tip = rod.Find("RodTip");
            if (tip != null) rodLength = tip.localPosition.x;
            float tilt = rodTilt * Mathf.Deg2Rad;
            Vector2 straightTip = new Vector2(armLength - GripInset + rodLength * Mathf.Cos(tilt), rodLength * Mathf.Sin(tilt)); // 팔이 0도일 때 낚싯대 끝
            reach = straightTip.magnitude;
            tipLead = Mathf.Atan2(straightTip.y, straightTip.x) * Mathf.Rad2Deg;
            target = new Vector2(1f, 1f).normalized * reach;
            PoseTo(target);
        }
        #endregion

        #region BuildSingleArm - 팔을 한 마디로 맞추기
        /// <summary>
        /// 낚싯대를 어깨(armPivot) 바로 아래로 옮기고, 팔 그림을 armLength 길이의 한 마디로 맞춘다. Awake가 한 번 호출한다.
        /// 이유: 저장된 씬에 예전 팔꿈치(Elbow)와 아래팔이 남아 있을 수 있다. 시작할 때 정리하면 씬을 다시 만들지 않아도 되고 맞춰 둔 값도 남는다.
        /// 팔 그림은 크기 1 사각형을 scale로 늘린 것이라 scale.x가 곧 길이다.
        /// </summary>
        private void BuildSingleArm()
        {
            rod.SetParent(armPivot, false);
            rod.localPosition = new Vector3(armLength - GripInset, 0f, 0f);
            Transform oldElbow = armPivot.Find("Elbow"); // 예전 두 마디 팔의 팔꿈치. 아래팔 그림이 붙어 있다
            if (oldElbow != null) oldElbow.gameObject.SetActive(false);

            Transform arm = armPivot.Find("Arm");
            if (arm == null) return;
            arm.localScale = new Vector3(armLength, arm.localScale.y, arm.localScale.z);
            arm.localPosition = new Vector3(armLength * 0.5f, 0f, 0f);
        }
        #endregion

        #region LateUpdate - 입력 읽기
        /// <summary>
        /// 마우스 속도, 우클릭, A/D를 읽고 낚싯대 끝의 목표를 옮긴다. Unity가 매 프레임 카메라 이동 뒤에 호출한다.
        /// 바로 다음에 FishingLine(1200)이 이 목표로 끝을 당기고, PoseTo로 팔 그림을 맞춘다.
        /// 이유: 카메라가 움직이기 전에 계산하면 마우스 월드 좌표가 한 프레임 늦어 팔이 미세하게 떨린다.
        /// </summary>
        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (aimCamera == null || dt <= 0f) return;

            float blendStep = powerBlendTime > 0f ? dt / powerBlendTime : 1f;
            powerAmount = Mathf.MoveTowards(powerAmount, input.PowerSwingHeld ? 1f : 0f, blendStep);
            if (Mathf.Abs(input.MoveX) > 0.1f) facing = Mathf.Sign(input.MoveX);

            Vector2 mouse = input.AimScreenPosition; // 마우스 화면 좌표(픽셀)
            UpdateMouseSpeed(mouse, dt);
            UpdateTarget(mouse, dt);
        }
        #endregion

        #region UpdateMouseSpeed - 마우스 속도 재기
        /// <summary>
        /// 마우스가 화면에서 움직인 속도(유닛/초)를 잰다. LateUpdate가 호출하고 UpdateTarget이 낚싯대 끝 최고 속도로 쓴다.
        /// 이유: 걷거나 카메라가 움직인 것은 휘두르기가 아니므로, 월드 좌표가 아니라 화면 픽셀 이동량을 유닛으로 바꿔 쓴다.
        /// 프레임이 마우스 신호보다 잦으면 한 프레임에 몰려 들어온 이동이 몇 배 빠르게 보이므로 짧게 평균 낸다.
        /// </summary>
        private void UpdateMouseSpeed(Vector2 screen, float dt)
        {
            float speed = 0f; // 이번 프레임 마우스 속도
            if (hasLastMouse && Screen.height > 0)
                speed = (screen - lastMouseScreen).magnitude * (2f * aimCamera.orthographicSize / Screen.height) / dt;
            lastMouseScreen = screen;
            hasLastMouse = true;
            smoothMouseSpeed = Mathf.Lerp(speed, smoothMouseSpeed, Mathf.Exp(-dt / MouseSmoothTime));
            float decay = swingMemory > 0f ? Mathf.Exp(-dt / swingMemory) : 0f;
            recentMouseSpeed = Mathf.Max(smoothMouseSpeed, recentMouseSpeed * decay);
        }
        #endregion

        #region UpdateTarget - 낚싯대 끝 목표 돌리기
        /// <summary>
        /// 낚싯대 끝의 목표를 마우스 방향으로 돌린다. LateUpdate가 호출하고 FishingLine이 TargetOffset으로 읽는다.
        /// 원 위에서 한 프레임에 움직이는 거리를 마우스가 움직인 거리(x followGain)까지로 제한한다.
        /// 이유: 마우스가 어깨 바로 옆을 지나면 방향은 순식간에 반대로 바뀐다. 거리로 제한하면 그때도 낚싯대가 천천히 넘어간다.
        /// 항상 가까운 쪽으로 돌고, 발밑도 지나갈 수 있다.
        /// </summary>
        private void UpdateTarget(Vector2 screen, float dt)
        {
            Vector3 point = screen;
            point.z = armPivot.position.z - aimCamera.transform.position.z; // 카메라에서 팔까지 거리
            Vector2 toMouse = (Vector2)aimCamera.ScreenToWorldPoint(point) - ShoulderPosition;
            if (toMouse.sqrMagnitude < 0.0001f) return; // 마우스가 어깨 위에 있으면 방향이 없으므로 그대로 둔다

            float step = Mathf.Max(Mathf.Min(settleSpeed, TopSpeed), SwingSpeed) * dt; // 이번 프레임에 움직일 수 있는 거리
            float angle = Mathf.Atan2(target.y, target.x) * Mathf.Rad2Deg; // 지금 목표 각도
            float goal = Mathf.Atan2(toMouse.y, toMouse.x) * Mathf.Rad2Deg; // 마우스 각도
            float next = Mathf.MoveTowardsAngle(angle, goal, step / reach * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            target = new Vector2(Mathf.Cos(next), Mathf.Sin(next)) * reach;
        }
        #endregion

        #region PoseTo - 팔 그림 맞추기
        /// <summary>
        /// 낚싯대 끝이 tipOffset(어깨 기준) 방향에 오도록 팔을 돌린다. FishingLine이 끝 위치를 계산한 뒤 매 프레임 호출한다.
        /// 낚싯대가 팔에서 꺾여 있으므로(tipLead) 그만큼 팔을 되돌려 놓고, 왼쪽을 볼 때는 거울처럼 반대로 꺾는다.
        /// 이유: 팔이 낚싯대 끝을 움직이는 게 아니라 끝에 팔을 맞춰야, 좌우로 뒤집혀도 찌가 채찍처럼 휘둘리지 않는다.
        /// </summary>
        public void PoseTo(Vector2 tipOffset)
        {
            float tipAngle = Mathf.Atan2(tipOffset.y, tipOffset.x) * Mathf.Rad2Deg;
            armPivot.rotation = Quaternion.Euler(0f, 0f, tipAngle - facing * tipLead);
            rod.localRotation = Quaternion.Euler(0f, 0f, facing * rodTilt);
        }
        #endregion
    }
}
