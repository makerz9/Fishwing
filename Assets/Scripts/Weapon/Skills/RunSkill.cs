using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 달리기: 누르고 있는 동안 SP를 쓰며 빨리 움직인다. 다른 스킬처럼 네 칸 중 하나에 넣어야 쓸 수 있고, 넣은 칸의 키로 달린다.
    /// 여기에는 이름, 아이콘, SP(1초에 쓰는 양)만 있다. 실제로 달리는 것은 PlayerCharacter의 UpdateRun이, 속도는 캐릭터 표의 runSpeed가 정한다.
    /// 공통 칸의 Cooldown, Hit Power, Max Weight Speed, Weight Force는 쓰지 않는다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/달리기", fileName = "Run")]
    public class RunSkill : MaceSkill
    {
        public override bool IsHeld => true; // 누르고 있는 동안 이어진다. PlayerCharacter가 이것을 보고 달리기인지 안다
        public override float StrikeStart => 0f; // 준비 동작이 없다

        #region Evaluate - 쓰지 않음
        /// <summary>
        /// 찌를 움직이지 않으므로 바로 끝났다고 알린다. MaceSkill이 반드시 만들라고 정한 함수라서 비워 둔다. IsHeld가 켜져 있어 실제로는 불리지 않는다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = default;
            return false;
        }
        #endregion
    }
}
