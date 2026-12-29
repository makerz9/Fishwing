using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 올려치기: 찌를 앞쪽 아래로 내렸다가 머리 위로 크게 퍼 올린다. 맞은 적이 위로 떠서 공중콤보를 시작하기 좋다.
    /// 적이 위로 뜨는 것은 WeightHitter가 찌가 움직이는 방향으로 날려 보내기 때문이다. 그래서 여기서는 아래에서 위로 움직이게만 하면 된다.
    /// 서점(BookShop)에서 사고, SkillLoadout의 칸에 넣어 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/올려치기", fileName = "Uppercut")]
    public class UppercutSkill : MaceSkill
    {
        [Header("올려치기")]
        [Tooltip("찌를 앞쪽 아래로 내리는 준비 시간(초)")]
        [SerializeField] private float windupTime = 0.2f; // 뒤에 있던 찌도 머리 위로 돌아 앞까지 올 시간
        [Tooltip("퍼 올리는 시간(초). 짧을수록 빠르다")]
        [SerializeField] private float strikeTime = 0.2f; // 약 3분의 1 바퀴를 도는 시간
        [Tooltip("올려친 뒤 멈춰 있는 시간(초)")]
        [SerializeField] private float recoverTime = 0.1f; // 찌가 팔보다 늦게 도착하는 것을 기다리고 빈틈도 준다
        [Tooltip("시작할 때 수평보다 아래로 내리는 각도(도)")]
        [SerializeField, Range(0f, 30f)] private float startDrop = 10f; // 크면 땅에서 찌가 바닥에 걸린다
        [Tooltip("머리 위를 지나 뒤로 넘어가는 각도(도)")]
        [SerializeField, Range(0f, 80f)] private float followThrough = 35f; // 머리 위에서 뚝 멈추면 힘이 없어 보인다
        [Tooltip("찌가 팔보다 늦게 따라오는 시간(초)")]
        [SerializeField] private float ropeDelay = 0.03f; // 막대기가 아니라 줄에 매달린 것처럼 보이게

        public override float StrikeStart => windupTime; // 이 뒤로 때리기 시작한다. 준비 동작은 아래로 내려오는 길이라 맞으면 안 된다

        #region Evaluate - 내렸다가 퍼 올리기
        /// <summary>
        /// 지금 팔 각도와 조금 전 팔 각도로 자세를 만든다. MaceSkillSlots가 매 프레임 호출하며, 다 끝나면 false를 돌려준다.
        /// 이유: 좌우 흔들기와 같은 Swing을 쓰면 준비 동작에서 찌가 튀지 않는 처리를 다시 만들지 않아도 된다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = Swing(c, ArmAngle(c, c.Time), ArmAngle(c, c.Time - ropeDelay));
            return c.Time < windupTime + strikeTime + recoverTime;
        }
        #endregion

        #region ArmAngle - 시간에 따른 팔 각도
        /// <summary>
        /// 시작한 뒤 t초일 때 팔 각도를 구한다. Evaluate가 지금 각도와 줄이 따라올 조금 전 각도를 각각 구할 때 쓴다.
        /// 때릴 때 SmoothStep을 쓰는 이유: 가운데에서 가장 빨라야 앞에 선 적을 지날 때 힘이 실리고, 끝에서 부드럽게 멈춘다.
        /// </summary>
        private float ArmAngle(in SkillContext c, float t)
        {
            float low = 90f - c.Side * (90f + startDrop); // 마우스 쪽 앞 아래
            float high = 90f + c.Side * followThrough; // 머리 위를 지난 곳
            if (t < windupTime) return Mathf.Lerp(OverTop(c.StartAngle), low, Mathf.SmoothStep(0f, 1f, t / windupTime));
            return Mathf.Lerp(low, high, Mathf.SmoothStep(0f, 1f, (t - windupTime) / strikeTime));
        }
        #endregion
    }
}
