using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 게임에 나오는 액티브 스킬 목록(Assets/Data/Skills/SkillCatalog). 서점(BookShop)과 출항 창(StageSelect)이 같은 에셋을 읽는다.
    /// 에셋 하나로 둔 이유: 스킬을 새로 만들었을 때 여기에 한 번만 넣으면 두 창에 모두 나온다. 이름, 설명, 가격은 스킬 에셋(MaceSkill)에 적는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/스킬 목록", fileName = "SkillCatalog")]
    public class SkillCatalog : ScriptableObject
    {
        [Tooltip("창에 나오는 순서. 서점 매대는 6개까지, 출항 창은 스크롤로 모두 보인다")]
        [SerializeField] private MaceSkill[] skills = new MaceSkill[0]; // 서점에서 파는 것과 처음부터 가진 것을 모두 넣는다
        [Tooltip("처음에 넣어 둘 스킬. 좌클릭, 우클릭, Shift, R 순서. 비운 칸은 빈 칸으로 시작한다")]
        [SerializeField] private MaceSkill[] startSlots = new MaceSkill[4]; // 책을 하나도 사지 않아도 싸울 수 있게

        public MaceSkill[] Skills => skills; // BookShop이 책을 꽂을 때, SkillBoard가 목록을 만들 때 읽는다
        public MaceSkill[] StartSlots => startSlots; // SkillLoadout.Begin에 넘긴다
    }
}
