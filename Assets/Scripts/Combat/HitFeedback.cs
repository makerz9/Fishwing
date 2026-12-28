using Fishwing.Core;
using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 맞는 순간의 연출: 게임이 잠깐 멈칫하고, 화면이 흔들리고, 충격 고리가 퍼진다. 카메라에 붙인다.
    /// WeightHitter가 Play로 부른다. 시간은 GamePause에 부탁해서 멈춘다. 첫 획득 화면처럼 다른 쪽이 멈춰 둔 시간을 멈칫함이 끝나면서 풀어 버리지 않게 하려고.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1400)] // 카메라(1000)와 팔(1100)이 다 계산한 뒤 화면만 흔들려고. 먼저 흔들면 마우스 조준점도 같이 흔들린다
    public class HitFeedback : MonoBehaviour
    {
        [Tooltip("약하게 맞았을 때와 세게 맞았을 때 멈칫하는 시간(초)")]
        [SerializeField] private Vector2 stopTime = new Vector2(0.02f, 0.08f); // x = 약, y = 강. 0으로 두면 멈칫하지 않는다
        [Tooltip("가장 세게 맞았을 때 화면이 흔들리는 거리(유닛)")]
        [SerializeField] private float shakeDistance = 0.3f; // 너무 크면 어지럽다
        [Tooltip("화면 흔들림이 사라지는 시간(초)")]
        [SerializeField] private float shakeTime = 0.22f; // 짧게 끝나야 다음 조준을 방해하지 않는다

        [Tooltip("콤보가 높을 때 멈칫함과 흔들림이 더 커지는 정도. 0.6 = 가장 높을 때 1.6배, 0 = 콤보와 상관없음")]
        [SerializeField, Range(0f, 2f)] private float comboPower = 0.6f; // 이어 갈수록 한 방 한 방이 묵직해지게

        private const int RingCount = 4; // 동시에 보일 수 있는 충격 고리 수
        private const int RingPoints = 28; // 고리를 이루는 점의 수. 많을수록 둥글다
        private const float RingTime = 0.22f; // 고리가 퍼지는 시간(초)
        private const float RingWidth = 0.22f; // 고리가 처음 나타날 때 굵기(유닛)

        private readonly LineRenderer[] rings = new LineRenderer[RingCount]; // 돌려 쓰는 충격 고리
        private readonly float[] ringAge = new float[RingCount]; // 고리마다 나타난 뒤 지난 시간(초)
        private readonly float[] ringRadius = new float[RingCount]; // 고리마다 다 퍼졌을 때 반경(유닛)
        private int nextRing; // 다음에 쓸 고리 번호
        private float stopLeft; // 멈칫하는 남은 시간(초)
        private float shakeLeft; // 흔들림의 남은 정도(1에서 0으로)
        private float shakePower; // 이번 흔들림의 세기(0~1, 콤보가 높으면 1을 넘는다)
        private Vector3 shakeOffset; // 이번 프레임에 화면을 옮긴 거리. 다음 프레임에 되돌리려고 기억한다

        public static HitFeedback Instance { get; private set; } // 씬에 하나뿐인 연출 담당. WeightHitter가 찾지 않고 바로 부르게

        #region OnEnable - 등록
        /// <summary>
        /// 자신을 Instance로 등록한다. Unity가 켜질 때 호출한다.
        /// 이유: 때리는 쪽이 카메라를 몰라도 연출을 부를 수 있게 한다. 없으면 연출만 빠지고 게임은 그대로 돈다.
        /// </summary>
        private void OnEnable() => Instance = this;
        #endregion

        #region OnDisable - 등록 해제
        /// <summary>
        /// 등록을 풀고 멈춘 시간과 화면을 되돌린다. Unity가 꺼질 때 호출한다.
        /// 이유: 멈칫하는 도중에 씬이 바뀌면 다음 씬이 멈춘 채로 시작하기 때문이다.
        /// </summary>
        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            GamePause.Release(this);
            stopLeft = shakeLeft = 0f;
            transform.position -= shakeOffset;
            shakeOffset = Vector3.zero;
        }
        #endregion

        #region Play - 연출 시작
        /// <summary>
        /// 세기(strength, 0~1)에 맞춰 멈칫함, 흔들림, 충격 고리를 시작한다. WeightHitter가 맞은 순간과 바닥 충격파 때 호출한다.
        /// heat(0~1)는 콤보가 높은 정도다. 콤보와 상관없는 연출(다쳤을 때, 부서질 때)은 비워 둔다.
        /// 여러 대상이 한꺼번에 맞으면 더하지 않고 가장 센 것만 쓴다. 이유: 더하면 여럿을 때릴 때 게임이 길게 끊긴다.
        /// </summary>
        public void Play(Vector2 position, float strength, float radius, Color color, Material material, float heat = 0f)
        {
            float boost = 1f + comboPower * heat; // 콤보로 커진 비율
            strength = Mathf.Clamp01(strength);
            stopLeft = Mathf.Max(stopLeft, Mathf.Lerp(stopTime.x, stopTime.y, strength) * boost);
            if (stopTime.y > 0f) GamePause.Request(this);
            shakePower = Mathf.Max(shakePower * shakeLeft, strength * boost);
            shakeLeft = 1f;
            ShowRing(position, radius, color, material);
        }
        #endregion

        #region Update - 멈칫함 끝내기와 화면 되돌리기
        /// <summary>
        /// 지난 프레임에 흔든 만큼 화면을 되돌리고, 멈칫하는 시간이 끝나면 시간을 다시 흐르게 한다. Unity가 매 프레임 호출한다.
        /// 이유: 카메라가 따라가기를 계산하기 전에 되돌려야 흔들림이 카메라 위치에 쌓이지 않는다. 시간이 멈춰 있으므로 unscaled 시간으로 센다.
        /// </summary>
        private void Update()
        {
            transform.position -= shakeOffset;
            shakeOffset = Vector3.zero;
            if (stopLeft <= 0f) return;
            stopLeft -= Time.unscaledDeltaTime;
            if (stopLeft <= 0f) GamePause.Release(this);
        }
        #endregion

        #region LateUpdate - 화면 흔들기와 고리 퍼뜨리기
        /// <summary>
        /// 화면을 잠깐 옮기고 충격 고리를 키운다. 모든 계산이 끝난 뒤 Unity가 매 프레임 호출한다.
        /// 이유: 멈칫하는 동안에도 흔들리고 퍼져야 게임이 끊긴 것이 아니라 세게 맞은 것으로 보여서 unscaled 시간을 쓴다.
        /// </summary>
        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (shakeLeft > 0f)
            {
                shakeLeft = Mathf.Max(0f, shakeLeft - dt / Mathf.Max(0.01f, shakeTime));
                shakeOffset = Random.insideUnitCircle * (shakeDistance * shakePower * shakeLeft);
                transform.position += shakeOffset;
            }
            for (int i = 0; i < RingCount; i++)
            {
                if (rings[i] == null || !rings[i].enabled) continue;
                ringAge[i] += dt;
                DrawRing(i);
            }
        }
        #endregion

        #region ShowRing - 충격 고리 띄우기
        /// <summary>
        /// 고리 하나를 position에 띄운다. 처음 쓸 때 LineRenderer를 만들고 그 뒤로는 돌려 쓴다. Play가 호출한다.
        /// 이유: 그림이나 파티클 없이도 보이게 줄과 같은 재질로 그린다. 새로 만들고 지우기를 반복하지 않아 끊기지 않는다.
        /// </summary>
        private void ShowRing(Vector2 position, float radius, Color color, Material material)
        {
            int i = nextRing;
            nextRing = (nextRing + 1) % RingCount;
            if (rings[i] == null)
            {
                rings[i] = new GameObject("ImpactRing").AddComponent<LineRenderer>();
                rings[i].useWorldSpace = false;
                rings[i].loop = true;
                rings[i].positionCount = RingPoints;
                rings[i].sortingOrder = 20;
            }
            rings[i].transform.position = position;
            rings[i].sharedMaterial = material;
            rings[i].startColor = rings[i].endColor = color;
            rings[i].enabled = true;
            ringAge[i] = 0f;
            ringRadius[i] = radius;
            DrawRing(i);
        }
        #endregion

        #region DrawRing - 고리 그리기
        /// <summary>
        /// 지난 시간에 맞는 크기와 굵기로 고리를 그리고, 다 퍼지면 숨긴다. ShowRing과 LateUpdate가 호출한다.
        /// 이유: 처음에 확 커지고 끝에서 느려지며 얇아져야 충격이 퍼지는 것처럼 보인다.
        /// </summary>
        private void DrawRing(int i)
        {
            float left = 1f - ringAge[i] / RingTime; // 남은 비율(1에서 0으로)
            if (left <= 0f)
            {
                rings[i].enabled = false;
                return;
            }
            float radius = ringRadius[i] * (1f - 0.8f * left * left); // 20% 크기에서 시작한다
            rings[i].widthMultiplier = RingWidth * left;
            for (int p = 0; p < RingPoints; p++)
            {
                float angle = p * 2f * Mathf.PI / RingPoints; // 이 점의 각도(라디안)
                rings[i].SetPosition(p, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
        }
        #endregion
    }
}
