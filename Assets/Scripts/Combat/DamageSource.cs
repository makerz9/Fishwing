using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 누가 어떤 공격으로 때렸는지. 때리는 쪽(EnemyBase)이 TakeDamage에 같이 넘기고, 그 데미지로 죽으면 게임오버 화면이 "죽은 이유"로 보여 준다.
    /// 적 오브젝트를 그대로 넘기지 않는 이유: 게임오버 씬으로 넘어가면 적은 사라진다. 이름, 설명, 그림만 옮겨 적어 두면 씬이 바뀌어도 남는다.
    /// </summary>
    public readonly struct DamageSource
    {
        public readonly string Name; // 때린 적의 이름(청새치). 비어 있으면 누구인지 모르는 데미지다
        public readonly string Attack; // 어떤 공격이었는지("물에서 튀어 올라 덮쳤습니다")
        public readonly Sprite Image; // 때린 적의 그림. 없으면 null
        public readonly bool IsCritical; // 치명타였는지. 갑자기 크게 깎인 이유를 알려 주려고

        #region 생성자 - 정보 담기
        /// <summary>
        /// 때린 순간의 정보를 담는다. EnemyBase.TouchPlayer가 만든다.
        /// 이유: readonly라서 만든 뒤에는 바뀌지 않는다. 화면에 나올 때까지 때린 순간의 값 그대로다.
        /// </summary>
        public DamageSource(string name, string attack, Sprite image, bool isCritical)
        {
            Name = name;
            Attack = attack;
            Image = image;
            IsCritical = isCritical;
        }
        #endregion
    }
}
