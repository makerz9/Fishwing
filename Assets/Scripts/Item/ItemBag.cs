using System.Collections.Generic;
using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Item
{
    /// <summary>
    /// 가진 아이템의 개수를 세고, 능력치마다 얼마나 오르는지 알려 주는 가방. 같은 아이템은 제한 없이 쌓이고 개수만큼 효과가 더해진다.
    /// - 넣는 곳: 마을의 상점(ItemShop)이 팔 때 Add를 부른다. 나중에 적이 떨어뜨리는 아이템도 Add만 부르면 된다.
    /// - 읽는 곳: PlayerCharacter(HP, SP, 공격력, 보호막, 회복, 피해 감소), PlayerController2D(이동 속도, 점프), PlayerArmAim(팔 힘), WeightHitter(치명타 확률, 충격파), ComboCounter(콤보 시간)가 Bonus를 더한다.
    /// - 보여 주는 곳: 일시정지 메뉴의 아이템 칸(ItemBoard)이 Owned를 읽는다.
    /// PlayerData(표의 값)에 직접 더하지 않는 이유: 에셋은 플레이 중에 바꾼 값이 에디터에 남아서, 플레이할 때마다 능력치가 계속 쌓인다.
    /// static인 이유: 씬이 바뀌어도 값이 남아서 마을에서 산 것이 전투로 넘어간다(SkillLoadout과 같은 방식). 저장하지 않으므로 게임을 끄거나 다시 시작하면(NewRun) 사라진다.
    /// </summary>
    public static class ItemBag
    {
        private static readonly Dictionary<ItemData, int> counts = new Dictionary<ItemData, int>(); // 아이템마다 가진 개수. 없는 아이템은 들어 있지 않다
        private static readonly List<ItemData> owned = new List<ItemData>(); // 가진 아이템의 종류를 얻은 순서대로. Dictionary는 순서를 약속하지 않아 따로 적는다
        private static readonly float[] bonuses = new float[System.Enum.GetValues(typeof(ItemStat)).Length]; // 능력치마다 오른 양의 합. 매 프레임 읽히므로 얻을 때 미리 더해 둔다

        #region Reset - 게임을 시작할 때 비우기
        /// <summary>
        /// 플레이를 시작할 때 지난 플레이의 값을 지운다. Unity가 첫 씬을 읽기 전에, NewRun이 다시 시작할 때 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다(SkillLoadout과 같은 이유).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            counts.Clear();
            owned.Clear();
            System.Array.Clear(bonuses, 0, bonuses.Length);
        }
        #endregion

        #region CountOf - 가진 개수
        /// <summary>이 아이템을 몇 개 가졌는지. 없으면 0. ItemShop이 카드의 "x2"와 설명에 쓴다</summary>
        public static int CountOf(ItemData item) => counts.TryGetValue(item, out int count) ? count : 0;
        #endregion

        #region Owned - 가진 아이템 목록
        /// <summary>
        /// 가진 아이템의 종류를 처음 얻은 순서대로 준다. 같은 아이템은 한 번만 나오고 개수는 CountOf로 센다. ItemBoard가 칸을 그릴 때 읽는다.
        /// 읽기 전용으로 주는 이유: 밖에서 목록만 바꾸면 개수와 능력치 합계가 어긋난다.
        /// </summary>
        public static IReadOnlyList<ItemData> Owned => owned;
        #endregion

        #region Add - 하나 얻기
        /// <summary>
        /// 아이템을 하나 넣고 능력치 합계에 더한다. 골드는 부르는 쪽(ItemShop)이 먼저 쓴다.
        /// </summary>
        public static void Add(ItemData item)
        {
            if (CountOf(item) == 0) owned.Add(item); // 처음 얻은 종류만 목록에 적는다
            counts[item] = CountOf(item) + 1;
            bonuses[(int)item.Stat] += item.Amount;
        }
        #endregion

        #region Bonus - 능력치가 오른 양
        /// <summary>
        /// 가진 아이템들이 이 능력치를 올려 준 양의 합. 하나도 없으면 0이다. 플레이어의 능력치를 읽는 스크립트들이 원래 값에 더한다.
        /// </summary>
        public static float Bonus(ItemStat stat) => bonuses[(int)stat];
        #endregion
    }
}
