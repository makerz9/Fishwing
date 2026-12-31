using Fishwing.Combat;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 나무에서 떨어진 오렌지. 땅에서 튕기고 구르며, 낚싯대로 치면 날아간다. 한동안 건드리지 않으면 작아지며 사라진다.
    /// TownTree가 Drop으로 만든다. 프리팹이 없는 이유: 그림 하나와 원 충돌체뿐이라 코드로 만드는 편이 간단하다.
    /// 허수아비(HitDummy)를 쓰지 않는 이유: 그쪽은 맞은 뒤 처음 자리로 돌아오는데, 오렌지는 나무 위로 돌아가면 안 된다.
    /// </summary>
    public class TownFruit : MonoBehaviour, IHittable
    {
        private const int Sorting = 7; // 그리는 순서. 부서진 조각(BonePiece)과 같다
        private const float Life = 8f; // 마지막으로 맞은 뒤 사라질 때까지 시간(초)
        private const float ShrinkTime = 0.4f; // 작아지며 사라지는 시간(초)
        private const float HitGap = 0.2f; // 한 번 휘둘렀는데 여러 번 맞지 않게 하는 시간(초)
        private const float Gravity = 2.5f; // 떨어지는 빠르기. 기본 중력의 배수
        private const float Bounce = 0.45f; // 튕길 때 남는 속도 비율
        private const float SpinPerSpeed = 40f; // 맞은 속도 1당 도는 속도(도/초)
        private const float GroundNormal = 0.6f; // 닿은 면이 이보다 위를 보면 땅으로 친다

        private static PhysicsMaterial2D rubber; // 잘 튕기는 재질. 모든 오렌지가 같이 쓴다

        private Rigidbody2D body; // 떨어지고 구르는 물리
        private float sinceHit; // 마지막으로 맞은 뒤(처음에는 떨어진 뒤) 지난 시간(초)

        public int LaunchHits { get; private set; } // 땅에 닿기 전까지 맞은 횟수. 공중콤보 보너스를 정한다(IHittable)

        #region Drop - 떨어뜨리기
        /// <summary>
        /// from 자리에서 velocity 속도로 시작하는 오렌지를 만든다. TownTree.Shake가 호출한다.
        /// 플레이어와 부딪히지 않게 하는 이유: 발에 걸리면 걷다가 멈추거나 오렌지를 밟고 올라선다. 때리기는 충돌이 아니라 WeightHitter가 직접 찾으므로 그대로 맞는다.
        /// </summary>
        public static void Drop(Sprite image, Material material, Vector2 from, Vector2 velocity)
        {
            if (rubber == null) rubber = new PhysicsMaterial2D("Fruit") { bounciness = Bounce, friction = 0.4f };
            var fruit = new GameObject("TownFruit").AddComponent<TownFruit>();
            fruit.transform.position = from;
            var sprite = fruit.gameObject.AddComponent<SpriteRenderer>(); // 오렌지 그림
            sprite.sprite = image;
            sprite.sharedMaterial = material;
            sprite.sortingOrder = Sorting;
            var circle = fruit.gameObject.AddComponent<CircleCollider2D>(); // 땅에 닿는 원
            circle.radius = image.bounds.extents.x * 0.9f;
            circle.sharedMaterial = rubber;
            fruit.body = fruit.gameObject.AddComponent<Rigidbody2D>();
            fruit.body.gravityScale = Gravity;
            fruit.body.linearVelocity = velocity;
            fruit.body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 세게 맞으면 한 번에 바닥을 뚫을 만큼 빠르다
            var player = FindAnyObjectByType<PlayerController2D>(); // 씬에 하나뿐인 플레이어
            if (player != null) Physics2D.IgnoreCollision(circle, player.GetComponent<Collider2D>());
        }
        #endregion

        #region Update - 사라지기
        /// <summary>
        /// 시간이 지나면 작아지다 없어진다. Unity가 매 프레임 호출한다. 맞으면 시간이 다시 0부터라 계속 가지고 놀 수 있다.
        /// </summary>
        private void Update()
        {
            sinceHit += Time.deltaTime;
            if (sinceHit < Life) return;
            float left = 1f - (sinceHit - Life) / ShrinkTime; // 남은 크기(1~0)
            if (left <= 0f) Destroy(gameObject);
            else transform.localScale = Vector3.one * left;
        }
        #endregion

        #region TryHit - 맞기
        /// <summary>
        /// 때린 방향으로 날아간다. WeightHitter가 호출하며, 방금 맞았거나 사라지는 중이면 false를 돌려준다. 체력이 없어서 damage는 쓰지 않는다.
        /// </summary>
        public bool TryHit(Vector2 launch, float damage)
        {
            if (sinceHit < HitGap || sinceHit >= Life) return false;
            sinceHit = 0f;
            LaunchHits++;
            body.linearVelocity = launch;
            body.angularVelocity = -launch.x * SpinPerSpeed;
            return true;
        }
        #endregion

        #region OnCollisionEnter2D - 땅에 닿기
        /// <summary>
        /// 위를 보는 면에 닿으면 공중콤보를 끝낸다. 다른 충돌체에 막 닿았을 때 Unity가 호출한다(HitDummy와 같은 규칙).
        /// </summary>
        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.GetContact(0).normal.y > GroundNormal) LaunchHits = 0;
        }
        #endregion
    }
}
