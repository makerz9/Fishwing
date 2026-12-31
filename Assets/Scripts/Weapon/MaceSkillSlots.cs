using Fishwing.Character;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 찌(물고기)에 달린 스킬 네 칸(좌클릭, 우클릭, Shift, R). 꾹 누르면 준비되는 대로 반복한다.
    /// - 어떤 스킬이 들었는지는 마을에서 고른 것(SkillLoadout)을 시작할 때 복사해 온다. 마을에서 칸을 바꾸면 바로 다시 복사한다. 전투 중에는 바꿀 수 없다.
    /// - 스킬이 정한 자세를 PlayerArmAim.DriveTo(팔)와 FishingLine.DriveWeight(찌)에 매 프레임 전달한다.
    /// - 대쉬처럼 누르는 순간 끝나는 스킬(IsInstant)은 자세가 없어서, 다른 스킬을 쓰는 중에도 바로 쓴다(TryInstant).
    /// - 시작할 때 스킬의 SpCost만큼 SP를 쓴다(PlayerCharacter.TrySpendSP). 모자라면 시작하지 않는다. 플레이어에 캐릭터가 없으면 공짜다.
    /// - 물고기를 들었든 빈 찌든 같은 스킬이 똑같이 나간다. 빈 찌는 WeightHitter가 꺼져 있어 데미지가 없을 뿐이다. 낚시 힘겨루기 동안에만 FishingCatch가 이 컴포넌트를 끈다.
    /// - 달리기(IsHeld)는 찌가 아니라 몸이 움직이므로 PlayerCharacter가 맡는다. 어느 칸에 들었는지는 이 컴포넌트에서 읽어 간다.
    /// - 마을의 찌에도 붙어 있어서 전투와 똑같이 모든 스킬을 쓸 수 있다.
    /// - 빈 칸의 버튼은 아무 일도 하지 않는다.
    /// 플레이어가 아니라 찌에 붙인다. 나중에 물고기마다 다른 스킬을 가질 수 있게 하기 위해서다.
    /// </summary>
    [RequireComponent(typeof(FishingLine), typeof(WeightHitter))]
    [DefaultExecutionOrder(1050)] // 카메라(1000)가 움직인 뒤, 팔(1100)과 찌(1200)가 계산하기 전에 자세를 정하려고
    public class MaceSkillSlots : MonoBehaviour
    {
        [Header("스킬 칸 (캐릭터에 기본 스킬이 없을 때만)")]
        [Tooltip("1번 스킬(좌클릭). 비우면 좌클릭은 아무 일도 하지 않는다. 마을에서 고른 스킬이나 캐릭터의 기본 스킬(PlayerData의 Start Skills)이 있으면 그쪽을 쓴다")]
        [SerializeField] private MaceSkill leftSkill; // 좌클릭으로 쓸 스킬
        [Tooltip("2번 스킬(우클릭)")]
        [SerializeField] private MaceSkill rightSkill; // 우클릭으로 쓸 스킬
        [Tooltip("3번 스킬(Shift)")]
        [SerializeField] private MaceSkill shiftSkill; // Shift로 쓸 스킬
        [Tooltip("4번 스킬(R)")]
        [SerializeField] private MaceSkill rSkill; // R로 쓸 스킬

        [Header("시험용")]
        [Tooltip("켜면 플레이 중에 Z(좌클릭 칸)와 X(우클릭 칸)로 아래 목록의 스킬을 바꿔 볼 수 있다. 배우지 않은 스킬도 나온다")]
        [SerializeField] private bool allowSwap = false; // 켜 두면 서점에서 사지 않은 스킬도 쓸 수 있어서 평소에는 끈다
        [Tooltip("Z/X로 바꿔 볼 스킬 목록")]
        [SerializeField] private MaceSkill[] swapList = new MaceSkill[0]; // 씬을 고치지 않고 조합을 비교하려고

        private const float FullSpeedReach = 4.7f; // 찌가 도는 반경(낚싯대 끝까지 + 줄)이 이보다 길면 그만큼 스킬이 느려진다(유닛). 스킬 시간을 이 반경에서 맞췄다
        private const float InputMemory = 0.2f; // 다른 스킬 중에 누른 클릭을 기억하는 시간(초). 이어서 쓸 때 씹히지 않게

        private FishingLine line; // 찌. 자세를 전달하고 바닥에 박힌 알림을 받는다
        private WeightHitter hitter; // 때리기 판정. 스킬의 힘과 충격파를 전달한다
        private PlayerArmAim arm; // 팔. 자세를 전달하고 마우스 각도를 읽는다
        private PlayerCharacter character; // SP를 쓸 캐릭터. 캐릭터를 붙이지 않은 예전 씬이면 null
        private PlayerController2D player; // 대쉬가 움직일 플레이어
        private PlayerInputReader input; // 좌클릭, 우클릭, Z/X를 읽어 오는 곳
        private readonly MaceSkill[] skills = new MaceSkill[SkillLoadout.KeyNames.Length]; // 지금 쓰는 네 칸
        private readonly float[] request = new float[SkillLoadout.KeyNames.Length]; // 칸마다 클릭을 기억하는 남은 시간(초)
        private readonly float[] cooldownLeft = new float[SkillLoadout.KeyNames.Length]; // 칸마다 다시 쓸 수 있을 때까지 남은 시간(초)
        private readonly bool[] waitRelease = new bool[SkillLoadout.KeyNames.Length]; // 켜진 칸은 키를 뗄 때까지 무시한다. IgnoreHeldClick이 켠다
        private int loadoutVersion; // 복사해 온 때의 SkillLoadout.Version. 달라지면 칸이 바뀐 것이다
        private MaceSkill current; // 지금 쓰는 스킬. 없으면 null
        private int currentSlot; // 지금 쓰는 스킬의 칸 번호
        private SkillContext context; // 지금 스킬의 진행 상태

        public MaceSkill Current => current; // 지금 쓰는 스킬. 없으면 null. ComboCounter가 어떤 공격으로 맞혔는지 볼 때 읽는다
        public bool IsActive => current != null; // 스킬을 쓰는 중인지. 나중에 낚시가 끼어들지 않게 할 때 읽을 예정

        #region SkillAt / CooldownRatio - 화면에 보여 줄 값
        /// <summary>
        /// slot번 칸(0 = 좌클릭, 1 = 우클릭, 2 = Shift, 3 = R)에 든 스킬. 비어 있으면 null. GameHud가 스킬 칸을 그릴 때 읽는다.
        /// </summary>
        public MaceSkill SkillAt(int slot) => skills[slot];

        /// <summary>
        /// slot번 칸이 다시 쓸 수 있을 때까지 남은 비율. 1 = 쓰는 중이거나 막 끝남, 0 = 쓸 수 있음. GameHud가 가림막 높이로 쓴다.
        /// </summary>
        public float CooldownRatio(int slot)
        {
            MaceSkill skill = SkillAt(slot);
            if (skill == null) return 0f;
            if (current != null && currentSlot == slot) return 1f;
            return skill.Cooldown > 0f ? Mathf.Clamp01(cooldownLeft[slot] / skill.Cooldown) : 0f;
        }
        #endregion

        #region Awake - 컴포넌트와 스킬 준비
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

        #region Start - 스킬 복사, 팔과 입력 연결
        /// <summary>
        /// 정해진 스킬(SkillLoadout)을 네 칸에 복사하고, FishingLine이 찾은 팔에서 입력을 가져와 알림을 구독한다. 달리기를 맡은 캐릭터에게는 이 스킬 칸을 알려 준다. Unity가 첫 프레임 전에 호출한다.
        /// 스킬을 Awake가 아니라 여기서 복사하는 이유: 캐릭터의 기본 스킬은 PlayerCharacter의 Awake가 넣는데, 어느 Awake가 먼저인지에 기대지 않게 한다.
        /// 이유: 줄이 이미 플레이어를 알고 있으므로 Inspector에서 플레이어를 또 연결하지 않아도 된다.
        /// </summary>
        private void Start()
        {
            SkillLoadout.Begin(new[] { leftSkill, rightSkill, shiftSkill, rSkill });
            CopyLoadout();
            arm = line.Arm;
            if (arm == null)
            {
                enabled = false; // 원인은 FishingLine이 이미 에러로 알렸다
                return;
            }
            character = arm.GetComponent<PlayerCharacter>();
            if (character != null) character.UseSkills(this);
            player = arm.GetComponent<PlayerController2D>();
            input = arm.GetComponent<PlayerInputReader>();
            input.SkillPressed += SwapSkill;
            line.Landed += OnLanded;
        }
        #endregion

        #region CopyLoadout - 정해진 스킬 복사
        /// <summary>
        /// 정해진 스킬(SkillLoadout)을 네 칸에 복사한다. Start가 처음에, LateUpdate가 마을의 출항 창에서 칸을 바꿨을 때 호출한다.
        /// SkillLoadout을 바로 읽지 않고 복사해 두는 이유: 시험용 스킬 바꾸기(SwapSkill)가 원래 정한 스킬을 건드리지 않게 한다.
        /// </summary>
        private void CopyLoadout()
        {
            loadoutVersion = SkillLoadout.Version;
            for (int i = 0; i < skills.Length; i++) skills[i] = SkillLoadout.SkillAt(i);
        }
        #endregion

        #region OnDestroy - 구독 해제
        /// <summary>
        /// 사라질 때 Start에서 한 구독을 푼다. Unity가 호출한다.
        /// 이유: 풀지 않으면 없어진 스킬 칸이 계속 알림을 받아 에러가 난다.
        /// </summary>
        private void OnDestroy()
        {
            if (input != null) input.SkillPressed -= SwapSkill;
            if (line != null) line.Landed -= OnLanded;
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
            if (loadoutVersion != SkillLoadout.Version) CopyLoadout(); // 창을 열어 시간이 멈춘 동안에도 화면의 스킬 칸이 바로 바뀌게 먼저 한다
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int slot = 0; slot < skills.Length; slot++)
            {
                bool held = input.SkillHeld(slot); // 이 칸의 키를 누르고 있는지
                if (!held) waitRelease[slot] = false;
                UpdateRequest(slot, held && !waitRelease[slot], dt);
                TryInstant(slot);
            }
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
                ResetHitter();
                return;
            }
            hitter.Power = context.Time < current.StrikeStart ? 0f : current.HitPower; // 준비 동작에 스친 대상을 미리 날려 버리면 정작 칠 때 맞지 않는다
            hitter.SkillDamage = current.DamageMultiplier;
            arm.DriveTo(pose.ArmAngle, pose.Lunge);
            line.DriveWeight(pose, current);
        }
        #endregion

        #region Cancel - 스킬 끊기
        /// <summary>
        /// 쓰던 스킬을 그 자리에서 끝내고 재사용 시간을 건다. 복어가 터져 무기가 사라질 때와, 스킬로 물고기를 맞혀 낚시가 시작될 때 FishingCatch가 호출한다.
        /// 이유: 스킬이 남은 채로 이 컴포넌트를 끄면 낚시가 끝나고 다시 켜졌을 때 끊긴 스킬이 이어진다. 팔과 찌는 매 프레임 불러야만 따라오므로 저절로 원래대로 돌아간다.
        /// </summary>
        public void Cancel()
        {
            if (current == null) return;
            cooldownLeft[currentSlot] = current.Cooldown;
            current = null;
            ResetHitter();
        }

        /// <summary>때리는 힘과 데미지 배율을 휘두르기 값(1)으로 돌린다. 스킬이 끝나거나(LateUpdate) 끊길 때(Cancel) 호출한다. 한곳에 둔 이유: 하나라도 빠뜨리면 그냥 휘둘러도 스킬 데미지가 나온다</summary>
        private void ResetHitter()
        {
            hitter.Power = 1f;
            hitter.SkillDamage = 1f;
        }
        #endregion

        #region IgnoreHeldClick - 누르고 있던 키 무시
        /// <summary>
        /// 지금 누르고 있는 스킬 키는 뗄 때까지 무시하고, 기억해 둔 입력도 지운다. 낚시 힘겨루기가 끝나 스킬이 다시 켜질 때 FishingCatch.EndFight가 호출한다.
        /// 이유: 스킬로 물고기를 맞히고 누른 키를 QTE 내내 떼지 않았으면, 끝난 순간 그대로 스킬이 또 나가 SP를 써 버린다. 달리기는 PlayerCharacter가 맡아서 여기에 걸리지 않는다.
        /// </summary>
        public void IgnoreHeldClick()
        {
            for (int slot = 0; slot < skills.Length; slot++)
            {
                waitRelease[slot] = true;
                request[slot] = 0f;
            }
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

        #region TryInstant - 누르는 순간 끝나는 스킬 쓰기
        /// <summary>
        /// slot번 칸이 대쉬 같은 스킬(IsInstant)이고 쓸 수 있으면, SP를 쓰고 효과를 낸 뒤 재사용 시간을 건다. LateUpdate가 칸마다 호출한다.
        /// 진행 중인 스킬(current)을 보지 않는 이유: 팔과 찌를 쓰지 않아서 겹쳐도 엉키지 않고, 공격하면서 파고들거나 빠질 수 있어야 대쉬가 쓸모 있다.
        /// </summary>
        private void TryInstant(int slot)
        {
            MaceSkill skill = skills[slot]; // 이 칸에 든 스킬
            if (skill == null || !skill.IsInstant || request[slot] <= 0f || cooldownLeft[slot] > 0f) return;
            if (player == null || !skill.CanUse(player)) return;
            if (character != null && !character.TrySpendSP(skill.SpCost)) return; // 다른 조건을 모두 통과한 뒤에 써야 SP만 빠지는 일이 없다
            request[slot] = 0f;
            cooldownLeft[slot] = skill.Cooldown;
            skill.Use(player);
        }
        #endregion

        #region TryBegin - 스킬 시작
        /// <summary>
        /// 클릭을 기억하고 있고 재사용 시간이 끝난 칸의 스킬을 SP를 쓰고 시작한다. SP가 모자라면 건너뛴다. 진행 중인 스킬이 없을 때 LateUpdate가 호출한다.
        /// 이유: 지금 팔 각도와 찌 위치를 시작점으로 기억해야 어떤 자세에서 눌러도 팔과 찌가 튀지 않는다.
        /// </summary>
        private void TryBegin()
        {
            for (int slot = 0; slot < skills.Length; slot++)
            {
                MaceSkill skill = skills[slot]; // 이 칸에 든 스킬
                if (skill == null || skill.IsInstant || skill.IsHeld || request[slot] <= 0f || cooldownLeft[slot] > 0f) continue; // 대쉬 같은 스킬은 TryInstant가, 달리기는 PlayerCharacter가 쓴다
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
        /// 시험용이라 allowSwap을 켰을 때만 되고, 여기서 바꾼 것은 다음 전투로 넘어가지 않는다. 다른 칸에 이미 있는 스킬은 건너뛴다.
        /// </summary>
        private void SwapSkill(int key)
        {
            if (!allowSwap || key > 1 || swapList.Length == 0) return;
            int index = System.Array.IndexOf(swapList, skills[key]); // 지금 스킬의 번호. 목록에 없으면 -1
            for (int i = 1; i <= swapList.Length; i++)
            {
                MaceSkill next = swapList[(index + i) % swapList.Length]; // 다음 후보
                if (next == null || System.Array.IndexOf(skills, next) >= 0) continue;
                skills[key] = next;
                return;
            }
        }
        #endregion
    }
}
