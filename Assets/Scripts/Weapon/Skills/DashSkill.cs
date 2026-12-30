using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 대쉬: 이동하는 방향으로 순간적으로 도약한다. 거리는 캐릭터의 이동 속도와 지금 움직이던 속도에 비례한다.
    /// 다른 스킬과 달리 찌를 움직이지 않는다. 그래서 휘두르거나 다른 스킬을 쓰는 도중에도 나간다.
    /// 실제로 움직이는 것은 PlayerController2D.Dash가 하고, 여기서는 세기와 시간만 정한다. 칸, SP, 재사용 시간은 MaceSkillSlots가 맡는다.
    /// 공통 칸의 Hit Power, Max Weight Speed, Weight Force는 찌를 움직일 때만 쓰여서 대쉬에는 영향이 없다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/대쉬", fileName = "Dash")]
    public class DashSkill : MaceSkill
    {
        [Header("대쉬")]
        [Tooltip("도약 속도 = 이동 속도 x 이 값 + 지금 움직이던 속도")]
        [SerializeField, Min(0f)] private float power = 1.4f; // 서 있다가 써도 걷는 것보다 빨라야 도약으로 느껴진다
        [Tooltip("도약하는 시간(초). 이 동안은 방향을 바꾸거나 점프할 수 없다")]
        [SerializeField, Min(0.02f)] private float time = 0.18f; // 길면 조작이 막힌 것처럼 답답하다
        [Tooltip("살짝 떠오르는 속도(유닛/초). 0이면 바닥을 미끄러진다")]
        [SerializeField, Min(0f)] private float hop = 4f; // 바닥의 작은 턱에 걸리지 않고 도약처럼 보이게

        public override bool IsInstant => true; // 누르는 순간 끝난다
        public override float StrikeStart => 0f; // 준비 동작이 없다

        #region CanUse / Use - 도약하기
        /// <summary>맞고 밀려나는 중이거나 이미 대쉬 중이면 쓸 수 없다. MaceSkillSlots가 SP를 쓰기 전에 확인한다</summary>
        public override bool CanUse(PlayerController2D player) => player.CanDash;

        /// <summary>
        /// 플레이어를 이동 방향으로 도약시킨다. MaceSkillSlots가 호출한다.
        /// 속도를 여기서 계산하지 않는 이유: 이동 속도와 입력을 아는 곳은 PlayerController2D라서, 거기에 맡기면 캐릭터나 달리기에 따라 저절로 달라진다.
        /// </summary>
        public override void Use(PlayerController2D player) => player.Dash(power, hop, time);
        #endregion

        #region Evaluate - 쓰지 않음
        /// <summary>
        /// 찌를 움직이지 않으므로 바로 끝났다고 알린다. MaceSkill이 반드시 만들라고 정한 함수라서 비워 둔다. IsInstant가 켜져 있어 실제로는 불리지 않는다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = default;
            return false;
        }
        #endregion
    }
}
