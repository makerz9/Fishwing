using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 둥근 네모 판. 화면 UI의 칸, 막대, 동그란 아이콘 자리를 모두 이것으로 그린다. 둥글기를 크게 주면 원이 된다.
    /// HudParts.NewPanel이 만든다. 그림 파일(Image) 대신 직접 그리는 이유: 크기가 달라도 모서리와 테두리 두께가 똑같고, 색과 둥글기를 숫자로 바꿀 수 있다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HudPanel : MaskableGraphic
    {
        private const int CornerSteps = 10; // 모서리 하나를 나누는 수. 크면 매끄럽지만 꼭짓점이 늘어난다
        private const int PointCount = (CornerSteps + 1) * 4; // 둘레 점의 수
        private const float Feather = 1.5f; // 가장자리를 흐리는 폭. 없으면 둥근 부분이 계단처럼 보인다

        private Color fillColor = Color.white; // 안쪽 색
        private Color borderColor = Color.white; // 테두리 색
        private float borderWidth; // 테두리 두께. 0이면 테두리 없음
        private float cornerRadius; // 모서리 둥글기. 짧은 변의 절반보다 크면 절반으로 줄인다

        #region SetStyle - 모양 정하기
        /// <summary>
        /// 안쪽 색, 테두리 색, 테두리 두께, 둥글기를 한 번에 정하고 다시 그리게 한다. HudParts.NewPanel이 호출한다.
        /// </summary>
        public void SetStyle(Color fill, Color border, float width, float radius)
        {
            fillColor = fill;
            borderColor = border;
            borderWidth = width;
            cornerRadius = radius;
            SetVerticesDirty();
        }
        #endregion

        #region SetBorder - 테두리 두께만 바꾸기
        /// <summary>
        /// 테두리 두께만 바꾼다. 0이면 테두리가 사라진다. 재사용 시간 동안 테두리를 숨길 때 SkillSlotView가 호출한다. 같은 두께면 다시 그리지 않는다.
        /// </summary>
        public void SetBorder(float width)
        {
            if (Mathf.Approximately(borderWidth, width)) return;
            borderWidth = width;
            SetVerticesDirty();
        }
        #endregion

        #region SetFill - 안쪽 색만 바꾸기
        /// <summary>
        /// 안쪽 색만 바꾼다. SP가 모자라 막대가 빨개질 때 HudBar가 호출한다. 같은 색이면 다시 그리지 않는다.
        /// </summary>
        public void SetFill(Color fill)
        {
            if (fillColor == fill) return;
            fillColor = fill;
            SetVerticesDirty();
        }
        #endregion

        #region OnPopulateMesh - 판 그리기
        /// <summary>
        /// 흐린 가장자리, 테두리, 안쪽을 차례로 그린다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 테두리를 고리로 따로 그리는 이유: 테두리 색으로 전부 칠하고 안쪽을 덮으면, 안쪽이 반투명일 때 테두리 색이 비친다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Color edge = borderWidth > 0f ? borderColor : fillColor; // 가장 바깥에 보이는 색
            Color clear = new Color(edge.r, edge.g, edge.b, 0f);
            AddRing(vh, -Feather, clear, 0f, edge);
            if (borderWidth > 0f) AddRing(vh, 0f, borderColor, borderWidth, borderColor);

            int center = vh.currentVertCount; // 가운데 점의 번호
            vh.AddVert(rectTransform.rect.center, fillColor, Vector2.zero);
            for (int i = 0; i < PointCount; i++) vh.AddVert(PointAt(i, borderWidth), fillColor, Vector2.zero);
            for (int i = 0; i < PointCount; i++) vh.AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % PointCount);
        }
        #endregion

        #region AddRing - 고리 그리기
        /// <summary>
        /// 가장자리에서 outer만큼 안쪽인 둘레와 inner만큼 안쪽인 둘레 사이를 칠한다. 두 둘레의 색이 다르면 그 사이가 서서히 바뀐다. OnPopulateMesh가 호출한다.
        /// </summary>
        private void AddRing(VertexHelper vh, float outer, Color outerColor, float inner, Color innerColor)
        {
            int n = vh.currentVertCount; // 이 고리의 첫 꼭짓점 번호
            for (int i = 0; i < PointCount; i++)
            {
                vh.AddVert(PointAt(i, outer), outerColor, Vector2.zero);
                vh.AddVert(PointAt(i, inner), innerColor, Vector2.zero);
            }
            for (int i = 0; i < PointCount; i++)
            {
                int a = n + i * 2; // 이 칸의 바깥 점
                int b = n + (i + 1) % PointCount * 2; // 다음 칸의 바깥 점
                vh.AddTriangle(a, b, b + 1);
                vh.AddTriangle(a, b + 1, a + 1);
            }
        }
        #endregion

        #region PointAt - 둘레의 점 구하기
        /// <summary>
        /// 둘레를 도는 index번째 점의 위치. inset만큼 안쪽으로 들인다(음수면 바깥). AddRing과 OnPopulateMesh가 쓴다.
        /// 모서리마다 작은 원의 1/4을 그린다. 이유: 원의 중심은 그대로 두고 반지름만 줄여야 테두리 두께가 모서리에서도 같다.
        /// </summary>
        private Vector3 PointAt(int index, float inset)
        {
            Rect r = rectTransform.rect;
            float radius = Mathf.Min(cornerRadius, Mathf.Min(r.width, r.height) * 0.5f); // 실제로 쓸 둥글기
            int corner = index / (CornerSteps + 1); // 0 = 오른쪽 위, 1 = 왼쪽 위, 2 = 왼쪽 아래, 3 = 오른쪽 아래
            float angle = (corner + index % (CornerSteps + 1) / (float)CornerSteps) * 90f * Mathf.Deg2Rad;
            float x = corner == 0 || corner == 3 ? r.xMax - radius : r.xMin + radius; // 모서리 원의 중심
            float y = corner < 2 ? r.yMax - radius : r.yMin + radius;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            if (radius > inset) return new Vector3(x + cos * (radius - inset), y + sin * (radius - inset));
            float rest = inset - radius; // 둥글기보다 더 들일 때 남는 거리. 각진 모서리로 들인다
            return new Vector3(x + (corner == 0 || corner == 3 ? -rest : rest), y + (corner < 2 ? -rest : rest));
        }
        #endregion
    }
}
