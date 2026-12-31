using Fishwing.Enemy;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 때리면 부서지는 마을 물건(통, 나무 상자, 생선 상자). hits번 맞으면 나무 조각으로 흩어지고, returnTime초 뒤에 다시 튀어나온다.
    /// 조각은 물고기 뼈 조각(BonePiece)을 그대로 쓴다. 이유: 튀어 올랐다 땅에 한 번 튕기고 사라지는 움직임이 같다.
    /// 돈이나 아이템은 나오지 않는다. 이유: 다시 생겨나는 물건이라 보상을 주면 마을에서 끝없이 벌 수 있다.
    /// </summary>
    public class TownBreakable : TownToy
    {
        [Header("부서지기")]
        [Tooltip("몇 번 맞으면 부서지는지")]
        [SerializeField, Min(1)] private int hits = 2; // 한 번은 흔들리고 두 번째에 부서져야 때리는 맛이 난다
        [Tooltip("부서진 뒤 다시 나타날 때까지 시간(초)")]
        [SerializeField, Min(0.5f)] private float returnTime = 6f; // 마을이 텅 빈 채로 남지 않게

        [Header("조각")]
        [Tooltip("조각 그림들. 조각마다 하나를 랜덤으로 고른다")]
        [SerializeField] private Sprite[] pieces = new Sprite[0];
        [SerializeField] private Material pieceMaterial; // 조각의 재질. 플레이어와 같은 것을 써야 밝기가 같다
        [SerializeField, Min(0)] private int pieceCount = 8; // 너무 적으면 부서진 것 같지 않다
        [Tooltip("조각이 위로 튀는 속도(유닛/초) (최소, 최대)")]
        [SerializeField] private Vector2 pieceJump = new Vector2(6f, 11f); // 뼈 조각(9~12)보다 낮게. 물건이 낮아서 너무 솟으면 어색하다

        private const float ShakeTime = 0.18f; // 맞고 흔들리는 시간(초)
        private const float ShakeAngle = 7f; // 흔들리는 각도(도)
        private const float PopTime = 0.3f; // 다시 튀어나오는 시간(초)
        private const float PieceGravity = 25f, PieceBounce = 0.5f, PieceSpin = 540f; // 조각이 떨어지는 가속도, 튕길 때 남는 속도, 가장 빠르게 도는 속도(도/초)

        private Renderer[] parts; // 모델과 바닥 그림자. 부서진 동안 함께 숨긴다
        private Vector3 fullScale; // 원래 크기. 다시 튀어나올 때 여기까지 커진다
        private Quaternion rest; // 흔들리지 않을 때의 방향
        private int hitsLeft; // 부서질 때까지 남은 횟수
        private float shakeLeft; // 흔들릴 남은 시간(초)
        private float returnLeft; // 다시 나타날 때까지 남은 시간(초)
        private float popped = 1f; // 다시 튀어나온 정도(0~1). 1이면 다 나왔다

        #region Awake - 원래 모습 기억하기
        /// <summary>
        /// 맞는 자리를 만들고(TownToy) 원래 크기와 방향을 기억한다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();
            parts = GetComponentsInChildren<Renderer>();
            fullScale = transform.localScale;
            rest = transform.localRotation;
            hitsLeft = hits;
        }
        #endregion

        #region OnHit - 맞기
        /// <summary>
        /// 남은 횟수를 줄이고, 다 맞았으면 부순다. 아니면 흔들기만 한다. TownToy.TryHit이 호출한다.
        /// </summary>
        protected override void OnHit(Vector2 launch)
        {
            shakeLeft = ShakeTime;
            if (--hitsLeft <= 0) Break(launch);
        }
        #endregion

        #region Break - 부서지기
        /// <summary>
        /// 모델과 맞는 자리를 숨기고, 보이던 자리에서 조각을 때린 쪽으로 튀긴다. OnHit이 호출한다.
        /// 오브젝트를 끄지 않고 그림만 숨기는 이유: 끄면 Update가 멈춰서 다시 나타날 때를 셀 수 없다.
        /// </summary>
        private void Break(Vector2 launch)
        {
            Show(false);
            returnLeft = returnTime;
            if (pieces.Length == 0) return;
            Vector2 half = Area.GetComponent<BoxCollider2D>().size * 0.4f; // 조각이 흩어져 시작할 범위의 절반. 테두리 안쪽에서 나오게 조금 줄인다
            for (int i = 0; i < pieceCount; i++)
            {
                Vector2 from = (Vector2)Area.transform.position + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
                var velocity = new Vector2(launch.x * 0.3f + Random.Range(-3f, 3f), Random.Range(pieceJump.x, pieceJump.y)); // 때린 쪽으로 조금 쏠린다
                new GameObject("TownPiece").AddComponent<BonePiece>().Launch(pieces[Random.Range(0, pieces.Length)], pieceMaterial, from, Random.Range(0f, 360f), 1f, false, velocity, Random.Range(-PieceSpin, PieceSpin), PieceGravity, PieceBounce);
            }
        }

        /// <summary>모델, 그림자, 맞는 자리를 함께 보이거나 숨긴다. Break와 Update가 호출한다. 하나라도 빠뜨리면 빈자리에 그림자가 남거나 안 보이는 것을 때리게 된다</summary>
        private void Show(bool on)
        {
            foreach (Renderer part in parts) part.enabled = on;
            Area.gameObject.SetActive(on);
        }
        #endregion

        #region Update - 흔들림과 다시 나타나기
        /// <summary>
        /// 맞은 뒤의 흔들림을 보여 주고, 부서졌으면 때가 됐을 때 튀어나오게 한다. Unity가 매 프레임 호출한다.
        /// 커질 때 살짝 넘쳤다가 돌아오게(sin) 하는 이유: 그냥 나타나면 언제 생겼는지 모른다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (returnLeft > 0f)
            {
                returnLeft -= dt;
                if (returnLeft > 0f) return;
                hitsLeft = hits;
                popped = shakeLeft = 0f;
                Show(true);
            }
            if (popped < 1f)
            {
                popped = Mathf.Min(1f, popped + dt / PopTime);
                transform.localScale = fullScale * (popped + 0.25f * Mathf.Sin(popped * Mathf.PI));
            }
            if (shakeLeft <= 0f && transform.localRotation == rest) return;
            shakeLeft = Mathf.Max(0f, shakeLeft - dt);
            float angle = Mathf.Sin(shakeLeft * 60f) * ShakeAngle * shakeLeft / ShakeTime; // 점점 잦아드는 흔들림. 끝나면 0이라 원래 방향으로 돌아간다
            transform.localRotation = Quaternion.Euler(0f, 0f, angle) * rest;
        }
        #endregion
    }
}
