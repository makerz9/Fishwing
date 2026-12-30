using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 화면 UI의 부품 공장. 판, 글자, 그림을 같은 색과 글꼴로 만든다. GameHud, HudBar, SkillSlotView, WeaponView, PauseMenu, ItemBoard가 쓴다.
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

        // 게임 화면이 잘 보이게 테두리 없이 옅은 검정 바탕
        public static readonly Color Line = Color.white; // 테두리. 스킬 네 칸에만 쓴다
        public static readonly Color Ink = new Color(0f, 0f, 0f, 0.65f); // 글자 그림자
        public static readonly Color Back = new Color(0.04f, 0.09f, 0.2f, 0.55f); // 판 바탕. 뒤의 게임 화면이 비친다
        public static readonly Color Empty = new Color(0.04f, 0.09f, 0.2f, 0.55f); // 막대의 빈 자리
        public static readonly Color Button = new Color(0.26f, 0.36f, 0.52f); // 메뉴 창의 버튼
        public static readonly Color Hp = new Color(1f, 0.55f, 0.15f); // 체력(주황)
        public static readonly Color Sp = new Color(0.25f, 0.55f, 1f); // SP(파랑)
        public static readonly Color Shield = new Color(0.2f, 0.7f, 0.9f); // 보호막(하늘색). 위에 흰 숫자가 겹쳐서 너무 밝으면 읽히지 않는다
        public static readonly Color Exp = new Color(1f, 0.85f, 0.1f); // 경험치와 코인(노랑)
        public static readonly Color Good = new Color(0.35f, 0.85f, 0.45f); // 내구도가 넉넉할 때
        public static readonly Color Danger = new Color(1f, 0.2f, 0.2f); // 내구도가 바닥일 때, SP가 모자랄 때

        public static readonly Color DarkText = new Color(0.06f, 0.1f, 0.2f); // 바탕 판 없이 하늘과 물 위에 바로 쓰는 글자

        public const float Border = 3f; // 테두리 두께. 스킬 칸이 쓴다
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
        /// 테두리 없는 둥근 판을 만든다. radius를 크게 주면 원이 되고, border를 주면 흰 테두리가 생긴다.
        /// raycastTarget을 끄는 이유: 보여 주기만 하는 판이 마우스 클릭을 가로막으면 그 위에서 스킬을 쓸 수 없다. 버튼만 따로 켠다.
        /// </summary>
        public static HudPanel NewPanel(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, Color fill, float radius, float border = 0f)
        {
            HudPanel panel = NewRect(objectName, parent, corner, place, size).gameObject.AddComponent<HudPanel>();
            panel.SetStyle(fill, Line, border, radius);
            panel.raycastTarget = false;
            return panel;
        }
        #endregion

        #region NewButton - 버튼 만들기
        /// <summary>
        /// 둥근 판에 글자를 올린 버튼을 만들고 누르면 action을 실행하게 한다. 글자를 나중에 바꾸거나 위에 그림을 얹을 수 있게 만든 버튼을 돌려준다.
        /// 키보드 이동(Navigation)을 끄는 이유: 켜 두면 한 번 누른 버튼이 선택된 채로 남아, 점프하려고 누른 Space에 메뉴가 또 열린다.
        /// </summary>
        public static UnityEngine.UI.Button NewButton(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, string label, UnityEngine.Events.UnityAction action)
        {
            HudPanel panel = NewPanel(objectName, parent, corner, place, size, corner == Middle ? Button : Back, 8f);
            panel.raycastTarget = true; // 클릭을 받아야 하는 판
            var button = panel.gameObject.AddComponent<UnityEngine.UI.Button>(); // Button만 쓰면 위의 버튼 색(Button)을 가리킨다
            button.targetGraphic = panel;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors; // 마우스를 올리거나 누를 때 어두워지는 정도
            colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            button.colors = colors;
            button.onClick.AddListener(action);
            NewText("Label", panel.transform, Middle, Vector2.zero, size - Vector2.one * 16f, Mathf.RoundToInt(Mathf.Min(size.y * 0.45f, 36f)), label);
            return button;
        }
        #endregion

        #region NewScroll - 스크롤되는 목록 만들기
        /// <summary>
        /// 위아래로 스크롤되는 빈 목록과 오른쪽 막대를 만든다. 내용은 돌려준 ScrollRect의 content 아래에 넣고, content의 세로 길이를 내용에 맞추면 된다. SkillBoard와 ItemBoard가 쓴다.
        /// 구조: List(보이는 창) 안의 Content(긴 판)가 위아래로 움직이고, RectMask2D가 창을 벗어난 부분을 자른다. 손잡이의 길이와 자리는 ScrollRect가 바꾼다.
        /// </summary>
        public static ScrollRect NewScroll(Transform parent, Vector2 place, Vector2 size, Color track)
        {
            HudPanel list = NewPanel("List", parent, Middle, place, size, Color.clear, 0f);
            list.raycastTarget = true; // 네모 사이의 빈 곳에서도 휠이 먹게
            list.gameObject.AddComponent<RectMask2D>();
            RectTransform content = NewRect("Content", list.transform, new Vector2(0.5f, 1f), Vector2.zero, size);
            content.pivot = new Vector2(0.5f, 1f); // 위쪽이 기준이라야 줄이 늘어도 첫 줄이 제자리에 있다

            HudPanel back = NewPanel("Scrollbar", parent, Middle, place + new Vector2(size.x * 0.5f + 11f, 0f), new Vector2(12f, size.y), track, 6f); // 막대가 움직이는 길
            back.raycastTarget = true;
            HudPanel handle = NewPanel("Handle", back.transform, Middle, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.75f), 6f); // 크기가 0인 이유: Scrollbar가 앵커를 늘려 길이를 정한다
            handle.raycastTarget = true;
            Scrollbar bar = back.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop; // 위로 올리면 목록의 처음
            bar.navigation = new Navigation { mode = Navigation.Mode.None }; // 키보드로 선택되어 움직이지 않게

            ScrollRect scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; // 끝에서 튕기지 않고 멈춘다
            scroll.scrollSensitivity = 40f; // 휠 한 칸에 움직이는 거리
            scroll.verticalScrollbar = bar;
            return scroll;
        }
        #endregion

        #region NewText - 글자 만들기
        /// <summary>
        /// 옅은 그림자가 있는 흰 글자를 만든다. 자리보다 글자가 길면 들어갈 때까지 줄인다(resizeTextForBestFit).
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
            Shadow shadow = text.gameObject.AddComponent<Shadow>(); // 외곽선(Outline) 없이도 밝은 하늘 위에서 읽히게 한쪽에만 그림자를 깐다
            shadow.effectColor = Ink;
            shadow.effectDistance = new Vector2(2f, -2f);
            return text;
        }
        #endregion

        #region NewBareText - 바탕 없는 글자 만들기
        /// <summary>
        /// 판 없이 게임 화면 위에 바로 쓰는 짙은 글자를 만든다. 레벨, 무기 이름, 내구도 숫자에 쓴다.
        /// 흰색이 아닌 이유: 외곽선이 없으면 밝은 하늘 위의 흰 글자는 읽히지 않는다. 짙은 글자에는 그림자가 지저분해 보여서 끈다.
        /// </summary>
        public static Text NewBareText(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, int fontSize, TextAnchor align = TextAnchor.MiddleCenter)
        {
            Text text = NewText(objectName, parent, corner, place, size, fontSize, "", align);
            text.color = DarkText;
            text.GetComponent<Shadow>().enabled = false;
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
