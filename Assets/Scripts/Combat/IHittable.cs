using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 찌에 맞을 수 있는 대상. 허수아비(HitDummy)와 적(EnemyBase)이 붙인다. 적은 받은 데미지를 IDamageable.TakeDamage로 넘긴다.
    /// WeightHitter는 이것만 보고 때리므로 적이 늘어나도 때리는 쪽 코드는 그대로다.
    /// </summary>
    public interface IHittable
    {
        /// <summary>
        /// launch 속도로 날아가고 damage만큼 체력이 줄어든다. 정말 맞았으면 true, 맞지 않는 상태(물속, 방금 맞음)면 false를 돌려준다.
        /// damage는 DamageCalculator가 계산한 최종 데미지다.
        /// 이유: false일 때 WeightHitter가 멈칫함과 충격 고리를 내지 않아 헛친 것과 구분된다.
        /// </summary>
        bool TryHit(Vector2 launch, float damage);
    }
}
