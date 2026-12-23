using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 내려찍기: 누르자마자 찌를 채 올려 마우스가 있는 쪽 바닥에 박는다. 제일 세고, 박힌 곳 주변도 맞는다.
    /// 바닥에 박혔는지는 FishingLine.Landed로 알고, 충격파는 MaceSkillSlots가 ShockRadius를 읽어 WeightHitter로 낸다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/내려찍기", fileName = "Slam")]
    public class SlamSkill : MaceSkill
    {
        [Header("내려찍기")]
        [Tooltip("찌를 위로 채 올리는 시간(초). 짧을수록 누르자마자 내려찍는다")]
        [SerializeField] private float liftTime = 0.1f; // 뒤로 젖히고 멈췄다 치면 동작이 끊겨 보여서, 멈추지 않고 바로 이어 친다
        [Tooltip("내려치는 시간(초). 땅에서는 다 내려가기 전에 바닥에 닿는다")]
        [SerializeField] private float smashTime = 0.19f; // 짧을수록 빠르다
        [Tooltip("박힌 뒤 팔이 멈춰 있는 시간(초)")]
        [SerializeField] private float recoverTime = 0.18f; // 세게 친 뒤의 빈틈. 연속으로만 쓰지 못하게 한다
        [Tooltip("채 올리는 높이(도). 0 = 수평, 90 = 똑바로 위. 팔이 이미 더 높으면 그대로 내려친다")]
        [SerializeField, Range(30f, 90f)] private float liftAngle = 80f; // 낮으면 더 빨리 나가지만 내려치는 힘이 약해 보인다
        [Tooltip("똑바로 위에서 앞으로 내려치는 각도(도). 90 = 수평")]
        [SerializeField, Range(90f, 170f)] private float strikeDown = 140f; // 점프 중에도 발밑까지 내려치게 수평보다 아래로
        [Tooltip("바닥에 박힐 때 주변을 때리는 반경(유닛). 0 = 충격파 없음")]
        [SerializeField] private float shockRadius = 2.2f; // 직접 맞히지 못해도 가까우면 튕겨 오르게
        [Tooltip("내려칠 때 찌가 팔보다 늦게 따라오는 시간(초)")]
        [SerializeField] private float ropeDelay = 0.02f; // 크면 철퇴처럼 늦게 넘어오지만, 박힐 때 낚싯대 끝이 땅속으로 들어간다

        private const float StrikeCurve = 1.3f; // 내려칠수록 빨라지는 정도. 1이면 일정한 속도
        private const float AirWait = 0.35f; // 점프 중에 쳤을 때 다 내려친 자세로 바닥에 닿기를 기다리는 시간(초). 짧으면 충격파 없이 끝난다

        public override float StrikeStart => liftTime; // 이 뒤에 바닥에 닿아야 내려찍은 것으로 본다
        public override float ShockRadius => shockRadius; // MaceSkillSlots가 충격파 크기로 쓴다

        #region Evaluate - 채 올리기, 내려치기, 박힌 채 멈추기
        /// <summary>
        /// 바닥에 닿기 전에는 정해진 각도로 돌고, 닿으면 그 순간의 팔 각도로 멈춘다. MaceSkillSlots가 호출한다.
        /// 박힌 뒤에는 찌를 끌지 않는다(DriveWeight = false). 이유: 계속 밀면 박힌 찌가 바닥에서 미끄러진다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            bool landed = c.LandedAt >= 0f; // 바닥에 박혔는지
            float t = landed ? c.LandedAt : c.Time; // 박혔으면 그 순간의 자세로 멈춘다
            pose = Swing(c, ArmAngle(c, t), ArmAngle(c, t - ropeDelay));
            pose.DriveWeight = !landed;
            float end = landed ? c.LandedAt : StrikeStart + smashTime + AirWait; // 때리기가 끝나는 시간
            return c.Time < end + (landed ? recoverTime : 0f);
        }
        #endregion

        #region ArmAngle - 시간에 따른 팔 각도
        /// <summary>
        /// 시작한 뒤 t초일 때 팔 각도를 구한다. Evaluate가 지금 각도와 줄이 따라올 조금 전 각도를 각각 구할 때 쓴다.
        /// 이유: 함수로 나눠 두면 "조금 전 각도"를 따로 기억하지 않아도 되어 에셋에 상태가 남지 않는다.
        /// </summary>
        private float ArmAngle(in SkillContext c, float t)
        {
            float start = OverTop(c.StartAngle); // 시작할 때 팔 각도
            float raised = 90f - c.Side * (90f - liftAngle); // 채 올린 각도
            raised = c.Side > 0f ? Mathf.Max(start, raised) : Mathf.Min(start, raised); // 이미 더 높으면 거기서 바로 친다
            if (t < liftTime) return Mathf.Lerp(start, raised, Mathf.Sin(Mathf.Clamp01(t / liftTime) * Mathf.PI * 0.5f)); // 처음이 가장 빨라 누르자마자 움직인다
            float k = Mathf.Pow(Mathf.Clamp01((t - StrikeStart) / smashTime), StrikeCurve);
            return Mathf.Lerp(raised, 90f - c.Side * strikeDown, k);
        }
        #endregion
    }
}
