using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보가 오를 때마다 콤보 UI 둘레에서 폭죽처럼 터지는 작은 불꽃. ComboBoard가 만들고 ComboHud.Show가 Burst로 터뜨린다.
    /// ParticleSystem을 쓰지 않는 이유: 화면에 바로 그리는 캔버스(ScreenSpaceOverlay)는 언제나 파티클보다 앞에 그려져서, 불꽃이 콤보 UI에 가려진다. 그래서 UI로 직접 그린다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ComboSparks : MaskableGraphic
    {
        /// <summary>
        /// 불꽃 알갱이 하나의 상태. 매 프레임 Update가 고친다.
        /// </summary>
        private struct Spark
        {
            public Vector2 Position; // 지금 자리
            public Vector2 Velocity; // 지금 속도(초당 거리)
            public float Age; // 터진 뒤 지난 시간(초). 음수면 아직 터지기 전이다
            public float Life; // 꺼지기까지 시간(초)
            public float Size; // 굵기 배율
            public Color Tint; // 색
        }

        private const float LifeTime = 0.55f; // 크기가 1배인 불꽃이 꺼지기까지 시간(초)
        private const float BurstDelay = 0.09f; // 다음 폭죽이 터지기까지 시간(초). 한꺼번에보다 팡팡팡 이어져야 폭죽 같다
        private const float Slowdown = 3.5f; // 빠르게 퍼졌다가 느려지는 정도
        private const float Gravity = 420f; // 아래로 처지는 가속도
        private const float Tail = 0.05f; // 꼬리 길이. 이 시간(초) 동안 갈 거리만큼 늘어난다
        private const float Thickness = 5f; // 알갱이 굵기의 절반
        private static readonly Color[] Tints = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.4f, 0.55f), new Color(1f, 0.5f, 0.1f), new Color(0.7f, 0.35f, 1f) }; // 폭죽마다 돌려 쓰는 색. 하늘과 물에 묻히는 흰색과 파란색은 뺐다

        private readonly List<Spark> sparks = new List<Spark>(); // 지금 날고 있거나 곧 터질 불꽃

        #region Burst - 폭죽 터뜨리기
        /// <summary>
        /// 콤보 UI 둘레의 랜덤한 자리에서 폭죽 bursts개를 차례로 터뜨린다. 하나마다 count개의 불꽃이 둥글게 퍼지고, size가 클수록 멀리, 굵게, 오래 퍼진다. ComboHud.Show가 콤보가 오를 때마다 호출한다.
        /// 가운데가 아니라 둘레에서 터뜨리는 이유: 가운데에서 터지면 숫자를 가려 읽기 어렵다.
        /// </summary>
        public void Burst(int bursts, int count, float size)
        {
            float start = Random.Range(0f, 360f); // 첫 폭죽의 방향(도)
            for (int b = 0; b < bursts; b++)
            {
                float side = (start + b * 360f / bursts + Random.Range(-25f, 25f)) * Mathf.Deg2Rad; // 폭죽이 터질 방향. 고르게 나눠 한곳에 몰리지 않게
                Vector2 center = new Vector2(Mathf.Cos(side) * 205f, Mathf.Sin(side) * 160f); // 터질 자리
                Color tint = Tints[Random.Range(0, Tints.Length)]; // 이번 폭죽의 색
                for (int i = 0; i < count; i++)
                {
                    float angle = (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / count; // 불꽃이 날아갈 방향
                    sparks.Add(new Spark
                    {
                        Position = center,
                        Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(260f, 460f) * size,
                        Age = -b * BurstDelay,
                        Life = LifeTime * Mathf.Sqrt(size), // 크기만큼 그대로 늘리면 다음 폭죽과 겹쳐 지저분해져서 덜 늘린다
                        Size = Mathf.Sqrt(size),
                        Tint = i % 3 == 0 ? Tints[0] : tint, // 노란 불꽃을 섞어 반짝여 보이게
                    });
                }
            }
        }
        #endregion

        #region Update - 불꽃 움직이기
        /// <summary>
        /// 불꽃을 움직이고 다 꺼진 것을 지운다. 불꽃이 없으면 아무것도 하지 않는다. Unity가 매 프레임 호출한다.
        /// 뒤에서부터 도는 이유: 앞에서부터 돌면서 지우면 번호가 당겨져 하나를 건너뛴다.
        /// </summary>
        private void Update()
        {
            if (sparks.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark spark = sparks[i]; // 구조체라 꺼내 고친 뒤 다시 넣어야 한다
                spark.Age += dt;
                if (spark.Age >= spark.Life)
                {
                    sparks.RemoveAt(i);
                    continue;
                }
                if (spark.Age > 0f)
                {
                    spark.Velocity *= Mathf.Exp(-Slowdown * dt); // 프레임 속도와 상관없이 똑같이 느려진다
                    spark.Velocity.y -= Gravity * dt;
                    spark.Position += spark.Velocity * dt;
                }
                sparks[i] = spark;
            }
            SetVerticesDirty();
        }
        #endregion

        #region OnPopulateMesh - 불꽃 그리기
        /// <summary>
        /// 불꽃마다 날아가는 쪽이 도톰하고 꼬리가 뾰족한 마름모를 그린다. 다시 그려야 할 때 Unity UI가 호출한다.
        /// 끝날수록 투명해지고 가늘어지는 이유: 갑자기 사라지지 않고 불씨가 꺼지는 것처럼 보인다.
        /// </summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (Spark spark in sparks)
            {
                if (spark.Age <= 0f) continue;
                float left = 1f - spark.Age / spark.Life; // 남은 정도(0~1)
                Color tint = spark.Tint;
                tint.a = Mathf.Min(1f, left * 2f);
                float thick = Thickness * spark.Size; // 이 불꽃의 굵기
                Vector2 along = spark.Velocity.normalized; // 날아가는 방향
                Vector2 side = new Vector2(-along.y, along.x) * (thick * (0.4f + 0.6f * left)); // 옆으로 굵기만큼
                int n = vh.currentVertCount; // 이 불꽃의 첫 꼭짓점 번호
                vh.AddVert(spark.Position + along * thick * 1.5f, tint, Vector2.zero);
                vh.AddVert(spark.Position + side, tint, Vector2.zero);
                vh.AddVert(spark.Position - along * thick - spark.Velocity * Tail, tint, Vector2.zero);
                vh.AddVert(spark.Position - side, tint, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }
        #endregion
    }
}
