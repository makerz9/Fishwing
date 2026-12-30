using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 속이 빈 타원 선. 해 지도(SeaMap)에서 마을과의 거리를 보여 주는 고리에 쓴다. 자리의 가로세로 크기에 꼭 맞게 그린다.
    /// HudPanel의 원을 납작하게 눌러 쓰지 않는 이유: 누르면 위아래 선이 옆보다 얇아진다. 여기서는 선의 두께가 어디나 같다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HudEllipse : MaskableGraphic
    {
        private const int Steps = 96; // 한 바퀴를 나누는 수. 작으면 큰 고리가 각져 보인다
        private const float Glow = 9f; // 선 양쪽으로 번지는 빛의 폭
        private float half = 2f; // 선 두께의 절반

        #region SetWidth - 두께 정하기
        /// <summary>선 두께를 정한다. SeaMap이 고리를 만들 때 호출한다</summary>
        public void SetWidth(float width)
        {
            half = width * 0.5f;
            SetVerticesDirty();
        }
        #endregion

        #region OnPopulateMesh - 고리 그리기
        /// <summary>
        /// 둘레를 돌며 점을 여섯 개씩(번지는 빛, 선, 번지는 빛) 놓고 이웃한 점끼리 이어 칠한다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 선의 바깥 방향(normal)을 따로 구하는 이유: 타원은 가운데에서 뻗은 방향과 선에 수직인 방향이 달라서, 그대로 밀면 두께가 들쭉날쭉하다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect area = rectTransform.rect; // 고리가 꼭 맞게 들어갈 자리
            float a = area.width * 0.5f, b = area.height * 0.5f; // 가로와 세로 반지름
            Color faint = new Color(color.r, color.g, color.b, color.a * 0.3f); // 선에 닿은 빛
            Color clear = new Color(color.r, color.g, color.b, 0f); // 다 번진 끝
            for (int i = 0; i < Steps; i++)
            {
                float angle = i * 2f * Mathf.PI / Steps; // 지금 점의 방향
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                Vector2 point = area.center + new Vector2(cos * a, sin * b);
                Vector2 normal = new Vector2(cos * b, sin * a).normalized;
                vh.AddVert(point + normal * (half + Glow), clear, Vector2.zero);
                vh.AddVert(point + normal * half, faint, Vector2.zero);
                vh.AddVert(point + normal * half, color, Vector2.zero);
                vh.AddVert(point - normal * half, color, Vector2.zero);
                vh.AddVert(point - normal * half, faint, Vector2.zero);
                vh.AddVert(point - normal * (half + Glow), clear, Vector2.zero);
            }
            for (int i = 0; i < Steps; i++)
            {
                int now = i * 6, next = (i + 1) % Steps * 6; // 이 칸과 다음 칸의 첫 꼭짓점 번호
                for (int band = 0; band < 6; band += 2) // 바깥 빛, 선, 안쪽 빛
                {
                    vh.AddTriangle(now + band, next + band, next + band + 1);
                    vh.AddTriangle(now + band, next + band + 1, now + band + 1);
                }
            }
        }
        #endregion
    }
}
