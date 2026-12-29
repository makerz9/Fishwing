using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보가 끊길 때까지 남은 시간을 보여 주는 바. 왼쪽은 두껍고 오른쪽으로 갈수록 얇아진다. ComboBoard가 만들고 ComboHud가 Ratio를 넣는다.
    /// Slider나 Image 대신 직접 그리는 이유: 그림처럼 한쪽이 좁아지는 모양은 네모난 Image로 만들 수 없다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ComboTimeBar : MaskableGraphic
    {
        private const float Length = 320f; // 바의 전체 길이
        private const float LeftHeight = 32f; // 왼쪽 끝 높이
        private const float RightHeight = 14f; // 오른쪽 끝 높이
        private const float Border = 4f; // 테두리 두께
        private static readonly Color EmptyColor = new Color(0.16f, 0.08f, 0.22f); // 시간이 지나 빈 자리
        private static readonly Color FullColor = new Color(1f, 0.85f, 0.25f); // 가득 찼을 때
        private static readonly Color LowColor = new Color(1f, 0.25f, 0.2f); // 거의 끝났을 때

        public static readonly Vector2 Center = new Vector2(Length * 0.5f, -(LeftHeight + RightHeight) * 0.25f); // 바의 눈에 보이는 가운데. 튈 때 도는 축으로 ComboBoard.Throw가 쓴다

        private float ratio = 1f; // 남은 시간 비율(0~1)

        public Color FrameColor { get; set; } = Color.white; // 테두리 색. ComboBoard가 글자 테두리와 같은 색을 넣는다
        public float Ratio { set { ratio = Mathf.Clamp01(value); SetVerticesDirty(); } } // 남은 시간 비율. 바뀌면 다시 그리게 알린다

        #region OnPopulateMesh - 바 그리기
        /// <summary>
        /// 테두리, 빈 자리, 남은 시간을 차례로 겹쳐 그린다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            AddPart(vh, 0f, 1f, 0f, FrameColor);
            AddPart(vh, 0f, 1f, Border, EmptyColor);
            AddPart(vh, 0f, ratio, Border, Color.Lerp(LowColor, FullColor, ratio));
        }
        #endregion

        #region AddPart - 바의 한 부분 그리기
        /// <summary>
        /// 바의 from에서 to(0~1)까지를 inset만큼 안쪽으로 들여 색칠한다. OnPopulateMesh가 세 번 호출한다.
        /// 높이를 자리마다 Lerp로 구하는 이유: 바가 줄어들어도 기울어진 위아래 선을 그대로 따라간다.
        /// </summary>
        private static void AddPart(VertexHelper vh, float from, float to, float inset, Color32 color)
        {
            int n = vh.currentVertCount; // 이 부분의 첫 꼭짓점 번호
            for (int i = 0; i < 2; i++)
            {
                float at = i == 0 ? from : to; // 왼쪽 끝과 오른쪽 끝
                float x = Mathf.Lerp(inset, Length - inset, at);
                float height = Mathf.Lerp(LeftHeight, RightHeight, at); // 이 자리의 바 높이
                vh.AddVert(new Vector3(x, -inset), color, Vector2.zero);
                vh.AddVert(new Vector3(x, inset - height), color, Vector2.zero);
            }
            vh.AddTriangle(n, n + 2, n + 3);
            vh.AddTriangle(n, n + 3, n + 1);
        }
        #endregion
    }
}
