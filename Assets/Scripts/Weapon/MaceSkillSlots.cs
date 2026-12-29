using Fishwing.Character;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 찌(물고기)에 달린 스킬 두 칸. 1번 칸은 좌클릭, 2번 칸은 우클릭으로 쓰고, 꾹 누르면 준비되는 대로 반복한다.
    /// - 칸에는 MaceSkill 에셋을 넣는다. 플레이 중에는 Z(1번 칸)와 X(2번 칸)로 바꿔 가며 비교할 수 있다.
    /// - 스킬이 정한 자세를 PlayerArmAim.DriveTo(팔)와 FishingLine.DriveWeight(찌)에 매 프레임 전달한다.
    /// - 시작할 때 스킬의 SpCost만큼 SP를 쓴다(PlayerCharacter.TrySpendSP). 모자라면 시작하지 않는다. 플레이어에 캐릭터가 없으면 공짜다.
    /// - 칸을 비우면 그 버튼은 원래 기능(좌클릭 순간 가속, 우클릭 빠른 스윙)으로 돌아간다.
    /// 플레이어가 아니라 찌에 붙인다. 나중에 물고기마다 다른 스킬을 가질 수 있게 하기 위해서다.
    /// </summary>
    [RequireComponent(typeof(FishingLine), typeof(WeightHitter))]
    [DefaultExecutionOrder(1050)] // 카메라(1000)가 움직인 뒤, 팔(1100)과 찌(1200)가 계산하기 전에 자세를 정하려고
    public class MaceSkillSlots : MonoBehaviour
    {
        [Header("스킬 칸")]
        [Tooltip("1번 스킬(좌클릭). 비우면 좌클릭은 순간 가속")]
        [SerializeField] private MaceSkill leftSkill; // 좌클릭으로 쓸 스킬
        [Tooltip("2번 스킬(우클릭). 비우면 우클릭은 빠른 스윙")]
        [SerializeField] private MaceSkill rightSkill; // 우클릭으로 쓸 스킬

        [Header("시험용")]
        [Tooltip("플레이 중 Z/X로 바꿔 볼 스킬 목록")]
        [SerializeField] private MaceSkill[] swapList = new MaceSkill[0]; // 씬을 고치지 않고 조합을 비교하려고
        [SerializeField] private bool showLabel = true; // 화면 왼쪽 위에 지금 칸에 든 스킬과 줄 길이를 보여줄지

        private const float FullSpeedReach = 4.7f; // 찌가 도는 반경(낚싯대 끝까지 + 줄)이 이보다 길면 그만큼 스킬이 느려진다(유닛). 스킬 시간을 이 반경에서 맞췄다
        private const float InputMemory = 0.2f; // 다른 스킬 중에 누른 클릭을 기억하는 시간(초). 이어서 쓸 때 씹히지 않게

        private FishingLine line; // 찌. 자세를 전달하고 바닥에 박힌 알림을 받는다
        private WeightHitter hitter; // 때리기 판정. 스킬의 힘과 충격파를 전달한다
        private PlayerArmAim arm; // 팔. 자세를 전달하고 마우스 각도를 읽는다
        private PlayerCharacter character; // SP를 쓸 캐릭터. 캐릭터를 붙이지 않은 예전 씬이면 null
        private PlayerInputReader input; // 좌클릭, 우클릭, Z/X를 읽어 오는 곳
        private readonly float[] request = new float[2]; // 칸마다 클릭을 기억하는 남은 시간(초)
        private readonly float[] cooldownLeft = new float[2]; // 칸마다 다시 쓸 수 있을 때까지 남은 시간(초)
        private bool waitRelease; // 켜져 있으면 좌클릭을 뗄 때까지 무시한다. IgnoreHeldClick이 켠다
        private MaceSkill current; // 지금 쓰는 스킬. 없으면 null
        private int currentSlot; // 지금 쓰는 스킬의 칸(0 = 좌, 1 = 우)
        private SkillContext context; // 지금 스킬의 진행 상태

        public MaceSkill Current => current; // 지금 쓰는 스킬. 없으면 null. ComboCounter가 어떤 공격으로 맞혔는지 볼 때 읽는다
        public bool IsActive => current != null; // 스킬을 쓰는 중인지. 나중에 낚시가 끼어들지 않게 할 때 읽을 예정

        #region Awake - 컴포넌트 찾기
        /// <summary>
        /// 같은 찌에 붙은 FishingLine과 WeightHitter를 찾는다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 팔과 입력은 FishingLine의 Awake가 끝나야 알 수 있어서 Start에서 따로 찾는다.
        /// </summary>
        private void Awake()
        {
            line = GetComponent<FishingLine>();
            hitter = GetComponent<WeightHitter>();
        }
        #endregion

        #region Start - 팔과 입력 연결
        /// <summary>
        /// FishingLine이 찾은 팔에서 입력을 가져오고 알림을 구독한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 줄이 이미 플레이어를 알고 있으므로 Inspector에서 플레이어를 또 연결하지 않아도 된다.
        /// </summary>
        private void Start()
        {
            arm = line.Arm;
            if (arm == null)
            {
                enabled = false; // 원인은 FishingLine이 이미 에러로 알렸다
                return;
            }
            character = arm.GetComponent<PlayerCharacter>();
            input = arm.GetComponent<PlayerInputReader>();
            input.SkillPressed += SwapSkill;
            line.Landed += OnLanded;
        }
        #endregion

        #region OnDestroy - 구독 해제
        /// <summary>
        /// 사라질 때 Start에서 한 구독을 풀고 버튼을 원래 기능으로 돌려놓는다. Unity가 호출한다.
        /// 이유: 물고기가 부서져 찌가 바뀌어도 없어진 스킬 칸이 입력을 붙잡고 있지 않게 한다.
        /// </summary>
        private void OnDestroy()
        {
            if (input != null) input.SkillPressed -= SwapSkill;
            if (line != null) line.Landed -= OnLanded;
            if (arm != null) arm.LeftClickTaken = arm.RightClickTaken = false;
        }
        #endregion

        #region LateUpdate - 스킬 시작과 진행
        /// <summary>
        /// 클릭을 기억하고, 쓸 수 있는 스킬을 시작하고, 진행 중인 스킬의 자세를 팔과 찌에 전달한다. Unity가 매 프레임 호출한다.
        /// 찌가 무거우면 WeightSpeedRatio만큼 시간이 천천히 흘러 스킬도 느려진다.
        /// 줄이 길 때도 도는 반경만큼 느려진다. 느려지지 않으면 찌가 최고 속도로도 못 따라와 머리 위로 돌지 않고 지름길로 끌려온다.
        /// 이유: 멈칫하는 동안(HitFeedback)에는 시간이 0이므로 건너뛴다. 팔과 찌도 같이 멈춰 있다.
        /// </summary>
        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            arm.LeftClickTaken = leftSkill != null;
            arm.RightClickTaken = rightSkill != null;

            if (!input.SwingBurstHeld) waitRelease = false;
            UpdateRequest(0, input.SwingBurstHeld && !waitRelease, dt);
            UpdateRequest(1, input.PowerSwingHeld, dt);
            if (current == null) TryBegin();
            if (current == null) return;

            float lengthRatio = Mathf.Min(1f, FullSpeedReach / (context.Reach + context.Rope)); // 줄이 길어서 느려진 비율(짧으면 1)
            context.Time += dt * arm.WeightSpeedRatio * lengthRatio;
            if (context.Time < current.StrikeStart) Aim();
            bool running = current.Evaluate(context, out SkillPose pose); // 아직 진행 중인지
            if (!running)
            {
                cooldownLeft[currentSlot] = current.Cooldown;
                current = null;
                hitter.Power = 1f;
                return;
            }
            hitter.Power = context.Time < current.StrikeStart ? 0f : current.HitPower; // 준비 동작에 스친 대상을 미리 날려 버리면 정작 칠 때 맞지 않는다
            arm.DriveTo(pose.ArmAngle, pose.Lunge);
            line.DriveWeight(pose, current);
        }
        #endregion

        #region Cancel - 스킬 끊기
        /// <summary>
        /// 쓰던 스킬을 그 자리에서 끝내고 재사용 시간을 건다. 복어가 터져 무기가 사라질 때 FishingCatch가 호출한다.
        /// 이유: 스킬이 남은 채로 이 칸을 끄면 다음 물고기를 낚았을 때 끊긴 스킬이 이어진다. 팔과 찌는 매 프레임 불러야만 따라오므로 저절로 원래대로 돌아간다.
        /// </summary>
        public void Cancel()
        {
            if (current == null) return;
            cooldownLeft[currentSlot] = current.Cooldown;
            current = null;
            hitter.Power = 1f;
        }
        #endregion

        #region IgnoreHeldClick - 누르고 있던 클릭 무시
        /// <summary>
        /// 지금 누르고 있는 좌클릭은 뗄 때까지 무시하고, 기억해 둔 클릭도 지운다. 물고기를 낚아 스킬이 켜질 때 FishingCatch.Catch가 호출한다.
        /// 이유: 물고기를 맞히려고 휘두르며 누른 좌클릭을 QTE 내내 떼지 않았으면, 낚은 순간 그대로 스킬로 이어져 SP를 써 버린다.
        /// </summary>
        public void IgnoreHeldClick()
        {
            waitRelease = true;
            request[0] = request[1] = 0f;
        }
        #endregion

        #region UpdateRequest - 클릭 기억하기
        /// <summary>
        /// 버튼을 누르고 있으면 기억하는 시간을 다시 채우고, 재사용 시간을 줄인다. LateUpdate가 칸마다 호출한다.
        /// 이유: 누르고 있는지로 판단하면 한 번 클릭과 꾹 누르기(반복)를 같은 코드로 처리할 수 있다.
        /// </summary>
        private void UpdateRequest(int slot, bool held, float dt)
        {
            request[slot] = held ? InputMemory : request[slot] - dt;
            cooldownLeft[slot] -= dt;
        }
        #endregion

        #region TryBegin - 스킬 시작
        /// <summary>
        /// 클릭을 기억하고 있고 재사용 시간이 끝난 칸의 스킬을 SP를 쓰고 시작한다. SP가 모자라면 건너뛴다. 진행 중인 스킬이 없을 때 LateUpdate가 호출한다.
        /// 이유: 지금 팔 각도와 찌 위치를 시작점으로 기억해야 어떤 자세에서 눌러도 팔과 찌가 튀지 않는다.
        /// </summary>
        private void TryBegin()
        {
            for (int slot = 0; slot < 2; slot++)
            {
                MaceSkill skill = slot == 0 ? leftSkill : rightSkill; // 이 칸에 든 스킬
                if (skill == null || request[slot] <= 0f || cooldownLeft[slot] > 0f) continue;
                if (character != null && !character.TrySpendSP(skill.SpCost)) continue; // 다른 조건을 모두 통과한 뒤에 써야 SP만 빠지는 일이 없다
                current = skill;
                currentSlot = slot;
                request[slot] = 0f;
                context = new SkillContext
                {
                    StartAngle = arm.TipAngle,
                    StartPlace = (Vector2)transform.position - arm.ShoulderPosition,
                    LandedAt = -1f,
                    Reach = arm.Reach,
                    Rope = line.RopeLength,
                };
                Aim();
                return;
            }
        }
        #endregion

        #region Aim - 겨누는 방향 갱신
        /// <summary>
        /// 마우스 각도와 마우스가 있는 쪽을 context에 넣는다. 시작할 때와 준비 동작 동안 호출된다.
        /// 이유: 준비 중에는 다시 겨눌 수 있게 하되, 어느 쪽인지(Side)는 처음에만 정한다. 도중에 바뀌면 팔이 반대편으로 순간이동한다.
        /// </summary>
        private void Aim()
        {
            context.AimAngle = arm.MouseAngle;
            if (context.Side == 0f) context.Side = Mathf.Cos(context.AimAngle * Mathf.Deg2Rad) >= 0f ? 1f : -1f;
        }
        #endregion

        #region OnLanded - 바닥에 박힌 순간
        /// <summary>
        /// 내려치는 중에 찌가 바닥에 박히면 시간을 기록하고 든 물고기의 몸 가운데 아래에서 충격파를 낸다. FishingLine.Landed에서 호출된다.
        /// 가로 자리만 물고기를 따르고 높이는 박힌 자리를 쓴다. 이유: 이 순간 머리는 아직 바닥 위나 아래로 기울어 있어서, 높이까지 따르면 충격파가 땅속이나 공중에서 난다.
        /// 반경은 옮긴 거리만큼 키운다. 이유: 긴 물고기일수록 충격파도 커지고, 가운데가 바깥으로 옮겨 가도 플레이어 가까이의 적이 빠지지 않는다. 보이는 고리와 맞는 범위는 언제나 같다.
        /// 이유: 충격파가 있는 스킬(내려찍기)만 바닥을 기다린다. 다른 스킬은 바닥을 스쳐도 끝까지 이어져야 한다.
        /// </summary>
        private void OnLanded(Vector2 position)
        {
            if (current == null || current.ShockRadius <= 0f || context.LandedAt >= 0f || context.Time < current.StrikeStart) return;
            context.LandedAt = context.Time;
            float centerX = line.HeldCenter.x - transform.position.x; // 찌에서 물고기 몸 가운데까지 가로 거리. 빈 찌면 0
            hitter.Shockwave(position + Vector2.right * centerX, current.ShockRadius + Mathf.Abs(centerX), current.TrailColor);
        }
        #endregion

        #region SwapSkill - 칸의 스킬 바꾸기
        /// <summary>
        /// Z를 누르면 1번 칸, X를 누르면 2번 칸을 swapList의 다음 스킬로 바꾼다. PlayerInputReader.SkillPressed에서 호출된다.
        /// 반대쪽 칸에 이미 있는 스킬은 건너뛴다. 이유: 두 칸이 같은 스킬이면 비교하는 의미가 없다.
        /// </summary>
        private void SwapSkill(int key)
        {
            if (key > 1 || swapList.Length == 0) return;
            MaceSkill other = key == 0 ? rightSkill : leftSkill; // 반대쪽 칸의 스킬
            int index = System.Array.IndexOf(swapList, key == 0 ? leftSkill : rightSkill); // 지금 스킬의 번호. 목록에 없으면 -1
            for (int i = 1; i <= swapList.Length; i++)
            {
                MaceSkill next = swapList[(index + i) % swapList.Length]; // 다음 후보
                if (next == null || next == other) continue;
                if (key == 0) leftSkill = next;
                else rightSkill = next;
                return;
            }
        }
        #endregion

        #region OnGUI - 지금 스킬 안내
        /// <summary>
        /// 화면 왼쪽 위에 두 칸의 스킬 이름과 바꾸는 키, 지금 줄 길이와 속도 보정을 보여준다. showLabel이 켜져 있을 때 Unity가 호출한다.
        /// 이유: 스킬 UI를 만들기 전에 시험하는 용도라, 씬에 아무것도 추가하지 않아도 되는 OnGUI로 간단히 그린다.
        /// </summary>
        private void OnGUI()
        {
            if (!showLabel) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 45) }; // 해상도에 맞춘 글자 크기
            style.normal.textColor = Color.black; // 배경이 밝은 하늘색이라 검정이 잘 보인다
            string left = leftSkill != null ? $"{leftSkill.DisplayName} (SP {leftSkill.SpCost:0})" : "순간 가속"; // 1번 칸 이름
            string right = rightSkill != null ? $"{rightSkill.DisplayName} (SP {rightSkill.SpCost:0})" : "빠른 스윙"; // 2번 칸 이름
            GUI.Label(new Rect(16f, 12f, Screen.width, style.fontSize * 5f), $"좌클릭: {left}  (Z로 바꾸기)\n우클릭: {right}  (X로 바꾸기)\n줄 길이: {line.RopeLength:F1}  (스크롤로 조절, 속도 보정 {hitter.LengthSpeedBonus * 100f:0}%)", style);
        }
        #endregion
    }
}
