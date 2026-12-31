using Fishwing.Stages;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 쓰러진 물고기가 남긴 뼈 조각 하나. 튀어 올랐다가 땅에 한 번 튕기고, 그다음에는 땅을 뚫고 아래로 빠져 화면 밖으로 사라진다.
    /// BoneScatter가 만들고 Launch로 시작시킨다. 마을에서 부서진 물건의 조각(TownBreakable)도 같이 쓴다. 프리팹 없이 코드로 만들고, 조각마다 그림만 다르다.
    /// Rigidbody2D와 충돌체를 쓰지 않고 직접 움직인다. 이유: 이 프로젝트는 모두 Default 레이어라서, 충돌체가 있으면 플레이어가 뼈에 걸리고 찌와 물고기도 막힌다. 땅만 CircleCast로 찾으면 다른 것에 영향을 주지 않고, 튕긴 뒤 땅을 통과시키기도 쉽다.
    /// </summary>
    public class BonePiece : MonoBehaviour
    {
        private const int Sorting = 7; // 그리는 순서. 땅(0)과 적(6)보다 앞이라 땅을 뚫고 떨어지는 모습이 가려지지 않는다
        private const float LifeTime = 5f; // 만들어진 뒤 없앨 때까지 시간(초). 화면 아래로 다 빠지고도 남는 시간이다
        private const float Thickness = 0.35f; // 땅에 닿는 원의 반지름이 그림 높이의 몇 배인지. 0.5면 가시 끝까지라 땅에서 떨어져 튕겨 보인다

        private static readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 땅 찾기 결과 재사용 배열. 모든 조각이 같이 쓴다

        private Vector2 velocity; // 지금 속도(유닛/초)
        private float spin; // 도는 속도(도/초)
        private float gravity; // 떨어지는 가속도
        private float bounce; // 땅에 튕길 때 남는 속도 비율
        private float radius; // 땅에 닿는 원의 반지름(유닛)
        private bool bounced; // 땅에 한 번 튕겼는지. 튕긴 뒤로는 땅을 찾지 않아서 아래로 빠진다

        #region Launch - 튀어 오르기 시작
        /// <summary>
        /// 그림과 자리를 정하고 움직임을 시작한다. BoneScatter.Scatter가 조각을 만들자마자 한 번 호출한다.
        /// flip은 위아래로 뒤집을지다. 이유: 뼈 그림은 왼쪽을 보므로, 오른쪽을 보던 물고기는 반 바퀴 돌아 위아래가 거꾸로 된다. 그때 한 번 더 뒤집어야 바로 보인다.
        /// </summary>
        public void Launch(Sprite image, Material material, Vector2 position, float startAngle, float scale, bool flip, Vector2 startVelocity, float startSpin, float fall, float bounceRatio)
        {
            var sprite = gameObject.AddComponent<SpriteRenderer>(); // 뼈 그림
            sprite.sprite = image;
            sprite.sharedMaterial = material;
            sprite.flipY = flip;
            sprite.sortingOrder = Sorting;
            transform.localScale = new Vector3(scale, scale, 1f);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, startAngle));
            radius = image.bounds.size.y * scale * Thickness;
            velocity = startVelocity;
            spin = startSpin;
            gravity = fall;
            bounce = bounceRatio;
            Destroy(gameObject, LifeTime);
        }
        #endregion

        #region Update - 날아가기
        /// <summary>
        /// 중력을 더해 움직이고 돈다. 아직 튕기지 않았으면 Move로 땅을 찾으며 가고, 튕긴 뒤에는 무엇에도 막히지 않고 떨어진다. Unity가 매 프레임 호출한다.
        /// 이유: 때린 순간의 멈칫(HitFeedback) 동안은 deltaTime이 0이라 조각도 같이 멈췄다가 튄다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            velocity.y -= gravity * dt;
            if (bounced) transform.position += (Vector3)(velocity * dt);
            else Move(dt);
            transform.Rotate(0f, 0f, spin * dt);
        }
        #endregion

        #region Move - 땅에 한 번 튕기기
        /// <summary>
        /// 가는 길에 땅이나 벽이 있으면 그 앞에서 튕긴다. Update가 땅에 튕기기 전까지 호출한다. 벽이나 천장은 튕긴 횟수로 세지 않는다.
        /// 지금 자리만 보지 않고 길을 훑는(CircleCast) 이유: 빠르게 떨어지면 한 프레임에 얇은 발판을 건너뛴다.
        /// 물고기, 플레이어, 찌에는 튕기지 않는다. 땅인지는 BoatFloat.IsGround가 알려 준다(FishingLine과 같은 방법).
        /// </summary>
        private void Move(float dt)
        {
            Vector2 position = transform.position;
            Vector2 step = velocity * dt; // 이번 프레임에 갈 거리
            float distance = step.magnitude;
            if (distance <= 0f) return;
            Vector2 direction = step / distance;

            int count = Physics2D.CircleCast(position, radius, direction, new ContactFilter2D(), hits, distance); // 기본 필터는 트리거(물, 맞는 판정)를 뺀다
            float nearest = distance; // 가장 가까운 땅까지 거리
            Vector2 normal = Vector2.zero; // 그 땅이 향하는 방향
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                if (!BoatFloat.IsGround(hit.collider) || hit.distance > nearest) continue;
                if (hit.distance <= 0f && velocity.y > 0f) continue; // 땅에 겹친 채 시작했으면(땅에서 파닥이던 물고기) 위로 빠져나가게 둔다
                nearest = hit.distance;
                normal = hit.normal;
            }
            transform.position = position + direction * nearest;
            if (normal == Vector2.zero) return; // 아무것도 닿지 않았다

            float into = Vector2.Dot(velocity, normal); // 땅으로 파고드는 속도(음수)
            velocity -= normal * (into * (1f + bounce)); // 파고드는 만큼 없애고 bounce만큼 반대로. 옆으로 가던 속도는 그대로다
            bounced = normal.y > 0.5f; // 위를 보는 면이면 땅이다
        }
        #endregion
    }
}
