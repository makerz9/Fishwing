namespace Fishwing.Combat
{
    /// <summary>
    /// 공격할 수 있는 쪽(때리는 쪽). 맞는 쪽은 IDamageable이다.
    /// 데미지를 계산하는 클래스가 공격력을 읽는 통로다. 그 클래스는 아직 없어서, 지금은 적(EnemyBase)이 몸으로 들이받을 때만 자기 공격력을 읽어 쓴다.
    /// </summary>
    public interface IAttackable
    {
        /// <summary>공격력. 플레이어는 무기 데미지에 더한다: (AttackPower + 무기 데미지) x 배율. 적은 몸이 무기라 이 값이 그대로 데미지다</summary>
        float AttackPower { get; }
    }
}
