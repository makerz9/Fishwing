using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보 판 하나: 숫자, COMBO 글자, 제한시간 바, 콤보 명, 버프 내용, 삐쭉한 물결 장식을 코드로 만들고 배치한다.
    /// ComboHud가 콤보가 시작될 때 만들고(Create), 콤보가 끊기면 조각내서 없앤다. 콤보가 이어지는 동안에는 글자만 바꾼다(SetTexts).
    /// 움직임마다 오브젝트를 따로 둔다: FloatNode(떠다니기) 안에 PopNode(커지기), 그 안에 BarNode(바 떨림).
    /// 이유: 한 오브젝트의 위치를 두 움직임이 같이 바꾸면 서로 덮어쓴다. 겹쳐 두면 부모와 자식의 움직임이 저절로 더해진다.
    /// </summary>
    public class ComboBoard : MonoBehaviour
    {
        private const float Tilt = 5f; // 판 전체를 오른쪽 위로 기울이는 각도(도). 그림처럼 힘차게 올라가 보이게
        private const float LeftEdge = -160f; // 글자와 바가 시작하는 왼쪽 끝(판 가운데 기준)
        private const float BarTop = 0f; // 숫자의 아래쪽이자 바의 위쪽 높이(판 가운데 기준)
        private const float NumberGap = 12f; // 숫자와 COMBO 사이
        private const int OutlineLayers = 5; // Outline은 글자를 네 방향으로 복사해 뒤에 깔아서, 글자 하나가 다섯 겹이 된다
        private const string ComboWord = "<size=92>C</size><size=82>O</size><size=70>M</size><size=62>B</size><size=54>O</size>"; // 그림처럼 뒤로 갈수록 작아지는 글자

        private static readonly Color OutlineColor = new Color(0.45f, 0.14f, 0.55f); // 테두리 보라색. 그림의 글자색
        private static readonly Color WaveColor = new Color(0.45f, 0.85f, 1f); // 물결 장식 하늘색. 그림의 장식 색
        private static readonly Color WaveOutline = new Color(0.08f, 0.35f, 0.65f); // 물결 테두리. 배경 하늘도 하늘색이라 진한 테두리가 있어야 보인다

        // 삐쭉한 물결 장식의 꺾이는 점들(판 가운데 기준). 그림의 하늘색 선을 따라 옮겼다
        private static readonly Vector2[][] Waves =
        {
            new[] { new Vector2(-70f, 142f), new Vector2(-28f, 170f), new Vector2(-32f, 150f), new Vector2(68f, 146f), new Vector2(54f, 130f), new Vector2(138f, 110f), new Vector2(122f, 98f), new Vector2(172f, 84f) }, // 위쪽
            new[] { new Vector2(140f, -22f), new Vector2(196f, -24f), new Vector2(150f, -36f) }, // 오른쪽 가시
            new[] { new Vector2(100f, -46f), new Vector2(166f, -50f), new Vector2(194f, -66f), new Vector2(200f, -94f) }, // 오른쪽 물결
            new[] { new Vector2(-176f, -104f), new Vector2(-192f, -118f), new Vector2(-150f, -140f), new Vector2(-72f, -144f), new Vector2(-80f, -156f), new Vector2(-10f, -154f), new Vector2(28f, -134f) }, // 아래쪽
            new[] { new Vector2(46f, -132f), new Vector2(76f, -146f), new Vector2(104f, -140f), new Vector2(112f, -120f) }, // 아래쪽 끝
        };

        private readonly List<ShatterEffect> pieces = new List<ShatterEffect>(); // 조각낼 요소들. 만들 때 모두 모아 둔다
        private Font font; // 글자를 만들 때 쓰는 글꼴
        private Text number; // 콤보 숫자
        private Text word; // COMBO 글자
        private Text title; // 콤보 명
        private Text buff; // 버프 내용

        public RectTransform FloatNode { get; private set; } // 떠다니는 부분. 판 전체
        public RectTransform PopNode { get; private set; } // 커졌다 작아지는 부분. 판 전체
        public RectTransform BarNode { get; private set; } // 떨리는 부분. 바만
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
        /// 움직임용 빈 오브젝트를 겹쳐 두고 그 안에 장식, 바, 글자를 만든다. Create가 한 번 호출한다.
        /// 장식을 먼저 만드는 이유: UI는 나중에 만든 것이 앞에 그려져서, 글자가 장식에 가려지지 않는다.
        /// </summary>
        private void Build()
        {
            FloatNode = NewRect("Float", transform, Vector2.zero);
            PopNode = NewRect("Pop", FloatNode, Vector2.zero);
            RectTransform tilted = NewRect("Tilted", PopNode, Vector2.zero); // 기울인 판. 크기와 위치를 바꾸는 움직임이 기울기를 건드리지 않게 따로 둔다
            tilted.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            foreach (Vector2[] points in Waves)
            {
                SpikeStroke wave = NewRect("Wave", tilted, Vector2.zero).gameObject.AddComponent<SpikeStroke>();
                wave.Points = points;
                wave.color = WaveColor;
                Finish(wave, WaveOutline, 2.5f, 30f);
            }

            BarNode = NewRect("BarShake", tilted, Vector2.zero);
            Bar = NewRect("Bar", BarNode, new Vector2(LeftEdge, BarTop)).gameObject.AddComponent<ComboTimeBar>();
            Bar.FrameColor = OutlineColor;
            Finish(Bar, Color.clear, 0f, 34f);

            number = NewText("Number", tilted, 150, 4.5f, 46f, true);
            word = NewText("Combo", tilted, 92, 4f, 36f, true);
            word.text = ComboWord;
            title = NewText("Title", tilted, 42, 3f, 24f, false);
            title.rectTransform.anchoredPosition = new Vector2(LeftEdge, -42f);
            buff = NewText("Buff", tilted, 28, 2.5f, 20f, false);
            buff.rectTransform.anchoredPosition = new Vector2(LeftEdge, -86f);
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

        #region SetShatter - 조각 날리기
        /// <summary>
        /// 모든 요소의 조각을 부서진 뒤 seconds초의 모습으로 만든다. progress(0~1)가 1에 가까울수록 투명하다. ComboHudMotion.Shatter가 매 프레임 호출한다.
        /// 판의 가운데(transform.position)를 함께 넘기는 이유: 요소마다 자기 가운데에서 터지면 따로 부서지고, 한 점에서 밀어내야 판이 통째로 깨진 것처럼 보인다.
        /// </summary>
        public void SetShatter(float seconds, float progress)
        {
            foreach (ShatterEffect piece in pieces) piece.Set(seconds, progress, transform.position);
        }
        #endregion

        #region NewText - 글자 만들기
        /// <summary>
        /// 흰 글자에 보라색 테두리를 두른 Text를 만든다. fromBottom이면 아래쪽, 아니면 위쪽을 기준으로 놓는다. Build가 호출한다.
        /// alignByGeometry를 켜는 이유: 글꼴의 위아래 빈 공간을 빼고 글자의 실제 모양으로 맞춰야 바와의 간격이 정확하다.
        /// Overflow로 두는 이유: 글자가 상자보다 커도 잘리거나 사라지지 않는다.
        /// </summary>
        private Text NewText(string objectName, Transform parent, int fontSize, float outline, float shardSize, bool fromBottom)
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
            Finish(text, OutlineColor, outline, shardSize);
            return text;
        }
        #endregion

        #region Finish - 테두리와 조각내기 붙이기
        /// <summary>
        /// 요소에 테두리(Outline)와 조각내기(ShatterEffect)를 붙이고 조각낼 목록에 넣는다. Build와 NewText가 요소마다 호출한다. outline이 0이면 테두리 없이 붙인다.
        /// 순서가 중요하다. 이유: 붙인 순서대로 적용되므로, 테두리를 먼저 붙여야 테두리까지 같이 조각난다.
        /// raycastTarget을 끄는 이유: 보여 주기만 하는 UI라 마우스 클릭을 가로막으면 안 된다.
        /// </summary>
        private void Finish(Graphic graphic, Color outlineColor, float outline, float shardSize)
        {
            graphic.raycastTarget = false;
            if (outline > 0f)
            {
                Outline border = graphic.gameObject.AddComponent<Outline>();
                border.effectColor = outlineColor;
                border.effectDistance = new Vector2(outline, outline);
            }
            ShatterEffect piece = graphic.gameObject.AddComponent<ShatterEffect>();
            piece.Setup(shardSize, outline > 0f ? OutlineLayers : 1);
            pieces.Add(piece);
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
