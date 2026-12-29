using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보 판 하나: 숫자, COMBO 글자, 제한시간 바, 콤보 명, 버프 내용, 둘레를 도는 물, 폭죽 불꽃을 코드로 만들고 배치한다.
    /// ComboHud가 콤보가 시작될 때 만들고(Create), 콤보가 끊기면 요소를 따로따로 튀긴다(Throw). 콤보가 이어지는 동안에는 글자만 바꾼다(SetTexts).
    /// 움직임마다 오브젝트를 따로 둔다: FloatNode(떠다니기) 안에 PopNode(커지기), 그 안에 BarNode(바 떨림).
    /// 이유: 한 오브젝트의 위치를 두 움직임이 같이 바꾸면 서로 덮어쓴다. 겹쳐 두면 부모와 자식의 움직임이 저절로 더해진다.
    /// </summary>
    public class ComboBoard : MonoBehaviour
    {
        private const float Tilt = 5f; // 판 전체를 오른쪽 위로 기울이는 각도(도). 그림처럼 힘차게 올라가 보이게
        private const float LeftEdge = -160f; // 글자와 바가 시작하는 왼쪽 끝(판 가운데 기준)
        private const float BarTop = 0f; // 숫자의 아래쪽이자 바의 위쪽 높이(판 가운데 기준)
        private const float NumberGap = 12f; // 숫자와 COMBO 사이
        private const string ComboWord = "<size=92>C</size><size=82>O</size><size=70>M</size><size=62>B</size><size=54>O</size>"; // 그림처럼 뒤로 갈수록 작아지는 글자

        private static readonly Color OutlineColor = new Color(0.45f, 0.14f, 0.55f); // 테두리 보라색. 그림의 글자색
        private static readonly Color HotOutlineColor = new Color(0.38f, 0.02f, 0.08f); // 콤보가 가장 높을 때 테두리. 붉은 글자와 구분되게 훨씬 어둡게
        private static readonly Color WarmColor = new Color(1f, 0.68f, 0.3f); // 콤보가 중간일 때 숫자와 COMBO의 색
        private static readonly Color HotColor = new Color(1f, 0.22f, 0.12f); // 콤보가 가장 높을 때 숫자와 COMBO의 색

        private Font font; // 글자를 만들 때 쓰는 글꼴
        private Text number; // 콤보 숫자
        private Text word; // COMBO 글자
        private Text title; // 콤보 명
        private Text buff; // 버프 내용
        private Outline[] outlines; // 글자들의 테두리. SetHeat이 색을 바꾼다

        public RectTransform FloatNode { get; private set; } // 떠다니는 부분. 판 전체
        public RectTransform PopNode { get; private set; } // 커졌다 작아지는 부분. 판 전체
        public RectTransform WaterNode { get; private set; } // 도는 물. 콤보가 끊기면 작아지며 사라진다
        public RectTransform BarNode { get; private set; } // 떨리는 부분. 바만
        public WaterSwirl Water { get; private set; } // 도는 물. ComboHud가 속도와 거센 정도를 넣는다
        public ComboSparks Sparks { get; private set; } // 폭죽 불꽃. ComboHud가 콤보가 오를 때 터뜨린다
        public ComboTimeBar Bar { get; private set; } // 제한시간 바. ComboHud가 남은 비율을 넣는다

        #region Create - 판 만들기
        /// <summary>
        /// 화면 왼쪽 위에서 position만큼 떨어진 자리에 판을 만들고 요소를 채운다. ComboHud.Show가 호출한다.
        /// 프리팹 대신 코드로 만드는 이유: 씬이나 Inspector에 아무것도 연결하지 않아도 되고, 테스트 씬을 다시 만들어도 사라지지 않는다.
        /// </summary>
        public static ComboBoard Create(Transform parent, Font font, Vector2 position, float size)
        {
            RectTransform root = NewRect("ComboBoard", parent, Vector2.zero);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f); // 화면 왼쪽 위에 붙인다. 해상도가 바뀌어도 자리를 지킨다
            root.anchoredPosition = new Vector2(position.x, -position.y);
            root.localScale = Vector3.one * size;
            ComboBoard board = root.gameObject.AddComponent<ComboBoard>();
            board.font = font;
            board.Build();
            return board;
        }
        #endregion

        #region Build - 요소 채우기
        /// <summary>
        /// 움직임용 빈 오브젝트를 겹쳐 두고 그 안에 물, 불꽃, 바, 글자를 만든다. Create가 한 번 호출한다.
        /// 물과 불꽃을 먼저 만드는 이유: UI는 나중에 만든 것이 앞에 그려져서, 글자가 물과 불꽃에 가려지지 않는다.
        /// </summary>
        private void Build()
        {
            FloatNode = NewRect("Float", transform, Vector2.zero);
            PopNode = NewRect("Pop", FloatNode, Vector2.zero);
            RectTransform tilted = NewRect("Tilted", PopNode, Vector2.zero); // 기울인 판. 크기와 위치를 바꾸는 움직임이 기울기를 건드리지 않게 따로 둔다
            tilted.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            WaterNode = NewRect("Water", tilted, Vector2.zero);
            Water = WaterNode.gameObject.AddComponent<WaterSwirl>();
            Water.raycastTarget = false;
            Sparks = NewRect("Sparks", tilted, Vector2.zero).gameObject.AddComponent<ComboSparks>();
            Sparks.raycastTarget = false;

            BarNode = NewRect("BarShake", tilted, Vector2.zero);
            Bar = NewRect("Bar", BarNode, new Vector2(LeftEdge, BarTop)).gameObject.AddComponent<ComboTimeBar>();
            Bar.FrameColor = OutlineColor;
            Bar.raycastTarget = false;

            number = NewText("Number", tilted, 150, 4.5f, true);
            word = NewText("Combo", tilted, 92, 4f, true);
            word.text = ComboWord;
            title = NewText("Title", tilted, 42, 3f, false);
            title.rectTransform.anchoredPosition = new Vector2(LeftEdge, -42f);
            buff = NewText("Buff", tilted, 28, 2.5f, false);
            buff.rectTransform.anchoredPosition = new Vector2(LeftEdge, -86f);
            outlines = tilted.GetComponentsInChildren<Outline>();
        }
        #endregion

        #region SetTexts - 글자 바꾸기
        /// <summary>
        /// 숫자, 콤보 명, 버프 내용을 바꾸고 COMBO를 숫자 바로 오른쪽으로 옮긴다. 콤보가 오를 때마다 ComboHud.Show가 호출한다.
        /// 숫자의 실제 너비(preferredWidth)를 쓰는 이유: 1과 10과 100은 너비가 달라서, 자리를 고정하면 겹치거나 벌어진다. 100부터는 화면을 벗어나지 않게 숫자를 줄인다.
        /// </summary>
        public void SetTexts(int count, string titleText, Color titleColor, string buffText)
        {
            number.fontSize = count < 100 ? 150 : 110;
            number.text = count.ToString();
            number.rectTransform.anchoredPosition = new Vector2(LeftEdge, BarTop + 10f);
            word.rectTransform.anchoredPosition = new Vector2(LeftEdge + number.preferredWidth + NumberGap, BarTop + 10f);
            title.text = titleText;
            title.color = titleColor;
            buff.text = buffText;
        }
        #endregion

        #region SetHeat - 붉게 물들이기
        /// <summary>
        /// 콤보가 높은 정도(heat, 0~1)만큼 숫자와 COMBO를 흰색에서 주황색을 거쳐 붉은색으로, 테두리를 보라색에서 검붉은색으로 바꾼다. 콤보가 오를 때마다 ComboHud.Show가 호출한다.
        /// 주황색을 거치는 이유: 흰색에서 바로 붉은색으로 가면 중간이 분홍색이 되어, 뜨겁게 달아오르는 느낌이 안 난다.
        /// 콤보 명과 버프의 글자색은 그대로 둔다. 이유: 콤보 명의 색은 종류를 나타내고, 작은 버프 글자는 붉어지면 읽기 어렵다.
        /// </summary>
        public void SetHeat(float heat)
        {
            number.color = word.color = heat < 0.5f
                ? Color.Lerp(Color.white, WarmColor, heat * 2f) // 앞 절반: 흰색에서 주황색으로
                : Color.Lerp(WarmColor, HotColor, heat * 2f - 1f); // 뒤 절반: 주황색에서 붉은색으로
            Color edge = Color.Lerp(OutlineColor, HotOutlineColor, heat); // 이번 테두리 색
            foreach (Outline outline in outlines) outline.effectColor = edge;
            Bar.FrameColor = edge; // 바는 매 프레임 다시 그려져서 색만 넣으면 된다
        }
        #endregion

        #region Throw - 요소를 따로따로 튀기기
        /// <summary>
        /// 숫자, COMBO, 게이지, 콤보 명, 버프를 저마다 통째로 튀긴다. 콤보가 끊기면 ComboHud.Break가 한 번 호출한다.
        /// 바닥 높이를 화면 기준에서 판 기준으로 바꿔 넘긴다. 이유: 요소는 판 안에서 움직이는데, 판은 크기 배율(size)이 곱해져 있어 같은 숫자라도 거리가 다르다.
        /// </summary>
        public void Throw(PieceThrow settings)
        {
            float screenFloor = settings.floor * transform.parent.lossyScale.y; // 바닥 높이(픽셀). 캔버스의 크기 배율을 곱한다
            float floorY = transform.InverseTransformPoint(new Vector3(0f, screenFloor)).y; // 판 기준 바닥 높이
            ComboPiece.Launch(number.rectTransform, CenterOf(number, true), transform, settings, floorY);
            ComboPiece.Launch(word.rectTransform, CenterOf(word, true), transform, settings, floorY);
            ComboPiece.Launch(Bar.rectTransform, ComboTimeBar.Center, transform, settings, floorY);
            ComboPiece.Launch(title.rectTransform, CenterOf(title, false), transform, settings, floorY);
            ComboPiece.Launch(buff.rectTransform, CenterOf(buff, false), transform, settings, floorY);
        }

        /// <summary>
        /// 글자의 눈에 보이는 가운데를 구한다. Throw가 도는 축을 정할 때 쓴다. fromBottom은 글자를 만들 때(NewText) 준 값과 같아야 한다.
        /// 이유: 글자 상자(340)는 글자보다 넓어서 상자의 가운데를 쓰면 축이 글자 밖에 놓인다.
        /// </summary>
        private static Vector2 CenterOf(Text text, bool fromBottom) =>
            new Vector2(text.preferredWidth * 0.5f, text.fontSize * (fromBottom ? 0.37f : -0.37f)); // 글자의 실제 높이는 글자 크기의 74%쯤이다
        #endregion

        #region NewText - 글자 만들기
        /// <summary>
        /// 흰 글자에 보라색 테두리를 두른 Text를 만든다. fromBottom이면 아래쪽, 아니면 위쪽을 기준으로 놓는다. Build가 호출한다.
        /// alignByGeometry를 켜는 이유: 글꼴의 위아래 빈 공간을 빼고 글자의 실제 모양으로 맞춰야 바와의 간격이 정확하다.
        /// Overflow로 두는 이유: 글자가 상자보다 커도 잘리거나 사라지지 않는다.
        /// </summary>
        private Text NewText(string objectName, Transform parent, int fontSize, float outline, bool fromBottom)
        {
            RectTransform rect = NewRect(objectName, parent, Vector2.zero);
            rect.pivot = new Vector2(0f, fromBottom ? 0f : 1f);
            rect.sizeDelta = new Vector2(340f, fontSize * 1.2f);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.alignment = fromBottom ? TextAnchor.LowerLeft : TextAnchor.UpperLeft;
            text.alignByGeometry = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.color = Color.white;
            text.raycastTarget = false; // 보여 주기만 하는 UI라 마우스 클릭을 가로막으면 안 된다
            Outline border = rect.gameObject.AddComponent<Outline>();
            border.effectColor = OutlineColor;
            border.effectDistance = new Vector2(outline, outline);
            return text;
        }
        #endregion

        #region NewRect - 빈 UI 오브젝트 만들기
        /// <summary>
        /// 부모의 가운데에서 place만큼 떨어진 곳에 빈 UI 오브젝트를 만든다. Create, Build, NewText가 쓴다.
        /// </summary>
        private static RectTransform NewRect(string objectName, Transform parent, Vector2 place)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>(); // UI는 Transform 대신 RectTransform이 있어야 한다
            rect.SetParent(parent, false);
            rect.anchoredPosition = place;
            return rect;
        }
        #endregion
    }
}
