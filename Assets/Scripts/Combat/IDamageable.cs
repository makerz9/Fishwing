using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 체력이 있어서 데미지를 받는 대상. CharacterBase가 구현하므로 상속받은 캐릭터는 모두 데미지를 받을 수 있다.
    /// 때리는 쪽은 상대가 피아인지 적인지 몰라도 이것만 찾아 TakeDamage를 부르면 된다.
    /// IHittable(찌에 맞으면 날아감, 허수아비 포함)과 하는 일이 비슷하다. 적 스크립트(#39)를 만들 때 하나로 합칠지 정한다.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>지금 체력</summary>
        float CurrentHP { get; }

        /// <summary>최대 체력. 체력 바의 비율을 구할 때 쓴다</summary>
        float MaxHP { get; }

        /// <summary>쓰러졌는지. true면 더 맞지 않는다</summary>
        bool IsDead { get; }

        /// <summary>damage만큼 체력이 줄고 knock 속도로 밀려난다. 정말 맞았으면 true, 무적이거나 쓰러졌으면 false</summary>
        bool TakeDamage(float damage, Vector2 knock);
    }
}
