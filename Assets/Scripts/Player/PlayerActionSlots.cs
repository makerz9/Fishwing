using UnityEngine;
using UnityEngine.Events;

namespace Fishwing.Player
{
    /// <summary>
    /// F(상호작용)와 Z/X/C(스킬) 입력을 받는 자리.
    /// 지금은 로그만 찍고, 실제 기능은 낚시/스킬 이슈에서 이벤트에 연결한다.
    /// </summary>
    [RequireComponent(typeof(PlayerInputReader))]
    public class PlayerActionSlots : MonoBehaviour
    {
        [SerializeField] private bool logToConsole = true; // 기능을 연결하기 전에 입력이 들어오는지 로그로 확인하는 용도

        public UnityEvent onInteract = new UnityEvent(); // F를 눌렀을 때 실행할 기능을 Inspector에서 연결하는 자리
        public UnityEvent onSkillZ = new UnityEvent(); // Z 스킬 연결 자리
        public UnityEvent onSkillX = new UnityEvent(); // X 스킬 연결 자리
        public UnityEvent onSkillC = new UnityEvent(); // C 스킬 연결 자리

        private PlayerInputReader input; // 상호작용/스킬 입력 알림을 받아 오는 곳

        #region Awake - 입력 컴포넌트 찾기
        /// <summary>
        /// 같은 오브젝트의 PlayerInputReader를 찾아 둔다. OnEnable에서 이벤트를 구독할 때 쓴다.
        /// 이유: RequireComponent로 같은 오브젝트에 항상 있으므로 Inspector에서 따로 연결할 필요가 없다.
        /// </summary>
        private void Awake() => input = GetComponent<PlayerInputReader>();
        #endregion

        #region OnEnable - 입력 구독
        /// <summary>
        /// PlayerInputReader의 InteractPressed, SkillPressed 이벤트를 구독해 입력을 받기 시작한다.
        /// 이유: Awake가 OnEnable보다 먼저 실행되므로 input이 준비된 상태에서 안전하게 연결된다.
        /// </summary>
        private void OnEnable()
        {
            input.InteractPressed += HandleInteract;
            input.SkillPressed += HandleSkill;
        }
        #endregion

        #region OnDisable - 입력 구독 해제
        /// <summary>
        /// 꺼질 때 구독을 풀어, 꺼진 뒤에 호출되는 것을 막는다.
        /// 이유: OnEnable과 짝을 맞춰야 껐다 켤 때 같은 기능이 두 번 실행되지 않는다.
        /// </summary>
        private void OnDisable()
        {
            input.InteractPressed -= HandleInteract;
            input.SkillPressed -= HandleSkill;
        }
        #endregion

        #region HandleInteract - 상호작용 처리
        /// <summary>
        /// 상호작용 입력을 처리한다. PlayerInputReader.InteractPressed에서 호출되고, onInteract에 연결된 기능을 실행한다.
        /// 이유: UnityEvent로 두면 낚시 기능이 생겼을 때 이 코드를 고치지 않고 Inspector에서 연결할 수 있다.
        /// </summary>
        private void HandleInteract()
        {
            if (logToConsole) Debug.Log("[Player] 상호작용 (F)");
            onInteract.Invoke();
        }
        #endregion

        #region HandleSkill - 스킬 처리
        /// <summary>
        /// 스킬 번호(0 = Z, 1 = X, 2 = C)에 맞는 이벤트를 실행한다.
        /// PlayerInputReader.SkillPressed에서 호출되고, onSkillZ/X/C에 연결된 기능을 실행한다.
        /// 이유: 스킬별 UnityEvent로 나눠 두면 각 스킬을 서로 영향 없이 따로 연결할 수 있다.
        /// </summary>
        private void HandleSkill(int index)
        {
            if (logToConsole) Debug.Log($"[Player] 스킬 {"ZXC"[index]}");
            switch (index)
            {
                case 0: onSkillZ.Invoke(); break;
                case 1: onSkillX.Invoke(); break;
                case 2: onSkillC.Invoke(); break;
            }
        }
        #endregion
    }
}
