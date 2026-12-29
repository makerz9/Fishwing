using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 화면 UI의 부품 공장. 판, 글자, 그림을 같은 색과 글꼴로 만든다. GameHud, HudBar, SkillSlotView, WeaponView, PauseMenu가 쓴다.
    /// 한곳에 모은 이유: 색이나 글꼴을 바꿀 때 여기만 고치면 모든 화면이 같이 바뀐다.
    /// </summary>
    public static class HudParts
    {
        // 자리의 기준이 되는 화면 모서리. 해상도가 바뀌어도 그 모서리에 붙어 있다
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        public static readonly Vector2 BottomRight = new Vector2(1f, 0f);
        public static readonly Vector2 Middle = new Vector2(0.5f, 0.5f); // 부모의 가운데. 칸 안의 글자와 그림에 쓴다

        // 콤보 UI와 어울리게 흰 테두리에 짙은 남색 바탕
        public static readonly Color Line = Color.white; // 테두리
        public static readonly Color Ink = new Color(0.12f, 0.1f, 0.25f); // 글자 외곽선. 콤보 글자의 바깥 선과 같은 색
        public static readonly Color Back = new Color(0.12f, 0.14f, 0.32f, 0.78f); // 판 바탕. 뒤가 살짝 비친다
        public static readonly Color Empty = new Color(0.1f, 0.08f, 0.2f); // 막대의 빈 자리
        public static readonly Color Hp = new Color(1f, 0.55f, 0.15f); // 체력(주황)
        public static readonly Color Sp = new Color(0.25f, 0.55f, 1f); // SP(파랑)
        public static readonly Color Exp = new Color(1f, 0.85f, 0.1f); // 경험치와 코인(노랑)
        public static readonly Color Good = new Color(0.35f, 0.85f, 0.45f); // 내구도가 넉넉할 때
        public static readonly Color Danger = new Color(1f, 0.2f, 0.2f); // 내구도가 바닥일 때, SP가 모자랄 때

        public const float Border = 4f; // 판 테두리 두께
        private static Font font; // 모든 글자의 글꼴(검은고딕). 처음 쓸 때 한 번만 읽는다

        #region SetUpCanvas - 캔버스 준비
        /// <summary>
        /// 화면 전체를 덮는 캔버스로 설정한다. order가 클수록 앞에 그린다. GameHud와 PauseMenu의 Awake가 호출한다.
        /// 화면 높이에 맞춰 커지게 하는 이유: 콤보 UI(ComboHud)와 같은 기준이라야 해상도가 바뀌어도 서로 겹치지 않는다.
        /// </summary>
        public static void SetUpCanvas(GameObject target, int order)
        {
            Canvas canvas = target.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = target.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
        }
        #endregion

        #region NewRect - 빈 자리 만들기
        /// <summary>
        /// corner 모서리에서 place만큼 떨어진 곳을 가운데로 하는 size 크기의 빈 UI를 만든다. x는 오른쪽, y는 위쪽이 +다. 아래 함수들이 모두 이것으로 자리를 잡는다.
        /// </summary>
        public static RectTransform NewRect(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>(); // UI는 Transform 대신 RectTransform이 있어야 한다
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = corner;
            rect.sizeDelta = size;
            rect.anchoredPosition = place;
            return rect;
        }
        #endregion

        #region NewPanel - 둥근 판 만들기
        /// <summary>
        /// 흰 테두리를 두른 둥근 판을 만든다. radius를 크게 주면 원이 된다.
        /// raycastTarget을 끄는 이유: 보여 주기만 하는 판이 마우스 클릭을 가로막으면 그 위에서 스킬을 쓸 수 없다. 버튼만 따로 켠다.
        /// </summary>
        public static HudPanel NewPanel(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, Color fill, float radius, float border = Border)
        {
            HudPanel panel = NewRect(objectName, parent, corner, place, size).gameObject.AddComponent<HudPanel>();
            panel.SetStyle(fill, Line, border, radius);
            panel.raycastTarget = false;
            return panel;
        }
        #endregion

        #region NewText - 글자 만들기
        /// <summary>
        /// 어두운 외곽선을 두른 흰 글자를 만든다. 자리보다 글자가 길면 들어갈 때까지 줄인다(resizeTextForBestFit).
        /// 기본 Text를 쓰는 이유: TextMeshPro는 한글 폰트 에셋을 따로 만들어야 하는데, 콤보 글꼴은 이미 기본 Text로 쓰고 있다.
        /// </summary>
        public static Text NewText(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, int fontSize, string content, TextAnchor align = TextAnchor.MiddleCenter)
        {
            if (font == null) font = Resources.Load<Font>("ComboFont");
            Text text = NewRect(objectName, parent, corner, place, size).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = align;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 10;
            text.resizeTextMaxSize = fontSize;
            text.raycastTarget = false;
            text.text = content;
            Outline line = text.gameObject.AddComponent<Outline>(); // 밝은 하늘과 밝은 막대 위에서도 읽히게
            line.effectColor = Ink;
            line.effectDistance = new Vector2(2f, 2f);
            return text;
        }
        #endregion

        #region NewImage - 그림 자리 만들기
        /// <summary>
        /// 그림(Sprite)을 비율을 지키며 보여 줄 자리를 만든다. 그림이 정해질 때까지는 숨긴다. SetSprite로 그림을 넣는다.
        /// </summary>
        public static Image NewImage(string objectName, Transform parent, Vector2 size)
        {
            Image image = NewRect(objectName, parent, Middle, Vector2.zero, size).gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        /// <summary>
        /// 그림을 바꾸고, 없으면 숨긴다. 그림이 있는지 돌려주어, 부르는 쪽이 대신 글자를 보여 줄 수 있다.
        /// 숨기는 이유: 그림이 없는 Image는 흰 네모로 보인다.
        /// </summary>
        public static bool SetSprite(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            return sprite != null;
        }
        #endregion
    }
}
