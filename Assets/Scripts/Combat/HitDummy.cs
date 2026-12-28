using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 맞으면 날아가는 허수아비. 스킬과 휘두르기의 손맛을 시험하는 용도이고, 괴물고기 적(#6)이 생기면 바뀐다.
    /// WeightHitter가 TryHit으로 때린다. 멈추거나 물에 빠지면 처음 자리로 돌아온다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(SpriteRenderer))]
    public class HitDummy : MonoBehaviour, IHittable
    {
        [Tooltip("맞고 나서 처음 자리로 돌아오기까지 시간(초)")]
        [SerializeField] private float returnDelay = 2.5f; // 날아간 것을 충분히 보고, 다시 때리러 갈 필요는 없게
        [Tooltip("한 번 맞은 뒤 다시 맞을 때까지 시간(초)")]
        [SerializeField] private float hitGap = 0.2f; // 한 번 휘둘렀는데 여러 번 맞지 않게. 좌우 흔들기 한 번(0.32)보다는 짧게
        [SerializeField] private Color flashColor = Color.white; // 맞은 순간의 색

        private const float GroundNormal = 0.6f; // 닿은 면이 이보다 위를 보면 땅으로 친다. 벽에 부딪친 것은 착지가 아니다
        private const float FlashTime = 0.12f; // 맞은 색이 남는 시간(초)
        private const float FallLimit = -6f; // 이 높이보다 아래로 떨어지면 바로 돌아온다(맵 바닥)
        private const float SpinPerSpeed = 40f; // 날아가는 속도 1당 도는 속도(도/초). 데굴데굴 굴러가 보이게

        private Rigidbody2D rb; // 날아가고 구르는 물리
        private SpriteRenderer sprite; // 맞은 순간 색을 바꿀 그림
        private Color baseColor; // 원래 색
        private Vector3 home; // 처음 자리
        private float sinceHit = 100f; // 마지막으로 맞은 뒤 지난 시간(초)
        private bool away; // 맞아서 자리를 떠났는지

        public int LaunchHits { get; private set; } // 땅에 닿기 전까지 맞은 횟수. 공중콤보 보너스를 정한다(IHittable)

        #region Awake - 준비
        /// <summary>
        /// 컴포넌트를 찾고 처음 자리와 색을 기억한다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 돌아올 자리를 씬에 놓인 위치로 정하면 Scene 뷰에서 옮기는 것만으로 배치를 바꿀 수 있다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            sprite = GetComponent<SpriteRenderer>();
            baseColor = sprite.color;
            home = transform.position;
        }
        #endregion

        #region Start - 플레이어와 겹치게 하기
        /// <summary>
        /// 플레이어 몸과는 부딪히지 않게 한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 부딪히면 걸어가다 허수아비를 밀거나 막혀서 때리는 거리를 재기 어렵다.
        /// </summary>
        private void Start()
        {
            var player = FindAnyObjectByType<PlayerController2D>(); // 씬에 하나뿐인 플레이어
            if (player != null) Physics2D.IgnoreCollision(GetComponent<Collider2D>(), player.GetComponent<Collider2D>());
        }
        #endregion

        #region Update - 색 되돌리기와 제자리로 돌아오기
        /// <summary>
        /// 맞은 색을 원래대로 되돌리고, 때가 되면 처음 자리로 돌려보낸다. Unity가 매 프레임 호출한다.
        /// 이유: 계속 때려 볼 수 있어야 재미를 판단할 수 있으므로 쓰러진 채로 두지 않는다.
        /// </summary>
        private void Update()
        {
            sinceHit += Time.deltaTime;
            sprite.color = Color.Lerp(flashColor, baseColor, sinceHit / FlashTime);
            if (transform.position.y < FallLimit || (away && sinceHit > returnDelay)) GoHome();
        }
        #endregion

        #region TryHit - 맞기
        /// <summary>
        /// launch 속도로 날아간다. WeightHitter가 호출하며, 방금 맞았으면 무시하고 false를 돌려준다.
        /// 체력이 없어서 damage는 쓰지 않는다. 데미지 숫자는 WeightHitter가 띄우므로 허수아비로도 배율을 시험할 수 있다.
        /// 이유: 힘을 더하지 않고 속도를 바로 정해야, 이미 날아가던 중에 맞아도 때린 방향으로 시원하게 날아간다.
        /// </summary>
        public bool TryHit(Vector2 launch, float damage)
        {
            if (sinceHit < hitGap) return false;
            sinceHit = 0f;
            away = true;
            LaunchHits++;
            rb.linearVelocity = launch;
            rb.angularVelocity = -launch.x * SpinPerSpeed;
            return true;
        }
        #endregion

        #region OnCollisionEnter2D, OnCollisionStay2D - 땅에 닿기
        /// <summary>
        /// 땅에 닿으면 공중콤보를 끝낸다. 다른 충돌체에 막 닿았을 때와 닿아 있는 동안 Unity가 호출한다.
        /// Stay에서만 속도를 보는 이유: 막 맞아 떠오르는 순간에는 아직 땅에 닿아 있어서, 그것을 착지로 보면 공중콤보가 시작되지 못한다. 새로 닿은 Enter는 튕겨 올라도 착지다.
        /// </summary>
        private void OnCollisionEnter2D(Collision2D collision) => Land(collision);
        private void OnCollisionStay2D(Collision2D collision)
        {
            if (rb.linearVelocity.y <= 0.1f) Land(collision);
        }

        /// <summary>
        /// 닿은 면이 위를 보는 땅이면 맞은 횟수를 0으로 되돌린다. 위의 두 함수가 호출한다.
        /// </summary>
        private void Land(Collision2D collision)
        {
            if (collision.GetContact(0).normal.y > GroundNormal) LaunchHits = 0;
        }
        #endregion

        #region GoHome - 처음 자리로
        /// <summary>
        /// 처음 자리에 똑바로 세우고 움직임을 멈춘다. Update가 호출한다.
        /// 이유: rb와 transform을 둘 다 옮겨야 다음 물리 계산 전에 옛 위치가 한 번 그려지지 않는다.
        /// </summary>
        private void GoHome()
        {
            away = false;
            LaunchHits = 0;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = home;
            rb.rotation = 0f;
            transform.SetPositionAndRotation(home, Quaternion.identity);
        }
        #endregion
    }
}
