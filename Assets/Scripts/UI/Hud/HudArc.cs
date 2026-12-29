using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 무기 동그라미의 오른쪽 아래를 감싸는 휘어진 내구도 게이지. WeaponView가 만들고 Ratio를 넣는다.
    /// Image의 Filled(Radial) 대신 직접 그리는 이유: 고리 모양 그림 파일이 필요 없고, 두께와 시작 각도를 숫자로 바꿀 수 있다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HudArc : MaskableGraphic
    {
        private const float StartAngle = -128f; // 게이지가 시작하는 각도(도). 오른쪽 0, 아래 -90. 왼쪽 아래에서 시작한다
        private const float EndAngle = -6f; // 가득 찼을 때 끝나는 각도(도). 오른쪽 옆
        private const float Radius = 80f; // 가운데에서 게이지 한가운데까지 거리. 무기 동그라미(반지름 64)를 살짝 띄워 감싼다
        private const float Thickness = 18f; // 게이지 두께(테두리 포함)
        private const float Border = 3f; // 테두리 두께
        private const int Steps = 32; // 휘어진 모양을 나누는 수

        private float ratio = 1f; // 남은 비율(0~1)

        public float Ratio // 남은 비율. 바뀔 때만 다시 그리게 알린다
        {
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(ratio, value)) return;
                ratio = value;
                SetVerticesDirty();
            }
        }

        #region OnPopulateMesh - 게이지 그리기
        /// <summary>
        /// 테두리, 빈 자리, 남은 내구도를 차례로 겹쳐 그린다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 테두리의 각도를 조금 넓히는 이유: 양쪽 끝에도 같은 두께의 테두리가 보이게 하려고.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float pad = Border / Radius * Mathf.Rad2Deg; // 테두리 두께를 각도로 바꾼 값
            AddArc(vh, StartAngle - pad, EndAngle + pad, Thickness, HudParts.Line);
            AddArc(vh, StartAngle, EndAngle, Thickness - Border * 2f, HudParts.Empty);
            if (ratio > 0f) AddArc(vh, StartAngle, Mathf.Lerp(StartAngle, EndAngle, ratio), Thickness - Border * 2f, WearColor(ratio));
        }
        #endregion

        #region WearColor - 남은 만큼의 색
        /// <summary>
        /// 가득이면 초록, 절반이면 노랑, 바닥이면 빨강. OnPopulateMesh가 호출한다.
        /// 노랑을 거치는 이유: 초록과 빨강을 바로 섞으면 가운데가 탁한 갈색이 된다.
        /// </summary>
        private static Color WearColor(float left) =>
            left > 0.5f ? Color.Lerp(HudParts.Exp, HudParts.Good, left * 2f - 1f) : Color.Lerp(HudParts.Danger, HudParts.Exp, left * 2f);
        #endregion

        #region AddArc - 휘어진 띠 그리기
        /// <summary>
        /// from에서 to까지(도) 두께 width의 띠를 칠한다. OnPopulateMesh가 세 번 호출한다.
        /// </summary>
        private static void AddArc(VertexHelper vh, float from, float to, float width, Color32 color)
        {
            int n = vh.currentVertCount; // 이 띠의 첫 꼭짓점 번호
            for (int i = 0; i <= Steps; i++)
            {
                float angle = Mathf.Lerp(from, to, i / (float)Steps) * Mathf.Deg2Rad;
                var way = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)); // 가운데에서 바깥으로 가는 방향
                vh.AddVert(way * (Radius + width * 0.5f), color, Vector2.zero);
                vh.AddVert(way * (Radius - width * 0.5f), color, Vector2.zero);
                if (i == 0) continue;
                int a = n + i * 2; // 이번 바깥 점
                vh.AddTriangle(a - 2, a, a + 1);
                vh.AddTriangle(a - 2, a + 1, a - 1);
            }
        }
        #endregion
    }
}
