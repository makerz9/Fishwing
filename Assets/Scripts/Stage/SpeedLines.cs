using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 얇은 하얀 선을 화면 오른쪽 밖에서 왼쪽 밖으로 빠르게 지나가게 한다. 배가 빠르게 달려 바람이 스치는 것처럼 보이는 연출이다.
    /// 배 맵 프리팹(ThreeBoats, BigBoat)에 두 개씩 있다. SpeedLines_Back은 플레이어와 배 뒤쪽, SpeedLines_Front는 플레이어 앞쪽에 선을 그린다.
    /// 어느 카메라가 그리는지는 이 오브젝트의 레이어가 정한다. Water는 MapCamera, TransparentFX는 FrontCamera가 그린다.
    /// 배경을 흘리는 ScrollLayer와 따로 둔 이유: 선은 정해진 그림이 도는 것이 아니라, 나올 때마다 높이, 길이, 속도가 달라야 무늬처럼 보이지 않는다.
    /// </summary>
    public class SpeedLines : MonoBehaviour
    {
        [Tooltip("이 맵을 찍는 카메라. 선이 나올 화면 오른쪽 끝을 여기서 읽는다")]
        [SerializeField] private MapCamera view; // 카메라가 움직이거나 줌이 바뀌어도 화면 밖에서 나오게 하려고
        [Tooltip("선을 그리는 재질")]
        [SerializeField] private Material material; // 양 끝이 흐려지는 선 그림(SpeedLine)이 들어 있다
        [Tooltip("1초에 나오는 선의 수. 0이면 나오지 않는다")]
        [SerializeField, Range(0f, 60f)] private float perSecond = 26f; // 많을수록 빠르게 느껴지지만 너무 많으면 비 오는 것처럼 보인다
        [Tooltip("선이 지나가는 속도(유닛/초). X는 가장 느린 선, Y는 가장 빠른 선")]
        [SerializeField] private Vector2 speed = new Vector2(70f, 110f); // 배경(ScrollLayer 18)보다 훨씬 빨라야 바람처럼 보인다
        [Tooltip("선의 길이(유닛). X는 가장 짧은 선, Y는 가장 긴 선")]
        [SerializeField] private Vector2 length = new Vector2(9f, 20f); // 길수록 빨라 보인다
        [Tooltip("선의 굵기(유닛). X는 가장 얇은 선, Y는 가장 굵은 선")]
        [SerializeField] private Vector2 width = new Vector2(0.1f, 0.2f); // 얇아야 바람처럼 보이고 물고기를 가리지 않는다
        [Tooltip("선의 진하기(0~1). X는 가장 흐린 선, Y는 가장 진한 선")]
        [SerializeField] private Vector2 alpha = new Vector2(0.4f, 0.85f); // 선마다 달라야 깊이가 느껴진다
        [Tooltip("선이 놓이는 깊이(z). 플레이어가 0이고 클수록 멀다. 카메라가 -20에 있으므로 -15보다 커야 한다")]
        [SerializeField] private Vector2 depth = new Vector2(4f, 28f); // 먼 선은 원근 때문에 저절로 가늘고 느리게 보인다
        [Tooltip("선이 나오는 가장 낮은 높이(유닛)")]
        [SerializeField] private float lowest = -3.5f; // 바다 높이(-4.5)보다 위. 물속에서 바람이 불면 어색하다
        [Tooltip("그리는 순서. 클수록 나중에, 위에 그려진다")]
        [SerializeField] private int sorting = -30; // 배(-40)보다 나중에 그려야 배에 덮이지 않는다. 배 뒤의 선은 깊이(ZTest)로 가려진다

        private ParticleSystem lines; // 선들. 하나의 파티클이 선 하나다
        private float waiting; // 아직 내보내지 않은 선의 수. 1이 쌓일 때마다 하나 내보낸다

        #region Awake - 파티클 준비
        /// <summary>
        /// 선을 그릴 ParticleSystem을 만든다. StageLoader가 맵을 만들 때 Unity가 한 번 호출한다.
        /// 프리팹에 미리 넣지 않고 코드로 만드는 이유: 불꽃(HitSparks)과 같은 방식이고, 바꿀 값만 Inspector에 남아 찾기 쉽다.
        /// World 공간을 쓰는 이유: 카메라나 플레이어가 움직여도 이미 나온 선은 제 길을 가야 바람처럼 보인다.
        /// Stretch 모드 대신 가로로 긴 네모(Billboard)를 쓰는 이유: 선은 늘 수평이라, 속도와 상관없이 Inspector에 적은 길이가 그대로 나오는 쪽이 맞추기 쉽다.
        /// </summary>
        private void Awake()
        {
            lines = gameObject.AddComponent<ParticleSystem>();
            var emission = lines.emission; // 저절로 나오는 것은 끄고 Update에서 직접 내보낸다
            emission.enabled = false;
            var main = lines.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize3D = true; // 길이와 굵기를 따로 주려고
            main.maxParticles = 200;

            var lineRenderer = GetComponent<ParticleSystemRenderer>(); // ParticleSystem을 붙이면 함께 생긴다
            lineRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            lineRenderer.maxParticleSize = 10f; // 기본값 0.5는 화면 절반보다 긴 선을 강제로 줄인다
            lineRenderer.sharedMaterial = material;
            lineRenderer.sortingOrder = sorting;
        }
        #endregion

        #region Update - 선 내보낼 때 정하기
        /// <summary>
        /// 1초에 perSecond개가 되도록 선을 내보낸다. Unity가 매 프레임 호출한다.
        /// 남은 소수를 waiting에 모으는 이유: 한 프레임에 나올 수는 0.43개처럼 1보다 작다. 버리면 선이 하나도 나오지 않는다.
        /// deltaTime을 쓰는 이유: 메뉴를 열어 게임이 멈추면 배경(ScrollLayer)과 함께 선도 멈춰야 한다.
        /// </summary>
        private void Update()
        {
            waiting += perSecond * Time.deltaTime;
            while (waiting >= 1f)
            {
                waiting -= 1f;
                Emit();
            }
        }
        #endregion

        #region Emit - 선 하나 내보내기
        /// <summary>
        /// 깊이를 하나 고르고, 그 깊이에서 보이는 화면의 오른쪽 바로 밖에 선을 놓아 왼쪽으로 날린다. Update가 호출한다.
        /// 깊이마다 화면 끝을 다시 묻는 이유(MapCamera.ViewAt): 원근 카메라는 멀수록 넓게 보여서, 한 자리에서 내보내면 먼 선이 화면 안에서 갑자기 나타난다.
        /// 수명을 거리 ÷ 속도로 구하는 이유: 왼쪽 밖으로 다 나간 뒤에 사라져야 중간에 끊겨 보이지 않는다.
        /// </summary>
        private void Emit()
        {
            float z = Random.Range(depth.x, depth.y); // 이 선의 깊이
            Rect seen = view.ViewAt(z); // 그 깊이에서 화면에 보이는 범위
            float lineLength = Random.Range(length.x, length.y);
            float lineSpeed = Random.Range(speed.x, speed.y);
            float bottom = Mathf.Max(seen.yMin, lowest); // 물속에는 내보내지 않는다
            if (bottom >= seen.yMax) return; // 화면에 바다만 보이면 나올 곳이 없다

            var line = new ParticleSystem.EmitParams
            {
                position = new Vector3(seen.xMax + lineLength * 0.5f, Random.Range(bottom, seen.yMax), z), // 선의 가운데 자리
                velocity = Vector3.left * lineSpeed,
                startSize3D = new Vector3(lineLength, Random.Range(width.x, width.y), 1f),
                startLifetime = (seen.width + lineLength) / lineSpeed,
                startColor = new Color(1f, 1f, 1f, Random.Range(alpha.x, alpha.y)),
            };
            lines.Emit(line, 1);
        }
        #endregion
    }
}
