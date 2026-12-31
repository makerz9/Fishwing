using System;
using Fishwing.Combat;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 플레이어가 적에게 맞았을 때: 밀려나고, 잠깐 무적이 되며 몸이 깜빡인다. 플레이어 루트에 붙인다.
    /// 체력은 여기서 다루지 않는다. PlayerCharacter가 데미지를 받을 때 TryHurt를 불러 밀려남과 무적을 맡긴다.
    /// </summary>
    [RequireComponent(typeof(PlayerController2D))]
    public class PlayerHurt : MonoBehaviour
    {
        [Tooltip("맞은 뒤 다시 맞지 않는 시간(초)")]
        [SerializeField] private float invincibleTime = 0.8f; // 청새치가 몸을 뚫고 지나가는 동안 여러 번 맞지 않게
        [Tooltip("맞고 조작이 안 되는 시간(초)")]
        [SerializeField] private float stunTime = 0.25f; // 너무 길면 답답하고, 짧으면 밀려난 것이 안 보인다
        [SerializeField] private Color hurtColor = new Color(1f, 0.2f, 0.2f); // 맞은 순간 몸 색

        private const float BlinkRate = 16f; // 무적 동안 1초에 깜빡이는 횟수

        private PlayerController2D controller; // 밀려나기를 맡길 곳
        private SpriteRenderer body; // 깜빡일 몸통 그림
        private Color bodyColor; // 원래 몸 색
        private float invincibleLeft; // 남은 무적 시간(초)

        public int HitCount { get; private set; } // 지금까지 맞은 횟수. 체력이 생기기 전까지 확인용
        public event Action Hurt; // 맞은 순간 알림. 체력, 효과음 연결용 (아직 구독하는 곳 없음)

        #region Awake - 준비
        /// <summary>
        /// 컨트롤러와 몸통 그림을 찾는다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 몸통은 자식(Body)에 있어서 한 번 찾아 둔다.
        /// </summary>
        private void Awake()
        {
            controller = GetComponent<PlayerController2D>();
            body = GetComponentInChildren<SpriteRenderer>();
            if (body != null) bodyColor = body.color;
        }
        #endregion

        #region Update - 깜빡임
        /// <summary>
        /// 무적 동안 몸을 깜빡이고 끝나면 원래대로 둔다. Unity가 매 프레임 호출한다.
        /// 이유: 무적인지 눈으로 알아야 다음 공격을 피할지 맞받아칠지 고를 수 있다.
        /// </summary>
        private void Update()
        {
            if (invincibleLeft <= 0f) return;
            invincibleLeft -= Time.deltaTime;
            if (body == null) return;
            bool on = invincibleLeft > 0f && Mathf.Repeat(invincibleLeft * BlinkRate, 1f) < 0.5f;
            body.color = on ? hurtColor : bodyColor;
        }
        #endregion

        #region TryHurt - 맞기
        /// <summary>
        /// knock 속도로 밀려나고 무적이 된다. 무적 중이면 무시하고 false. PlayerCharacter가 데미지를 받을 때 호출한다. 캐릭터가 안 붙어 있으면 적(EnemyBase)이 바로 부른다.
        /// 이유: 맞았는지는 맞는 쪽이 정해야 적이 여럿이어도 무적 시간이 하나로 지켜진다.
        /// </summary>
        public bool TryHurt(Vector2 knock)
        {
            if (invincibleLeft > 0f || !enabled) return false;
            controller.Knockback(knock, stunTime);
            ShowHurt();
            return true;
        }
        #endregion

        #region ShowHurt - 다친 모습과 무적
        /// <summary>
        /// 무적 시간을 시작하고 깜빡임과 화면 흔들림을 보여 준다. 밀려나지는 않는다. TryHurt와, 물에 빠졌을 때 PlayerCharacter가 호출한다.
        /// TryHurt에서 나눈 이유: 물에 빠지면 위로 튀어올라야 하는데, 밀려나기(Knockback)가 그 속도를 지운다.
        /// 물에 빠졌을 때도 무적을 주는 이유: 튀어오르는 길에 물고기와 부딪혀 체력을 연달아 잃지 않게 한다.
        /// </summary>
        public void ShowHurt()
        {
            invincibleLeft = invincibleTime;
            HitCount++;
            if (HitFeedback.Instance != null && body != null)
                HitFeedback.Instance.Play(transform.position, 0.6f, 1f, hurtColor, body.sharedMaterial);
            Hurt?.Invoke();
        }
        #endregion
    }
}
