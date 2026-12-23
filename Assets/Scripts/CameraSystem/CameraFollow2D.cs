using Fishwing.Player;
using UnityEngine;

namespace Fishwing.CameraSystem
{
    /// <summary>
    /// 플레이어를 천천히 따라가는 2D 카메라. 맵 경계(worldBounds) 밖은 보여주지 않는다.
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
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
        [Tooltip("클수록 천천히 따라간다 (초)")]
        [SerializeField] private Vector2 smoothTime = new Vector2(0.175f, 0.225f);
        [Tooltip("바라보는 방향으로 조금 더 앞을 보여준다")]
        [SerializeField] private float lookAhead = 1.5f;
        [SerializeField] private float lookAheadSmoothTime = 0.3f;

        [Header("상하 스크롤 완화")]
        [Tooltip("공중에서 기준 높이보다 이만큼(유닛) 넘게 올라가야 위로 따라간다. 최대 점프 높이(3.2)보다 커야 한다")]
        [SerializeField] private float airUpMargin = 3.6f;
        [Tooltip("공중에서 기준 높이보다 이만큼(유닛) 넘게 내려가면 아래로 따라간다")]
        [SerializeField] private float airDownMargin = 0.5f;

        [Header("맵 경계")]
        [SerializeField] private bool clampToBounds = true;
        [SerializeField] private Rect worldBounds = new Rect(-19.2f, -6f, 38.4f, 21.6f);

        private Camera cam;
        private PlayerController2D player;
        private float velX;
        private float velY;
        private float anchorY;
        private float currentLookAhead;
        private float lookAheadVel;

        public Rect WorldBounds
        {
            get => worldBounds;
            set => worldBounds = value;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            SetTarget(target);
        }

        private void OnDestroy()
        {
            if (player != null) player.Respawned -= SnapToTarget;
        }

        public void SetTarget(Transform newTarget)
        {
            if (player != null) player.Respawned -= SnapToTarget;

            target = newTarget;
            player = target != null ? target.GetComponent<PlayerController2D>() : null;
            if (player != null) player.Respawned += SnapToTarget;

            SnapToTarget();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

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
        }

        /// <summary>땅에서는 발 디딘 높이로, 공중에서는 여유 범위를 벗어난 만큼만 기준 높이를 옮긴다.</summary>
        private void UpdateAnchorY()
        {
            float y = target.position.y;
            anchorY = player == null || player.IsGrounded
                ? y
                : Mathf.Clamp(anchorY, y - airUpMargin, y + airDownMargin);
        }

        /// <summary>천천히 따라가지 않고 바로 대상 위치로 옮긴다 (시작, 리스폰).</summary>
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

        private Vector2 Clamp(Vector2 p)
        {
            if (!clampToBounds) return p;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;

            p.x = worldBounds.width > halfW * 2f
                ? Mathf.Clamp(p.x, worldBounds.xMin + halfW, worldBounds.xMax - halfW)
                : worldBounds.center.x;
            p.y = worldBounds.height > halfH * 2f
                ? Mathf.Clamp(p.y, worldBounds.yMin + halfH, worldBounds.yMax - halfH)
                : worldBounds.center.y;
            return p;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(worldBounds.center, worldBounds.size);
        }
    }
}
