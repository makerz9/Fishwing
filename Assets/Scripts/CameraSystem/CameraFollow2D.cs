using Fishwing.Player;
using UnityEngine;

namespace Fishwing.CameraSystem
{
    /// <summary>
    /// 플레이어를 천천히 따라가는 2D 카메라. 맵 경계(worldBounds) 밖은 보여주지 않는다. 마을처럼 원근 카메라인 씬에서도 쓴다.
    ///
    /// 상하 스크롤: 마지막으로 서 있던 바닥 높이(anchorY)를 기준으로 한다.
    /// 자체 점프(airUpMargin 이내)로는 움직이지 않고, 그보다 높이 올라가거나 아래로 떨어지거나
    /// 다른 높이에 착지했을 때만 따라간다.
    ///
    /// 떨림 방지:
    /// - 플레이어 Rigidbody2D는 Interpolate라서 transform이 매 프레임 부드럽게 움직인다.
    /// - 카메라는 LateUpdate에서(모든 이동이 끝난 뒤) 그 보간된 위치를 따라간다.
    /// - FixedUpdate나 Update에서 카메라를 움직이면 물리 틱과 렌더 프레임이 어긋나서 캐릭터가 떨려 보인다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1000)]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target; // 따라갈 대상(플레이어). PlayerTestSceneBuilder가 연결한다
        [Tooltip("켜면 카메라가 플레이어에 딱 붙어 같이 움직인다(부드럽게 따라가기, 앞쪽 보기, 점프 때 높이 고정을 모두 끔). 카메라가 늦게 따라오면 마우스 조준점이 움직여 팔이 돌아가기 때문")]
        [SerializeField] private bool followTight = true; // 낚싯대 조준이 흔들리지 않게 기본은 딱 붙어 따라가기
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f); // 대상에서 이만큼 옮긴 곳을 화면 중심으로 삼는다
        [Tooltip("클수록 천천히 따라간다 (초)")]
        [SerializeField] private Vector2 smoothTime = new Vector2(0.14f, 0.18f); // 좌우(x)/상하(y) 따라가는 빠르기
        [Tooltip("바라보는 방향으로 조금 더 앞을 보여준다")]
        [SerializeField] private float lookAhead = 1.5f; // 앞쪽을 미리 보여주는 거리(유닛). 0이면 쏠림 없음
        [SerializeField] private float lookAheadSmoothTime = 0.24f; // 방향을 바꿀 때 앞쪽으로 옮겨 가는 시간(초)

        [Header("상하 스크롤 완화")]
        [Tooltip("공중에서 기준 높이보다 이만큼(유닛) 넘게 올라가야 위로 따라간다. 최대 점프 높이(3.2)보다 커야 한다")]
        [SerializeField] private float airUpMargin = 3.6f; // 점프할 때마다 화면이 위아래로 흔들리는 것을 막는다
        [Tooltip("공중에서 기준 높이보다 이만큼(유닛) 넘게 내려가면 아래로 따라간다")]
        [SerializeField] private float airDownMargin = 0.5f; // 떨어질 때 아래쪽을 놓치지 않게 한다

        [Header("줌 (낚시)")]
        [Tooltip("줌을 켜고 끌 때 화면 크기가 바뀌는 시간(초)")]
        [SerializeField] private float zoomTime = 0.25f; // 너무 빠르면 화면이 튀고, 느리면 힘겨루기가 시작돼도 멀리 보인다

        [Header("맵 경계")]
        [SerializeField] private bool clampToBounds = true; // 맵 밖을 보여주지 않을지 여부
        [SerializeField] private Rect worldBounds = new Rect(-19.2f, -6f, 38.4f, 21.6f); // 카메라가 보여줄 수 있는 맵 범위

        private Camera cam; // 화면 크기를 구해 경계를 계산하는 데 쓴다
        private PlayerController2D player; // 방향, 착지 여부, 리스폰 알림을 받아 오는 곳
        private float velX; // 좌우 SmoothDamp가 쓰는 현재 속도
        private float velY; // 상하 SmoothDamp가 쓰는 현재 속도
        private float anchorY; // 상하 스크롤의 기준 높이(마지막 바닥)
        private float currentLookAhead; // 지금 앞쪽으로 옮겨 간 거리
        private float lookAheadVel; // 앞쪽 보기 SmoothDamp가 쓰는 현재 속도
        private float baseSize; // 줌하지 않을 때 화면 크기(orthographicSize)
        private float zoomSize; // 줌할 때 화면 크기. FishingCatch가 정한다
        private float zoomAmount; // 지금 줌 정도(0 = 평소, 1 = 다 줌함)
        private bool zooming; // 줌을 켰는지
        private float wide = 1f; // 평소보다 넓게 보는 배율. 전투에 들어갈 때만 1보다 크다
        private Vector2 focusPoint; // 줌할 때 플레이어와 함께 화면에 담을 곳(낚인 물고기)

        public Rect WorldBounds // 맵이 바뀔 때 밖에서 범위를 바꾸는 용도 (아직 쓰는 곳 없음)
        {
            get => worldBounds;
            set => worldBounds = value;
        }

        #region Awake - 카메라와 대상 준비
        /// <summary>
        /// 카메라를 찾고 Inspector에 연결된 대상을 따라가기 시작한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 대상 연결을 SetTarget 한 곳에 모아, 시작할 때와 나중에 대상을 바꿀 때 같은 과정을 거치게 한다.
        /// </summary>
        private void Awake()
        {
            cam = GetComponent<Camera>();
            baseSize = cam.orthographicSize;
            SetTarget(target);
        }
        #endregion

        #region OnDestroy - 리스폰 구독 해제
        /// <summary>
        /// 사라질 때 PlayerController2D.Respawned 구독을 풀어, 없어진 카메라가 호출되는 것을 막는다.
        /// 이유: 구독을 남겨 두면 플레이어가 이미 사라진 카메라를 호출해 에러가 날 수 있다.
        /// </summary>
        private void OnDestroy()
        {
            if (player != null) player.Respawned -= SnapToTarget;
        }
        #endregion

        #region SetTarget - 따라갈 대상 변경
        /// <summary>
        /// 따라갈 대상을 바꾼다. Awake가 호출하며, 밖에서 대상을 바꿀 때도 쓸 수 있다.
        /// 대상의 PlayerController2D.Respawned에 SnapToTarget을 연결해, 리스폰하면 카메라가 바로 따라가게 한다.
        /// 이유: 이전 대상의 구독을 먼저 풀어야 예전 플레이어의 리스폰에 카메라가 반응하지 않는다.
        /// </summary>
        public void SetTarget(Transform newTarget)
        {
            if (player != null) player.Respawned -= SnapToTarget;

            target = newTarget;
            player = target != null ? target.GetComponent<PlayerController2D>() : null;
            if (player != null) player.Respawned += SnapToTarget;

            SnapToTarget();
        }
        #endregion

        #region LateUpdate - 카메라 이동
        /// <summary>
        /// 카메라를 대상 쪽으로 부드럽게 옮긴다. 모든 이동이 끝난 뒤 Unity가 매 프레임 호출한다.
        /// 방향은 PlayerController2D.FacingDirection, 높이는 UpdateAnchorY, 맵 경계는 Clamp를 쓴다.
        /// 이유: 플레이어 이동이 끝난 뒤 움직여야 한 프레임 늦은 위치를 따라가며 떨리는 것을 막을 수 있다.
        /// SmoothDamp는 목표에 가까워질수록 느려져서 급하게 멈추지 않는다.
        /// </summary>
        private void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float zoom = UpdateZoom(); // 줌 정도(0~1). 0이면 평소 그대로

            if (followTight)
            {
                // 딱 붙어 따라가기: 플레이어 위치 그대로(맵 경계만 지킴). 화면이 플레이어와 같이 움직여 마우스 조준이 흔들리지 않는다.
                Vector2 tight = Clamp((Vector2)target.position + offset);
                transform.position = new Vector3(tight.x, tight.y, transform.position.z);
                velX = velY = 0f;
                anchorY = target.position.y; // 끄고 다시 켤 때 튀지 않게 기준 높이도 맞춰 둔다
                BlendToFocus(zoom);
                return;
            }

            if (player != null)
                currentLookAhead = Mathf.SmoothDamp(currentLookAhead, player.FacingDirection * lookAhead,
                    ref lookAheadVel, lookAheadSmoothTime, Mathf.Infinity, dt);

            UpdateAnchorY();
            Vector2 desired = Clamp(new Vector2(target.position.x + currentLookAhead, anchorY) + offset);
            Vector3 pos = transform.position;
            pos.x = Mathf.SmoothDamp(pos.x, desired.x, ref velX, smoothTime.x, Mathf.Infinity, dt);
            pos.y = Mathf.SmoothDamp(pos.y, desired.y, ref velY, smoothTime.y, Mathf.Infinity, dt);

            Vector2 clamped = Clamp(pos);
            transform.position = new Vector3(clamped.x, clamped.y, pos.z);
            BlendToFocus(zoom);
        }
        #endregion

        #region ZoomTo / EndZoom - 낚시 줌 켜고 끄기
        /// <summary>
        /// 화면을 size 크기로 줌하고 플레이어와 point 사이를 비춘다. FishingCatch가 힘겨루기 동안 매 프레임 호출한다.
        /// 이유: 매 프레임 물고기 위치를 받아야 물고기가 흔들려도 화면 안에 있다.
        /// </summary>
        public void ZoomTo(Vector2 point, float size)
        {
            if (!zooming && zoomAmount <= 0f && wide <= 1f) baseSize = cam.orthographicSize; // Inspector에서 바꾼 크기도 존중한다
            zooming = true;
            focusPoint = point;
            zoomSize = size;
        }

        /// <summary>
        /// 원래 화면 크기와 따라가기로 돌아간다. FishingCatch가 낚시가 끝나면 호출한다.
        /// </summary>
        public void EndZoom() => zooming = false;
        #endregion

        #region SetWide - 넓게 보기
        /// <summary>
        /// 화면을 평소의 ratio배로 넓힌다. 1이면 평소 크기다. 전투에 들어갈 때 SeaDive가 1까지 줄여서 맵으로 다가가는 것처럼 보이게 한다.
        /// 맵보다 넓게는 벌리지 않는다. 이유: 맵 바깥의 빈 곳이 보인다. 낚시 줌(UpdateZoom)이 켜져 있으면 크기는 그쪽이 정한다.
        /// </summary>
        public void SetWide(float ratio)
        {
            bool free = zoomAmount <= 0f; // 낚시 줌이 아직 화면 크기를 바꾸지 않았는지
            if (free && wide <= 1f) baseSize = cam.orthographicSize; // 넓히기 전의 크기로 돌아와야 한다
            float most = Mathf.Min(worldBounds.height, worldBounds.width / cam.aspect) * 0.5f / baseSize; // 맵을 벗어나지 않는 가장 큰 배율
            wide = Mathf.Max(1f, Mathf.Min(ratio, most));
            if (free) cam.orthographicSize = baseSize * wide;
        }
        #endregion

        #region UpdateZoom - 줌 진행
        /// <summary>
        /// 줌 정도를 zoomTime에 걸쳐 바꾸고 화면 크기를 맞춘다. LateUpdate가 위치를 정하기 전에 호출한다.
        /// 이유: 화면 크기가 바뀌면 맵 경계(Clamp)도 달라지므로 크기를 먼저 정하고 위치를 맞춘다.
        /// </summary>
        private float UpdateZoom()
        {
            if (!zooming && zoomAmount <= 0f) return 0f;
            float step = zoomTime > 0f ? Time.unscaledDeltaTime / zoomTime : 1f;
            zoomAmount = Mathf.MoveTowards(zoomAmount, zooming ? 1f : 0f, step);
            float t = zoomAmount * zoomAmount * (3f - 2f * zoomAmount); // 부드럽게 시작하고 멈춘다
            cam.orthographicSize = Mathf.Lerp(baseSize * wide, zoomSize, t);
            return t;
        }
        #endregion

        #region BlendToFocus - 플레이어와 물고기 사이 비추기
        /// <summary>
        /// 평소 따라가기로 정한 위치를 줌 정도만큼 플레이어와 물고기 가운데로 옮긴다. LateUpdate가 마지막에 호출한다.
        /// 이유: 줌이 풀리는 동안에도 섞어 주어야 화면이 플레이어 쪽으로 툭 튀지 않고 미끄러져 돌아간다.
        /// </summary>
        private void BlendToFocus(float t)
        {
            if (t <= 0f) return;
            Vector2 middle = Vector2.Lerp(target.position, focusPoint, 0.5f); // 플레이어와 물고기 가운데
            Vector2 pos = Clamp(Vector2.Lerp(transform.position, middle, t));
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        }
        #endregion

        #region UpdateAnchorY - 상하 스크롤 기준 높이
        /// <summary>
        /// 상하 스크롤의 기준 높이(anchorY)를 정한다. LateUpdate가 매 프레임 호출한다.
        /// 땅에서는(PlayerController2D.IsGrounded) 발 디딘 높이로, 공중에서는 여유 범위를 벗어난 만큼만 옮긴다.
        /// 이유: 플레이어 높이를 그대로 따라가면 점프할 때마다 화면이 흔들려 어지럽기 때문이다.
        /// 크게 튀어 오를 때는 화면 밖으로 나가지 않게 벗어난 만큼 따라간다.
        /// </summary>
        private void UpdateAnchorY()
        {
            float y = target.position.y;
            anchorY = player == null || player.IsGrounded
                ? y
                : Mathf.Clamp(anchorY, y - airUpMargin, y + airDownMargin);
        }
        #endregion

        #region SnapToTarget - 대상 위치로 즉시 이동
        /// <summary>
        /// 천천히 따라가지 않고 바로 대상 위치로 옮긴다.
        /// 시작할 때 SetTarget이, 리스폰할 때 PlayerController2D.Respawned 이벤트가 호출한다.
        /// 이유: 리스폰은 순간이동이라 부드럽게 따라가면 화면이 맵을 길게 훑는다. 남은 속도도 0으로 지워 옮긴 뒤 밀리지 않게 한다.
        /// </summary>
        public void SnapToTarget()
        {
            if (target == null) return;
            if (cam == null) cam = GetComponent<Camera>();

            currentLookAhead = player != null ? player.FacingDirection * lookAhead : 0f;
            velX = velY = lookAheadVel = 0f;
            anchorY = target.position.y;
            Vector2 p = Clamp(new Vector2(target.position.x + currentLookAhead, anchorY) + offset);
            transform.position = new Vector3(p.x, p.y, transform.position.z);
        }
        #endregion

        #region Clamp - 맵 경계 안으로 제한
        /// <summary>
        /// 카메라가 맵 밖을 보여주지 않도록 위치를 worldBounds 안으로 제한한다.
        /// LateUpdate와 SnapToTarget이 쓴다. 맵이 화면보다 작으면 맵 가운데에 맞춘다.
        /// 이유: 카메라 위치는 화면 중심이므로 화면 절반 크기만큼 안쪽으로 제한해야 맵 밖이 보이지 않는다.
        /// </summary>
        private Vector2 Clamp(Vector2 p)
        {
            if (!clampToBounds) return p;

            float halfH = HalfHeight;
            float halfW = halfH * cam.aspect;

            p.x = worldBounds.width > halfW * 2f
                ? Mathf.Clamp(p.x, worldBounds.xMin + halfW, worldBounds.xMax - halfW)
                : worldBounds.center.x;
            p.y = worldBounds.height > halfH * 2f
                ? Mathf.Clamp(p.y, worldBounds.yMin + halfH, worldBounds.yMax - halfH)
                : worldBounds.center.y;
            return p;
        }
        #endregion

        #region HalfHeight - 화면 절반 높이
        /// <summary>
        /// 플레이어가 있는 깊이에서 화면에 보이는 높이의 절반(유닛). Clamp가 맵 경계를 계산할 때 읽는다.
        /// 원근 카메라(마을)는 멀수록 넓게 보여서 orthographicSize를 쓸 수 없다. 거리와 시야각으로 직각삼각형을 그려 tan으로 구한다.
        /// 전투 씬처럼 원근이 없는 카메라는 전과 똑같이 orthographicSize를 쓴다.
        /// </summary>
        private float HalfHeight
        {
            get
            {
                if (cam.orthographic || target == null) return cam.orthographicSize;
                float distance = Mathf.Abs(target.position.z - transform.position.z); // 카메라에서 플레이어까지 깊이
                return distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            }
        }
        #endregion

        #region OnDrawGizmosSelected - 맵 범위 표시
        /// <summary>
        /// 카메라를 선택했을 때 Scene 뷰에 맵 범위를 노란 선으로 그린다. 범위를 눈으로 맞추기 위한 에디터용 표시다.
        /// 이유: 숫자만 보고 맞추기 어려운 범위를 눈으로 확인하기 위해서이며, 게임 화면에는 나오지 않는다.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(worldBounds.center, worldBounds.size);
        }
        #endregion
    }
}
