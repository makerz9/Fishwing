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
        [SerializeField] private bool logToConsole = true;

        public UnityEvent onInteract = new UnityEvent();
        public UnityEvent onSkillZ = new UnityEvent();
        public UnityEvent onSkillX = new UnityEvent();
        public UnityEvent onSkillC = new UnityEvent();

        private PlayerInputReader input;

        private void Awake() => input = GetComponent<PlayerInputReader>();

        private void OnEnable()
        {
            input.InteractPressed += HandleInteract;
            input.SkillPressed += HandleSkill;
        }

        private void OnDisable()
        {
            input.InteractPressed -= HandleInteract;
            input.SkillPressed -= HandleSkill;
        }

        private void HandleInteract()
        {
            if (logToConsole) Debug.Log("[Player] 상호작용 (F)");
            onInteract.Invoke();
        }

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
    }
}
