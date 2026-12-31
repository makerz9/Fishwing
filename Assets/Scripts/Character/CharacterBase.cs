using System;
using Fishwing.Combat;
using UnityEngine;

namespace Fishwing.Character
{
    /// <summary>
    /// 모든 캐릭터의 부모. 체력, 맞기, 회복, 쓰러짐처럼 플레이어와 적이 똑같이 하는 일만 둔다.
    /// 상속 순서: CharacterBase > PlayerCharacter(플레이어 공용) > Pia, Wonyang, Bubu. 적은 CharacterBase > EnemyBase(적 공용) > LeapingFishEnemy > MarlinEnemy 등.
    /// 이동과 휘두르기는 적이 하지 않으므로 여기 두지 않고 PlayerCharacter에 둔다.
    /// </summary>
    [DisallowMultipleComponent] // 한 오브젝트에 피아와 원양이 같이 붙으면 체력이 둘이 된다
    public abstract class CharacterBase : MonoBehaviour, IDamageable
    {
        public abstract float MaxHP { get; } // 최대 체력. 어디서 읽는지는 캐릭터마다 달라서 자식이 정한다
        protected virtual float HpRegen => 0f; // 1초에 회복하는 체력. 회복하지 않는 캐릭터는 그대로 둔다

        public float CurrentHP { get; private set; } // 지금 체력. private set이라 자식도 TakeDamage, LoseHP, Heal, Revive로만 바꾼다
        public bool IsDead { get; private set; } // 쓰러졌는지. 쓰러진 뒤 또 맞거나 회복하지 않게 막는다

        protected DamageSource LastSource { get; private set; } // 마지막으로 맞은 공격. 쓰러졌을 때 죽은 이유가 된다
        protected float LastDamage { get; private set; } // 그 공격의 데미지

        public event Action<float> Damaged; // 맞은 순간 받은 데미지와 함께 알림. PlayerCharacter가 받은 데미지를 기록할 때 쓴다. 체력 바, 효과음도 여기에 연결하면 된다
        public event Action Died; // 쓰러진 순간 알림. 효과음 연결용 (아직 구독하는 곳 없음)

        #region Awake - 체력 채우기
        /// <summary>
        /// 체력을 가득 채운다. Unity가 시작할 때 한 번 호출한다.
        /// virtual인 이유: 자식이 필요한 컴포넌트를 먼저 찾은 뒤 base.Awake()를 불러야 MaxHP를 읽을 수 있다.
        /// </summary>
        protected virtual void Awake() => CurrentHP = MaxHP;
        #endregion

        #region Update - 체력 회복
        /// <summary>
        /// 살아 있으면 HpRegen만큼 조금씩 회복한다. Unity가 매 프레임 호출한다.
        /// Time.deltaTime을 곱하는 이유: 프레임 속도가 달라도 1초에 회복하는 양이 같다.
        /// </summary>
        protected virtual void Update() => Heal(HpRegen * Time.deltaTime);
        #endregion

        #region TakeDamage - 데미지 받기
        /// <summary>
        /// 체력을 깎고, 0이 되면 쓰러진다. 때리는 쪽이 IDamageable을 통해 호출한다.
        /// 정말 맞았는지는 자식의 TryReact가 정한다. 이유: 순서(확인 > 반응 > 체력 > 쓰러짐)는 모두 같고 맞는 모습만 다르다.
        /// Reduce로 줄어든 데미지를 기록하는 이유: 게임오버 화면의 "받은 데미지"가 실제로 깎인 체력과 같아야 한다.
        /// source(누가 어떻게 때렸는지)를 기억해 두는 이유: 쓰러진 뒤에 OnDied가 죽은 이유로 읽는다.
        /// </summary>
        public bool TakeDamage(float damage, Vector2 knock, DamageSource source = default)
        {
            if (IsDead || !TryReact(knock)) return false;
            damage = Reduce(damage);
            LastSource = source;
            LastDamage = damage;
            CurrentHP = Mathf.Max(0f, CurrentHP - Mathf.Max(0f, damage)); // 음수 데미지가 회복이 되지 않게
            Damaged?.Invoke(damage);
            if (CurrentHP <= 0f) Die();
            else OnHurt();
            return true;
        }
        #endregion

