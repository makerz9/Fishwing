using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 좌우로 흔들기: 머리 위로 양옆을 번갈아 크게 쓴다. 여러 마리에게 둘러싸였을 때 쓴다.
    /// 첫 번째는 마우스가 있는 쪽으로 쓸고, 그 뒤 반대쪽과 번갈아 간다. MaceSkillSlots의 칸에 넣어 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스킬/좌우 흔들기", fileName = "Sweep")]
    public class SweepSkill : MaceSkill
    {
        [Header("좌우 흔들기")]
        [Tooltip("반대쪽으로 팔을 빼는 준비 시간(초)")]
        [SerializeField] private float windupTime = 0.26f; // 첫 번째도 끝에서 끝까지 크게 쓸게. 짧으면 준비 동작이 때리는 동작만큼 빨라진다
        [Tooltip("한쪽 끝에서 반대쪽 끝까지 쓰는 시간(초)")]
        [SerializeField] private float sweepTime = 0.32f; // 짧을수록 빠르다. 한 바퀴의 절반이라 0.25보다 짧으면 눈으로 따라가기 어렵다
        [Tooltip("쓰는 횟수")]
        [SerializeField, Range(1, 6)] private int sweepCount = 3; // 두 번은 허전하고 네 번부터는 길게 묶인다
        [Tooltip("양 끝에서 수평보다 아래로 내려가는 각도(도)")]
        [SerializeField, Range(0f, 30f)] private float endDrop = 8f; // 땅에 선 적이 맞게 낮추되 바닥에는 닿지 않게
        [Tooltip("찌가 팔보다 늦게 따라오는 시간(초)")]
        [SerializeField] private float ropeDelay = 0.05f; // 방향을 바꿀 때 찌가 뒤늦게 넘어오게

        public override float StrikeStart => windupTime; // 첫 번째로 쓸기 시작하는 시간

        #region Evaluate - 좌우로 쓸기
        /// <summary>
        /// 준비 뒤 sweepCount번 끝에서 끝까지 쓴다. MaceSkillSlots가 호출한다.
        /// 마지막에 ropeDelay만큼 더 기다린다. 이유: 찌가 팔보다 늦게 도착하므로 바로 끝내면 마지막 끝에 선 적을 못 때린다.
        /// </summary>
        public override bool Evaluate(in SkillContext c, out SkillPose pose)
        {
            pose = Swing(c, ArmAngle(c, c.Time), ArmAngle(c, c.Time - ropeDelay));
            return c.Time < windupTime + sweepTime * sweepCount + ropeDelay;
        }
        #endregion

        #region ArmAngle - 시간에 따른 팔 각도
        /// <summary>
        /// 시작한 뒤 t초일 때 팔 각도를 구한다. Evaluate가 지금 각도와 줄이 따라올 조금 전 각도를 각각 구할 때 쓴다.
        /// 이유: 양 끝에서 느려졌다가 가운데에서 빨라지게(SmoothStep) 해야 방향을 바꿀 때 뚝 꺾이지 않고 무거워 보인다.
        /// </summary>
        private float ArmAngle(in SkillContext c, float t)
        {
            float front = 90f - c.Side * (90f + endDrop); // 마우스 쪽 끝
            float back = 90f + c.Side * (90f + endDrop); // 반대쪽 끝
            if (t < windupTime) return Mathf.Lerp(OverTop(c.StartAngle), back, Mathf.SmoothStep(0f, 1f, t / windupTime));
            float progress = Mathf.Min((t - windupTime) / sweepTime, sweepCount - 0.0001f); // 지금까지 쓴 횟수(소수 포함)
            int index = Mathf.FloorToInt(progress); // 몇 번째 쓸기인지
            bool forward = index % 2 == 0; // 마우스 쪽으로 쓰는 차례인지
            float k = Mathf.SmoothStep(0f, 1f, progress - index);
            return forward ? Mathf.Lerp(back, front, k) : Mathf.Lerp(front, back, k);
        }
        #endregion
    }
}
