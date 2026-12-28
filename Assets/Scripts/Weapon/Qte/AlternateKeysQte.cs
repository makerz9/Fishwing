using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// A/D 연타 QTE. 번갈아 누르면 빨간 바가 왼쪽에서 오른쪽으로 차오르고, 가만히 있으면 줄어든다.
    /// 파란 선까지 채우면 성공, 바닥나면 실패. 시간 제한은 없다.
    /// 플레이어 머리 위에 작은 바와 키 두 개만 그린다. FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class AlternateKeysQte : FishingQte
    {
        [Tooltip("시작할 때 바가 찬 정도(0~1)")]
        [SerializeField, Range(0.05f, 0.95f)] private float start = 0.4f; // 0에서 시작하면 누르기도 전에 놓친다
        [Tooltip("성공하는 파란 선의 위치(0~1)")]
        [SerializeField, Range(0.1f, 1f)] private float goal = 0.85f; // 끝보다 조금 앞에 두어야 목표가 눈에 띈다
        [Tooltip("한 번 누를 때 차오르는 양(0~1)")]
        [SerializeField, Min(0f)] private float pushPerPress = 0.06f; // 1초에 6번 누르면 3초쯤에 낚는다
        [Tooltip("1초에 줄어드는 양(0~1). 물고기의 FightStrength가 곱해진다")]
        [SerializeField, Min(0f)] private float drain = 0.2f; // 아무것도 안 하면 2초 만에 놓친다
        [Tooltip("켜면 A와 D를 번갈아 눌러야만 차오른다. 끄면 같은 키를 연타해도 된다")]
        [SerializeField] private bool mustAlternate = true; // 한 키만 두드리는 것보다 손이 바쁘게

        private const float KeyClickTime = 0.12f; // 키가 눌려 들어갔다 돌아오는 시간(초)

        private float fill; // 바가 찬 정도(0~1)
        private float strength; // 물고기의 힘. 줄어드는 빠르기에 곱한다
        private int lastSide; // 마지막으로 누른 키(-1 = A, 1 = D, 0 = 아직 없음)
        private float leftClick, rightClick; // A, D 키가 눌려 들어간 정도(0~1)

        public override float Danger => 1f - Mathf.Clamp01(fill / goal); // 바가 비어 갈수록 위험하다

        #region Begin - 시작
        /// <summary>
        /// 바를 start만큼 채우고 누른 기록을 지운다. FishingCatch.BeginFight가 호출한다.
        /// </summary>
        public override void Begin(float fishStrength)
        {
            strength = Mathf.Max(0f, fishStrength);
            fill = Mathf.Min(start, goal * 0.9f); // Inspector에서 start를 goal보다 크게 넣어도 시작하자마자 끝나지 않게
            lastSide = 0;
            leftClick = rightClick = 0f;
            Pulled = false;
        }
        #endregion

        #region Tick - 한 프레임 진행
        /// <summary>
        /// 바를 줄이고, 누른 만큼 채운 뒤 끝났는지 본다. FishingCatch.Fight가 매 프레임 호출한다.
        /// </summary>
        public override QteResult Tick(float dt, PlayerInputReader input)
        {
            Pulled = false;
            leftClick = Mathf.MoveTowards(leftClick, 0f, dt / KeyClickTime);
            rightClick = Mathf.MoveTowards(rightClick, 0f, dt / KeyClickTime);
            fill -= drain * strength * dt;
            if (input.ReelLeftPressed) Press(-1);
            if (input.ReelRightPressed) Press(1);
            if (fill >= goal) return QteResult.Success;
            return fill <= 0f ? QteResult.Fail : QteResult.Playing;
        }
        #endregion

        #region Press - 한 번 누르기
        /// <summary>
        /// 키 그림을 눌러 들어가게 하고, 번갈아 눌렀으면 바를 채운다. Tick이 A나 D가 눌린 프레임에 호출한다.
        /// </summary>
        private void Press(int side)
        {
            if (side < 0) leftClick = 1f;
            else rightClick = 1f;
            if (mustAlternate && side == lastSide) return; // 같은 키를 또 누르면 딸깍이기만 한다
            lastSide = side;
            fill += pushPerPress;
            Pulled = true;
        }
        #endregion

        #region Draw - 바와 키 두 개
        /// <summary>
        /// 머리 위에 작은 바를, 그 위에 A와 D를 그린다. 다음에 누를 키만 밝은 테두리를 두른다. FishingCatch.OnGUI가 호출한다.
        /// </summary>
        public override void Draw(Vector2 head, Vector2 fish, float unit)
        {
            const float width = 380f, height = 30f, key = 62f, gap = 14f; // 바 크기, 키 한 변, 간격(픽셀, 1080 기준)
            head = QteGui.KeepOnScreen(head, new Vector2(width * 0.5f + 20f, height + key + 50f) * unit, 20f * unit);
            var bar = new Rect(head.x - width * 0.5f * unit, head.y - height * unit, width * unit, height * unit);
            QteGui.Frame(bar, unit);
            float front = bar.x + bar.width * Mathf.Clamp01(fill); // 빨간 바의 끝
            QteGui.Fill(new Rect(bar.x, bar.y, front - bar.x, bar.height), QteGui.Red);
            QteGui.Fill(new Rect(front - 3f * unit, bar.y - 4f * unit, 6f * unit, bar.height + 8f * unit), QteGui.Spark); // 차오르는 끝을 밝게 해서 움직임이 눈에 띄게
            QteGui.Fill(new Rect(bar.x + bar.width * goal - 4f * unit, bar.y - 6f * unit, 8f * unit, bar.height + 12f * unit), QteGui.Goal);

            int next = mustAlternate ? -lastSide : 0; // 다음에 눌러야 하는 키(0이면 아무거나)
            float y = bar.y - (key + 22f) * unit; // 키의 윗변
            QteGui.Key(new Rect(head.x - (key + gap * 0.5f) * unit, y, key * unit, key * unit), "A", leftClick, next <= 0, unit);
            QteGui.Key(new Rect(head.x + gap * 0.5f * unit, y, key * unit, key * unit), "D", rightClick, next >= 0, unit);
        }
        #endregion
    }
}
