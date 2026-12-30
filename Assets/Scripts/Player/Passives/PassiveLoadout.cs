using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 산 패시브 스킬과 그 단계를 기억하고, 능력치마다 얼마나 오르는지 알려 주는 곳.
    /// - 적는 곳: 마을의 상점(PassiveShop)이 살 때 Upgrade를 부른다.
    /// - 읽는 곳: PlayerCharacter(HP, SP, 공격력), PlayerController2D(이동 속도), WeightHitter(치명타 확률)가 Bonus를 더한다.
    /// PlayerData(표의 값)에 직접 더하지 않는 이유: 에셋은 플레이 중에 바꾼 값이 에디터에 남아서, 플레이할 때마다 능력치가 계속 쌓인다.
    /// static인 이유: 씬이 바뀌어도 값이 남아서 마을에서 산 것이 전투로 넘어간다(SkillLoadout과 같은 방식). 쓰러져도 남고, 게임을 끄면 사라진다. 저장 기능이 생기면 여기에 붙인다.
    /// </summary>
    public static class PassiveLoadout
    {
        private static readonly Dictionary<PassiveSkill, int> levels = new Dictionary<PassiveSkill, int>(); // 산 스킬과 단계. 안 산 스킬은 들어 있지 않다
        private static readonly float[] bonuses = new float[System.Enum.GetValues(typeof(PassiveStat)).Length]; // 능력치마다 오른 양의 합. 매 프레임 읽히므로 살 때 미리 더해 둔다

        #region Reset - 플레이 시작할 때 비우기
        /// <summary>
        /// 플레이를 시작할 때 지난 플레이의 값을 지운다. Unity가 첫 씬을 읽기 전에 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다(SkillLoadout과 같은 이유).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            levels.Clear();
            System.Array.Clear(bonuses, 0, bonuses.Length);
        }
        #endregion

        #region LevelOf / IsMax - 산 단계 읽기
        /// <summary>이 스킬의 지금 단계. 안 샀으면 0. PassiveShop이 카드와 가격을 정할 때 호출한다</summary>
        public static int LevelOf(PassiveSkill passive) => levels.TryGetValue(passive, out int level) ? level : 0;

        /// <summary>더 올릴 단계가 없는지. PassiveShop이 사기를 막을 때 호출한다</summary>
        public static bool IsMax(PassiveSkill passive) => LevelOf(passive) >= passive.MaxLevel;
        #endregion

        #region Upgrade - 한 단계 올리기
        /// <summary>
        /// 스킬을 한 단계 올리고 능력치 합계에 더한다. 골드는 부르는 쪽(PassiveShop)이 먼저 쓴다. 이미 끝까지 올렸으면 아무 일도 하지 않는다.
        /// </summary>
        public static void Upgrade(PassiveSkill passive)
        {
            if (IsMax(passive)) return;
            levels[passive] = LevelOf(passive) + 1;
            bonuses[(int)passive.Stat] += passive.Amount;
        }
        #endregion

        #region Bonus - 능력치가 오른 양
        /// <summary>
        /// 산 패시브들이 이 능력치를 올려 준 양의 합. 하나도 없으면 0이다. 플레이어의 능력치를 읽는 스크립트들이 원래 값에 더한다.
        /// </summary>
        public static float Bonus(PassiveStat stat) => bonuses[(int)stat];
        #endregion
    }
}
