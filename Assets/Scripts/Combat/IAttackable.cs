namespace Fishwing.Combat
{
    /// <summary>
    /// 공격할 수 있는 쪽(때리는 쪽). 맞는 쪽은 IDamageable이다.
    /// 데미지를 계산하는 클래스가 공격력을 읽는 통로다. 그 클래스는 적 스크립트(#39) 다음에 만들어서 아직 읽는 곳이 없다.
    /// </summary>
    public interface IAttackable
    {
        /// <summary>무기 데미지에 더하는 공격력. 데미지 = (AttackPower + 무기 데미지) x 배율</summary>
        float AttackPower { get; }
    }
}
