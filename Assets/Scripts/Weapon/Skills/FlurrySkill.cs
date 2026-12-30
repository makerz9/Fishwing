using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 연속 찌르기: 팔을 당겼다가 마우스 쪽으로 짧고 빠르게 여러 번 찌른다. 한 마리를 몰아쳐 콤보를 쌓을 때 쓴다.
    /// 찌르기(StabSkill)보다 짧게 닿는 대신 여러 번 맞는다. 서점(BookShop)에서 사고, SkillLoadout의 칸에 넣어 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/연속 찌르기", fileName = "Flurry")]
    public class FlurrySkill : MaceSkill
    {
        [Header("연속 찌르기")]
        [Tooltip("팔을 뒤로 당기는 준비 시간(초)")]
        [SerializeField] private float windupTime = 0.16f; // 어디로 찌를지 겨눌 틈
        [Tooltip("한 번 찌르는 시간(초)")]
        [SerializeField] private float strikeTime = 0.1f; // 짧을수록 빠르다
        [Tooltip("다음 찌르기까지 당겨 오는 시간(초)")]
        [SerializeField] private float returnTime = 0.13f; // 찌르기와 합쳐 0.2초보다 길어야 한다. 적은 맞은 뒤 0.2초(hitGap) 동안 또 맞지 않는다
        [Tooltip("찌르는 횟수")]
        [SerializeField, Range(2, 8)] private int count = 3; // 늘리면 그만큼 오래 묶여 있다. 4였을 때는 마지막 찌르기가 거의 맞지 않았다
        [Tooltip("당길 때 팔을 뒤로 빼는 거리(유닛)")]
        [SerializeField] private float pullBack = 0.7f; // 작으면 제자리에서 떠는 것처럼 보인다
        [Tooltip("찌를 때 팔을 앞으로 내미는 거리(유닛)")]
        [SerializeField] private float reachForward = 0.5f; // 찌만 나가지 않고 몸도 같이 찌르게

        private const float HeldRope = 0.3f; // 당겼을 때 찌를 낚싯대 끝에서 이만큼 앞에 붙인다(유닛)

        public override float StrikeStart => windupTime; // 이 뒤로는 마우스를 움직여도 방향이 바뀌지 않는다

        #region Evaluate - 당기고 여러 번 찌르기
        /// <summary>
        /// 준비 때 팔을 당기고, 그 뒤 count번 뻗었다가 당긴다. MaceSkillSlots가 매 프레임 호출하며, 다 찌르면 false를 돌려준다.
        /// 뻗은 정도(k) 하나로 팔과 찌를 같이 정하는 이유: 몇 번째 찌르기든 같은 식을 쓰므로 횟수를 바꿔도 코드를 고칠 필요가 없다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = new SkillPose { ArmAngle = c.AimAngle, DriveWeight = true };
            float ready = Mathf.SmoothStep(0f, 1f, c.Time / windupTime); // 준비 자세에 다가간 정도(0~1)
            float strike = c.Time - windupTime; // 찌르기 시작한 뒤 지난 시간. 음수면 준비 중
            float k = strike < 0f ? 0f : Extend(Mathf.Repeat(strike, strikeTime + returnTime)); // 지금 뻗은 정도(0~1)
            if (strike < 0f) pose.ArmAngle = c.StartAngle + Mathf.DeltaAngle(c.StartAngle, c.AimAngle) * ready;
            pose.Lunge = strike < 0f ? -pullBack * ready : Mathf.Lerp(-pullBack, reachForward, k);

            float near = c.Reach - pullBack + HeldRope; // 당겼을 때의 찌 거리
            float far = c.Reach + reachForward + c.Rope; // 다 뻗었을 때의 찌 거리
            pose.WeightPlace = Polar(pose.ArmAngle, Mathf.Lerp(near, far, k));
            if (strike < 0f) pose.WeightPlace = Vector2.Lerp(c.StartPlace, pose.WeightPlace, ready); // 바로 끌면 찌르기 전에 찌가 먼저 튄다
            return strike < (strikeTime + returnTime) * count;
        }
        #endregion

        #region Extend - 한 번 찌르는 동안 뻗은 정도
        /// <summary>
        /// 한 번의 찌르기를 시작한 뒤 t초일 때 얼마나 뻗었는지(0~1). Evaluate가 호출한다.
        /// 나갈 때는 처음이 가장 빠르고, 돌아올 때는 부드럽게 당긴다. 이유: 튀어 나가는 순간이 빨라야 찌르기답다.
        /// </summary>
        private float Extend(float t)
        {
            if (t >= strikeTime) return 1f - Mathf.SmoothStep(0f, 1f, (t - strikeTime) / returnTime);
            float left = 1f - t / strikeTime; // 남은 비율(1에서 0으로)
            return 1f - left * left;
        }
        #endregion
    }
}
