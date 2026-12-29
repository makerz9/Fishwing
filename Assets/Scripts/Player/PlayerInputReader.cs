using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Fishwing.Player
{
    /// <summary>
    /// Input System 액션(FishwingControls)을 읽어서 다른 플레이어 컴포넌트에 넘겨준다.
    /// A/D 이동, 왼쪽 Shift 달리기, Space 점프, F 상호작용, Tab 쟁여두기, C 판매(꾹 누르기), Z/X 스킬 시험, R 스킬, 마우스 위치(조준), 우클릭(빠른 스윙), 좌클릭(순간 가속), 마우스 스크롤(줄 길이), 낚시 QTE의 A/D 연타(ReelLeft/ReelRight), 스페이스바 연타와 노트(ReelMash).
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions; //액션이름
        [SerializeField] private string actionMapName = "Player"; // 입력 에셋 안에서 사용할 액션 맵 이름

        private InputActionMap map; // 플레이어 액션 묶음. 한꺼번에 켜고 끄려고 보관한다
        private InputAction move; // 좌우 이동(A/D). MoveX가 읽는다
        private InputAction run; // 달리기(왼쪽 Shift). RunHeld가 읽는다
        private InputAction jump; // 점프(Space). JumpHeld와 JumpPressed에 쓴다
        private InputAction interact; // 상호작용(F)
        private InputAction stash; // 쟁여두기(Tab)
        private InputAction sell; // 든 물고기 팔기(C). SellHeld가 읽는다
        private InputAction[] skills; // 스킬 2개(Z/X). 배열 순서가 스킬 번호가 된다
        private InputAction skillR; // R 스킬. SkillHeld가 읽는다
        private InputAction aim; // 마우스 화면 좌표. PlayerArmAim이 팔을 돌릴 방향을 정할 때 읽는다
        private InputAction powerSwing; // 우클릭. 누르고 있는 동안 빠른 스윙 상태
        private InputAction swingBurst; // 좌클릭. 누르면 휘두르기가 잠깐 빨라지고, 꾹 누르면 반복된다
        private InputAction lineLength; // 마우스 스크롤. 줄을 풀고 감는다
        private InputAction reelLeft; // 낚시 중 A(왼쪽 화살표). 이동과 따로 두어야 이동을 막아도 연타를 읽을 수 있다
        private InputAction reelRight; // 낚시 중 D(오른쪽 화살표)

        /// <summary>켜면 이동과 점프 입력을 0으로 본다. 낚시 중에 FishingCatch가 켠다</summary>
        public bool MoveLocked { get; set; } // A/D를 연타해도 캐릭터가 걷거나 팔이 뒤집히지 않게

        /// <summary>-1(왼쪽) ~ 1(오른쪽)</summary>
        public float MoveX => move != null && !MoveLocked ? move.ReadValue<float>() : 0f; // 좌우 입력값. PlayerController2D가 이동 속도를 정할 때 읽는다

        /// <summary>달리기 키(왼쪽 Shift)를 누르고 있는 중인지</summary>
        public bool RunHeld => run != null && !MoveLocked && run.IsPressed(); // PlayerCharacter가 SP를 쓰며 달릴지 정할 때 읽는다

        /// <summary>판매 키(C)를 누르고 있는 중인지</summary>
        public bool SellHeld => sell != null && sell.IsPressed(); // FishSeller가 테두리를 채울 때 읽는다. 얼마나 눌렀는지는 그쪽에서 센다

        /// <summary>점프 키를 누르고 있는 중인지</summary>
        public bool JumpHeld => jump != null && !MoveLocked && jump.IsPressed(); // 점프 높이 조절용. PlayerController2D가 읽는다

        /// <summary>마우스가 메뉴 버튼처럼 클릭을 받는 UI 위에 있는지</summary>
        private static bool OnButton => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(); // 메뉴를 누르는 클릭으로 스킬이 나가지 않게

        /// <summary>빠른 스윙 버튼(우클릭)을 누르고 있는지</summary>
        public bool PowerSwingHeld => powerSwing != null && !OnButton && powerSwing.IsPressed(); // PlayerArmAim이 팔/추 속도를 올릴지 정할 때 읽는다

        /// <summary>순간 가속 버튼(좌클릭)을 이번 프레임에 눌렀는지</summary>
        public bool SwingBurstPressed => swingBurst != null && !OnButton && swingBurst.WasPressedThisFrame(); // PlayerArmAim이 순간 가속을 시작할 때 읽는다

        /// <summary>순간 가속 버튼(좌클릭)을 누르고 있는지</summary>
        public bool SwingBurstHeld => swingBurst != null && !OnButton && swingBurst.IsPressed(); // 꾹 누르면 반복해서 터지게 PlayerArmAim이 읽는다

        /// <summary>slot번 스킬 칸의 키를 누르고 있는지. 0 = 좌클릭, 1 = 우클릭, 2 = Shift, 3 = R (SkillLoadout.KeyNames와 같은 순서)</summary>
        public bool SkillHeld(int slot) => slot switch // MaceSkillSlots가 칸마다 읽는다. 키가 바뀌어도 그쪽은 고치지 않아도 되게 여기서 고른다
        {
            0 => SwingBurstHeld,
            1 => PowerSwingHeld,
            2 => RunHeld,
            _ => skillR != null && skillR.IsPressed(),
        };

        /// <summary>마우스의 화면 좌표(픽셀)</summary>
        public Vector2 AimScreenPosition => aim != null ? aim.ReadValue<Vector2>() : Vector2.zero; // 팔 조준용. PlayerArmAim이 월드 좌표로 바꿔 쓴다

        /// <summary>이번 프레임에 스크롤한 칸 수. 위로 굴리면 +, 안 굴리면 0</summary>
        public float LineScroll => lineLength != null ? lineLength.ReadValue<float>() : 0f; // FishingLine이 줄 길이를 바꿀 때 읽는다

        /// <summary>낚시 연타: A를 이번 프레임에 눌렀는지</summary>
        public bool ReelLeftPressed => reelLeft != null && reelLeft.WasPressedThisFrame(); // AlternateKeysQte가 읽는다

        /// <summary>낚시 연타: D를 이번 프레임에 눌렀는지</summary>
        public bool ReelRightPressed => reelRight != null && reelRight.WasPressedThisFrame(); // AlternateKeysQte가 읽는다

        /// <summary>낚시 연타: 스페이스바를 이번 프레임에 눌렀는지. 이동을 잠가도 읽힌다</summary>
        public bool ReelMashPressed => jump != null && jump.WasPressedThisFrame(); // SpaceMashQte와 NoteTimingQte가 읽는다. 점프와 같은 키라 액션을 새로 만들지 않고 같이 쓴다

        public event Action JumpPressed; // 점프를 누른 순간 알림. PlayerController2D가 구독
        public event Action InteractPressed; // 상호작용을 누른 순간 알림. PlayerActionSlots가 구독
        public event Action StashPressed; // 쟁여두기를 누른 순간 알림. FishingCatch가 구독
        /// <summary>0 = Z, 1 = X</summary>
        public event Action<int> SkillPressed; // 스킬을 누른 순간 번호와 함께 알림. PlayerActionSlots가 구독

        #region Awake - 입력 액션 찾기
        /// <summary>
        /// 입력 에셋에서 필요한 액션을 이름으로 찾아 보관한다. Unity가 시작할 때 한 번 호출한다.
        /// 에셋 연결은 PlayerTestSceneBuilder가 씬을 만들 때 해 주며, 비어 있으면 에러를 남기고 스스로 꺼진다.
        /// 이유: 시작할 때 한 번만 찾아 두면 매번 이름으로 검색하지 않아도 되고, 이름이 틀리면 바로 에러로 알 수 있다.
        /// </summary>
        private void Awake()
        {
            if (actions == null)
            {
                Debug.LogError($"{name}: PlayerInputReader에 InputActionAsset이 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }

            map = actions.FindActionMap(actionMapName, true);
            move = map.FindAction("Move", true);
            run = map.FindAction("Run", true);
            jump = map.FindAction("Jump", true);
            interact = map.FindAction("Interact", true);
            stash = map.FindAction("StashFish", true);
            sell = map.FindAction("SellFish", true);
            skillR = map.FindAction("SkillR", true);
            aim = map.FindAction("Aim", true);
            powerSwing = map.FindAction("PowerSwing", true);
            swingBurst = map.FindAction("SwingBurst", true);
            lineLength = map.FindAction("LineLength", true);
            reelLeft = map.FindAction("ReelLeft", true);
            reelRight = map.FindAction("ReelRight", true);
            skills = new[]
            {
                map.FindAction("Skill1", true),
                map.FindAction("Skill2", true),
            };
        }
        #endregion

        #region OnEnable - 입력 받기 시작
        /// <summary>
        /// 키 입력을 받기 시작한다. 각 액션을 OnJump/OnInteract/OnStash/OnSkill에 연결하고 액션 맵을 켠다.
        /// 이유: started에 연결하면 키를 누른 순간 한 번만 호출되어, 누르고 있어도 점프나 스킬이 반복되지 않는다.
        /// </summary>
        private void OnEnable()
        {
            if (map == null) return;

            jump.started += OnJump;
            interact.started += OnInteract;
            stash.started += OnStash;
            for (int i = 0; i < skills.Length; i++)
                skills[i].started += OnSkill;
            map.Enable();
        }
        #endregion

        #region OnDisable - 입력 받기 중지
        /// <summary>
        /// 꺼질 때 OnEnable에서 한 연결을 풀고 액션 맵을 끈다. 꺼진 플레이어가 입력에 반응하는 것을 막는다.
        /// 이유: 액션 에셋은 오브젝트가 꺼져도 남아 있으므로 직접 연결을 풀어 줘야 한다.
        /// </summary>
        private void OnDisable()
        {
            if (map == null) return;

            jump.started -= OnJump;
            interact.started -= OnInteract;
            stash.started -= OnStash;
            for (int i = 0; i < skills.Length; i++)
                skills[i].started -= OnSkill;
            map.Disable();
        }
        #endregion

        #region OnJump - 점프 입력 전달
        /// <summary>
        /// 점프 키 입력을 JumpPressed 이벤트로 바꿔 보낸다. PlayerController2D.OnJumpPressed로 이어진다.
        /// 이유: Input System 타입을 여기서만 다루면, 다른 스크립트는 키 설정이 바뀌어도 고칠 필요가 없다.
        /// </summary>
        private void OnJump(InputAction.CallbackContext _)
        {
            if (!MoveLocked) JumpPressed?.Invoke(); // 낚시 중에는 뛰지 않는다
        }
        #endregion

        #region OnInteract - 상호작용 입력 전달
        /// <summary>
        /// 상호작용 키 입력을 InteractPressed 이벤트로 바꿔 보낸다. PlayerActionSlots.HandleInteract로 이어진다.
        /// 이유: OnJump와 같이 Input System을 다른 스크립트와 분리하기 위해서다.
        /// </summary>
        private void OnInteract(InputAction.CallbackContext _) => InteractPressed?.Invoke();
        #endregion

        #region OnStash - 쟁여두기 입력 전달
        /// <summary>
        /// 쟁여두기 키 입력을 StashPressed 이벤트로 바꿔 보낸다. FishingCatch.SwapStored로 이어진다.
        /// 낚시 중인지는 여기서 보지 않는다. 이유: 바꿔도 되는 때인지는 물고기를 관리하는 FishingCatch가 안다.
        /// Alt를 누르고 있으면 무시한다. 이유: Alt+Tab으로 다른 창에 갈 때 생선이 바뀌면 안 된다.
        /// </summary>
        private void OnStash(InputAction.CallbackContext _)
        {
            if (Keyboard.current != null && Keyboard.current.altKey.isPressed) return;
            StashPressed?.Invoke();
        }
        #endregion

        #region OnSkill - 스킬 입력 전달
        /// <summary>
        /// 눌린 스킬이 몇 번째인지 찾아 SkillPressed 이벤트로 보낸다. PlayerActionSlots.HandleSkill로 이어진다.
        /// 이유: 스킬마다 함수를 따로 만들지 않고 배열 순서를 번호로 써서, 스킬이 늘어도 이 함수는 그대로 쓸 수 있다.
        /// </summary>
        private void OnSkill(InputAction.CallbackContext ctx)
        {
            int index = Array.IndexOf(skills, ctx.action);
            if (index >= 0) SkillPressed?.Invoke(index);
        }
        #endregion
    }
}
