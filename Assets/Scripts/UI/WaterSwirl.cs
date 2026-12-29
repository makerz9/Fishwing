using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보 글자 둘레를 도는 물줄기와 물방울을 그리는 UI. ComboBoard가 글자 뒤에 만든다.
    /// 그림 하나를 돌리지 않고 매 프레임 다시 그리는 이유: 둘레가 옆으로 긴 타원이라 그림을 돌리면 타원까지 기울어진다. 물줄기만 타원을 따라 흘러야 물이 도는 것처럼 보인다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class WaterSwirl : MaskableGraphic
    {
        private const int StreamCount = 4; // 물줄기 수
        private const int Steps = 28; // 물줄기 하나를 몇 조각으로 이어 그릴지. 적으면 각져서 물 같지 않다
        private const int DropCount = 9; // 잔잔할 때 같이 도는 물방울 수
        private const int StormDropCount = 22; // 가장 거셀 때 물방울 수
        private const float ChangeTime = 0.4f; // 콤보가 올라 물이 거세질 때 바뀌는 시간(초). 갑자기 굵어지면 끊겨 보인다
        private const float Width = 13f; // 잔잔할 때 물줄기 굵기의 절반
        private const float Outline = 3f; // 진한 테두리 두께
        private const float Ripple = 7f; // 잔잔할 때 물줄기가 안팎으로 출렁이는 폭
        private static readonly Vector2 Radius = new Vector2(208f, 150f); // 도는 타원의 가로, 세로 반지름. 글자를 둘러싸는 크기
        private static readonly Color32 DeepColor = new Color32(20, 95, 170, 255); // 테두리. 배경 하늘도 하늘색이라 진해야 보인다
        private static readonly Color32 BodyColor = new Color32(75, 180, 245, 255); // 물 색
        private static readonly Color32 FoamColor = new Color32(235, 250, 255, 255); // 물 위의 흰 물결

        private float turned; // 물줄기가 지금까지 돈 각도(도)
        private float dropTurned; // 물방울이 지금까지 돈 각도(도). 물줄기보다 빨라서 따로 센다
        private float time; // 출렁임에 쓰는 시간(초). 거셀수록 빨리 흐른다
        private float speed = 110f; // 지금 도는 속도(도/초)
        private float power; // 지금 거센 정도. 0 = 잔잔함, 1 = 거셈
        private float targetSpeed = 110f; // 바뀌어 갈 속도
        private float targetPower; // 바뀌어 갈 거센 정도

        #region SetFlow - 물살 정하기
        /// <summary>
        /// 도는 속도(도/초)와 거센 정도를 받는다. 콤보가 오를 때마다 ComboHud.Show가 호출한다. 바로 바꾸지 않고 Update가 서서히 따라간다.
        /// </summary>
        public void SetFlow(float newSpeed, float newPower)
        {
            targetSpeed = newSpeed;
            targetPower = newPower;
        }
        #endregion

        #region Update - 물 돌리기
        /// <summary>
        /// 물살을 정해진 값으로 다가가게 하고, 도는 각도와 시간을 늘린 뒤 다시 그리게 한다. Unity가 매 프레임 호출한다.
        /// 각도를 '시간 x 속도'로 구하지 않고 조금씩 더하는 이유: 곱하면 속도가 바뀌는 순간 지나온 각도까지 바뀌어 물이 순간이동한다.
        /// </summary>
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            speed = Mathf.Lerp(speed, targetSpeed, dt / ChangeTime);
            power = Mathf.Lerp(power, targetPower, dt / ChangeTime);
            time += dt * (1f + power);
            turned = Mathf.Repeat(turned + speed * dt, 360f);
            dropTurned = Mathf.Repeat(dropTurned + speed * 1.35f * dt, 360f);
            SetVerticesDirty();
        }
        #endregion

        #region OnPopulateMesh - 물 그리기
        /// <summary>
        /// 물줄기마다 테두리, 물, 흰 물결을 겹쳐 그리고 물방울을 더한다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 물방울을 물줄기보다 빠르게 돌리는 이유: 모두 같은 속도면 한 장의 그림이 도는 것 같고, 속도가 달라야 흐르는 물처럼 보인다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            float width = Width * (1f + 0.6f * power); // 거셀수록 굵은 물줄기
            for (int i = 0; i < StreamCount; i++)
            {
                float head = -turned + i * 360f / StreamCount; // 물줄기 앞쪽 끝의 각도. 빼면 시계 방향으로 돈다
                float length = i % 2 == 0 ? 82f : 58f; // 물줄기 길이(도). 번갈아 달라야 덜 기계 같다
                AddStream(vh, head, length, width + Outline, 0f, DeepColor);
                AddStream(vh, head - 1f, length - 3f, width, 0f, BodyColor);
                AddStream(vh, head - 7f, length * 0.6f, width * 0.28f, width * 0.35f, FoamColor);
            }
            float drops = Mathf.Lerp(DropCount, StormDropCount, power); // 지금 물방울 수. 소수면 마지막 하나가 그만큼 작다
            for (int i = 0; i < drops; i++)
            {
                float angle = -dropTurned + i * 137.5f; // 물방울의 각도. 137.5도씩 벌리면 수가 늘어도 고르게 흩어지고 먼저 있던 것은 자리를 지킨다
                float outward = (8f + i % 4 * 6f + 6f * Mathf.Sin(time * 3f + i * 2f)) * (1f + power); // 타원 밖으로 튄 거리
                float size = (3.5f + i % 3 * 1.8f) * Mathf.Min(1f, drops - i); // 물방울 반지름. 새로 생기는 것은 0에서 커진다
                AddDrop(vh, PointAt(angle, outward), size * 1.4f, DeepColor);
                AddDrop(vh, PointAt(angle, outward), size, i % 3 == 0 ? FoamColor : BodyColor);
            }
        }
        #endregion

        #region AddStream - 물줄기 하나 그리기
        /// <summary>
        /// head 각도에서 시작해 length도만큼 이어지는 띠를 그린다. 앞은 둥글고 도톰하고 뒤로 갈수록 가늘다. OnPopulateMesh가 세 겹을 그릴 때 호출한다.
        /// half는 굵기의 절반, shift는 띠를 타원 바깥쪽으로 옮기는 거리다.
        /// 굵기를 Sqrt와 (1 - t)로 정하는 이유: 앞쪽 끝에서 빠르게 두꺼워졌다가 꼬리까지 천천히 가늘어져 물방울처럼 흐르는 모양이 된다.
        /// </summary>
        private void AddStream(VertexHelper vh, float head, float length, float half, float shift, Color32 water)
        {
            int first = vh.currentVertCount; // 이 띠의 첫 꼭짓점 번호
            for (int i = 0; i <= Steps; i++)
            {
                float t = (float)i / Steps; // 띠에서의 위치. 0 = 앞, 1 = 꼬리
                float angle = head + length * t;
                float width = half * Mathf.Sqrt(Mathf.Min(1f, t * 7f)) * (1f - t); // 이 자리의 굵기
                vh.AddVert(PointAt(angle, shift + width), water, Vector2.zero);
                vh.AddVert(PointAt(angle, shift - width), water, Vector2.zero);
                if (i == 0) continue;
                int n = first + i * 2; // 이 자리의 첫 꼭짓점 번호
                vh.AddTriangle(n - 2, n, n + 1);
                vh.AddTriangle(n - 2, n + 1, n - 1);
            }
        }
        #endregion

        #region AddDrop - 물방울 하나 그리기
        /// <summary>
        /// center에 반지름 size인 팔각형을 그린다. OnPopulateMesh가 호출한다. 이유: 이만큼 작으면 팔각형도 동그랗게 보인다.
        /// </summary>
        private static void AddDrop(VertexHelper vh, Vector2 center, float size, Color32 water)
        {
            int first = vh.currentVertCount; // 가운데 꼭짓점 번호
            vh.AddVert(center, water, Vector2.zero);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size, water, Vector2.zero);
                vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % 8);
            }
        }
        #endregion

        #region PointAt - 타원 위의 자리
        /// <summary>
        /// 타원의 angle도 자리에서 바깥으로 outward만큼 떨어진 곳을 구한다. AddStream과 OnPopulateMesh가 쓴다.
        /// 각도와 시간으로 출렁임(Ripple)을 더하는 이유: 매끈한 타원이면 물이 아니라 고리처럼 보인다.
        /// </summary>
        private Vector2 PointAt(float angle, float outward)
        {
            float rad = angle * Mathf.Deg2Rad;
            float wave = Ripple * (1f + 1.4f * power) * Mathf.Sin(rad * 5f + time * 4f); // 이 자리의 출렁임. 거셀수록 크게
            return new Vector2(Mathf.Cos(rad) * (Radius.x + outward + wave), Mathf.Sin(rad) * (Radius.y + outward + wave));
        }
        #endregion
    }
}
