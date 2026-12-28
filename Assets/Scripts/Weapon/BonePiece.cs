using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 부서진 물고기가 남긴 뼈 조각 하나. 튀어 올랐다가 떨어져 바닥에 눕고, 시간이 지나면 흐려지며 사라진다.
    /// BoneScatter가 만들고 Launch로 시작시킨다. 프리팹 없이 코드로 만들고, 조각마다 그림만 다르다.
    /// Rigidbody2D와 충돌체를 쓰지 않고 직접 움직인다. 이유: 이 프로젝트는 모두 Default 레이어라서, 충돌체가 있으면 플레이어가 뼈에 걸리고 찌와 물고기도 막힌다. 땅만 CircleCast로 찾으면 다른 것에 영향을 주지 않는다.
    /// </summary>
    public class BonePiece : MonoBehaviour
    {
        private const int Sorting = 4; // 그리는 순서. 땅(0) 앞, 물 밖의 적(6) 뒤라서 싸움을 가리지 않는다
        private const float Bounce = 0.35f; // 바닥에서 튕길 때 남는 속도 비율. 한두 번 작게 튀고 멈춘다
        private const float Slide = 0.5f; // 바닥에 닿을 때 남는 옆 속도 비율
        private const float RestSpeed = 1.2f; // 튕긴 뒤 위로 오르는 속도가 이보다 느리면 멈춘 것으로 본다(유닛/초)
        private const float LieSpeed = 540f; // 땅에 닿은 뒤 눕는 빠르기(도/초)
        private const float FadeTime = 1f; // 흐려지는 시간(초)
        private const float Thickness = 0.35f; // 땅에 닿는 원의 반지름이 그림 높이의 몇 배인지. 0.5면 가시 끝까지라 떠 보여서 조금 묻히게 한다

        private static readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 땅 찾기 결과 재사용 배열. 모든 조각이 같이 쓴다

        private SpriteRenderer sprite; // 뼈 그림
        private Vector2 velocity; // 지금 속도(유닛/초)
        private float spin; // 도는 속도(도/초)
        private float gravity; // 떨어지는 가속도
        private float radius; // 땅에 닿는 원의 반지름(유닛)
        private float angle; // 지금 기울기(도)
        private float stayTime; // 남아 있을 시간(초). 0이면 사라지지 않는다
        private float age; // 만들어진 뒤 지난 시간(초)
        private bool landed; // 땅에 한 번이라도 닿았는지. 닿은 뒤로는 돌지 않고 눕는다
        private bool resting; // 멈췄는지. 멈추면 더는 땅을 찾지 않는다

        #region Launch - 튀어 오르기 시작
        /// <summary>
        /// 그림과 자리를 정하고 움직임을 시작한다. BoneScatter.Scatter가 조각을 만들자마자 한 번 호출한다.
        /// flip은 위아래로 뒤집을지다. 이유: 뼈 그림은 왼쪽을 보므로, 오른쪽을 보던 물고기는 반 바퀴 돌아 위아래가 거꾸로 된다. 그때 한 번 더 뒤집어야 바로 보인다.
        /// </summary>
        public void Launch(Sprite image, Material material, Vector2 position, float startAngle, float scale, bool flip, Vector2 startVelocity, float startSpin, float fall, float stay)
        {
            sprite = gameObject.AddComponent<SpriteRenderer>();
            sprite.sprite = image;
            sprite.sharedMaterial = material;
            sprite.flipY = flip;
            sprite.sortingOrder = Sorting;
            transform.localScale = new Vector3(scale, scale, 1f);
            radius = image.bounds.size.y * scale * Thickness;
            velocity = startVelocity;
            spin = startSpin;
            gravity = fall;
            stayTime = stay;
            angle = startAngle;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        }
        #endregion

        #region Update - 움직이고 사라지기
        /// <summary>
        /// 떨어지고, 돌거나 눕고, 시간이 다 되면 흐려지며 사라진다. Unity가 매 프레임 호출한다.
        /// 이유: 부서지는 순간의 멈칫(HitFeedback) 동안은 deltaTime이 0이라 조각도 같이 멈췄다가 튄다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (!resting) Move(dt);
            if (landed)
            {
                float flat = Mathf.Round(angle / 180f) * 180f; // 가장 가까운 누운 각도. 서 있는 채로 멈추면 떠 보인다
                angle = Mathf.MoveTowards(angle, flat, LieSpeed * dt);
            }
            else angle += spin * dt;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            age += dt;
            if (stayTime <= 0f || age < stayTime) return;
            float left = 1f - (age - stayTime) / FadeTime; // 남은 진하기(1~0)
            if (left <= 0f) Destroy(gameObject);
            else sprite.color = new Color(1f, 1f, 1f, left);
        }
        #endregion

        #region Move - 떨어지고 튕기기
        /// <summary>
        /// 중력을 더해 움직이고, 가는 길에 땅이나 벽이 있으면 그 앞에서 튕긴다. Update가 멈추기 전까지 호출한다.
        /// 지금 자리만 보지 않고 길을 훑는(CircleCast) 이유: 빠르게 떨어지면 한 프레임에 얇은 발판을 건너뛴다.
        /// 물고기, 플레이어, 찌는 Rigidbody2D가 있고 땅은 없어서 attachedRigidbody가 null인 것만 땅으로 본다(FishingLine과 같은 방법).
        /// </summary>
        private void Move(float dt)
        {
            velocity.y -= gravity * dt;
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
                if (hit.collider.attachedRigidbody != null || hit.distance > nearest) continue;
                if (hit.distance <= 0f && velocity.y > 0f) continue; // 바닥에 겹친 채 시작했으면 위로 빠져나가게 둔다
                nearest = hit.distance;
                normal = hit.normal;
            }
            transform.position = position + direction * nearest;
            if (normal == Vector2.zero) return; // 아무것도 닿지 않았다

            float into = Vector2.Dot(velocity, normal); // 땅으로 파고드는 속도(음수)
            Vector2 along = velocity - normal * into; // 땅을 따라 미끄러지는 속도
            velocity = along * Slide - normal * (into * Bounce);
            if (normal.y < 0.5f) return; // 벽이나 천장이면 튕기기만 한다
            landed = true;
            resting = velocity.y < RestSpeed;
        }
        #endregion
    }
}
