using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 글자든 바든 UI 하나를 삼각형 조각으로 쪼개 흩날리는 효과. ComboBoard가 콤보 판의 모든 요소에 붙이고, 콤보가 끊기면 Set으로 시간을 넣는다.
    /// UI는 모두 삼각형으로 그려진다. 그 삼각형을 더 잘게 나누고 따로 움직이면, 그림을 새로 만들지 않아도 보이던 모습 그대로 깨진다.
    /// BaseMeshEffect는 Unity의 Outline도 쓰는 방식으로, UI를 그리기 직전에 꼭짓점을 고칠 수 있게 해 준다.
    /// </summary>
    public class ShatterEffect : BaseMeshEffect
    {
        private const float PushSpeed = 260f; // 가운데에서 밀려나는 속도(초당 거리)
        private const float RandomSpeed = 190f; // 조각마다 제각각 튀는 속도
        private const float FallSpeed = 1100f; // 떨어지는 가속도. 유리 조각처럼 쏟아지게
        private const float SpinSpeed = 540f; // 도는 속도의 최대치(도/초)
        private const float FadeStart = 0.45f; // 이만큼 진행된 뒤부터 투명해진다. 처음부터 흐려지면 깨지는 모습이 안 보인다

        private static readonly List<UIVertex> source = new List<UIVertex>(); // 쪼개기 전 삼각형들. 매번 새로 만들지 않으려고 같이 쓴다
        private static readonly List<UIVertex> shards = new List<UIVertex>(); // 쪼갠 조각들
        private float shardSize = 30f; // 조각의 변이 이보다 길면 더 나눈다. 작을수록 잘게 부서진다
        private int layers = 1; // Outline이 겹쳐 그린 수. 겹마다 같은 조각이 같은 쪽으로 날아가게
        private float seconds; // 부서진 뒤 지난 시간(초). 0이면 멀쩡하다
        private float progress; // 부서진 정도(0~1)
        private Vector2 origin; // 터지는 중심(이 요소 기준)

        #region Setup - 조각 수 정하기
        /// <summary>
        /// 조각의 최대 크기와 테두리까지 몇 겹인지를 받는다. ComboBoard.Finish가 만들 때 한 번 호출한다.
        /// 이유: 요소마다 크기가 달라서, 작은 글자를 큰 숫자와 같은 크기로 나누면 거의 부서지지 않는다.
        /// </summary>
        public void Setup(float maxShardSize, int layerCount)
        {
            shardSize = maxShardSize;
            layers = layerCount;
        }
        #endregion

        #region Set - 부서진 시간 넣기
        /// <summary>
        /// 부서진 뒤 지난 시간과 진행 정도, 터지는 중심(월드)을 받고 다시 그리게 한다. ComboBoard.SetShatter가 매 프레임 호출한다.
        /// </summary>
        public void Set(float time, float ratio, Vector3 worldOrigin)
        {
            seconds = time;
            progress = ratio;
            origin = transform.InverseTransformPoint(worldOrigin);
            graphic.SetVerticesDirty();
        }
        #endregion

        #region ModifyMesh - 조각내기
        /// <summary>
        /// 그려질 삼각형을 모두 가져와 잘게 나누고, 조각마다 옮기고 돌려서 돌려준다. UI가 다시 그려질 때마다 Unity가 호출한다. 부서지기 전에는 아무것도 하지 않는다.
        /// </summary>
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || seconds <= 0f) return;
            source.Clear();
            shards.Clear();
            vh.GetUIVertexStream(source);
            int perLayer = Mathf.Max(1, source.Count / 3 / layers); // 한 겹의 삼각형 수
            for (int i = 0; i + 2 < source.Count; i += 3)
                Cut(source[i], source[i + 1], source[i + 2], i / 3 % perLayer + 1);
            vh.Clear();
            vh.AddUIVertexTriangleStream(shards);
        }
        #endregion

        #region Cut - 삼각형 나누기
        /// <summary>
        /// 가장 긴 변 위에 점을 찍어 삼각형을 둘로 나누기를, 변이 모두 shardSize보다 짧아질 때까지 되풀이한 뒤 Throw로 날린다. ModifyMesh가 호출한다.
        /// 가장 긴 변을 자르는 이유: 아무 변이나 자르면 바처럼 길쭉한 것이 바늘 모양으로 쪼개진다. 긴 쪽부터 자르면 조각이 도톰해진다.
        /// 점을 변의 가운데가 아니라 조금씩 어긋나게 찍는 이유: 조각이 모두 같은 모양이면 깨진 것이 아니라 타일처럼 보인다.
        /// seed는 조각의 번호다. 이유: 같은 번호에서는 늘 같은 무작위 값이 나와야, 매 프레임 다시 나눠도 조각이 같은 길로 날아간다.
        /// </summary>
        private void Cut(UIVertex a, UIVertex b, UIVertex c, int seed)
        {
            float ab = Length(a, b), bc = Length(b, c), ca = Length(c, a); // 세 변의 길이
            if (bc > ab && bc >= ca) (a, b, c) = (b, c, a); // 가장 긴 변이 a-b가 되게 차례를 돌린다
            else if (ca > ab) (a, b, c) = (c, a, b);
            if (Length(a, b) <= shardSize)
            {
                Throw(a, b, c, seed);
                return;
            }
            UIVertex middle = Mix(a, b, 0.35f + 0.3f * Noise(seed, 1)); // 가장 긴 변 위의 점
            Cut(a, middle, c, seed * 2);
            Cut(middle, b, c, seed * 2 + 1);
        }

        /// <summary>
        /// 두 꼭짓점 사이의 거리. Cut이 가장 긴 변을 찾을 때 쓴다.
        /// </summary>
        private static float Length(UIVertex a, UIVertex b) => ((Vector2)(a.position - b.position)).magnitude;
        #endregion

        #region Throw - 조각 날리기
        /// <summary>
        /// 조각 하나를 터지는 중심의 바깥으로 밀고, 떨어뜨리고, 돌리고, 흐리게 해서 목록에 넣는다. Cut이 호출한다.
        /// 위치를 조금씩 더하지 않고 시간으로 바로 계산하는 이유: 조각마다 지금 위치와 속도를 기억하지 않아도 된다.
        /// </summary>
        private void Throw(UIVertex a, UIVertex b, UIVertex c, int seed)
        {
            Vector2 center = (a.position + b.position + c.position) / 3f; // 조각의 가운데. 여기를 축으로 돈다
            Vector2 speed = (center - origin).normalized * PushSpeed
                + new Vector2(Noise(seed, 4) * 2f - 1f, Noise(seed, 5) * 2f - 0.6f) * RandomSpeed; // 위로 조금 더 튀게 해서 솟았다가 떨어진다
            Vector2 move = speed * seconds + Vector2.down * (0.5f * FallSpeed * seconds * seconds); // 지금까지 날아간 거리
            Quaternion spin = Quaternion.Euler(0f, 0f, (Noise(seed, 6) * 2f - 1f) * SpinSpeed * seconds); // 지금까지 돈 각도
            float alpha = 1f - Mathf.InverseLerp(FadeStart, 1f, progress); // 남은 진하기
            Add(a, center, move, spin, alpha);
            Add(b, center, move, spin, alpha);
            Add(c, center, move, spin, alpha);
        }

        /// <summary>
        /// 꼭짓점 하나를 center를 축으로 돌리고 옮겨서 목록에 넣는다. Throw가 세 꼭짓점에 쓴다.
        /// </summary>
        private static void Add(UIVertex v, Vector2 center, Vector2 move, Quaternion spin, float alpha)
        {
            v.position = (Vector3)(center + move) + spin * (v.position - (Vector3)center);
            v.color.a = (byte)(v.color.a * alpha);
            shards.Add(v);
        }
        #endregion

        #region Mix - 두 꼭짓점 사이
        /// <summary>
        /// 두 꼭짓점 사이 t(0~1) 지점의 꼭짓점을 만든다. Cut이 변 위의 점을 찍을 때 쓴다.
        /// uv0(글꼴 그림에서 읽을 자리)도 같이 섞는 이유: 그래야 조각마다 원래 그 자리에 있던 글자 모양이 그대로 남는다.
        /// </summary>
        private static UIVertex Mix(UIVertex a, UIVertex b, float t)
        {
            a.position = Vector3.Lerp(a.position, b.position, t);
            a.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
            a.color = Color32.Lerp(a.color, b.color, t);
            return a;
        }
        #endregion

        #region Noise - 번호로 정해지는 무작위 값
        /// <summary>
        /// 조각 번호(seed)와 용도(use)로 0~1 사이 값을 만든다. 같은 번호면 늘 같은 값이다. Cut과 Throw가 쓴다.
        /// Random.value를 쓰지 않는 이유: 매 프레임 값이 달라져 조각이 제자리에서 지글거린다.
        /// </summary>
        private static float Noise(int seed, int use) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + use * 78.233f) * 43758.547f, 1f);
        #endregion
    }
}
