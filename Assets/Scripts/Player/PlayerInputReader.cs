using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fishwing.Player
{
    /// <summary>
    /// Input System 액션(FishwingControls)을 읽어서 다른 플레이어 컴포넌트에 넘겨준다.
    /// A/D 이동, Space 점프, F 상호작용, Z/X/C 스킬.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "Player";

        private InputActionMap map;
        private InputAction move;
        private InputAction jump;
        private InputAction interact;
        private InputAction[] skills;

        /// <summary>-1(왼쪽) ~ 1(오른쪽)</summary>
        public float MoveX => move != null ? move.ReadValue<float>() : 0f;

        /// <summary>점프 키를 누르고 있는 중인지</summary>
        public bool JumpHeld => jump != null && jump.IsPressed();

        public event Action JumpPressed;
        public event Action InteractPressed;
        /// <summary>0 = Z, 1 = X, 2 = C</summary>
        public event Action<int> SkillPressed;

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
            jump = map.FindAction("Jump", true);
            interact = map.FindAction("Interact", true);
            skills = new[]
            {
                map.FindAction("Skill1", true),
                map.FindAction("Skill2", true),
                map.FindAction("Skill3", true),
            };
        }

        private void OnEnable()
        {
            if (map == null) return;

            jump.started += OnJump;
            interact.started += OnInteract;
            for (int i = 0; i < skills.Length; i++)
                skills[i].started += OnSkill;
            map.Enable();
        }

        private void OnDisable()
        {
            if (map == null) return;

            jump.started -= OnJump;
            interact.started -= OnInteract;
            for (int i = 0; i < skills.Length; i++)
                skills[i].started -= OnSkill;
            map.Disable();
        }

        private void OnJump(InputAction.CallbackContext _) => JumpPressed?.Invoke();

        private void OnInteract(InputAction.CallbackContext _) => InteractPressed?.Invoke();

        private void OnSkill(InputAction.CallbackContext ctx)
        {
            int index = Array.IndexOf(skills, ctx.action);
            if (index >= 0) SkillPressed?.Invoke(index);
        }
    }
}
