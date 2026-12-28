using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 마우스 쪽으로 팔과 낚싯대를 돌린다. 찌는 팔을 끌어당기지 못하고, 무거울수록 팔이 느려지기만 한다.
    /// - 팔은 한 마디이고 낚싯대와 한 덩어리로 어깨에서만 돈다. 그래서 낚싯대 끝은 어깨를 중심으로 한 원(Reach) 위에서만 움직인다.
    ///   팔꿈치가 있을 때는 마우스 거리에 따라 낚싯대가 접혀 휘두르는 궤도가 계속 달라졌다.
    /// - 회전(TurnArm): 낚싯대 끝의 속도가 마우스 속도의 followGain배를 넘지 못한다. 살짝 움직이면 살짝만 돈다.
    ///   이 제한이 없으면 마우스가 어깨 근처를 지날 때 방향이 순식간에 바뀌어 찌가 발사된다.
    /// - 무게(CarryWeight): FishingLine이 찌 무게를 알려 준다. 무거울수록 팔의 최고 속도와 가속이 줄어 출발이 묵직해진다.
    ///   예전에는 찌가 줄로 낚싯대 끝을 되당겼는데, 찌의 관성에 팔이 끌려다녀 조준이 마음대로 되지 않았다.
    /// - 휘두르는 힘(Strength): 캐릭터의 SwingForce가 클수록 찌를 그만큼 가볍게 느낀다. 200이면 지금과 같다. 콤보를 이으면 ComboCounter가 StrengthBoost로 더 키운다.
    /// - 순간 가속(UpdateBurst): 휘두르며 좌클릭하면 팔이 마우스를 지나쳐 확 내려치고, FishingLine도 BurstAmount를 읽어 찌를 같은 방향으로 민다.
    /// - 스킬(DriveTo): 스킬을 쓰는 동안에는 MaceSkillSlots가 정한 각도를 그대로 따르고, 끝나면 마우스 쪽으로 돌아온다.
    /// - 자세(PoseTo): 낚싯대 끝 위치에 팔 그림을 맞춘다. 그림만 바꾸므로 A/D로 뒤집혀도 찌는 움직이지 않는다.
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
        [SerializeField] private float armTopSpeed = 30f; // 20은 팔이 답답하게 늦었다. 더 올리면 팔만 먼저 도착하고 찌가 채찍처럼 뒤늦게 튄다
        [Tooltip("마우스가 멈춘 뒤 빠르기를 기억하는 시간(초). 크면 휘두른 뒤 끝까지 따라가고, 작으면 바로 느려진다")]
        [SerializeField] private float swingMemory = 0.5f; // 휘두르다 마우스를 멈춰도 끝까지 따라가게. 0.15일 때는 목표까지 한참 남기고 느려졌다

        [Header("팔 무게감")]
        [Tooltip("우클릭 중 낚싯대 끝이 빨라지는 정도(유닛/초^2, 찌 무게 1 기준). 작을수록 출발이 묵직하다")]
        [SerializeField] private float tipAcceleration = 200f; // 무거운 것을 휘두르듯 처음엔 느리다가 점점 빨라지게
        [Tooltip("목표에 다가갈 때 느려지는 정도(유닛/초^2). 클수록 끝에서 딱 멈춘다")]
        [SerializeField] private float tipBraking = 250f; // 너무 크면 팔이 뚝 멈추면서 찌가 채찍처럼 튄다
        [Tooltip("찌 무게가 팔 최고 속도를 얼마나 줄이는지. 0 = 영향 없음, 0.5 = 무게 4배면 속도 절반, 1 = 무게에 반비례")]
        [SerializeField, Range(0f, 1f)] private float weightSlowdown = 0.5f; // 물고기마다 무게가 달라질 때 차이를 정한다
        [Tooltip("평소 가속과 낚싯대 끝, 찌의 최고 속도 = 우클릭 값 x 이 비율")]
        [SerializeField, Range(0.1f, 1f)] private float normalSwingRatio = 0.75f; // 평소에도 땅을 칠 만큼은 세게, 공격보다는 약하게
        [Tooltip("평소와 빠른 스윙 사이를 오가는 데 걸리는 시간(초)")]
        [SerializeField] private float powerBlendTime = 0.1f; // 버튼을 누르고 떼는 순간 속도가 툭 튀지 않게

        [Header("순간 가속 (좌클릭)")]
        [Tooltip("순간 가속 동안 팔의 최고 속도와 가속에 곱하는 값. 1 = 효과 없음")]
        [SerializeField, Range(1f, 4f)] private float burstArmSpeed = 2f; // 찌만 빨라지면 팔과 따로 노는 것처럼 보여서 팔도 같이 친다
        [Tooltip("순간 가속 동안 팔이 마우스를 지나쳐 더 내려치는 각도(도). 0 = 마우스까지만")]
        [SerializeField, Range(0f, 150f)] private float burstOvershoot = 60f; // 마우스에서 멈추면 아무리 빨라도 티가 안 난다. 동작이 커져야 눌렀다는 느낌이 난다
        [Tooltip("순간 가속이 최대로 이어지는 시간(초)")]
        [SerializeField] private float burstHold = 0.15f; // 누르자마자 줄어들면 티가 나지 않아서 잠깐 최대를 유지한다
        [Tooltip("순간 가속 사이의 간격(초). 꾹 누르고 휘두르면 이 간격마다 터지고, 연타해도 이보다 빨리 터지지 않는다")]
        [SerializeField] private float burstInterval = 0.5f; // 박자처럼 규칙적으로 터지게. 너무 짧으면 계속 빠른 상태가 된다

        [Header("팔 그림")]
        [Tooltip("어깨에서 손까지 길이(유닛). 시작할 때 팔 그림을 이 길이로 맞춘다")]
        [SerializeField] private float armLength = 1.05f; // 두 마디였을 때 위팔과 아래팔을 합친 길이
        [Tooltip("팔 방향에서 낚싯대가 위로 꺾인 각도(도)")]
        [SerializeField, Range(0f, 90f)] private float rodTilt = 35f; // 낚싯대를 비스듬히 든 모습. 휘두르는 동안 변하지 않는다

        private const float GripInset = 0.05f; // 낚싯대를 팔 끝에서 이만큼 안쪽에 쥔다(유닛)
        private const float BurstFadeTime = 0.08f; // 순간 가속이 끝날 때 줄어드는 시간(초). 뚝 끊기지 않게
        private const float BurstWaitTime = 0.25f; // 휘두르기보다 먼저 누른 좌클릭을 기억하는 시간(초)
        private const float BurstMinSpeed = 4f; // 낚싯대 끝이 이보다 느리면(유닛/초) 휘두르는 것으로 보지 않는다. 걸어서 돌 때(settleSpeed 3)는 터지지 않게
        private const float BurstReturnTime = 0.6f; // 지나친 팔이 마우스로 빨리 돌아오는 시간(초)
        private const float BurstReturnSpeed = 8f; // 그때 낚싯대 끝의 속도(유닛/초). 마우스가 멈춰 있어도 답답하지 않게 돌아온다
        private const float LungeReturnSpeed = 6f; // 스킬이 끝난 뒤 내밀었던 팔이 제자리로 돌아오는 속도(유닛/초)
        private const float MouseSmoothTime = 0.02f; // 마우스 속도를 평균 내는 시간(초). 프레임이 마우스 신호보다 잦을 때 속도가 튀는 것을 막는다

        private PlayerInputReader input; // 마우스 좌표, 우클릭, A/D를 읽어 오는 곳
        private PlayerStats stats; // 캐릭터 데이터를 넣는 칸. 없거나 비어 있으면 지금 조작감 그대로다
        private Vector2 tipOffset; // 지금 낚싯대 끝 위치(어깨 기준). FishingLine이 줄의 시작점으로 쓴다
        private float tipSpeed; // 낚싯대 끝이 원을 도는 속도(유닛/초, 반시계 +)
        private Vector2 lastMouseScreen; // 지난 프레임 마우스 화면 좌표(픽셀)
        private bool hasLastMouse; // 첫 프레임에는 이전 좌표가 없어서 속도를 0으로 본다
        private float smoothMouseSpeed; // 짧게 평균 낸 마우스 속도(유닛/초)
        private float recentMouseSpeed; // 최근 마우스 속도의 최고값. swingMemory에 걸쳐 줄어든다
        private float powerAmount; // 지금 빠른 스윙 정도(0 = 평소, 1 = 우클릭)
        private float rodLength = 1.44f; // 손에서 낚싯대 끝까지 길이. 시작할 때 RodTip 위치로 잰다
        private float reach = 2.33f; // 어깨에서 낚싯대 끝까지 거리. 시작할 때 팔 길이, 낚싯대 길이, 꺾인 각도로 계산한다
        private float tipLead; // 팔 방향과 낚싯대 끝 방향 사이 각도(도). 낚싯대가 꺾여 있어서 생긴다
        private float burstTimer = -100f; // 순간 가속이 끝날 때까지 남은 시간(초). 0 이하면 꺼진 상태이고, 끝난 뒤 지난 시간도 여기서 읽는다
        private float burstCooldownLeft; // 순간 가속을 다시 쓸 수 있을 때까지 남은 시간(초)
        private float burstRequest; // 좌클릭을 기억하는 남은 시간(초). 이 안에 휘두르기 시작하면 터진다
        private float burstTurn = 1f; // 순간 가속이 터질 때 돌던 방향(1 = 반시계, -1 = 시계)
        private Vector3 pivotRest; // 팔을 내밀지 않았을 때 어깨 회전축 위치(플레이어 기준)
        private Vector2 lungeOffset; // 팔 그림을 어깨에서 옮긴 거리(유닛). 어깨 위치를 구할 때 다시 뺀다
        private float lunge; // 스킬이 팔을 앞으로 내민 거리(유닛). 음수면 뒤로 당긴 것
        private bool driven; // 이번 프레임에 스킬이 팔을 움직이는지. DriveTo가 켜고 LateUpdate가 끈다
        private float drivenAngle; // 스킬이 정한 낚싯대 끝 각도(도)
        private float facing = 1f; // 바라보는 방향(1 = 오른쪽, -1 = 왼쪽). A/D를 누를 때만 바뀐다

        public Vector2 ShoulderPosition => (Vector2)armPivot.position - lungeOffset; // 어깨 월드 위치. FishingLine이 낚싯대 끝 계산의 기준으로 쓴다
        public Vector2 TipOffset => tipOffset; // 낚싯대 끝 위치(어깨 기준). FishingLine이 읽는다
        public float CarryWeight { get; set; } = 1f; // 들고 있는 찌 무게. FishingLine이 넣어 준다
        public float Reach => reach + lunge; // 어깨에서 낚싯대 끝까지 거리. FishingLine이 끝을 이 원 위에 둔다
        public float SwingSpeed => Mathf.Min(TopSpeed, recentMouseSpeed * followGain * BurstRatio); // 마우스가 요구하는 낚싯대 끝 속도(유닛/초). FishingLine이 휘두르는 중인지 판단할 때 읽는다
        private float PowerRatio => Mathf.Lerp(normalSwingRatio, 1f, powerAmount); // 평소에는 normalSwingRatio, 우클릭 중에는 1
        private PlayerData Data => PlayerStats.Read(stats); // 지금 캐릭터 데이터. 없으면 null
        public float StrengthBoost { get; set; } = 1f; // 팔 힘에 곱하는 값. 콤보가 오르면 ComboCounter가 키우고, 끊기면 1로 되돌린다
        private float Strength => (Data != null ? Data.SwingForce / tipAcceleration : 1f) * StrengthBoost; // 팔 힘(지금 = 1배). SwingForce가 tipAcceleration(200)과 같으면 1이다
        private float FeltWeight => Mathf.Max(0.1f, CarryWeight / Mathf.Max(0.1f, Strength)); // 힘까지 따져 팔이 느끼는 무게. 힘이 2배면 무게 2짜리를 1처럼 휘두른다
        private float ArmSpeedRatio => 1f / Mathf.Pow(FeltWeight, weightSlowdown); // 느끼는 무게에 따른 팔 속도 비율(1 = 지금). 힘이 세면 1을 넘는다
        public float WeightSpeedRatio => Mathf.Min(1f, ArmSpeedRatio); // 무게 때문에 느려진 비율. FishingLine이 휘두르기 기준 속도에, MaceSkillSlots가 스킬 속도에 곱한다. 1을 넘기면 힘센 캐릭터가 오히려 더 빨리 휘둘러야 인정된다
        private float TopSpeed => armTopSpeed * PowerRatio * ArmSpeedRatio * BurstRatio; // 지금 낚싯대 끝 최고 속도. 무거울수록 느리고 힘이 셀수록 빠르다
        public float BurstAmount => Mathf.Clamp01(burstTimer / BurstFadeTime); // 순간 가속 정도(0~1). FishingLine이 찌를 미는 힘과 잔상에 쓴다
        public float BurstTurn => burstTurn; // 순간 가속이 미는 방향(1 = 반시계). FishingLine이 읽는다
        private float BurstRatio => Mathf.Lerp(1f, burstArmSpeed, BurstAmount); // 순간 가속으로 팔이 빨라진 비율
        public float TipAngle => Mathf.Atan2(tipOffset.y, tipOffset.x) * Mathf.Rad2Deg; // 지금 낚싯대 끝 각도(도). 스킬이 시작 자세로 쓴다
        public float MouseAngle => TryGetMouseAngle(input.AimScreenPosition, out float angle) ? angle : TipAngle; // 어깨에서 마우스를 보는 각도(도). 스킬이 겨눌 때 읽는다
        public bool LeftClickTaken { get; set; } // 좌클릭을 스킬이 쓰는지. 켜지면 순간 가속을 하지 않는다. MaceSkillSlots가 정한다
        public bool RightClickTaken { get; set; } // 우클릭을 스킬이 쓰는지. 켜지면 빠른 스윙을 하지 않는다. MaceSkillSlots가 정한다
        public float PowerAmount => powerAmount; // 빠른 스윙 정도(0~1). FishingLine이 찌 속도 상한을 고를 때 읽는다
        public float NormalSpeedRatio => normalSwingRatio; // 평소 비율. FishingLine이 찌 속도 상한에 곱한다

        #region Awake - 컴포넌트 준비
        /// <summary>
        /// 입력과 카메라를 찾고 팔 길이와 낚싯대 길이를 준비한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 첫 위치를 정면 위로 정해 둬야 FishingLine이 줄을 처음 늘어뜨릴 때 낚싯대 끝 위치가 정해져 있다.
        /// </summary>
        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            stats = GetComponent<PlayerStats>();
            if (aimCamera == null) aimCamera = Camera.main;
            if (armPivot == null || rod == null)
            {
                Debug.LogError($"{name}: PlayerArmAim에 armPivot(어깨)이나 rod(낚싯대)가 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }
            BuildSingleArm();
            pivotRest = armPivot.localPosition;
            Transform tip = rod.Find("RodTip");
            if (tip != null) rodLength = tip.localPosition.x;
            float tilt = rodTilt * Mathf.Deg2Rad;
            Vector2 straightTip = new Vector2(armLength - GripInset + rodLength * Mathf.Cos(tilt), rodLength * Mathf.Sin(tilt)); // 팔이 0도일 때 낚싯대 끝
            reach = straightTip.magnitude;
            tipLead = Mathf.Atan2(straightTip.y, straightTip.x) * Mathf.Rad2Deg;
            tipOffset = new Vector2(1f, 1f).normalized * reach;
            PoseTo();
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
        /// 마우스 속도, 우클릭, A/D를 읽고 팔을 돌린다. Unity가 매 프레임 카메라 이동 뒤에 호출한다.
        /// 바로 다음에 FishingLine(1200)이 낚싯대 끝 위치를 읽어 줄과 찌를 계산한다.
        /// 이유: 카메라가 움직이기 전에 계산하면 마우스 월드 좌표가 한 프레임 늦어 팔이 미세하게 떨린다.
        /// </summary>
        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (aimCamera == null) return;
            if (dt <= 0f)
            {
                lastMouseScreen = input.AimScreenPosition; // 멈칫하는 동안(HitFeedback) 움직인 마우스가 다음 프레임에 몰려 팔이 튀지 않게
                return;
            }

            float blendStep = powerBlendTime > 0f ? dt / powerBlendTime : 1f;
            powerAmount = Mathf.MoveTowards(powerAmount, input.PowerSwingHeld && !RightClickTaken ? 1f : 0f, blendStep);
            if (Mathf.Abs(input.MoveX) > 0.1f) facing = Mathf.Sign(input.MoveX);

            Vector2 mouse = input.AimScreenPosition; // 마우스 화면 좌표(픽셀)
            UpdateMouseSpeed(mouse, dt);
            if (driven)
            {
                FollowSkill();
            }
            else
            {
                lunge = Mathf.MoveTowards(lunge, 0f, LungeReturnSpeed * dt);
                TurnArm(mouse, dt);
                UpdateBurst(dt);
            }
            PoseTo();
        }
        #endregion

        #region DriveTo - 스킬이 팔 움직이기
        /// <summary>
        /// 이번 프레임의 낚싯대 끝 각도(도)와 팔을 내미는 거리를 정한다. MaceSkillSlots가 스킬 동안 매 프레임 호출한다.
        /// 이유: 매 프레임 불러야만 유지되게 하면, 스킬이 어떻게 끝나든 다음 프레임에 저절로 마우스 조준으로 돌아온다.
        /// </summary>
        public void DriveTo(float angle, float forward)
        {
            driven = true;
            drivenAngle = angle;
            lunge = forward;
        }
        #endregion

        #region FollowSkill - 스킬 자세 따르기
        /// <summary>
        /// 낚싯대 끝을 스킬이 정한 각도에 놓는다. DriveTo가 불린 프레임에 LateUpdate가 TurnArm 대신 호출한다.
        /// 순간 가속은 방금 끝난 상태로 둔다. 이유: 스킬이 끝난 뒤 팔이 BurstReturnSpeed로 빨리 돌아오고, 돌아오는 동안 거꾸로 터지지 않는다.
        /// </summary>
        private void FollowSkill()
        {
            driven = false;
            float rad = drivenAngle * Mathf.Deg2Rad;
            tipOffset = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * Reach;
            tipSpeed = 0f;
            burstTimer = burstRequest = 0f;
        }
        #endregion

        #region UpdateBurst - 좌클릭 순간 가속
        /// <summary>
        /// 좌클릭하면 순간 가속을 터뜨린다. LateUpdate가 팔을 돌린 뒤 매 프레임 호출한다.
        /// 꾹 누르고 있으면 휘두르는 동안 burstInterval마다 반복해서 터진다.
        /// 낚싯대가 돌고 있으면 바로, 아직이면 BurstWaitTime 안에 돌기 시작할 때 터진다. 끝까지 돌지 않으면 아무 일도 없고 대기 시간도 쓰지 않는다.
        /// 팔은 TopSpeed와 가속에 BurstRatio를 곱하고, 찌는 FishingLine의 ApplyBurst가 BurstTurn 방향으로 민다.
        /// 이유: 사람은 휘두르기 시작할 때 거의 동시에 누른다. 휘두르기가 인정된 뒤에만 받으면 대부분의 클릭이 사라진다.
        /// </summary>
        private void UpdateBurst(float dt)
        {
            burstTimer -= dt;
            burstCooldownLeft -= dt;
            burstRequest -= dt;
            if (LeftClickTaken) return;
            if (input.SwingBurstPressed) burstRequest = BurstWaitTime;
            if (!input.SwingBurstHeld && burstRequest <= 0f) return;
            if (burstCooldownLeft > 0f || Mathf.Abs(tipSpeed) < BurstMinSpeed) return;
            // 지나친 팔이 저절로 돌아오는 중이면 거꾸로 터지므로, 마우스를 실제로 움직이고 있을 때만 받는다
            bool returning = burstTimer > -BurstReturnTime;
            if (returning && smoothMouseSpeed * followGain < BurstMinSpeed) return;
            burstTurn = Mathf.Sign(tipSpeed);
            burstTimer = burstHold + BurstFadeTime;
            burstCooldownLeft = burstInterval;
            burstRequest = 0f;
        }
        #endregion

        #region UpdateMouseSpeed - 마우스 속도 재기
        /// <summary>
        /// 마우스가 화면에서 움직인 속도(유닛/초)를 잰다. LateUpdate가 호출하고 TurnArm이 낚싯대 끝 최고 속도로 쓴다.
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

        #region TurnArm - 팔 돌리기
        /// <summary>
        /// 낚싯대 끝을 마우스 방향으로 돌린다. LateUpdate가 매 프레임 호출하고, 결과는 FishingLine이 TipOffset으로 읽는다.
        /// 최고 속도는 마우스 속도(x followGain)와 찌 무게로 정한다. 마우스가 어깨 바로 옆을 지나 방향이 순식간에 바뀌어도 천천히 넘어간다.
        /// 출발은 tipAcceleration으로 서서히 빨라지고(무거울수록 천천히, 캐릭터의 힘이 셀수록 빨리), 목표 앞에서는 tipBraking으로 멈출 수 있는 속도까지만 낸다.
        /// 이유: 무게를 힘이 아니라 속도와 가속에만 반영하면, 팔은 항상 마우스 쪽으로만 움직이고 찌에 끌려다니지 않는다.
        /// </summary>
        private void TurnArm(Vector2 screen, float dt)
        {
            if (!TryGetMouseAngle(screen, out float goal)) return; // goal = 마우스 각도. 방향이 없으면 그대로 둔다
            float angle = TipAngle; // 지금 각도
            float left = Mathf.DeltaAngle(angle, goal) * Mathf.Deg2Rad * reach; // 원을 따라 남은 거리(부호 있음)

            left += burstTurn * burstOvershoot * Mathf.Deg2Rad * reach * BurstAmount; // 순간 가속 동안에는 마우스를 지나쳐 내려친다

            float limit = Mathf.Max(Mathf.Min(settleSpeed, TopSpeed), SwingSpeed); // 지금 낼 수 있는 최고 속도
            if (BurstAmount > 0f) limit = TopSpeed; // 마우스가 이미 멈췄어도 끝까지 내려친다
            else if (burstTimer > -BurstReturnTime) limit = Mathf.Max(limit, Mathf.Min(BurstReturnSpeed, TopSpeed));
            float stoppable = Mathf.Sqrt(2f * tipBraking * Mathf.Abs(left)); // 목표에서 멈출 수 있는 속도
            float want = Mathf.Sign(left) * Mathf.Min(limit, stoppable);
            bool braking = tipSpeed * want < 0f || Mathf.Abs(want) < Mathf.Abs(tipSpeed); // 느려지거나 방향을 바꾸는 중인지
            float rate = braking ? tipBraking : tipAcceleration * PowerRatio * BurstRatio / FeltWeight;
            tipSpeed = Mathf.MoveTowards(tipSpeed, want, rate * dt);

            float move = tipSpeed * dt; // 이번 프레임에 움직일 거리
            if (move * left >= 0f && Mathf.Abs(move) >= Mathf.Abs(left))
            {
                move = left; // 목표를 지나치지 않는다
                tipSpeed = left / dt;
            }
            float next = angle * Mathf.Deg2Rad + move / reach;
            tipOffset = new Vector2(Mathf.Cos(next), Mathf.Sin(next)) * Reach;
        }
        #endregion

        #region TryGetMouseAngle - 마우스 각도 구하기
        /// <summary>
        /// 어깨에서 마우스를 보는 각도(도)를 구한다. TurnArm과 MouseAngle(스킬 조준)이 쓴다.
        /// 마우스가 어깨 바로 위에 있으면 방향이 없으므로 false를 돌려준다.
        /// 이유: 휘두르기와 스킬이 같은 계산을 써야 같은 곳을 겨눈다.
        /// </summary>
        private bool TryGetMouseAngle(Vector2 screen, out float angle)
        {
            Vector3 point = screen;
            point.z = armPivot.position.z - aimCamera.transform.position.z; // 카메라에서 팔까지 거리
            Vector2 toMouse = (Vector2)aimCamera.ScreenToWorldPoint(point) - ShoulderPosition;
            angle = Mathf.Atan2(toMouse.y, toMouse.x) * Mathf.Rad2Deg;
            return toMouse.sqrMagnitude >= 0.0001f;
        }
        #endregion

        #region PoseTo - 팔 그림 맞추기
        /// <summary>
        /// 낚싯대 끝이 tipOffset 방향에 오도록 팔 그림을 돌린다. Awake와 LateUpdate가 호출한다.
        /// 낚싯대가 팔에서 꺾여 있으므로(tipLead) 그만큼 팔을 되돌려 놓고, 왼쪽을 볼 때는 거울처럼 반대로 꺾는다.
        /// 이유: 팔이 낚싯대 끝을 움직이는 게 아니라 끝에 팔을 맞춰야, 좌우로 뒤집혀도 찌가 채찍처럼 휘둘리지 않는다.
        /// </summary>
        private void PoseTo()
        {
            float tipAngle = TipAngle;
            lungeOffset = tipOffset.normalized * lunge; // 팔 길이는 그대로 두고 어깨째 앞뒤로 옮긴다
            armPivot.localPosition = new Vector3(pivotRest.x + lungeOffset.x, pivotRest.y + lungeOffset.y, pivotRest.z);
            armPivot.rotation = Quaternion.Euler(0f, 0f, tipAngle - facing * tipLead);
            rod.localRotation = Quaternion.Euler(0f, 0f, facing * rodTilt);
        }
        #endregion
    }
}
