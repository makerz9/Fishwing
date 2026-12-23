using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 마우스 움직임을 "낚싯대 끝이 가야 할 곳"으로 바꾸고, 정해진 낚싯대 끝 위치에 맞춰 팔 그림을 접고 편다.
    /// - 조준(UpdateTarget): 낚싯대 끝은 마우스가 있는 곳으로 간다. 손이 닿는 거리(minReach~maxReach) 밖이면 그 방향의 끝까지만 간다.
    ///   예전에는 마우스 "방향"으로 팔을 돌려서, 어깨 근처에서는 마우스를 살짝만 움직여도 팔이 반 바퀴 돌아 찌가 발사됐다.
    ///   지금은 낚싯대 끝의 속도가 마우스 속도의 followGain배를 넘지 못한다. 살짝 움직이면 살짝만 움직인다.
    /// - 힘(PullForce): 팔 힘에는 한계가 있다. 실제로 끝을 움직이고 무거운 찌를 끄는 계산은 FishingLine이 한다.
    /// - 자세(PoseTo): FishingLine이 계산한 낚싯대 끝 위치를 받아 어깨, 팔꿈치, 낚싯대 각도를 정한다. 그림만 바꾸므로
    ///   A/D로 팔이 좌우로 뒤집혀도 낚싯대 끝과 찌는 움직이지 않는다.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [DefaultExecutionOrder(1100)] // CameraFollow2D(1000)가 카메라를 옮긴 뒤에 마우스 월드 좌표를 계산하려고
    public class PlayerArmAim : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Transform armPivot; // 어깨 위치의 회전축. 팔 그림과 낚싯대가 이 아래에 붙는다
        [SerializeField] private Transform rod; // 손에 쥔 낚싯대. 아래에 RodTip(낚싯대 끝)이 있다
        [SerializeField] private Transform elbow; // 팔꿈치 관절. 비우면 시작할 때 팔 그림을 나눠 자동으로 만든다
        [SerializeField] private Camera aimCamera; // 마우스 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main

        [Header("조준")]
        [Tooltip("낚싯대 끝이 어깨에서 멀어질 수 있는 최대 거리(유닛). 팔과 낚싯대를 다 편 길이보다 조금 짧게")]
        [SerializeField] private float maxReach = 2.75f; // 팔(1.0) + 낚싯대(1.8)가 닿는 거리
        [Tooltip("낚싯대 끝이 어깨에 가까워질 수 있는 최소 거리(유닛)")]
        [SerializeField] private float minReach = 1f; // 이보다 가까우면 팔과 낚싯대를 접어도 닿을 수 없다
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
        [Tooltip("어깨에서 팔꿈치까지 길이(유닛)")]
        [SerializeField] private float upperArmLen = 0.525f; // 위팔 길이
        [Tooltip("팔꿈치에서 손까지 길이(유닛)")]
        [SerializeField] private float forearmLen = 0.525f; // 아래팔 길이. 낚싯대가 이 끝에 붙는다
        [Tooltip("낚싯대 끝이 가장 가까울 때 팔꿈치가 접히는 각도(도)")]
        [SerializeField, Range(0f, 90f)] private float foldedElbow = 60f; // 가까이 당기면 팔을 접는다
        [Tooltip("낚싯대 끝이 가장 멀 때 팔꿈치가 접히는 각도(도)")]
        [SerializeField, Range(0f, 45f)] private float straightElbow = 10f; // 다 뻗어도 살짝 굽혀 자연스럽게

        private const float GripInset = 0.05f; // 낚싯대를 아래팔 끝에서 이만큼 안쪽에 쥔다(유닛)
        private const float MouseSmoothTime = 0.02f; // 마우스 속도를 평균 내는 시간(초). 프레임이 마우스 신호보다 잦을 때 속도가 튀는 것을 막는다

        private PlayerInputReader input; // 마우스 좌표, 우클릭, A/D를 읽어 오는 곳
        private Vector2 target; // 낚싯대 끝이 가려는 곳(어깨 기준). FishingLine이 이쪽으로 끝을 당긴다
        private Vector2 lastMouseScreen; // 지난 프레임 마우스 화면 좌표(픽셀)
        private bool hasLastMouse; // 첫 프레임에는 이전 좌표가 없어서 속도를 0으로 본다
        private float smoothMouseSpeed; // 짧게 평균 낸 마우스 속도(유닛/초)
        private float recentMouseSpeed; // 최근 마우스 속도의 최고값. swingMemory에 걸쳐 줄어든다
        private float powerAmount; // 지금 빠른 스윙 정도(0 = 평소, 1 = 우클릭)
        private float rodLength = 1.8f; // 손에서 낚싯대 끝까지 길이. 시작할 때 RodTip 위치로 잰다
        private float facing = 1f; // 바라보는 방향(1 = 오른쪽, -1 = 왼쪽). A/D를 누를 때만 바뀐다

        public Vector2 ShoulderPosition => armPivot.position; // 어깨 월드 위치. FishingLine이 낚싯대 끝 계산의 기준으로 쓴다
        public Vector2 TargetOffset => target; // 낚싯대 끝이 가려는 곳(어깨 기준). FishingLine이 읽는다
        public float MinReach => minReach; // 낚싯대 끝이 있을 수 있는 최소 거리. FishingLine이 읽는다
        public float MaxReach => maxReach; // 낚싯대 끝이 있을 수 있는 최대 거리. FishingLine이 읽는다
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
            if (elbow == null) BuildElbow();
            ApplyArmLengths();
            Transform tip = rod.Find("RodTip");
            if (tip != null) rodLength = tip.localPosition.x;
            target = new Vector2(1f, 1f).normalized * maxReach;
            PoseTo(target);
        }
        #endregion

        #region BuildElbow - 팔꿈치 자동 만들기
        /// <summary>
        /// 씬에 팔꿈치가 없을 때, 어깨 아래의 팔 그림(Arm)을 위팔과 아래팔로 나누고 그 사이에 Elbow를 만든다. Awake가 한 번 호출한다.
        /// 낚싯대(rod)는 Elbow 아래로 옮기고, 손 위치(어깨에서의 거리)는 그대로 둔다.
        /// 이유: 씬을 메뉴로 다시 만들면 저장해 둔 Inspector 값이 초기화되므로, 지금 씬 그대로 두 마디 팔을 쓸 수 있게 했다.
        /// 새로 만드는 씬은 PlayerTestSceneBuilder가 처음부터 Elbow를 만든다.
        /// </summary>
        private void BuildElbow()
        {
            elbow = new GameObject("Elbow").transform;
            elbow.SetParent(armPivot, false);

            Transform arm = armPivot.Find("Arm");
            if (arm != null)
            {
                var forearm = Instantiate(arm.gameObject, elbow).transform; // 같은 그림을 복사해 아래팔로 쓴다
                forearm.name = "Forearm";
                forearm.localRotation = Quaternion.identity;
            }

            if (rod != null && rod.parent == armPivot) rod.SetParent(elbow, false); // 위치는 ApplyArmLengths가 맞춘다
        }
        #endregion

        #region ApplyArmLengths - 팔 길이 맞추기
        /// <summary>
        /// 위팔(Arm), 팔꿈치(Elbow), 아래팔(Forearm), 낚싯대(Rod) 위치와 그림 길이를 upperArmLen, forearmLen에 맞춘다. Awake가 한 번 호출한다.
        /// 이유: 팔 길이를 씬을 다시 만들지 않고 Inspector 값만으로 바꿀 수 있게 하려고. 팔 그림은 크기 1 사각형을 scale로 늘린 것이라 scale.x가 곧 길이다.
        /// 낚싯대는 손(아래팔 끝)에서 0.05 안쪽에 잡는다. 길이에 맞는 각도는 PoseTo가 계산한다.
        /// </summary>
        private void ApplyArmLengths()
        {
            elbow.localPosition = new Vector3(upperArmLen, 0f, 0f);
            Transform arm = armPivot.Find("Arm");
            if (arm != null)
            {
                arm.localScale = new Vector3(upperArmLen, arm.localScale.y, arm.localScale.z);
                arm.localPosition = new Vector3(upperArmLen * 0.5f, 0f, 0f);
            }
            Transform forearm = elbow.Find("Forearm");
            if (forearm != null)
            {
                forearm.localScale = new Vector3(forearmLen, forearm.localScale.y, forearm.localScale.z);
                forearm.localPosition = new Vector3(forearmLen * 0.5f, 0f, 0f);
            }
            if (rod != null && rod.parent == elbow)
                rod.localPosition = new Vector3(Mathf.Max(0f, forearmLen - GripInset), rod.localPosition.y, rod.localPosition.z);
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

        #region UpdateTarget - 낚싯대 끝 목표 옮기기
        /// <summary>
        /// 낚싯대 끝의 목표를 마우스 쪽으로 옮긴다. LateUpdate가 호출하고 FishingLine이 TargetOffset으로 읽는다.
        /// 한 프레임에 움직이는 거리를 마우스가 움직인 거리(x followGain)까지로 제한한다.
        /// 이유: 마우스가 어깨 바로 옆을 지나면 방향은 순식간에 반대로 바뀐다. 거리를 제한하면 그때도 끝이 어깨를 돌아 천천히 넘어간다.
        /// 어깨 가까이(minReach 안)에는 끝이 갈 수 없으므로, 직선이 아니라 거리와 각도를 따로 옮겨 어깨 둘레로 돌아가게 한다.
        /// </summary>
        private void UpdateTarget(Vector2 screen, float dt)
        {
            Vector3 point = screen;
            point.z = armPivot.position.z - aimCamera.transform.position.z; // 카메라에서 팔까지 거리
            Vector2 toMouse = (Vector2)aimCamera.ScreenToWorldPoint(point) - ShoulderPosition;
            if (toMouse.sqrMagnitude < 0.0001f) return; // 마우스가 어깨 위에 있으면 방향이 없으므로 그대로 둔다

            float step = Mathf.Max(Mathf.Min(settleSpeed, TopSpeed), SwingSpeed) * dt; // 이번 프레임에 움직일 수 있는 거리
            Vector2 desired = toMouse.normalized * Mathf.Clamp(toMouse.magnitude, minReach, maxReach); // 최종으로 가려는 곳
            Vector2 next = target + Vector2.ClampMagnitude(desired - target, step);
            if (next.magnitude < minReach)
            {
                // 어깨를 가로지르는 길이면 가까운 쪽으로 둘레를 따라 돈다
                float angle = Mathf.Atan2(target.y, target.x) * Mathf.Rad2Deg;
                float goal = Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg;
                float turned = Mathf.MoveTowardsAngle(angle, goal, step / minReach * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                next = new Vector2(Mathf.Cos(turned), Mathf.Sin(turned)) * minReach;
            }
            target = next;
        }
        #endregion

        #region PoseTo - 팔 그림 맞추기
        /// <summary>
        /// 낚싯대 끝이 tipOffset(어깨 기준)에 오도록 어깨, 팔꿈치, 낚싯대를 돌린다. FishingLine이 끝 위치를 계산한 뒤 매 프레임 호출한다.
        /// 팔꿈치는 끝이 가까울수록 접고, 어깨~손~낚싯대 끝 삼각형의 각도를 코사인 법칙으로 구한다.
        /// 이유: 예전에는 팔 각도가 낚싯대 끝을 정해서 팔꿈치나 좌우 뒤집기가 찌를 채찍처럼 휘둘렀다. 순서를 거꾸로 해서 그림이 물리에 영향을 주지 않게 했다.
        /// </summary>
        public void PoseTo(Vector2 tipOffset)
        {
            float distance = Mathf.Max(0.01f, tipOffset.magnitude); // 어깨에서 낚싯대 끝까지
            float fore = Mathf.Max(0.01f, forearmLen - GripInset); // 팔꿈치에서 낚싯대를 쥔 곳까지
            float bend = Mathf.Lerp(foldedElbow, straightElbow, Mathf.InverseLerp(minReach, maxReach, distance)); // 팔꿈치 접힘(도)
            float bendRad = bend * Mathf.Deg2Rad;
            float handX = upperArmLen + fore * Mathf.Cos(bendRad); // 위팔 방향을 기준으로 잰 손 위치
            float handY = fore * Mathf.Sin(bendRad);
            float handDistance = Mathf.Sqrt(handX * handX + handY * handY); // 어깨에서 손까지

            float cos = (handDistance * handDistance + distance * distance - rodLength * rodLength) / (2f * handDistance * distance);
            float spread = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg; // 손 방향과 낚싯대 끝 방향 사이 각도
            float tipAngle = Mathf.Atan2(tipOffset.y, tipOffset.x) * Mathf.Rad2Deg;
            float handAngle = tipAngle - facing * spread; // 오른쪽을 볼 때 손은 낚싯대 끝보다 아래쪽(시계 방향)에 둔다
            float upperAngle = handAngle - facing * Mathf.Atan2(handY, handX) * Mathf.Rad2Deg;

            float handRad = handAngle * Mathf.Deg2Rad;
            Vector2 hand = new Vector2(Mathf.Cos(handRad), Mathf.Sin(handRad)) * handDistance;
            Vector2 rodDir = tipOffset - hand; // 손에서 낚싯대 끝을 향하는 방향
            armPivot.rotation = Quaternion.Euler(0f, 0f, upperAngle);
            elbow.localRotation = Quaternion.Euler(0f, 0f, bend * facing);
            rod.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(rodDir.y, rodDir.x) * Mathf.Rad2Deg);
        }
        #endregion
    }
}
