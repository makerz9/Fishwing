using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 상점(PassiveShop)이 파는 패시브 스킬 목록(Assets/Data/Passives/PassiveCatalog).
    /// 에셋으로 둔 이유: 씬을 고치지 않고 여기에 넣고 빼는 것만으로 파는 물건을 바꿀 수 있다(액티브 스킬의 SkillCatalog와 같은 방식).
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/패시브 스킬 목록", fileName = "PassiveCatalog")]
    public class PassiveCatalog : ScriptableObject
    {
        [Tooltip("상점에 나오는 순서. 여섯 개까지 보인다")]
        [SerializeField] private PassiveSkill[] passives = new PassiveSkill[0]; // 왼쪽 위부터 오른쪽으로, 한 줄에 세 개씩

        public PassiveSkill[] Passives => passives; // PassiveShop이 카드를 만들 때 읽는다
    }
}
