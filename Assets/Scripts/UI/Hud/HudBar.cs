using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 왼쪽에서 오른쪽으로 차는 막대 하나. 체력, SP, 경험치가 같이 쓴다. GameHud가 만들고(Create) 값을 넣는다(SetValue).
    /// Slider를 쓰지 않은 이유: Slider는 손잡이를 끄는 입력용이라, 보여 주기만 할 때는 필요 없는 부품이 딸려 온다.
    /// </summary>
    public class HudBar : MonoBehaviour
    {
        private const float FollowSpeed = 2.5f; // 막대가 실제 값을 따라가는 빠르기(전체 길이/초). 맞았을 때 줄어드는 것이 눈에 보이게
        private RectTransform fill; // 차오르는 부분. 오른쪽 끝(anchorMax.x)만 움직인다
        private HudPanel fillPanel; // 차오르는 부분의 색
        private Text label; // 막대 위의 글자
        private float shown = -1f; // 지금 보이는 비율. 음수면 아직 값을 받은 적이 없다
        private float target; // 따라갈 비율
        private int lastValue = -1, lastMax = -1; // 마지막으로 적은 숫자. 같으면 글자를 다시 만들지 않는다

        #region Create - 막대 만들기
        /// <summary>
        /// 바탕, 차오르는 부분, 글자를 만든다. GameHud가 막대마다 한 번 호출한다.
        /// 차오르는 부분을 테두리만큼 줄인 자리(Inside) 안에 두는 이유: 비율을 그대로 anchorMax.x에 넣으면 되고, 테두리를 덮지 않는다.
        /// </summary>
        public static HudBar Create(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, Color color)
        {
            HudPanel back = HudParts.NewPanel(objectName, parent, corner, place, size, HudParts.Empty, size.y * 0.35f);
            HudBar bar = back.gameObject.AddComponent<HudBar>();
            Vector2 inner = size - Vector2.one * HudParts.Border * 2f; // 테두리를 뺀 안쪽 크기
            RectTransform inside = HudParts.NewRect("Inside", back.transform, HudParts.Middle, Vector2.zero, inner);
            bar.fillPanel = HudParts.NewPanel("Fill", inside, Vector2.zero, Vector2.zero, Vector2.zero, color, inner.y * 0.3f, 0f);
            bar.fill = bar.fillPanel.rectTransform;
            bar.fill.anchorMin = Vector2.zero;
            bar.fill.anchorMax = Vector2.one;
            bar.label = HudParts.NewText("Label", back.transform, HudParts.Middle, Vector2.zero, inner, Mathf.RoundToInt(inner.y * 0.72f), "");
            return bar;
        }
        #endregion

        #region SetValue - 값 넣기
        /// <summary>
        /// 지금 값과 최대치를 넣는다. 글자는 "HP 80/100"처럼 적는다. GameHud가 매 프레임 호출한다.
        /// 숫자가 바뀔 때만 글자를 만드는 이유: 글자를 매 프레임 새로 만들면 쓰레기 메모리가 쌓이고 UI를 계속 다시 그린다.
        /// 올림(CeilToInt)하는 이유: 체력이 0.3 남았을 때 0으로 보이면 죽은 것처럼 보인다.
        /// </summary>
        public void SetValue(string title, float value, float max, Color color)
        {
            target = max > 0f ? Mathf.Clamp01(value / max) : 0f;
            if (shown < 0f) shown = target; // 처음에는 바로 맞춘다
            fillPanel.SetFill(color);
            int now = Mathf.CeilToInt(value), top = Mathf.CeilToInt(max); // 화면에 적을 숫자
            if (now == lastValue && top == lastMax) return;
            lastValue = now;
            lastMax = top;
            label.text = $"{title} {now}/{top}";
        }
        #endregion

        #region Update - 부드럽게 따라가기
        /// <summary>
        /// 보이는 비율을 실제 비율까지 조금씩 옮긴다. Unity가 매 프레임 호출한다.
        /// unscaled 시간인 이유: 맞는 순간 HitFeedback이 시간을 멈춰도 체력 막대는 바로 줄기 시작해야 한다.
        /// </summary>
        private void Update()
        {
            shown = Mathf.MoveTowards(shown, target, FollowSpeed * Time.unscaledDeltaTime);
            fillPanel.enabled = shown > 0.001f; // 0이면 가는 줄이 남지 않게 숨긴다
            fill.anchorMax = new Vector2(Mathf.Max(0f, shown), 1f);
        }
        #endregion
    }
}
