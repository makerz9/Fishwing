using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 배운 액티브 스킬과, 네 칸(좌클릭, 우클릭, Shift, R)에 넣은 스킬, 칸에 넣지 않은 스킬의 순서를 기억하는 곳.
    /// - 적는 곳: 마을의 서점(BookShop)이 배운 스킬을, 출항 창(StageSelect)의 SkillBoard가 칸을 바꾼다.
    /// - 읽는 곳: 찌의 MaceSkillSlots가 시작할 때 복사해 가고, 마을에서 칸을 바꾸면(Version) 다시 복사한다. 전투 씬에는 칸을 바꾸는 창이 없어서 전투 중에는 바뀌지 않는다.
    /// - 죽으면 하나만 남는다: 게임오버 화면이 Keepable에서 고른 스킬 하나를 NewRun이 새 게임에 다시 넣는다(Learn).
    /// static인 이유: 씬이 바뀌면 씬 안의 오브젝트는 모두 사라지지만 static 값은 남아서, 마을에서 고른 것을 전투로 넘길 수 있다(RunRecord와 같은 방식).
    /// 저장하지 않으므로 게임을 끄거나 다시 시작하면(NewRun) 처음으로 돌아간다.
    /// </summary>
    public static class SkillLoadout
    {
        public static readonly string[] KeyNames = { "좌클릭", "우클릭", "Shift", "R" }; // 칸 번호 순서의 키 이름. GameHud와 SkillBoard가 같은 이름을 쓰게 한곳에 둔다

        private static readonly HashSet<MaceSkill> learned = new HashSet<MaceSkill>(); // 배운 스킬. 책을 산 것과 캐릭터의 기본 스킬
        private static readonly HashSet<MaceSkill> starters = new HashSet<MaceSkill>(); // 캐릭터의 기본 스킬. 서점이 이미 가진 책을 꽂지 않게 따로 기억한다
        private static readonly MaceSkill[] slots = new MaceSkill[KeyNames.Length]; // 칸마다 넣은 스킬. 빈 칸은 null
        private static readonly List<MaceSkill> spare = new List<MaceSkill>(); // 배웠지만 칸에 넣지 않은 스킬. 얻은 순서대로 있고, 칸에서 뺀 스킬은 맨 뒤로 온다
        public static int Version { get; private set; } // 칸이 바뀐 횟수. MaceSkillSlots가 자기 것과 다르면 다시 복사한다. 알림(event)은 static이라 끊는 것을 잊으면 사라진 찌를 부르므로 숫자로 둔다
        private static bool started; // 처음 스킬을 넣었는지. 다시 넣으면 플레이어가 고른 것이 지워진다

        #region Reset - 게임을 시작할 때 비우기
        /// <summary>
        /// 플레이를 시작할 때 지난 플레이의 값을 지운다. Unity가 첫 씬을 읽기 전에, NewRun이 다시 시작할 때 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다(GamePause와 같은 이유).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            learned.Clear();
            starters.Clear();
            spare.Clear();
            System.Array.Clear(slots, 0, slots.Length);
            started = false;
        }
        #endregion

        #region Begin - 처음 가진 스킬 넣기
        /// <summary>
        /// 아직 아무것도 정해지지 않았으면 처음 스킬을 칸에 넣는다. 한 번 넣은 뒤에는 아무 일도 하지 않는다.
        /// 캐릭터의 기본 스킬(PlayerData의 Start Skills)을 PlayerCharacter.Awake가 먼저 넣는다. 캐릭터 데이터가 없는 씬이면 MaceSkillSlots.Start가 Inspector의 칸을 넣는다.
        /// 기본 스킬은 가격이 있어도 배운 것으로 친다. 이유: 그러지 않으면 칸에서 뺐을 때 스킬 목록에 없어 다시 넣을 수 없다.
        /// 모두 빈 칸이면 넣은 것으로 치지 않는 이유: 기본 스킬을 아직 안 정한 캐릭터도 MaceSkillSlots의 칸으로 싸울 수 있다.
        /// </summary>
        public static void Begin(IReadOnlyList<MaceSkill> first)
        {
            if (started) return;
            for (int i = 0; i < slots.Length && i < first.Count; i++)
            {
                slots[i] = first[i];
                if (first[i] == null) continue;
                started = true;
                starters.Add(first[i]);
                learned.Add(first[i]);
                spare.Remove(first[i]); // 칸에 들어갔으므로 목록에는 없다
            }
        }
        #endregion

        #region IsLearned / IsStarter / Learn - 배운 스킬
        /// <summary>
        /// 배운 스킬인지. 가격이 0인 스킬은 처음부터 배운 것으로 본다. BookShop이 팔지, SkillBoard가 목록에 보여 줄지 정할 때 호출한다.
        /// </summary>
        public static bool IsLearned(MaceSkill skill) => skill.Price <= 0 || learned.Contains(skill);

        /// <summary>캐릭터가 처음부터 가진 스킬인지. BookShop이 매대에 꽂을 책을 고를 때 호출한다</summary>
        public static bool IsStarter(MaceSkill skill) => starters.Contains(skill);

        /// <summary>
        /// 스킬을 배운 것으로 적고 목록의 맨 뒤에 놓는다. 골드는 부르는 쪽(BookShop)이 먼저 쓴다.
        /// 처음 배울 때만 목록에 넣는 이유: 같은 스킬을 또 적어도 목록에 두 번 나오지 않는다.
        /// </summary>
        public static void Learn(MaceSkill skill)
        {
            if (learned.Add(skill)) PutBack(skill);
        }
        #endregion

        #region Keepable - 죽어도 가져갈 수 있는 스킬
        /// <summary>
        /// 배운 스킬 중 캐릭터의 기본 스킬을 뺀 것을 칸 순서, 목록 순서로 돌려준다. 게임오버 화면(KeepSkillPanel)이 고를 스킬을 보여 줄 때 호출한다.
        /// 기본 스킬을 빼는 이유: 새 게임에서 어차피 다시 받으므로 골라도 얻는 것이 없다. 가격이 0이라 처음부터 배운 스킬도 learned에 없어서 저절로 빠진다.
        /// </summary>
        public static List<MaceSkill> Keepable()
        {
            var result = new List<MaceSkill>(); // 고를 수 있는 스킬
            foreach (MaceSkill skill in slots) AddKeepable(result, skill);
            foreach (MaceSkill skill in spare) AddKeepable(result, skill);
            return result;
        }

        /// <summary>가져갈 수 있는 스킬이면 목록에 넣는다. 빈 칸(null)은 넘어간다. Keepable이 칸과 목록에 똑같이 쓰려고 나눴다</summary>
        private static void AddKeepable(List<MaceSkill> result, MaceSkill skill)
        {
            if (skill != null && learned.Contains(skill) && !starters.Contains(skill)) result.Add(skill);
        }
        #endregion

        #region SpareSkills / PutBack - 칸에 넣지 않은 스킬
        /// <summary>
        /// 칸에 넣지 않은 스킬을 얻은 순서대로 돌려준다. SkillBoard가 목록을 그릴 때 호출한다. all은 게임에 나오는 스킬 전부다.
        /// all을 받는 이유: 가격이 0인 스킬은 Learn을 거치지 않고 배운 것이 되어서, 아직 목록에 없으면 여기서 넣어야 한다.
        /// </summary>
        public static IReadOnlyList<MaceSkill> SpareSkills(MaceSkill[] all)
        {
            foreach (MaceSkill skill in all)
                if (IsLearned(skill)) PutBack(skill);
            return spare;
        }

        /// <summary>
        /// 스킬을 목록의 맨 뒤에 놓는다. 칸에 있거나 이미 목록에 있으면 그대로 둔다. Learn, SpareSkills, Assign이 호출한다.
        /// 이유: 스킬은 칸과 목록 중 한 곳에만 있어야 한다. 그 확인을 여기에서만 하면 빠뜨리는 곳이 없다.
        /// </summary>
        private static void PutBack(MaceSkill skill)
        {
            if (SlotOf(skill) < 0 && !spare.Contains(skill)) spare.Add(skill);
        }
        #endregion

        #region SkillAt / SlotOf - 칸 읽기
        /// <summary>slot번 칸의 스킬. 비어 있으면 null</summary>
        public static MaceSkill SkillAt(int slot) => slots[slot];

        /// <summary>이 스킬이 든 칸의 번호. 넣지 않았으면 -1</summary>
        public static int SlotOf(MaceSkill skill) => System.Array.IndexOf(slots, skill);
        #endregion

        #region Assign - 칸에 넣기
        /// <summary>
        /// slot번 칸에 스킬을 넣는다. null이면 칸을 비운다. SkillBoard가 스킬을 칸에 놓거나 뺄 때 호출한다.
        /// 넣은 스킬은 목록(spare)에서 빠지고, 칸에서 나온 스킬은 목록의 맨 뒤로 간다.
        /// 이미 다른 칸에 있던 스킬이면 두 칸을 맞바꾼다. 이유: 같은 스킬이 두 칸에 들어가면 한 칸을 버리는 셈이고, 그냥 옮기면 원래 있던 스킬이 말없이 빠진다.
        /// </summary>
        public static void Assign(int slot, MaceSkill skill)
        {
            int from = skill != null ? SlotOf(skill) : -1; // 이 스킬이 원래 있던 칸
            MaceSkill before = slots[slot]; // 이 칸에 있던 스킬. 없으면 null
            if (from >= 0) slots[from] = before;
            slots[slot] = skill;
            spare.Remove(skill);
            Version++;
            if (before != null) PutBack(before); // 다른 칸으로 옮겨 갔으면 PutBack이 알아서 넘어간다
        }
        #endregion
    }
}
