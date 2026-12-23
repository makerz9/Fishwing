using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 내려찍기: 찌를 머리 뒤로 들어 올렸다가 마우스가 있는 쪽 바닥에 박는다. 느리지만 제일 세고, 박힌 곳 주변도 맞는다.
    /// 바닥에 박혔는지는 FishingLine.Landed로 알고, 충격파는 MaceSkillSlots가 ShockRadius를 읽어 WeightHitter로 낸다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/내려찍기", fileName = "Slam")]
    public class SlamSkill : MaceSkill
    {
        [Header("내려찍기")]
        [Tooltip("머리 뒤로 들어 올리는 시간(초)")]
        [SerializeField] private float raiseTime = 0.26f; // 천천히 들어야 무거워 보인다
        [Tooltip("다 들고 멈춰 있는 시간(초)")]
        [SerializeField] private float holdTime = 0.08f; // 내려치기 직전의 짧은 정적이 한 방을 더 세게 느끼게 한다
        [Tooltip("내려치는 시간(초). 땅에서는 다 내려가기 전에 바닥에 닿는다")]
        [SerializeField] private float strikeTime = 0.24f; // 짧을수록 빠르다
        [Tooltip("박힌 뒤 팔이 멈춰 있는 시간(초)")]
        [SerializeField] private float recoverTime = 0.18f; // 세게 친 뒤의 빈틈. 연속으로만 쓰지 못하게 한다
        [Tooltip("똑바로 위에서 뒤로 더 젖히는 각도(도)")]
        [SerializeField, Range(0f, 90f)] private float raiseBack = 35f; // 뒤로 젖힐수록 크게 내려친다
        [Tooltip("똑바로 위에서 앞으로 내려치는 각도(도). 90 = 수평")]
        [SerializeField, Range(90f, 170f)] private float strikeDown = 140f; // 점프 중에도 발밑까지 내려치게 수평보다 아래로
        [Tooltip("바닥에 박힐 때 주변을 때리는 반경(유닛). 0 = 충격파 없음")]
        [SerializeField] private float shockRadius = 2.2f; // 직접 맞히지 못해도 가까우면 튕겨 오르게
        [Tooltip("내려칠 때 찌가 팔보다 늦게 따라오는 시간(초)")]
        [SerializeField] private float ropeDelay = 0.02f; // 크면 철퇴처럼 늦게 넘어오지만, 박힐 때 낚싯대 끝이 땅속으로 들어간다

        private const float StrikeCurve = 1.5f; // 내려칠수록 빨라지는 정도. 1이면 일정한 속도
        private const float AirWait = 0.12f; // 공중에서 바닥에 닿지 않았을 때 다 내려친 자세로 기다리는 시간(초)

        public override float StrikeStart => raiseTime + holdTime; // 이 뒤에 바닥에 닿아야 내려찍은 것으로 본다
        public override float ShockRadius => shockRadius; // MaceSkillSlots가 충격파 크기로 쓴다

        #region Evaluate - 들기, 내려치기, 박힌 채 멈추기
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
            float end = landed ? c.LandedAt : StrikeStart + strikeTime + AirWait; // 때리기가 끝나는 시간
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
            float raised = 90f + c.Side * raiseBack; // 머리 뒤로 든 각도
            if (t < StrikeStart) return Mathf.Lerp(OverTop(c.StartAngle), raised, Mathf.SmoothStep(0f, 1f, t / raiseTime));
            float k = Mathf.Pow(Mathf.Clamp01((t - StrikeStart) / strikeTime), StrikeCurve);
            return Mathf.Lerp(raised, 90f - c.Side * strikeDown, k);
        }
        #endregion
    }
}
