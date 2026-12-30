using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 왼쪽에서 오른쪽으로 차는 막대 하나. 체력, SP, 경험치가 같이 쓴다. GameHud가 만들고(Create) 값을 넣는다(SetValue).
    /// 체력 막대는 보호막도 이어서 보여 준다(AddExtra, SetExtra). 막대 전체가 최대 체력 + 최대 보호막이고, 체력이 끝난 자리부터 보호막이 다른 색으로 찬다.
    /// Slider를 쓰지 않은 이유: Slider는 손잡이를 끄는 입력용이라, 보여 주기만 할 때는 필요 없는 부품이 딸려 온다.
    /// </summary>
    public class HudBar : MonoBehaviour
    {
        private const float FollowSpeed = 2.5f; // 막대가 실제 값을 따라가는 빠르기(전체 길이/초). 맞았을 때 줄어드는 것이 눈에 보이게
        private const float Radius = 5f; // 모서리 둥글기
        private RectTransform fill; // 차오르는 부분. 오른쪽 끝(anchorMax.x)만 움직인다
        private HudPanel fillPanel; // 차오르는 부분의 색
        private RectTransform extraFill; // 이어서 차는 부분(보호막). 보호막이 없는 막대는 null
        private HudPanel extraPanel; // 이어서 차는 부분을 보이고 숨길 때 쓴다
        private Text label; // 막대 위의 글자
        private float shown = -1f; // 지금 보이는 비율. 음수면 아직 값을 받은 적이 없다
        private float target; // 따라갈 비율
        private float extra, maxExtra; // 지금 보호막과 그 최대치. SetValue가 체력에 더해 막대 전체 길이와 숫자를 정한다
        private float shownEnd; // 보호막까지 합쳐 지금 보이는 오른쪽 끝의 비율
        private float targetEnd; // 보호막까지 합쳐 따라갈 비율
        private int lastValue = -1, lastMax = -1; // 마지막으로 적은 숫자. 같으면 글자를 다시 만들지 않는다

        #region Create - 막대 만들기
        /// <summary>
        /// 바탕, 차오르는 부분, 글자를 만든다. GameHud가 막대마다 한 번 호출한다.
        /// 차오르는 부분을 바탕의 자식으로 두는 이유: 앵커는 부모 크기에 대한 비율이라, 남은 비율을 그대로 anchorMax.x에 넣으면 된다.
        /// </summary>
        public static HudBar Create(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, Color color)
        {
            HudPanel back = HudParts.NewPanel(objectName, parent, corner, place, size, HudParts.Empty, Radius);
            HudBar bar = back.gameObject.AddComponent<HudBar>();
            bar.fillPanel = HudParts.NewPanel("Fill", back.transform, Vector2.zero, Vector2.zero, Vector2.zero, color, Radius);
            bar.fill = bar.fillPanel.rectTransform;
            bar.fill.anchorMin = Vector2.zero;
            bar.fill.anchorMax = Vector2.one;
            bar.label = HudParts.NewText("Label", back.transform, HudParts.Middle, Vector2.zero, size, Mathf.RoundToInt(size.y * 0.72f), "");
            return bar;
        }
        #endregion

        #region AddExtra / SetExtra - 옆에 이어서 차는 값 (보호막)
        /// <summary>
        /// 이어서 차는 부분을 color 색으로 만든다. GameHud가 체력 막대에만 한 번 호출한다.
        /// 맨 뒤에 두고 막대 왼쪽 끝부터 그리는 이유: 앞의 체력이 겹친 만큼 가려서 보호막만 옆에 남는다. 두 조각을 맞대면 둥근 모서리 사이로 바탕이 보인다.
        /// </summary>
        public void AddExtra(Color color)
        {
            extraPanel = HudParts.NewPanel("Extra", transform, Vector2.zero, Vector2.zero, Vector2.zero, color, Radius);
            extraFill = extraPanel.rectTransform;
            extraFill.anchorMin = Vector2.zero;
            extraFill.anchorMax = Vector2.up; // 값을 받기 전에는 폭이 0이다
            extraFill.SetAsFirstSibling();
        }

        /// <summary>
        /// 이어서 찰 양과 그 최대치를 정한다. GameHud가 매 프레임 SetValue보다 먼저 호출한다.
        /// 먼저 부르는 이유: 막대 길이와 숫자는 체력과 보호막을 더한 값이라, SetValue가 한 번에 계산한다.
        /// </summary>
        public void SetExtra(float value, float max)
        {
            extra = value;
            maxExtra = max;
        }
        #endregion

        #region SetValue - 값 넣기
        /// <summary>
        /// 지금 값과 최대치를 넣는다. showNumber가 켜져 있으면 막대 위에 "80 / 100"처럼 적는다. 무엇의 막대인지는 색으로 구분한다. GameHud가 매 프레임 호출한다.
        /// 숫자가 바뀔 때만 글자를 만드는 이유: 글자를 매 프레임 새로 만들면 쓰레기 메모리가 쌓이고 UI를 계속 다시 그린다.
        /// 올림(CeilToInt)하는 이유: 체력이 0.3 남았을 때 0으로 보이면 죽은 것처럼 보인다.
        /// </summary>
        public void SetValue(float value, float max, Color color, bool showNumber = true)
        {
            float whole = max + maxExtra; // 막대 전체가 나타내는 양. 보호막이 없으면 max 그대로다
            target = whole > 0f ? Mathf.Clamp01(value / whole) : 0f;
            targetEnd = whole > 0f ? Mathf.Clamp01((value + extra) / whole) : 0f;
            if (shown < 0f) // 처음에는 바로 맞춘다
            {
                shown = target;
                shownEnd = targetEnd;
            }
            fillPanel.SetFill(color);
            if (!showNumber) return;
            int now = Mathf.CeilToInt(value + extra), top = Mathf.CeilToInt(whole); // 화면에 적을 숫자. 보호막도 더한다
            if (now == lastValue && top == lastMax) return;
            lastValue = now;
            lastMax = top;
            label.text = $"{now} / {top}";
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
            if (extraFill == null) return;
            shownEnd = Mathf.MoveTowards(shownEnd, targetEnd, FollowSpeed * Time.unscaledDeltaTime);
            extraPanel.enabled = shownEnd > shown + 0.001f; // 보호막이 없으면 체력 테두리로 색이 새어 나오지 않게 숨긴다
            extraFill.anchorMax = new Vector2(Mathf.Max(0f, shownEnd), 1f);
        }
        #endregion
    }
}
