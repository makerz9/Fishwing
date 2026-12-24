using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Character
{
    /// <summary>
    /// 플레이어 캐릭터의 공용 부모. 피아, 원양, 부부가 상속받는다.
    /// 지금까지 만든 이동(PlayerController2D), 휘두르기(PlayerArmAim), 피격(PlayerHurt)을 모든 캐릭터가 같이 쓰게 묶는다.
    /// 그 코드를 여기로 옮기지 않고 컴포넌트째 쓰는 이유: 맞춰 둔 조작감과 씬에 저장된 Inspector 값이 그대로 남는다.
    /// 스탯은 PlayerStats 칸의 데이터에서 읽는다. 칸이 비어 있으면 defaultMaxHP를 쓴다.
    /// </summary>
    [RequireComponent(typeof(PlayerController2D), typeof(PlayerArmAim), typeof(PlayerHurt))]
    [RequireComponent(typeof(PlayerStats), typeof(PlayerInputReader))]
    public abstract class PlayerCharacter : CharacterBase, IAttackable
    {
        [Tooltip("PlayerStats 칸이 비어 있을 때 쓰는 최대 체력")]
        [SerializeField, Min(1f)] private float defaultMaxHP = 100f; // 데이터 없이 시험할 때도 시작하자마자 쓰러지지 않게
        [Tooltip("F 키로 상호작용할 수 있는 거리(유닛)")]
        [SerializeField, Min(0f)] private float interactRadius = 1.5f; // 바로 옆에 붙지 않아도 말을 걸 수 있게

        private const float TestDamage = 10f; // Inspector 메뉴로 맞아 볼 때의 데미지

        private PlayerStats stats; // 캐릭터 데이터를 넣는 칸
        private PlayerHurt hurt; // 밀려남, 깜빡임, 무적 시간을 맡는 곳
        private PlayerInputReader input; // F 키 알림을 받는 곳
        private ContactFilter2D interactFilter; // 상호작용 대상을 찾는 조건
        private readonly Collider2D[] near = new Collider2D[16]; // 주변 검사 결과 재사용 배열

        protected PlayerController2D Movement { get; private set; } // 이동과 점프. 자식이 캐릭터 능력을 만들 때도 쓴다
        protected PlayerArmAim Arm { get; private set; } // 휘두르는 팔. 자식이 캐릭터 능력을 만들 때 쓴다
        protected PlayerData Data => PlayerStats.Read(stats); // 지금 캐릭터 데이터. 없으면 null

        protected abstract int DataId { get; } // 이 캐릭터의 표 번호(1000번대). 다른 캐릭터의 데이터를 넣었는지 확인하는 용도

        public override float MaxHP => Data != null ? Data.MaxHP : defaultMaxHP;
        protected override float HpRegen => Data != null ? Data.HpRegen : 0f;
        public float AttackPower => Data != null ? Data.AttackPower : 0f; // 0이면 무기 데미지만 들어간다

        #region Awake - 공용 컴포넌트 찾기
        /// <summary>
        /// 공용 컴포넌트를 찾고, 넣은 데이터가 이 캐릭터의 것인지 확인한 뒤 체력을 채운다. Unity가 시작할 때 한 번 호출한다.
        /// base.Awake()를 마지막에 부르는 이유: stats를 찾은 뒤라야 데이터의 최대 체력으로 채울 수 있다.
        /// </summary>
        protected override void Awake()
        {
            stats = GetComponent<PlayerStats>();
            hurt = GetComponent<PlayerHurt>();
            input = GetComponent<PlayerInputReader>();
            Movement = GetComponent<PlayerController2D>();
            Arm = GetComponent<PlayerArmAim>();
            interactFilter = new ContactFilter2D { useTriggers = true }; // 상점처럼 통과할 수 있는 대상은 트리거로 만든다

            if (Data != null && Data.Id != DataId)
                Debug.LogWarning($"{GetType().Name}(id {DataId})에 다른 캐릭터의 데이터가 들어 있습니다: {Data.DisplayName}(id {Data.Id})", this);
            base.Awake();
        }
        #endregion

        #region OnEnable - F 키 구독
        /// <summary>
        /// 상호작용 입력을 받기 시작한다. PlayerInputReader.InteractPressed에 OnInteract를 연결한다.
        /// </summary>
        protected virtual void OnEnable() => input.InteractPressed += OnInteract;
        #endregion

        #region OnDisable - F 키 구독 해제
        /// <summary>
        /// 꺼질 때 연결을 푼다. 이유: OnEnable과 짝을 맞춰야 껐다 켤 때 한 번 눌러 두 번 실행되지 않는다.
        /// </summary>
        protected virtual void OnDisable() => input.InteractPressed -= OnInteract;
        #endregion

        #region TryReact - 맞는 반응
        /// <summary>
        /// 밀려나고 깜빡인다. 무적 시간이면 false. CharacterBase.TakeDamage가 호출한다.
        /// 이유: 이미 있는 PlayerHurt에 맡겨야 무적 시간이 한 곳에서만 관리된다.
        /// </summary>
        protected override bool TryReact(Vector2 knock) => hurt.TryHurt(knock);
        #endregion

        #region OnDied - 다시 시작
        /// <summary>
        /// 시작 위치로 돌아가 체력을 채우고 다시 일어난다. CharacterBase가 체력이 0일 때 호출한다.
        /// 이유: 게임 오버 화면이 아직 없어서, 물에 빠졌을 때와 같은 방식으로 이어서 시험할 수 있게 한다.
        /// </summary>
        protected override void OnDied()
        {
            Movement.Respawn();
            Revive();
        }
        #endregion

        #region OnInteract - 가까운 대상과 상호작용
        /// <summary>
        /// interactRadius 안에서 가장 가까운 IInteractable을 찾아 Interact를 부른다. F를 누르면 호출된다.
        /// 물고기 놓기(FishingCatch)도 F를 쓴다. 대상이 없으면 여기서는 아무 일도 하지 않아 지금과 똑같다.
        /// 이유: 매 프레임 찾지 않고 누른 순간에만 찾아도 충분하다.
        /// </summary>
        private void OnInteract()
        {
            Vector2 center = transform.position;
            int count = Physics2D.OverlapCircle(center, interactRadius, interactFilter, near);
            IInteractable closest = null; // 지금까지 찾은 가장 가까운 대상
            float best = float.MaxValue; // 그 대상까지 거리의 제곱
            for (int i = 0; i < count; i++)
            {
                var target = near[i].GetComponentInParent<IInteractable>(); // 충돌체가 자식에 있어도 찾게
                if (target == null || !target.CanInteract) continue;
                float distance = ((Vector2)near[i].bounds.center - center).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = target;
            }
            if (closest != null) closest.Interact(this);
        }
        #endregion

        #region TestTakeDamage - Inspector에서 맞아 보기
        /// <summary>
        /// 플레이 중에 데미지를 한 번 받고 남은 체력을 Console에 쓴다. Inspector에서 컴포넌트의 점 세 개 메뉴로 실행한다.
        /// 이유: 적이 아직 데미지를 주지 않아서, 체력과 쓰러짐을 미리 확인할 방법이 필요하다.
        /// </summary>
        [ContextMenu("데미지 10 받아 보기 (플레이 중)")]
        private void TestTakeDamage()
        {
            if (!Application.isPlaying) return;
            bool hit = TakeDamage(TestDamage, new Vector2(-6f, 6f)); // 왼쪽 위로 밀려나 맞은 것이 보이게
            Debug.Log($"{GetType().Name}: {(hit ? "맞음" : "무적")}, 체력 {CurrentHP}/{MaxHP}", this);
        }
        #endregion
    }
}
