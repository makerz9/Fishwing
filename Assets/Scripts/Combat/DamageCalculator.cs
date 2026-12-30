using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 한 번 때린 데미지의 계산 결과. DamageCalculator가 만들고, 때리는 쪽(WeightHitter)이 데미지를 주고 숫자를 띄울 때 읽는다.
    /// 데미지만 돌려주지 않는 이유: 치명타였는지도 알아야 숫자를 다르게 보여 줄 수 있다.
    /// </summary>
    public readonly struct DamageResult
    {
        public readonly float Amount; // 최종 데미지. TakeDamage에 넘기는 값
        public readonly bool IsCritical; // 치명타였는지. DamageNumbers가 글자 색을 바꾼다

        #region 생성자 - 결과 담기
        /// <summary>
        /// 계산한 값을 담는다. DamageCalculator만 부른다.
        /// 이유: readonly라서 만든 뒤에는 바뀌지 않는다. 준 데미지와 화면의 숫자가 달라질 수 없다.
        /// </summary>
        public DamageResult(float amount, bool isCritical)
        {
            Amount = amount;
            IsCritical = isCritical;
        }
        #endregion
    }

    /// <summary>
    /// 데미지가 얼마인지 정하는 곳. 데미지 공식은 모두 여기에 둔다.
    /// - 플레이어가 찌로 때릴 때(Swing): (공격력 + 무기 데미지 + 추가 데미지) x 배율(속도 x 콤보) x 치명타 + 공중콤보 데미지. WeightHitter가 부른다.
    /// - 적이 몸으로 들이받을 때(Touch): 적의 공격력 x 치명타. EnemyBase가 부른다.
    /// 여기서는 계산만 하고, 체력을 깎는 일은 맞는 쪽의 CharacterBase.TakeDamage가 한다.
    /// 이름이 TakeDamage가 아닌 이유: CharacterBase에 같은 이름의 함수가 있어서, 캐릭터와 적 안에서 TakeDamage라고 쓰면 C#이 클래스가 아니라 그 함수로 읽는다.
    /// static인 이유: 기억할 값이 없는 계산기라서, 씬에 붙이거나 연결하지 않고 어디서든 바로 부르면 된다.
    /// </summary>
    public static class DamageCalculator
    {
        private const float Percent = 100f; // 표의 치명타 값은 % 단위(20 = 20%, 150 = 1.5배)라서 나눌 값

        #region Swing - 찌로 때린 데미지
        /// <summary>
        /// 휘두르기, 스킬, 충격파로 때린 데미지를 계산한다. WeightHitter의 Hit이 대상 하나마다 부른다.
        /// attacker(플레이어 캐릭터)가 없으면 공격력 0, weapon(물고기 데이터)이 없으면 bareDamage에 치명타 없음으로 계산한다.
        /// bonusDamage는 능력이 무기 데미지에 더하는 값이다(부푼 복어). 표의 값은 여러 마리가 같이 써서 고칠 수 없으므로 따로 받는다.
        /// multiplier는 속도 배율에 콤보 배율(ComboCounter)을 곱한 값이다. 찌 속도와 줄 길이로 정해지므로 찌를 아는 WeightHitter가 구해서 넘긴다.
        /// flatDamage는 공중콤보의 고정 데미지다. 맨 마지막에 더하는 이유: 배율이나 치명타가 곱해지지 않아야 "5씩 증가"가 언제나 정확히 5다.
        /// bonusCritical은 상점에서 산 패시브가 더해 주는 치명타 확률(%)이다. 적(Touch)에는 없으므로 Swing만 받는다.
        /// 공격력을 배율보다 먼저 더하는 이유: 배율 뒤에 더하면 빠르게 휘두를수록 공격력의 몫이 작아져서 캐릭터 차이가 사라진다.
        /// </summary>
        public static DamageResult Swing(IAttackable attacker, FishWeaponData weapon, float bareDamage, float multiplier, float bonusDamage = 0f, float flatDamage = 0f, float bonusCritical = 0f)
        {
            float attackPower = attacker != null ? attacker.AttackPower : 0f; // 캐릭터의 공격력
            float weaponDamage = (weapon != null ? weapon.Damage : bareDamage) + bonusDamage; // 무기의 데미지
            DamageResult hit = ApplyCritical((attackPower + weaponDamage) * multiplier, weapon, bonusCritical); // 고정 데미지를 더하기 전
            return new DamageResult(hit.Amount + flatDamage, hit.IsCritical);
        }
        #endregion

        #region Touch - 몸으로 들이받은 데미지
        /// <summary>
        /// 적이 몸으로 들이받은 데미지를 계산한다. EnemyBase의 TouchPlayer가 부른다.
        /// 치명타가 나면 공격력에 치명타 배율을 곱하고, 아니면 공격력 그대로다. body(그 물고기의 데이터)가 없으면 치명타도 없다.
        /// 속도 배율을 넣지 않는 이유: 속도 보상은 플레이어가 잘 휘둘렀을 때 주는 것이라 적에게는 쓰지 않는다.
        /// 무기 데미지를 더하지 않는 이유: 적은 몸이 곧 무기라서 공격력이 이미 표의 damage다. 또 더하면 두 번 세게 된다.
        /// </summary>
        public static DamageResult Touch(IAttackable attacker, FishWeaponData body) => ApplyCritical(attacker.AttackPower, body);
        #endregion

        #region ApplyCritical - 치명타 적용
        /// <summary>
        /// 치명타를 뽑아서 났으면 데미지에 표의 치명타 배율을 곱한다. Swing과 Touch가 마지막에 부른다.
        /// 이유: 플레이어와 적의 치명타 규칙이 같아서 한 곳에만 둔다. 데이터가 없으면 확률과 배율을 알 수 없으므로 치명타가 나지 않는다. bonusChance(%)는 표의 확률에 더한다.
        /// </summary>
        private static DamageResult ApplyCritical(float damage, FishWeaponData data, float bonusChance = 0f)
        {
            bool critical = data != null && RollCritical(data.CriticalChance + bonusChance); // 이번에 치명타가 났는지
            return new DamageResult(critical ? damage * data.CriticalMultiplier / Percent : damage, critical);
        }
        #endregion

        #region RollCritical - 치명타 뽑기
        /// <summary>
        /// chance(%) 확률로 true를 돌려준다. ApplyCritical이 부른다.
        /// 100 이상을 따로 보는 이유: Random.value는 0부터 1까지이고 1도 나올 수 있어서, 비교만 하면 확률 100%도 아주 드물게 빗나간다.
        /// </summary>
        private static bool RollCritical(float chance) => chance >= Percent || Random.value * Percent < chance;
        #endregion
    }
}
