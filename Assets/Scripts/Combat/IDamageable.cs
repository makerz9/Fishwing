using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 체력이 있어서 데미지를 받는 대상. CharacterBase가 구현하므로 상속받은 캐릭터는 모두 데미지를 받을 수 있다.
    /// 때리는 쪽은 상대가 피아인지 적인지 몰라도 이것만 찾아 TakeDamage를 부르면 된다.
    /// IHittable(찌에 맞는 대상)과 합치지 않는다. 플레이어도 IDamageable이라, 합치면 휘두른 찌가 플레이어 자신을 때린다.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>지금 체력</summary>
        float CurrentHP { get; }

        /// <summary>최대 체력. 체력 바의 비율을 구할 때 쓴다</summary>
        float MaxHP { get; }

        /// <summary>쓰러졌는지. true면 더 맞지 않는다</summary>
        bool IsDead { get; }

        /// <summary>damage만큼 체력이 줄고 knock 속도로 밀려난다. source는 누가 어떻게 때렸는지로, 게임오버 화면의 죽은 이유가 된다(생략하면 알 수 없음). 정말 맞았으면 true, 무적이거나 쓰러졌으면 false</summary>
        bool TakeDamage(float damage, Vector2 knock, DamageSource source = default);
    }
}
