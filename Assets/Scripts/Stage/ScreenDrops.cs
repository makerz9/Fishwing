using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 카메라 유리에 물방울이 조금씩 튀었다가 바람에 왼쪽으로 밀리며 사라지게 한다. 배가 물살을 가르며 달리는 느낌을 주는 연출이다.
    /// 배 맵 프리팹(ThreeBoats, BigBoat)의 ScreenDrops 오브젝트에 붙어 있다. 레이어가 TransparentFX라서 가장 나중에 그리는 FrontCamera가 플레이어와 배 위에 그린다.
    /// UI(Canvas)로 만들지 않은 이유: 체력바 같은 게임 UI까지 물방울이 덮으면 숫자를 읽기 어렵다. 이 방식이면 늘 UI 아래에 그려진다.
    /// 물방울을 통해 뒤가 휘어 보이는 효과는 넣지 않았다. 화면을 한 번 더 복사해야 해서 무겁고, 방울이 작아 거의 티가 나지 않는다.
    /// </summary>
    [DefaultExecutionOrder(1600)] // MapCamera(1500)가 화면 흔들기까지 반영한 뒤에 따라가야 물방울이 유리에 붙은 것처럼 보인다
    public class ScreenDrops : MonoBehaviour
    {
        [Tooltip("이 맵을 찍는 카메라. 화면의 위치와 크기를 여기서 읽는다")]
        [SerializeField] private MapCamera view; // 카메라가 움직여도 물방울이 화면에 붙어 있게 하려고
        [Tooltip("물방울을 그리는 재질")]
        [SerializeField] private Material material; // 물방울 모양 네 개가 한 장에 든 그림(ScreenDrop)이 들어 있다
        [Tooltip("1초에 튀는 물방울의 수. 0이면 튀지 않는다")]
        [SerializeField, Range(0f, 20f)] private float perSecond = 3f; // 조금만. 많으면 비가 오는 것처럼 보인다
        [Tooltip("물방울의 크기(화면 높이의 비율). X는 가장 작은 방울, Y는 가장 큰 방울")]
        [SerializeField] private Vector2 size = new Vector2(0.025f, 0.07f); // 비율이라 낚시 줌으로 화면이 좁아져도 같은 크기로 보인다
        [Tooltip("물방울이 남아 있는 시간(초). X는 가장 짧게, Y는 가장 길게")]
        [SerializeField] private Vector2 life = new Vector2(1f, 2.2f); // 바람에 금방 날아가는 정도
        [Tooltip("물방울의 진하기(0~1)")]
        [SerializeField, Range(0f, 1f)] private float alpha = 0.95f; // 낮출수록 전투에 덜 거슬린다
        [Tooltip("바람이 왼쪽으로 미는 세기(화면 높이/초²). 클수록 빨리 밀려난다")]
        [SerializeField, Min(0f)] private float wind = 0.12f; // 처음에는 붙어 있다가 점점 빨리 밀린다
        [Tooltip("화면 가운데를 비워 두는 정도(0~1). 0이면 어디에나 튀고, 클수록 가장자리에만 튄다")]
        [SerializeField, Range(0f, 0.9f)] private float clearCenter = 0.55f; // 플레이어와 물고기가 싸우는 가운데를 가리지 않으려고

        private const float Depth = -10f; // 물방울을 놓는 깊이(z). 카메라(-20)와 플레이어(0) 사이라 무엇에도 가려지지 않는다
        private const int Sorting = 50; // 그리는 순서. 앞쪽 바람 선(10)보다 위

        private ParticleSystem drops; // 물방울들. 하나의 파티클이 방울 하나다
        private float waiting; // 아직 내보내지 않은 물방울의 수. 1이 쌓일 때마다 하나 튄다

        #region Awake - 파티클 준비
        /// <summary>
        /// 물방울을 그릴 ParticleSystem을 만들고, 밀리고 사라지는 움직임을 정한다. StageLoader가 맵을 만들 때 Unity가 한 번 호출한다.
        /// Local 공간을 쓰는 이유: 바람 선(SpeedLines)과 반대로, 물방울은 유리에 붙어 카메라와 함께 움직여야 한다.
        /// Hierarchy 크기 방식을 쓰는 이유: 이 오브젝트의 크기를 화면 높이로 맞추면(LateUpdate) 물방울의 자리, 크기, 바람을 모두 화면 비율로 적을 수 있다.
        /// </summary>
        private void Awake()
        {
            drops = gameObject.AddComponent<ParticleSystem>();
            var emission = drops.emission; // 저절로 나오는 것은 끄고 LateUpdate에서 직접 내보낸다
            emission.enabled = false;
            var main = drops.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 60;

            var force = drops.forceOverLifetime; // 계속 미는 힘. 시간이 갈수록 빨라진다
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.Local;
            force.x = -wind;
            force.y = -wind * 0.25f; // 물이라 조금 아래로도 흐른다
            force.z = 0f;

            var fade = drops.colorOverLifetime; // 톡 나타나서 천천히 사라진다
            fade.enabled = true;
            var gradient = new Gradient(); // 시간(0~1)에 따른 투명도
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var sheet = drops.textureSheetAnimation; // 그림 한 장을 2 x 2로 나눠 방울마다 다른 모양을 쓴다
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f); // 네 모양 중 하나를 무작위로 고른다
            sheet.frameOverTime = 0f; // 고른 모양을 끝까지 유지한다

            var dropRenderer = GetComponent<ParticleSystemRenderer>(); // ParticleSystem을 붙이면 함께 생긴다
            dropRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            dropRenderer.sharedMaterial = material;
            dropRenderer.sortingOrder = Sorting;
        }
        #endregion

        #region LateUpdate - 화면에 붙어 다니며 튀기기
        /// <summary>
        /// 이 오브젝트를 화면 가운데에 놓고 크기를 화면 높이에 맞춘 뒤, 1초에 perSecond개씩 물방울을 튀긴다. Unity가 매 프레임 호출한다.
        /// 이렇게 하면 오브젝트 안에서는 늘 "화면 높이 = 1"이라, 낚시 줌으로 화면이 좁아져도 물방울이 그대로 보인다.
        /// </summary>
        private void LateUpdate()
        {
            Rect seen = view.ViewAt(Depth); // 물방울 깊이에서 화면에 보이는 범위
            if (seen.height <= 0f) return; // 메인 카메라가 없는 씬
            transform.position = new Vector3(seen.center.x, seen.center.y, Depth);
            transform.localScale = Vector3.one * seen.height;

            waiting += perSecond * Time.deltaTime;
            while (waiting >= 1f)
            {
                waiting -= 1f;
                Splash(seen.width / seen.height);
            }
        }
        #endregion

        #region Splash - 물방울 하나 튀기기
        /// <summary>
        /// 화면의 아무 곳에나 물방울 하나를 놓는다. 가운데가 걸리면 가장자리로 밀어낸다. LateUpdate가 호출한다.
        /// 가운데를 비우는 이유: 플레이어와 물고기가 거기서 싸우는데, 물방울에 가려 맞으면 억울하다.
        /// 다시 뽑지 않고 밀어내는 이유: 다시 뽑기는 몇 번 걸릴지 알 수 없다. 가장 먼 축을 기준으로 밀면 한 번에 끝난다.
        /// </summary>
        private void Splash(float aspect)
        {
            var spot = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)); // 화면 위의 자리. 가운데가 0, 끝이 1
            float far = Mathf.Max(Mathf.Abs(spot.x), Mathf.Abs(spot.y), 0.01f); // 가운데에서 떨어진 정도(0~1). 0으로 나누지 않게 0.01부터
            spot *= Mathf.Lerp(clearCenter, 1f, far) / far; // 0~1이던 거리를 clearCenter~1로 옮긴다

            float dropSize = Random.Range(size.x, size.y);
            var drop = new ParticleSystem.EmitParams
            {
                position = new Vector3(spot.x * aspect * 0.5f, spot.y * 0.5f, 0f),
                velocity = Vector3.zero, // 처음에는 유리에 붙어 있다
                startSize = dropSize,
                startLifetime = Random.Range(life.x, life.y),
                startColor = new Color(1f, 1f, 1f, alpha),
            };
            drops.Emit(drop, 1);
        }
        #endregion
    }
}
