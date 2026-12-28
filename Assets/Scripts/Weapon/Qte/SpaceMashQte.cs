using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// 스페이스바 연타 QTE. 누를 때마다 오른쪽 세로 게이지가 차오르고, 안 누르면 내려간다.
    /// 시간이 끝났을 때 제한선을 넘은 상태면 성공이다. 일찍 넘겨도 쉬면 다시 내려가므로 끝까지 눌러야 한다.
    /// 물고기의 남은 체력이 많을수록 게이지가 빨리 내려가 더 빨리 눌러야 한다. FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class SpaceMashQte : FishingQte
    {
        [Tooltip("끝날 때 넘어 있어야 하는 제한선의 높이(0~1)")]
        [SerializeField, Range(0.1f, 1f)] private float goal = 0.8f; // 그림처럼 꼭대기보다 조금 아래
        [Tooltip("한 번 누를 때 차오르는 양(0~1)")]
        [SerializeField, Min(0f)] private float pushPerPress = 0.16f; // 남은 체력이 75%일 때 1초에 5번쯤이 겨우 성공하는 선이다
        [Tooltip("남은 체력 단계마다 1초에 내려가는 양(0~1). 클수록 어렵다. 물고기의 FightStrength가 곱해진다")]
        [SerializeField] private ValueByHp drainByHp = new ValueByHp(0.43f, 0.33f, 0.2f, 0.06f); // 한 손가락 연타라서 가장 어려울 때도 A/D보다 1초에 1번쯤 적게 눌러도 되게

        private const float KeyClickTime = 0.1f; // 키가 눌려 들어갔다 돌아오는 시간(초)
        private const int Slices = 36; // 게이지를 몇 줄로 나눠 그릴지. 많을수록 곡선이 매끈하다

        private float fill; // 게이지가 찬 정도(0~1)
        private float drain; // 이번에 1초에 내려가는 양. 시작할 때 체력 단계와 물고기의 힘으로 한 번 정한다
        private float click; // 스페이스바가 눌려 들어간 정도(0~1)

        protected override bool IsPassing => fill >= goal; // 제한선을 넘어 있는지
        public override float Danger => 1f - Mathf.Clamp01(fill / goal); // 제한선에서 멀수록 위험하다

        #region OnBegin - 시작
        /// <summary>
        /// 내려가는 빠르기를 체력 단계에 맞추고 게이지를 비운다. FishingQte.Begin이 호출한다.
        /// </summary>
        protected override void OnBegin(float fishStrength)
        {
            drain = drainByHp.Pick(Step) * fishStrength;
            fill = click = 0f;
        }
        #endregion

        #region OnTick - 한 프레임 진행
        /// <summary>
        /// 게이지를 내리고, 누른 만큼 채운다. FishingQte.Tick이 매 프레임 호출한다.
        /// </summary>
        protected override void OnTick(float dt, PlayerInputReader input)
        {
            click = Mathf.MoveTowards(click, 0f, dt / KeyClickTime);
            fill = Mathf.Max(0f, fill - drain * dt);
            if (input.ReelMashPressed)
            {
                fill = Mathf.Min(1f, fill + pushPerPress);
                click = 1f;
                Pulled = true;
            }
        }
        #endregion

        #region Draw - 스페이스바와 세로 게이지
        /// <summary>
        /// 머리 위에 스페이스바와 남은 시간을, 그 오른쪽 위에 게이지와 제한선을 그린다. FishingCatch.OnGUI가 호출한다.
        /// </summary>
        public override void Draw(Vector2 head, Vector2 fish, float unit)
        {
            const float keyWidth = 230f, keyHeight = 62f, gaugeWidth = 56f, gaugeHeight = 210f; // 키와 게이지 크기(픽셀, 1080 기준)
            head = QteGui.KeepOnScreen(head, new Vector2(keyWidth * 0.5f + gaugeWidth + 50f, gaugeHeight + 70f) * unit, 20f * unit);

            var time = new Rect(head.x - keyWidth * 0.5f * unit, head.y - 10f * unit, keyWidth * unit, 10f * unit); // 남은 시간 줄
            QteGui.Timer(time, TimeLeft, unit);

            var key = new Rect(time.x, time.y - (keyHeight + 18f) * unit, keyWidth * unit, keyHeight * unit);
            QteGui.Key(key, "SPACE", click, true, unit);
            for (int side = -1; side <= 1; side += 2) // 누를 때 키 양옆으로 튀는 줄
            {
                float x = side < 0 ? key.x : key.xMax; // 키의 그쪽 끝
                float away = (14f + 16f * (1f - click)) * unit; // 시간이 갈수록 멀어진다
                QteGui.Fill(new Rect(x + side * away - 4f * unit, key.y + 12f * unit, 8f * unit, key.height - 24f * unit), new Color(1f, 1f, 1f, click));
            }

            var gauge = new Rect(key.xMax + 34f * unit, key.y - (gaugeHeight - keyHeight) * unit, gaugeWidth * unit, gaugeHeight * unit);
            DrawGauge(gauge, 1f, 5f * unit, QteGui.Border); // 바깥 테두리
            DrawGauge(gauge, 1f, 0f, QteGui.Back);
            DrawGauge(gauge, fill, 0f, IsPassing ? QteGui.Good : QteGui.Red); // 넘어 있는 동안 초록. 지금 끝나면 성공이라는 뜻
            float line = gauge.yMax - gauge.height * goal; // 제한선 높이
            for (float x = gauge.x - 16f * unit; x < gauge.xMax + 16f * unit; x += 14f * unit) // 점선
            {
                QteGui.Fill(new Rect(x - 2f * unit, line - 5f * unit, 13f * unit, 10f * unit), QteGui.Back); // 하늘색 배경에서도 보이게 어두운 테두리
                QteGui.Fill(new Rect(x, line - 3f * unit, 9f * unit, 6f * unit), Color.white);
            }
        }

        /// <summary>
        /// 아래가 뾰족하고 위로 갈수록 넓어지는 게이지를 아래에서부터 amount(0~1)만큼 칠한다. grow는 사방으로 키우는 두께로, 테두리를 그릴 때 쓴다. Draw가 호출한다.
        /// 이유: 휘어진 그림 파일을 따로 만들지 않으려고, 폭이 조금씩 다른 가로줄을 쌓아서 모양을 만든다.
        /// </summary>
        private static void DrawGauge(Rect rect, float amount, float grow, Color color)
        {
            float step = 1f / Slices; // 가로줄 하나의 높이(전체를 1로 봤을 때)
            for (int i = 0; i < Slices; i++)
            {
                float low = i * step; // 이 줄의 아랫변 높이(0~1)
                if (low >= amount) return;
                float high = Mathf.Min(amount, low + step); // 마지막 줄은 남은 만큼만
                float width = rect.width * Mathf.Sqrt(low + step * 0.5f); // 제곱근이라 아래에서 빨리 넓어지고 위에서는 거의 곧다
                float top = rect.yMax - rect.height * high - grow;
                QteGui.Fill(new Rect(rect.x - grow, top, width + grow * 2f, rect.height * (high - low) + grow * 2f), color);
            }
        }
        #endregion
    }
}
