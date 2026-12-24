namespace Fishwing.Combat
{
    /// <summary>
    /// 공격할 수 있는 쪽(때리는 쪽). 맞는 쪽은 IDamageable이다.
    /// DamageCalculator가 공격력을 읽는 통로다. 플레이어(PlayerCharacter)와 적(EnemyBase)이 구현한다.
    /// </summary>
    public interface IAttackable
    {
        /// <summary>공격력. 플레이어는 무기 데미지에 더한다: (AttackPower + 무기 데미지) x 배율 x 치명타. 적은 몸이 무기라 무기 데미지를 더하지 않는다: AttackPower x 치명타</summary>
        float AttackPower { get; }
    }
}
