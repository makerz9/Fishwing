using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// 스페이스바 연타 QTE. 누를 때마다 오른쪽 세로 게이지가 차오르고, 안 누르면 내려간다.
    /// 제한 시간(3초) 안에 제한선을 넘기면 바로 성공, 못 넘기면 실패. 게이지가 0이어도 시간이 남았으면 계속할 수 있다.
    /// FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class SpaceMashQte : FishingQte
    {
        [Tooltip("제한 시간(초)")]
        [SerializeField, Min(0.5f)] private float timeLimit = 3f; // 이 안에 제한선을 넘겨야 한다
        [Tooltip("성공하는 제한선의 높이(0~1)")]
        [SerializeField, Range(0.1f, 1f)] private float goal = 0.8f; // 그림처럼 꼭대기보다 조금 아래
        [Tooltip("한 번 누를 때 차오르는 양(0~1)")]
        [SerializeField, Min(0f)] private float pushPerPress = 0.1f; // 1초에 5번이 겨우 성공하는 선이다
        [Tooltip("1초에 내려가는 양(0~1). 물고기의 FightStrength가 곱해진다")]
        [SerializeField, Min(0f)] private float drain = 0.2f; // 쉬면 손해지만 한 번 놓쳤다고 끝나지는 않게
        [Tooltip("QTE가 뜬 뒤 시간이 흐르기 시작할 때까지(초)")]
        [SerializeField, Min(0f)] private float readyTime = 0.4f; // 셋 중 무엇이 나왔는지 알아볼 시간

        private const float KeyClickTime = 0.1f; // 키가 눌려 들어갔다 돌아오는 시간(초)
        private const int Slices = 36; // 게이지를 몇 줄로 나눠 그릴지. 많을수록 곡선이 매끈하다

        private float fill; // 게이지가 찬 정도(0~1)
        private float strength; // 물고기의 힘. 내려가는 빠르기에 곱한다
        private float timeLeft; // 남은 시간(초)
        private float readyLeft; // 시간이 흐르기 전 남은 준비 시간(초)
        private float click; // 스페이스바가 눌려 들어간 정도(0~1)

        public override float Danger => 1f - Mathf.Clamp01(timeLeft / timeLimit); // 시간이 줄수록 위험하다

        #region Begin - 시작
        /// <summary>
        /// 게이지를 비우고 시간을 가득 채운다. FishingCatch.BeginFight가 호출한다.
        /// </summary>
        public override void Begin(float fishStrength)
        {
            strength = Mathf.Max(0f, fishStrength);
            fill = click = 0f;
            timeLeft = timeLimit;
            readyLeft = readyTime;
            Pulled = false;
        }
        #endregion

        #region Tick - 한 프레임 진행
        /// <summary>
        /// 게이지를 내리고, 누른 만큼 채운 뒤 제한선과 시간을 확인한다. FishingCatch.Fight가 매 프레임 호출한다.
        /// 제한선을 시간보다 먼저 보는 이유: 마지막 프레임에 넘긴 것도 성공으로 쳐야 억울하지 않다.
        /// </summary>
        public override QteResult Tick(float dt, PlayerInputReader input)
        {
            Pulled = false;
            click = Mathf.MoveTowards(click, 0f, dt / KeyClickTime);
            if (readyLeft > 0f) readyLeft -= dt; // 준비 시간에 누른 것도 게이지에는 들어간다
            else timeLeft -= dt;
            fill = Mathf.Max(0f, fill - drain * strength * dt);
            if (input.ReelMashPressed)
            {
                fill = Mathf.Min(1f, fill + pushPerPress);
                click = 1f;
                Pulled = true;
            }
            if (fill >= goal) return QteResult.Success;
            return timeLeft <= 0f ? QteResult.Fail : QteResult.Playing;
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
            QteGui.Frame(time, unit);
            QteGui.Fill(new Rect(time.x, time.y, time.width * Mathf.Clamp01(timeLeft / timeLimit), time.height), QteGui.Spark);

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
            DrawGauge(gauge, fill, 0f, fill >= goal ? QteGui.Spark : QteGui.Red);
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
