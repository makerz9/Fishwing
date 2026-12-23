using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 몸통과 따로 달린 팔(armPivot)을 마우스 쪽으로 돌린다. 낚싯대는 팔의 자식이라 팔과 함께 돈다.
    /// - 어깨(armPivot)를 축으로 마우스를 향해 회전한다.
    /// - 팔 회전 속도는 우클릭을 누르는 동안(빠른 스윙) swingTopSpeed이고, 평소에는 그 normalSwingRatio(75%)배다.
    ///   평소와 공격을 따로 맞추면 한쪽이 너무 약해지거나 너무 거칠어져서, 하나의 값과 비율로 묶었다. FishingLine도 같은 비율을 쓴다.
    ///   두 속도 사이는 powerBlendTime에 걸쳐 부드럽게 바뀐다. PowerAmount(0~1)는 FishingLine이 추 속도 상한을 고를 때 읽는다.
    /// - 기본은 팔이 360도 자유롭게 돈다(마우스 쪽으로 가까운 방향으로). limitSwingArc를 켜면 머리 위쪽 swingArc 안에서만 돌고,
    ///   발밑으로 지나가지 않으며 왼쪽과 오른쪽 사이는 항상 머리 위로 넘어간다.
    /// - 낚싯대(rod)는 탄성 있는 막대처럼 스프링으로 팔을 따라온다. 휘두르면 뒤로 휘었다가, 팔이 멈추면 앞으로 튕겨 나가며 줄에 힘을 싣는다.
    /// - 팔 좌우 뒤집기는 기본적으로 A/D(이동)를 누를 때만 한다(flipByMoveKeys). 예전에는 마우스가 몸 왼쪽에 가면 뒤집혀서, 휘두를 때마다 팔이 뒤집혀 궤도가 꼬였다.
    /// - (flipByMoveKeys를 끄면) 마우스가 몸 왼쪽에 있으면 팔을 위아래로 뒤집어 낚싯대가 거꾸로 보이지 않게 한다. 낚싯대 끝이 순간이동하지 않게 짧은 시간에 걸쳐 뒤집는다.
    /// - 팔은 위팔(어깨~팔꿈치)과 아래팔(팔꿈치~손) 두 마디다(useElbow). 마우스가 어깨에서 가까우면 팔꿈치가 최대 maxElbowBend(90도)까지 접히고,
    ///   멀면 쭉 펴진다. 팔꿈치는 elbowSpeed로만 움직여서, 어깨만 휙 도는 것보다 정교하게(짧게 끊어 치기, 앞으로 뻗어 찌르기) 다룰 수 있다.
    ///   씬에 팔꿈치(elbow)가 없으면 시작할 때 기존 팔 그림을 반으로 나눠 자동으로 만든다(씬을 다시 만들 필요 없음).
    /// - 휘두르려는 것인지(SwingIntent 0~1)는 마우스 속도로만 판단한다. 걷기, 돌아서기, 맵 끝에서 카메라가 멈추는 것 때문에
    ///   조준점이 움직인 것은 휘두르기가 아니므로, 이때는 팔꿈치도 천천히 움직이고 FishingLine의 스윙 가이드도 켜지지 않는다.
    /// - 지금 회전 속도(AngularSpeed)를 공개해 나중에 휘두르는 속도 기반 공격력 배율에 쓴다.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    [DefaultExecutionOrder(1100)] // CameraFollow2D(1000)가 카메라를 옮긴 뒤에 마우스 월드 좌표를 계산하려고
    public class PlayerArmAim : MonoBehaviour
    {
        [SerializeField] private Transform armPivot; // 어깨 위치의 회전축. 팔 그림과 낚싯대가 이 아래에 붙는다
        [SerializeField] private Transform rod; // 팔 끝에 붙은 낚싯대. 팔보다 늦게 따라오게 회전을 따로 준다. 비우면 늦춤 없이 팔과 같이 돈다
        [Tooltip("낚싯대 탄성. 클수록 뻣뻣해서 팔과 거의 같이 움직이고, 작을수록 많이 휘청인다")]
        [SerializeField] private float rodStiffness = 350f; // 낚싯대가 원래 모양으로 돌아가려는 힘 (1/초^2)
        [Tooltip("낚싯대 흔들림이 멈추는 정도. 작을수록 휘두른 뒤 앞뒤로 더 출렁인다")]
        [SerializeField] private float rodDamping = 16f; // 낚싯대 진동을 줄이는 힘 (1/초)
        [SerializeField] private Camera aimCamera; // 마우스 좌표를 월드 좌표로 바꿀 카메라. 비우면 Camera.main
        [Tooltip("우클릭을 누르고 있을 때(빠른 스윙) 팔이 1초에 돌 수 있는 최대 각도")]
        [SerializeField] private float swingTopSpeed = 640f; // 공격할 때 휘두르는 최고 속도(도/초). 너무 빠르면 막 흔들기만 해도 추가 늘 빨라진다
        [Tooltip("팔이 빨라지는 정도(도/초^2). 작을수록 출발이 묵직하다. 0 = 바로 최고 속도(예전 방식)")]
        [SerializeField] private float swingAcceleration = 3000f; // 무거운 걸 휘두르듯 처음엔 버티다 점점 빨라지게. 낮출수록 막 흔들 때 약해진다
        [Tooltip("평소 속도 = 빠른 스윙 속도 x 이 비율. 팔 회전 속도와 추 최고 속도에 같이 쓴다")]
        [SerializeField, Range(0.1f, 1f)] private float normalSwingRatio = 0.75f; // 평소에도 땅을 칠 만큼은 세게, 공격보다는 확실히 약하게
        [Tooltip("평소와 빠른 스윙 사이를 오가는 데 걸리는 시간(초)")]
        [SerializeField] private float powerBlendTime = 0.1f; // 버튼을 누르고 떼는 순간 팔이 툭 튀지 않게
        [Tooltip("켜면 팔이 swingArc 범위 안에서만 돈다. 끄면 360도 자유롭게 돈다")]
        [SerializeField] private bool limitSwingArc = false; // 원하는 방향으로 공격할 수 있게 기본은 제한 없음
        [Tooltip("limitSwingArc가 켜져 있을 때 팔이 움직일 수 있는 범위(도). 바로 위를 가운데로 양쪽 절반씩. 180 = 수평까지, 200 = 수평보다 10도 아래까지")]
        [SerializeField, Range(90f, 360f)] private float swingArc = 200f; // 팔이 발밑을 지나가지 않게 막는 범위
        [Header("마우스 속도 제한")]
        [Tooltip("켜면 팔이 마우스가 움직이는 속도보다 많이 빨리 돌지 않는다. 마우스가 어깨 가까이를 천천히 지나갈 때 팔이 반 바퀴 휙 돌아 찌가 미친 듯이 도는 것을 막는다")]
        [SerializeField] private bool limitByMouseSpeed = true; // 마우스를 천천히 움직이면 팔도 천천히 돌게
        [Tooltip("마우스가 거의 안 움직여도 팔이 돌 수 있는 최소 속도(도/초)")]
        [SerializeField] private float minTurnSpeed = 120f; // 조준을 맞출 때는 이 속도로 천천히 따라간다
        [Tooltip("마우스 속도 1(유닛/초)마다 팔 최고 속도가 늘어나는 양(도/초)")]
        [SerializeField] private float turnPerMouseSpeed = 40f; // 마우스를 빨리 휘두를수록 팔도 빨라진다
        [Tooltip("이보다 느린 마우스 움직임(유닛/초)은 팔 속도를 올리지 않는다")]
        [SerializeField] private float mouseSpeedDeadband = 3f; // 살짝 움직이는 것은 휘두르기로 치지 않는다
        [Tooltip("마우스가 멈춘 뒤에도 빠르기를 기억하는 시간(초). 짧으면 휘두르다 마우스를 멈출 때 팔도 바로 느려져 내리찍기가 약해진다")]
        [SerializeField] private float mouseSpeedMemory = 0.3f; // 0.15면 내리찍기가 57.5 -> 54로 약해졌다

        [Tooltip("마우스가 이 속도(유닛/초)보다 느리면 휘두르기로 보지 않는다. 팔꿈치가 천천히 움직이고 줄을 밀어 주는 힘(스윙 가이드)도 꺼진다")]
        [SerializeField] private float swingMouseSpeedMin = 3f; // A/D만 누르거나 마우스를 천천히 돌릴 때 찌가 발사되지 않게
        [Tooltip("마우스가 이 속도(유닛/초)보다 빠르면 완전한 휘두르기로 본다. 그 사이는 서서히 바뀐다")]
        [SerializeField] private float swingMouseSpeedFull = 12f; // 제대로 휘두를 때는 예전과 같은 힘이 나오게

        [Header("팔꿈치")]
        [Tooltip("켜면 팔이 팔꿈치에서 접힌다. 끄면 예전처럼 한 마디 팔")]
        [SerializeField] private bool useElbow = true; // 어깨 회전만으로는 너무 단순해서, 접고 펴는 동작으로 섬세하게 다루려고
        [Tooltip("팔꿈치 관절. 비우면 시작할 때 팔 그림을 나눠 자동으로 만든다")]
        [SerializeField] private Transform elbow; // 아래팔과 낚싯대가 이 아래에 붙는다
        [Tooltip("어깨에서 팔꿈치까지 길이(유닛). 시작할 때 팔 그림과 팔꿈치 위치를 이 길이로 맞춘다")]
        [SerializeField] private float upperArmLen = 0.525f; // 위팔 길이. 예전 0.35의 1.5배
        [Tooltip("팔꿈치에서 손까지 길이(유닛). 낚싯대가 이 끝에 붙는다")]
        [SerializeField] private float forearmLen = 0.525f; // 아래팔 길이. 예전 0.35의 1.5배
        [Tooltip("팔꿈치가 접히는 최대 각도(도). 0 = 접히지 않음")]
        [SerializeField, Range(0f, 150f)] private float maxElbowBend = 90f; // 펴짐(0)과 직각(90) 사이만 움직이게
        [Tooltip("마우스가 어깨에서 이 거리(유닛)보다 가까우면 팔꿈치가 끝까지 접힌다")]
        [SerializeField] private float foldNearDistance = 1f; // 마우스를 몸 가까이 당기면 팔을 접는다
        [Tooltip("마우스가 어깨에서 이 거리(유닛)보다 멀면 팔이 쭉 펴진다")]
        [SerializeField] private float foldFarDistance = 3f; // 마우스를 멀리 밀면 팔을 뻗는다(찌르기)
        [Tooltip("팔꿈치가 1초에 접히거나 펴지는 최대 각도. 작을수록 묵직하다")]
        [SerializeField] private float elbowSpeed = 400f; // 팔꿈치가 순식간에 펴지면 다시 가벼워지므로 속도를 제한한다
        [Tooltip("휘두르지 않을 때(마우스가 느릴 때) 팔꿈치가 1초에 움직이는 최대 각도")]
        [SerializeField] private float elbowIdleSpeed = 120f; // 맵 끝에서 걷기만 해도 마우스까지 거리가 변해 팔꿈치가 확 펴지며 찌를 던졌다
        [Tooltip("켜면 A/D(좌우 이동)를 누를 때만 팔 방향이 뒤집힌다. 끄면 예전처럼 마우스가 몸 왼쪽에 가면 뒤집힌다")]
        [SerializeField] private bool flipByMoveKeys = true; // 마우스로 휘두를 때마다 팔이 뒤집히면 궤도가 꼬여서, 이동 방향으로만 정한다
        [SerializeField] private bool flipWhenAimingLeft = true; // flipByMoveKeys가 꺼져 있을 때만: 왼쪽을 조준하면 팔을 뒤집는다
        [Tooltip("A/D로 돌아설 때 팔이 뒤집히는 속도. 2 = 0.5초에 다 뒤집힘. 크면 낚싯대 끝이 순식간에 반대편으로 넘어가 추가 한 바퀴 휙 돈다")]
        [SerializeField] private float turnAroundSpeed = 3f; // 12일 때는 0.17초 만에 뒤집혀 추가 0.2초 만에 고리를 그리며 돌았다. 3이면 약 0.7초
        [Tooltip("좌우로 뒤집는 속도. 1초에 scale이 바뀌는 양 (2 = 뒤집기 전체가 1초)")]
        [SerializeField] private float flipSpeed = 12f; // 한 번에 뒤집으면 낚싯대 끝이 순간이동해 줄 끝 추가 튕기므로 천천히 뒤집는다

        private float facing = 1f; // A/D로 정한 바라보는 방향(1 = 오른쪽, -1 = 왼쪽). flipByMoveKeys일 때 flip이 이 값으로 간다
        private float flip = 1f; // 1 = 오른쪽 자세, -1 = 왼쪽 자세. 사이 값은 뒤집는 중. 낚싯대 꺾임 방향에 곱한다

        private PlayerInputReader input; // 마우스 화면 좌표를 읽어 오는 곳
        private float powerAmount; // 지금 빠른 스윙 정도(0 = 평소, 1 = 빠른 스윙)
        private float currentAngle; // 지금 팔 각도(도, 0 = 오른쪽, 반시계 방향이 +)
        private float currentFromUp; // 바로 위(90도)를 0으로 잰 지금 팔 각도. +는 왼쪽, -는 오른쪽. 범위 제한을 이 값으로 계산한다
        private float rodFromUp; // 낚싯대가 실제로 향하는 각도(currentFromUp과 같은 기준). 팔 각도를 늦게 따라간다
        private float rodVelocity; // 낚싯대가 휘는 속도(도/초). 스프링 계산에 쓴다
        private Vector2 lastMouseScreen; // 지난 프레임 마우스 화면 좌표(픽셀)
        private bool hasLastMouse; // 첫 프레임에는 이전 좌표가 없어서 속도를 0으로 본다
        private float smoothMouseSpeed; // 아주 짧게 평균 낸 마우스 속도(유닛/초). 프레임이 마우스 신호보다 잦을 때 속도가 튀는 것을 막는다
        private const float MouseSmoothTime = 0.02f; // 위 평균을 내는 시간(초). 길면 휘두르기 시작이 늦게 잡힌다
        private float recentSmoothSpeed; // smoothMouseSpeed의 최근 최고값(유닛/초). 휘두르려는 것인지(SwingIntent) 판단할 때만 쓴다
        private float recentMouseSpeed; // 최근 마우스 속도(유닛/초). 빠르게 올라가고 mouseSpeedMemory에 걸쳐 천천히 줄어든다. 팔 속도 제한에 쓴다
        private float armSpeed; // 지금 팔이 도는 속도(도/초). 가속을 쓸 때 0에서 swingTopSpeed까지 올라간다
        private float lastTurnSign; // 지난 프레임 팔이 돈 방향(+1/-1). 방향이 바뀌면 속도를 0부터 다시 올린다
        private float elbowBend; // 지금 팔꿈치가 접힌 각도(도, 0 = 쭉 폄). 실제 회전 방향은 flip을 곱한다
        private float rodBaseTilt; // 낚싯대가 팔에서 원래 꺾여 있는 각도(씬에 놓인 그대로). 늦춤은 이 각도에 더한다

        public float NormalSpeedRatio => normalSwingRatio; // FishingLine이 평소 추 최고 속도를 정할 때 읽는다
        public float PowerAmount => powerAmount; // 빠른 스윙 정도(0~1). FishingLine이 추 속도 상한을 고를 때 읽는다
        public float SwingIntent => Mathf.InverseLerp(swingMouseSpeedMin, swingMouseSpeedFull, recentSmoothSpeed); // 휘두르려는 정도(0~1). FishingLine이 스윙 가이드를 켤지 정할 때 읽는다
        public float ElbowBend => elbowBend; // 지금 팔꿈치 접힘(도). 나중에 찌르기 판정 등에 쓸 수 있다
        public float AimAngle => currentAngle; // 지금 팔 각도. 낚시(찌 던지기) 방향 등에 쓸 수 있다
        public float AngularSpeed { get; private set; } // 이번 프레임 팔 회전 속도(도/초, 부호 없음). 공격력 속도 배율에 쓸 예정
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
            currentFromUp = Mathf.DeltaAngle(90f, armPivot.eulerAngles.z);
            if (limitSwingArc) currentFromUp = Mathf.Clamp(currentFromUp, -swingArc * 0.5f, swingArc * 0.5f);
            currentAngle = 90f + currentFromUp;
            rodFromUp = currentFromUp;
            if (rod != null) rodBaseTilt = rod.localEulerAngles.z;
            if (useElbow && elbow == null) BuildElbow();
            if (useElbow && elbow != null) ApplyArmLengths();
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
        /// 낚싯대는 손(아래팔 끝)에서 0.05 안쪽에 잡는다. FishingLine은 낚싯대 끝(RodTip)을 따라가므로 따로 고칠 것이 없다.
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
                rod.localPosition = new Vector3(Mathf.Max(0f, forearmLen - 0.05f), rod.localPosition.y, rod.localPosition.z);
        }
        #endregion

        #region LateUpdate - 팔 회전
        /// <summary>
        /// 마우스 월드 좌표를 구해 그쪽으로 팔을 돌린다. Unity가 매 프레임, 카메라 이동 뒤에 호출한다.
        /// FishingLine은 이 뒤(실행 순서 1200)에 낚싯대 끝 위치를 읽어 줄을 그린다.
        /// 이유: 카메라가 움직이기 전에 계산하면 마우스 월드 좌표가 한 프레임 늦어 팔이 미세하게 떨린다.
        /// 각도를 "바로 위에서 얼마나 기울었나"로 바꿔 계산한다. 이 값은 머리 위를 지나 연속으로 이어지므로,
        /// 그 안에서 MoveTowards로 움직이면 왼쪽과 오른쪽 사이를 항상 머리 위로 넘어가고 발밑을 지나는 짧은 길은 쓰지 않는다.
        /// 마우스가 범위 밖(발밑)에 있으면 팔이 지금 있는 쪽의 끝에서 멈춘다. 그래야 마우스가 발밑을 좌우로 지날 때 팔이 반대편으로 튀지 않는다.
        /// </summary>
        private void LateUpdate()
        {
            if (aimCamera == null) return;
            UpdateMouseSpeed(input.AimScreenPosition); // 팔꿈치와 팔 속도 제한이 모두 쓰므로 맨 먼저 잰다

            Vector3 screen = input.AimScreenPosition;
            screen.z = armPivot.position.z - aimCamera.transform.position.z; // 카메라에서 팔까지 거리
            Vector2 mouseWorld = aimCamera.ScreenToWorldPoint(screen);
            Vector2 toMouse = mouseWorld - (Vector2)armPivot.position;
            if (toMouse.sqrMagnitude < 0.0001f) return; // 마우스가 어깨 위에 있으면 방향이 없으므로 그대로 둔다

            float targetAngle = Mathf.Atan2(toMouse.y, toMouse.x) * Mathf.Rad2Deg;
            if (useElbow && elbow != null)
            {
                // 마우스 거리로 팔꿈치를 접고 편다. 가까우면 maxElbowBend, 멀면 0.
                float extend = Mathf.InverseLerp(foldNearDistance, foldFarDistance, toMouse.magnitude);
                elbowBend = Mathf.MoveTowards(elbowBend, maxElbowBend * (1f - extend), Mathf.Lerp(elbowIdleSpeed, elbowSpeed, SwingIntent) * Time.deltaTime);
                // 팔꿈치가 접힌 만큼 어깨를 반대로 반만 돌려서, 팔 전체(어깨~손)가 여전히 마우스 쪽을 향하게 한다.
                targetAngle -= elbowBend * 0.5f * flip;
            }
            else elbowBend = 0f;
            float blendStep = powerBlendTime > 0f ? Time.deltaTime / powerBlendTime : 1f;
            powerAmount = Mathf.MoveTowards(powerAmount, input.PowerSwingHeld ? 1f : 0f, blendStep);
            float maxTurnSpeed = swingTopSpeed * Mathf.Lerp(normalSwingRatio, 1f, powerAmount); // 이번 프레임 팔 최고 속도

            float previous = currentFromUp;
            float targetFromUp = Mathf.DeltaAngle(90f, targetAngle);
            if (limitByMouseSpeed) maxTurnSpeed = Mathf.Min(maxTurnSpeed, MouseTurnLimit());
            maxTurnSpeed = AccelerateArm(targetFromUp, maxTurnSpeed);
            if (limitSwingArc)
            {
                float half = swingArc * 0.5f;
                if (Mathf.Abs(targetFromUp) > half)
                    targetFromUp = currentFromUp >= 0f ? half : -half; // 발밑이면 지금 쪽 끝에 머문다
                currentFromUp = Mathf.MoveTowards(currentFromUp, targetFromUp, maxTurnSpeed * Time.deltaTime);
            }
            else
            {
                // 제한 없음: 마우스 쪽으로 가까운 방향으로 돈다. -180/180 경계(발밑)를 넘을 수 있어 각도를 다시 감싼다.
                currentFromUp = Mathf.DeltaAngle(0f, Mathf.MoveTowardsAngle(currentFromUp, targetFromUp, maxTurnSpeed * Time.deltaTime));
            }
            currentAngle = 90f + currentFromUp;
            AngularSpeed = Time.deltaTime > 0f ? Mathf.Abs(Mathf.DeltaAngle(previous, currentFromUp)) / Time.deltaTime : 0f;

            armPivot.rotation = Quaternion.Euler(0f, 0f, currentAngle);
            if (elbow != null) elbow.localRotation = Quaternion.Euler(0f, 0f, elbowBend * flip); // 오른쪽을 볼 땐 위로, 왼쪽을 볼 땐 거울처럼 접힌다

            if (flipByMoveKeys)
            {
                // A/D를 누를 때만 방향을 정한다. 손을 떼면 마지막 방향을 그대로 둔다.
                float moveX = input.MoveX;
                if (Mathf.Abs(moveX) > 0.1f) facing = Mathf.Sign(moveX);
                flip = Mathf.MoveTowards(flip, facing, turnAroundSpeed * Time.deltaTime);
            }
            else if (flipWhenAimingLeft)
            {
                // 위팔이 아니라 팔 전체의 가운데 방향으로 판단한다. 위팔은 팔꿈치가 접힌 만큼(bend/2 x flip) 틀어져 있어서,
                // 위팔로 판단하면 발밑을 볼 때 뒤집기가 서로를 바꿔 매 프레임 왔다 갔다 하며 손이 떨렸다.
                float middleAngle = currentAngle + elbowBend * 0.5f * flip;
                bool left = Mathf.Abs(Mathf.DeltaAngle(middleAngle, 0f)) > 90f;
                flip = Mathf.MoveTowards(flip, left ? -1f : 1f, flipSpeed * Time.deltaTime);
            }

            UpdateRodLag();
        }
        #endregion

        #region UpdateMouseSpeed - 마우스 속도 재기
        /// <summary>
        /// 마우스가 화면에서 움직인 속도(유닛/초)를 재서 recentMouseSpeed와 recentSmoothSpeed에 넣는다. LateUpdate가 맨 먼저 호출한다.
        /// MouseTurnLimit(팔 속도 제한)과 SwingIntent(팔꿈치 속도, FishingLine의 스윙 가이드)가 이 값을 쓴다.
        /// 이유: 걷거나 카메라가 움직여도 속도로 치지 않게, 월드 좌표가 아니라 화면 픽셀 이동량을 유닛으로 바꿔 쓴다.
        /// 프레임이 마우스 신호보다 잦으면 한 프레임에 몰려 들어온 이동이 실제보다 몇 배 빠르게 보이므로, 휘두르기 판단에는 짧게 평균 낸 값을 쓴다.
        /// 팔 속도 제한은 평균 내지 않은 값을 그대로 쓴다. 평균을 쓰면 지금 맞춰 둔 휘두르기 손맛이 약해지기 때문이다.
        /// </summary>
        private void UpdateMouseSpeed(Vector2 screen)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float speed = 0f;
            if (hasLastMouse && Screen.height > 0)
            {
                float unitsPerPixel = aimCamera.orthographic ? 2f * aimCamera.orthographicSize / Screen.height : 0.01f;
                speed = (screen - lastMouseScreen).magnitude * unitsPerPixel / dt;
            }
            lastMouseScreen = screen;
            hasLastMouse = true;
            smoothMouseSpeed = Mathf.Lerp(speed, smoothMouseSpeed, Mathf.Exp(-dt / MouseSmoothTime));
            float decay = mouseSpeedMemory > 0f ? Mathf.Exp(-dt / mouseSpeedMemory) : 0f;
            recentMouseSpeed = Mathf.Max(speed, recentMouseSpeed * decay);
            recentSmoothSpeed = Mathf.Max(smoothMouseSpeed, recentSmoothSpeed * decay);
        }
        #endregion

        #region MouseTurnLimit - 마우스 속도로 팔 속도 제한
        /// <summary>
        /// 최근 마우스 속도로 이번 프레임 팔 최고 속도를 정한다. LateUpdate가 AccelerateArm 전에 호출한다. 속도는 UpdateMouseSpeed가 잰다.
        /// 이유: 팔은 마우스 "방향"을 따라가서, 마우스가 어깨 바로 옆을 천천히 지나가도 방향은 순식간에 180도 바뀐다.
        /// 그러면 팔이 최고 속도로 반 바퀴 돌고 찌가 2~3바퀴 휙 돈다. 마우스 자체가 느리면 팔도 느리게 돌게 해서 막는다.
        /// 어깨 주변에 반응하지 않는 영역을 두는 방법은 마우스가 그 영역을 벗어날 때 팔이 튀어서 오히려 나빴다.
        /// </summary>
        private float MouseTurnLimit() =>
            Mathf.Max(minTurnSpeed, turnPerMouseSpeed * (recentMouseSpeed - mouseSpeedDeadband));
        #endregion

        #region AccelerateArm - 팔 가속
        /// <summary>
        /// 이번 프레임에 팔이 돌 수 있는 속도를 정한다. LateUpdate가 팔을 돌리기 직전에 호출한다.
        /// 팔이 멈춰 있거나 도는 방향이 바뀌면 속도를 0부터 swingAcceleration으로 올려, 최고 속도(maxTurnSpeed)를 넘지 않게 한다.
        /// 이유: 바로 최고 속도로 돌면 마우스를 막 흔들기만 해도 추가 늘 빨라서 "무지성 휘두르기"가 된다.
        /// 출발만 느리게 하면 막 흔들 때는 약하고, 크게 제대로 휘두를 때는 최고 속도에 닿아 내리찍기 힘은 거의 그대로다.
        /// 예전에 넣었던 팔 가속(롤백함)은 멈출 때도 감속해서 팔이 목표를 지나쳐 이상하게 돌았다. 이 방식은 감속 없이 목표에서 바로 멈춘다.
        /// </summary>
        private float AccelerateArm(float targetFromUp, float maxTurnSpeed)
        {
            if (swingAcceleration <= 0f) return maxTurnSpeed; // 0이면 예전처럼 바로 최고 속도
            float remaining = limitSwingArc ? targetFromUp - currentFromUp : Mathf.DeltaAngle(currentFromUp, targetFromUp);
            float sign = Mathf.Sign(remaining);
            if (Mathf.Abs(remaining) < 0.5f || sign != lastTurnSign) armSpeed = 0f; // 멈췄거나 반대로 돌기 시작하면 처음부터
            lastTurnSign = Mathf.Abs(remaining) < 0.5f ? 0f : sign;
            armSpeed = Mathf.Min(maxTurnSpeed, armSpeed + swingAcceleration * Time.deltaTime);
            return armSpeed;
        }
        #endregion

        #region UpdateRodLag - 낚싯대 탄성
        /// <summary>
        /// 낚싯대 각도를 스프링(rodStiffness)과 감쇠(rodDamping)로 팔 각도 쪽으로 당기고, 그 차이만큼 낚싯대를 팔에서 더 꺾는다. LateUpdate가 팔을 돌린 뒤 호출한다.
        /// 실제 낚싯대처럼 휘두를 때 뒤로 휘고, 팔이 멈추면 반대로 튕겨 그 힘이 줄과 추로 전달된다.
        /// 프레임 시간이 길어도 스프링이 폭주하지 않게 4번으로 나눠 계산한다.
        /// FishingLine은 낚싯대 끝(RodTip)을 줄 시작점으로 쓰므로, 줄도 이 휘청임을 그대로 받는다.
        /// 이유: 줄 시작점만 따로 늦추면 줄이 낚싯대 끝에서 떨어져 보인다. 낚싯대 자체를 늦춰야 그림과 줄이 맞는다.
        /// 팔과 같은 "바로 위 기준" 각도로 계산해서, 낚싯대도 발밑으로 돌아가지 않는다.
        /// 좌우 뒤집기는 ArmPivot의 scale이 아니라 낚싯대 꺾임 각도(rodBaseTilt x flip)로 한다.
        /// scale.y를 1 -> 0 -> -1로 바꾸면 0을 지날 때 낚싯대가 팔 위로 납작해져 끝이 튀고, 그 힘으로 추가 여러 바퀴 돈다.
        /// 나중에 그림을 좌우 반전해야 하면 SpriteRenderer.flipY처럼 그림만 뒤집고, RodTip의 부모 scale은 건드리지 않는다.
        /// </summary>
        private void UpdateRodLag()
        {
            if (rod == null) return; // rod가 없으면 좌우 뒤집기도 하지 않는다
            // 낚싯대가 따라갈 각도 = 손(아래팔) 방향. 팔꿈치가 있으면 어깨 각도에 접힌 각도를 더한다.
            bool onElbow = elbow != null && rod.parent == elbow;
            float handFromUp = onElbow ? Mathf.DeltaAngle(0f, currentFromUp + elbowBend * flip) : currentFromUp;
            const int SubSteps = 4;
            float h = Time.deltaTime / SubSteps;
            for (int i = 0; i < SubSteps; i++)
            {
                // DeltaAngle: 팔이 발밑(-180/180 경계)을 지나도 낚싯대가 반대로 한 바퀴 돌지 않게 짧은 쪽 차이를 쓴다
                float accel = rodStiffness * Mathf.DeltaAngle(rodFromUp, handFromUp) - rodDamping * rodVelocity;
                rodVelocity += accel * h;
                rodFromUp = Mathf.DeltaAngle(0f, rodFromUp + rodVelocity * h);
            }
            float lag = Mathf.DeltaAngle(handFromUp, rodFromUp); // 손보다 뒤처진 각도
            rod.localRotation = Quaternion.Euler(0f, 0f, rodBaseTilt * flip + lag);
        }
        #endregion
    }
}
