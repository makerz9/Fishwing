using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// A/D 연타 QTE. 번갈아 누르면 빨간 바가 왼쪽에서 오른쪽으로 차오르고, 가만히 있으면 줄어든다.
    /// 시간이 끝났을 때 파란 선을 넘은 상태면 성공이다. 일찍 넘겨도 쉬면 다시 내려가므로 끝까지 눌러야 한다. 바닥나도 시간이 남았으면 다시 채울 수 있다.
    /// 물고기의 남은 체력이 많을수록 바가 빨리 줄어들어 더 빨리 눌러야 한다.
    /// 플레이어 머리 위에 작은 바와 키 두 개만 그린다. FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class AlternateKeysQte : FishingQte
    {
        [Tooltip("시작할 때 바가 찬 정도(0~1)")]
        [SerializeField, Range(0.05f, 0.95f)] private float start = 0.55f; // 처음부터 줄다리기하는 느낌이 나고, 2초 안에 파란 선까지 갈 수 있게
        [Tooltip("끝날 때 넘어 있어야 하는 파란 선의 위치(0~1)")]
        [SerializeField, Range(0.1f, 1f)] private float goal = 0.85f; // 끝보다 조금 앞에 두어야 목표가 눈에 띈다
        [Tooltip("한 번 누를 때 차오르는 양(0~1)")]
        [SerializeField, Min(0f)] private float pushPerPress = 0.09f; // 남은 체력이 75%일 때 1초에 6번쯤이 겨우 성공하는 선이다
        [Tooltip("남은 체력 단계마다 1초에 줄어드는 양(0~1). 클수록 어렵다. 물고기의 FightStrength가 곱해진다")]
        [SerializeField] private ValueByHp drainByHp = new ValueByHp(0.37f, 0.28f, 0.19f, 0.1f); // 한 단계 약하게 만들 때마다 확실히 쉬워지게 같은 폭으로 줄인다
        [Tooltip("켜면 A와 D를 번갈아 눌러야만 차오른다. 끄면 같은 키를 연타해도 된다")]
        [SerializeField] private bool mustAlternate = true; // 한 키만 두드리는 것보다 손이 바쁘게

        private const float KeyClickTime = 0.12f; // 키가 눌려 들어갔다 돌아오는 시간(초)

        private float fill; // 바가 찬 정도(0~1)
        private float drain; // 이번에 1초에 줄어드는 양. 시작할 때 체력 단계와 물고기의 힘으로 한 번 정한다
        private int lastSide; // 마지막으로 누른 키(-1 = A, 1 = D, 0 = 아직 없음)
        private float leftClick, rightClick; // A, D 키가 눌려 들어간 정도(0~1)

        protected override bool IsPassing => fill >= goal; // 파란 선을 넘어 있는지
        public override float Danger => 1f - Mathf.Clamp01(fill / goal); // 바가 비어 갈수록 위험하다

        #region OnBegin - 시작
        /// <summary>
        /// 줄어드는 빠르기를 체력 단계에 맞추고, 바를 start만큼 채우고 누른 기록을 지운다. FishingQte.Begin이 호출한다.
        /// </summary>
        protected override void OnBegin(float fishStrength)
        {
            drain = drainByHp.Pick(Step) * fishStrength;
            fill = start;
            lastSide = 0;
            leftClick = rightClick = 0f;
        }
        #endregion

        #region OnTick - 한 프레임 진행
        /// <summary>
        /// 바를 줄이고, 누른 만큼 채운다. FishingQte.Tick이 매 프레임 호출한다.
        /// </summary>
        protected override void OnTick(float dt, PlayerInputReader input)
        {
            leftClick = Mathf.MoveTowards(leftClick, 0f, dt / KeyClickTime);
            rightClick = Mathf.MoveTowards(rightClick, 0f, dt / KeyClickTime);
            fill = Mathf.Max(0f, fill - drain * dt);
            if (input.ReelLeftPressed) Press(-1);
            if (input.ReelRightPressed) Press(1);
        }
        #endregion

        #region Press - 한 번 누르기
        /// <summary>
        /// 키 그림을 눌러 들어가게 하고, 번갈아 눌렀으면 바를 채운다. OnTick이 A나 D가 눌린 프레임에 호출한다.
        /// </summary>
        private void Press(int side)
        {
            if (side < 0) leftClick = 1f;
            else rightClick = 1f;
            if (mustAlternate && side == lastSide) return; // 같은 키를 또 누르면 딸깍이기만 한다
            lastSide = side;
            fill = Mathf.Min(1f, fill + pushPerPress);
            Pulled = true;
        }
        #endregion

        #region Draw - 바와 키 두 개
        /// <summary>
        /// 머리 위에 작은 바를, 그 위에 A와 D를, 바 아래에 남은 시간을 그린다. 다음에 누를 키만 밝은 테두리를 두른다. FishingCatch.OnGUI가 호출한다.
        /// </summary>
        public override void Draw(Vector2 head, Vector2 fish, float unit)
        {
            const float width = 380f, height = 30f, key = 62f, gap = 14f; // 바 크기, 키 한 변, 간격(픽셀, 1080 기준)
            head = QteGui.KeepOnScreen(head, new Vector2(width * 0.5f + 20f, height + key + 50f) * unit, 34f * unit);
            var bar = new Rect(head.x - width * 0.5f * unit, head.y - height * unit, width * unit, height * unit);
            QteGui.Frame(bar, unit);
            float front = bar.x + bar.width * Mathf.Clamp01(fill); // 빨간 바의 끝
            QteGui.Fill(new Rect(bar.x, bar.y, front - bar.x, bar.height), IsPassing ? QteGui.Good : QteGui.Red); // 넘어 있는 동안 초록. 지금 끝나면 성공이라는 뜻
            QteGui.Fill(new Rect(front - 3f * unit, bar.y - 4f * unit, 6f * unit, bar.height + 8f * unit), QteGui.Spark); // 차오르는 끝을 밝게 해서 움직임이 눈에 띄게
            QteGui.Fill(new Rect(bar.x + bar.width * goal - 4f * unit, bar.y - 6f * unit, 8f * unit, bar.height + 12f * unit), QteGui.Goal);

            QteGui.Timer(new Rect(bar.x, bar.yMax + 14f * unit, bar.width, 10f * unit), TimeLeft, unit);

            int next = mustAlternate ? -lastSide : 0; // 다음에 눌러야 하는 키(0이면 아무거나)
            float y = bar.y - (key + 22f) * unit; // 키의 윗변
            QteGui.Key(new Rect(head.x - (key + gap * 0.5f) * unit, y, key * unit, key * unit), "A", leftClick, next <= 0, unit);
            QteGui.Key(new Rect(head.x + gap * 0.5f * unit, y, key * unit, key * unit), "D", rightClick, next >= 0, unit);
        }
        #endregion
    }
}
