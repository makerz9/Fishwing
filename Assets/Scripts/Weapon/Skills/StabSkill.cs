using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 찌르기: 팔을 뒤로 당겼다가 마우스 쪽으로 찌를 곧게 쏘고 다시 당겨 온다. 멀리 있는 적 하나를 노릴 때 쓴다.
    /// 휘두르기로는 닿지 않는 거리까지 가도록 줄을 잠깐 더 푼다. MaceSkillSlots의 칸에 넣어 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/찌르기", fileName = "Stab")]
    public class StabSkill : MaceSkill
    {
        [Header("찌르기")]
        [Tooltip("팔을 뒤로 당기는 시간(초)")]
        [SerializeField] private float windupTime = 0.14f; // 짧아도 당기는 동작이 보여야 쏘는 느낌이 산다
        [Tooltip("찌를 쏘는 시간(초). 짧을수록 빠르다")]
        [SerializeField] private float strikeTime = 0.12f; // 이동 거리를 이 시간으로 나눈 값이 찌 속도가 된다
        [Tooltip("다시 당겨 오는 시간(초)")]
        [SerializeField] private float returnTime = 0.24f; // 쏠 때보다 느려야 찌른 순간이 강조된다
        [Tooltip("준비할 때 팔을 뒤로 당기는 거리(유닛)")]
        [SerializeField] private float pullBack = 0.9f; // 클수록 힘을 모으는 것처럼 보인다
        [Tooltip("쏠 때 팔을 앞으로 내미는 거리(유닛)")]
        [SerializeField] private float reachForward = 0.6f; // 찌만 나가지 않고 몸도 같이 찌르게
        [Tooltip("쏠 때 줄을 더 푸는 길이(유닛). 클수록 멀리 닿는다")]
        [SerializeField] private float extraRope = 2f; // 휘두르기(약 4.7)보다 멀리 닿는 것이 찌르기의 장점이다

        private const float HeldRope = 0.3f; // 준비할 때 찌를 낚싯대 끝에서 이만큼 앞에 붙인다(유닛)

        public override float StrikeStart => windupTime; // 이 뒤로는 마우스를 움직여도 방향이 바뀌지 않는다

        #region Evaluate - 당기기, 쏘기, 되당기기
        /// <summary>
        /// 준비 때는 마우스를 따라 겨누며 팔을 당기고, 그 뒤 정해진 방향으로 찌를 곧게 보냈다가 당겨 온다. MaceSkillSlots가 호출한다.
        /// 쏠 때는 처음이 가장 빠르고 끝에서 느려진다. 이유: 누른 직후에 튀어 나가야 찌르기답고, 끝에서 줄이 툭 채이지 않는다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = new SkillPose { ArmAngle = c.AimAngle, DriveWeight = true };
            float near = c.Reach - pullBack + HeldRope; // 준비 자세의 찌 거리
            float far = c.Reach + reachForward + c.Rope + extraRope; // 다 뻗었을 때의 찌 거리
            float distance; // 이번 순간의 찌 거리(어깨 기준)

            float strike = c.Time - windupTime; // 쏘기 시작한 뒤 지난 시간
            float back = strike - strikeTime; // 되당기기 시작한 뒤 지난 시간
            if (strike < 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, c.Time / windupTime);
                pose.ArmAngle = c.StartAngle + Mathf.DeltaAngle(c.StartAngle, c.AimAngle) * k;
                pose.Lunge = -pullBack * k;
                distance = c.Reach + pose.Lunge + HeldRope;
            }
            else if (back < 0f)
            {
                float left = 1f - strike / strikeTime; // 남은 비율(1에서 0으로)
                float k = 1f - left * left;
                pose.Lunge = Mathf.Lerp(-pullBack, reachForward, k);
                pose.ExtraRope = extraRope;
                distance = Mathf.Lerp(near, far, k);
            }
            else
            {
                float k = Mathf.SmoothStep(0f, 1f, back / returnTime);
                pose.Lunge = Mathf.Lerp(reachForward, 0f, k);
                pose.ExtraRope = Mathf.Lerp(extraRope, 0f, k);
                distance = Mathf.Lerp(far, c.Reach + c.Rope * 0.6f, k);
            }
            pose.WeightPlace = Polar(pose.ArmAngle, distance);
            if (strike < 0f) // 준비 동안에는 찌가 있던 자리에서 천천히 끌어온다. 바로 끌면 쏘기 전에 찌가 먼저 튄다
                pose.WeightPlace = Vector2.Lerp(c.StartPlace, pose.WeightPlace, Mathf.SmoothStep(0f, 1f, c.Time / windupTime));
            return back < returnTime;
        }
        #endregion
    }
}
