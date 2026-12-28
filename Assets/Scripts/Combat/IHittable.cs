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

        /// <summary>
        /// 맞아서 뜬 뒤 땅(적은 물에 빠져도)에 닿을 때까지 맞은 횟수. 닿으면 0이 된다. WeightHitter가 때리기 직전에 읽어 공중콤보 보너스를 정한다(ComboCounter.AirDamage).
        /// 이유: 땅에 닿았는지는 대상만 안다. 대상마다 따로 세야 한 마리가 떨어져도 다른 마리의 공중콤보가 이어진다.
        /// </summary>
        int LaunchHits { get; }
    }
}