        #region LoseHP - 막을 수 없는 체력 손실
        /// <summary>
        /// 무적, 보호막, 피해 감소를 거치지 않고 체력을 amount만큼 깎는다. 0이 되면 쓰러진다. 물에 빠졌을 때 PlayerCharacter가 호출한다.
        /// TakeDamage를 쓰지 않은 이유: 적에게 맞은 직후의 무적 시간에 빠지면 공짜가 되고, 피해 감소 아이템이 있으면 정한 비율(20%)보다 적게 깎인다.
        /// 이미 쓰러졌으면 아무것도 하지 않고 false.
        /// </summary>
        protected bool LoseHP(float amount, DamageSource source)
        {
            if (IsDead) return false;
            LastSource = source;
            LastDamage = amount;
            CurrentHP = Mathf.Max(0f, CurrentHP - amount);
            Damaged?.Invoke(amount);
            if (CurrentHP <= 0f) Die();
            return true;
        }
        #endregion

        #region Reduce / OnHurt - 자식이 끼어드는 자리
        /// <summary>
        /// 체력을 깎기 전에 데미지를 줄인다. 보통은 그대로 돌려주고, PlayerCharacter가 피해 감소와 보호막을 넣는다. 정말 맞았을 때만 TakeDamage가 호출한다.
        /// </summary>
        protected virtual float Reduce(float damage) => damage;

        /// <summary>
        /// 맞고도 살아 있을 때 할 일. 보통은 없고, PlayerCharacter가 맞으면 회복하는 아이템에 쓴다. TakeDamage가 마지막에 호출한다.
        /// 쓰러졌으면 부르지 않는 이유: 체력이 0이 된 공격에서 회복해 되살아나면 안 된다.
        /// </summary>
        protected virtual void OnHurt() { }
        #endregion

        #region TryReact - 맞는 반응
        /// <summary>
        /// 밀려나고 깜빡이는 등 맞는 모습을 보인다. 무적이라 맞지 않았으면 false. TakeDamage가 체력을 깎기 전에 호출한다.
        /// 이유: 무적 시간은 캐릭터마다 달라서 자식이 정하게 한다.
        /// </summary>
        protected abstract bool TryReact(Vector2 knock);
        #endregion

        #region Heal - 회복
        /// <summary>
        /// 최대 체력까지만 회복한다. Update의 자동 회복이 호출하고, 회복 아이템도 쓸 수 있다.
        /// 이유: 최대치를 여기서 막으면 부르는 쪽마다 확인하지 않아도 된다. 플레이 중에 최대 체력이 줄어도 여기서 맞춰진다.
        /// </summary>
        public void Heal(float amount)
        {
            if (!IsDead) CurrentHP = Mathf.Min(MaxHP, CurrentHP + Mathf.Max(0f, amount));
        }
        #endregion

        #region Die - 쓰러지기
        /// <summary>
        /// 쓰러진 것으로 표시하고 알린 뒤, 자식의 OnDied를 부른다. TakeDamage가 체력이 0일 때 호출한다.
        /// 이유: IsDead를 먼저 켜야 Died를 받은 쪽이 다시 때려도 두 번 쓰러지지 않는다.
        /// </summary>
        private void Die()
        {
            IsDead = true;
            Died?.Invoke();
            OnDied();
        }
        #endregion

        #region OnDied - 쓰러진 뒤 할 일
        /// <summary>
        /// 쓰러진 뒤에 할 일을 자식이 정한다. 플레이어는 게임오버 화면으로 넘어가고, 적은 사라지면 된다. Die가 호출한다.
        /// abstract인 이유: 빠뜨리면 체력이 0인 채 돌아다니므로, 반드시 만들게 한다.
        /// </summary>
        protected abstract void OnDied();
        #endregion

        #region Revive - 다시 일어나기
        /// <summary>
        /// 체력을 가득 채우고 다시 움직이게 한다. 게임오버 씬을 열 수 없을 때 PlayerCharacter가 호출한다.
        /// 이유: Heal은 쓰러진 캐릭터를 회복시키지 않으므로 일으키는 함수가 따로 필요하다.
        /// </summary>
        protected void Revive()
        {
            IsDead = false;
            CurrentHP = MaxHP;
        }
        #endregion
    }
}
