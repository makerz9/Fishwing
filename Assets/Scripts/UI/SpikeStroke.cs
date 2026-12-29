using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 양 끝이 뾰족한 꺾인 선을 그리는 UI. 콤보 판을 둘러싼 물결 장식에 쓴다(ComboBoard가 만든다).
    /// 이유: 그림 파일 없이 점 몇 개로 모양을 바꿀 수 있고, 크게 키워도 깨지지 않는다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class SpikeStroke : MaskableGraphic
    {
        private const float Thickness = 8f; // 가운데에서 선 굵기의 절반. 양 끝으로 갈수록 0이 되어 뾰족하다
        private Vector2[] points = new Vector2[0]; // 선이 지나가는 점들(오브젝트 기준)

        public Vector2[] Points { set { points = value; SetVerticesDirty(); } } // ComboBoard가 넣는다. 바뀌면 다시 그리게 알린다

        #region OnPopulateMesh - 선 그리기
        /// <summary>
        /// 점마다 선의 양옆으로 꼭짓점을 두 개씩 놓고 이웃한 것끼리 이어 면을 만든다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 굵기를 Sin으로 정하는 이유: 양 끝에서 0, 가운데에서 1이 되어, 끝이 가시처럼 뾰족하고 가운데는 도톰한 붓 자국이 된다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 along = points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(i - 1, 0)]; // 이 점에서 선이 나아가는 방향
                float width = Mathf.Sin(Mathf.PI * i / (points.Length - 1)) * Thickness; // 이 점의 굵기
                Vector2 side = new Vector2(-along.y, along.x).normalized * width; // 선의 옆 방향으로 굵기만큼
                vh.AddVert(points[i] + side, color, Vector2.zero);
                vh.AddVert(points[i] - side, color, Vector2.zero);
                if (i == 0) continue;
                int n = i * 2; // 이 점의 첫 꼭짓점 번호
                vh.AddTriangle(n - 2, n, n + 1);
                vh.AddTriangle(n - 2, n + 1, n - 1);
            }
        }
        #endregion
    }
}
