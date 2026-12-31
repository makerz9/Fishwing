using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 밟고 싸우는 배를 물 위에 뜬 것처럼 천천히 위아래로 움직이고, 원하면 좌우로도 조금씩 떠다니게 한다.
    /// 큰 배 맵은 Ground에 하나 붙어 배 전체가 같이 오르내리고, 배 세 척 맵은 Ship_1~3에 하나씩 붙어 배마다 따로 움직이며 배 사이가 멀어졌다 가까워진다.
    /// 배 위의 소품, 그림자, 난간, 선반은 이 오브젝트의 자식이라 함께 움직인다. 새 소품을 놓을 때도 배의 자식으로 넣어야 한다.
    /// 마을의 FloatBob을 그대로 쓰지 않은 이유: FloatBob은 그림의 Transform만 옮겨서, 충돌체가 있는 배에 쓰면 플레이어가 갑판에서 미끄러지거나 파묻힌다.
    /// 여기서는 Rigidbody2D(Kinematic)의 속도로 움직인다. 플레이어(PlayerController2D), 물고기(LeapingFishEnemy)는 VelocityOf로 배의 속도를 읽고, 찌(FishingLine)는 배가 움직인 거리를 읽어 배에 실려 간다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [DefaultExecutionOrder(-100)] // 플레이어와 물고기가 이번 물리 틱의 배 속도를 읽을 수 있게 먼저 움직인다
    public class BoatFloat : MonoBehaviour
    {
        [Tooltip("위아래로 움직이는 거리(유닛). 처음 높이에서 위로 이만큼, 아래로 이만큼 움직인다")]
        [SerializeField, Range(0f, 0.6f)] private float height = 0.3f; // 배 세 척은 0.55. 0.6보다 크면 배 밑이 물 위로 드러난다
        [Tooltip("위아래로 한 번 오르내리는 시간(초). 클수록 느긋하다")]
        [SerializeField, Min(2f)] private float heightTime = 5f; // 큰 배일수록 길게 줘야 무거워 보인다. 2초보다 짧으면 배가 떨어지는 플레이어보다 빨리 내려가 발이 뜬다
        [Tooltip("좌우로 떠다니는 거리(유닛). 0이면 제자리에서 오르내리기만 한다")]
        [SerializeField, Range(0f, 1.5f)] private float drift; // 배 세 척만 1. 배 사이가 약 4.3~8로 변해 건널 때를 노려야 한다. 더 크게 하려면 배끼리 간격도 벌려야 뱃머리가 겹치지 않는다
        [Tooltip("좌우로 한 번 갔다 오는 시간(초)")]
        [SerializeField, Min(1f)] private float driftTime = 11f; // 위아래보다 느려야 물살에 떠밀리는 것처럼 보인다

        private const float FadeInTime = 2f; // 시작한 뒤 움직임이 다 커지기까지 시간(초). 처음부터 다 움직이면 첫 틱에 배가 튀어 플레이어를 쏘아 올린다

        private Rigidbody2D rb; // 배의 물리 본체. 자식 충돌체(갑판, 난간, 선반)가 모두 여기에 묶여 같이 움직인다
        private Vector2 startPosition; // 처음 놓인 자리. 늘 여기서 벗어난 만큼만 계산해 배가 떠내려가지 않게 한다
        private float seed; // 배마다 다른 숫자. 세 척이 같은 박자로 움직이지 않게 한다
        private float time; // 움직이기 시작한 뒤 지난 시간(초)

        #region Awake - 처음 자리와 물리 준비
        /// <summary>
        /// 처음 자리를 적어 두고 Rigidbody2D를 코드로만 움직이는 방식(Kinematic)으로 맞춘다. StageLoader가 맵을 만들 때 Unity가 한 번 호출한다.
        /// 보간(Interpolate)을 켜는 이유: 물리는 1초에 50번만 돌아서 그대로 그리면 배가 뚝뚝 끊긴다. 플레이어도 보간을 쓰므로 둘이 어긋나 떨리지도 않는다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            startPosition = transform.position;
            seed = startPosition.x * 1.37f;
        }
        #endregion

        #region FixedUpdate - 배 움직이기
        /// <summary>
        /// 이번 틱이 끝날 때 있어야 할 자리를 구하고, 거기까지 가는 속도를 넣는다. Unity가 물리 틱마다 호출한다.
        /// 자리를 바로 바꾸지 않고 속도를 넣는 이유: 순간이동한 배는 위에 선 플레이어를 밀지 못하고 파고든다. 속도가 있으면 물리가 플레이어를 들어 올린다.
        /// 메뉴를 열어 게임이 멈추면 물리 틱도 멈춰서 배도 같이 멈춘다.
        /// </summary>
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            time += dt;
            float grow = Mathf.SmoothStep(0f, 1f, time / FadeInTime); // 움직임의 크기(0~1)
            var offset = new Vector2(Wave(time / driftTime, seed + 2f) * drift, Wave(time / heightTime, seed) * height); // 처음 자리에서 벗어날 거리
            rb.linearVelocity = (startPosition + offset * grow - rb.position) / dt;
        }
        #endregion

        #region Wave - 물결 값
        /// <summary>
        /// turns바퀴째의 물결 높이를 -1~1로 돌려준다. FixedUpdate가 위아래와 좌우에 한 번씩 부른다.
        /// 빠르기가 다른 Sin 두 개를 더하는 이유: 하나만 쓰면 똑같이 반복돼 기계 같다. 1.7배는 딱 나누어떨어지지 않아 매번 조금씩 다르게 오르내린다.
        /// FloatBob의 PerlinNoise를 쓰지 않은 이유: 끝에서 값이 잘려 속도가 갑자기 바뀌는데, 밟고 선 배에서는 그것이 덜컥거림으로 느껴진다. Sin은 늘 부드럽고 -1~1을 넘지 않아 배 사이 간격도 정확히 지킬 수 있다.
        /// </summary>
        private static float Wave(float turns, float phase)
        {
            float angle = turns * Mathf.PI * 2f;
            return Mathf.Sin(angle + phase) * 0.7f + Mathf.Sin(angle * 1.7f + phase * 2.3f) * 0.3f;
        }
        #endregion

        #region IsGround / VelocityOf - 배도 땅으로 알아보기
        /// <summary>
        /// 이 충돌체가 땅인지. Rigidbody2D가 없는 보통 땅이거나 움직이는 배면 true. FishingLine, LeapingFishEnemy, BonePiece가 부른다.
        /// 이유: 원래는 "Rigidbody2D가 없으면 땅"으로 구분했는데, 배는 움직이느라 Rigidbody2D가 생겼다. 구분 방법을 한곳에 두면 다음에 움직이는 땅이 늘어도 여기만 고치면 된다.
        /// </summary>
        public static bool IsGround(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody; // 이 충돌체를 움직이는 물리
            return body == null || body.TryGetComponent(out BoatFloat _);
        }

        /// <summary>
        /// 이 땅이 지금 움직이는 속도(유닛/초). 보통 땅은 0. 플레이어와 물고기가 배에 실려 가고 착지를 판정할 때 읽는다.
        /// 이유: 배가 떠오르는 동안에는 서 있기만 해도 위로 움직인다. 배의 속도를 빼고 봐야 점프한 것과 구분된다.
        /// </summary>
        public static Vector2 VelocityOf(Collider2D other)
        {
            Rigidbody2D body = other.attachedRigidbody;
            return body != null && body.TryGetComponent(out BoatFloat _) ? body.linearVelocity : Vector2.zero;
        }
        #endregion
    }
}
