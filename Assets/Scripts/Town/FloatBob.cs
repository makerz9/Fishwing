using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 물에 뜬 물건을 불규칙하게 둥둥 떠다니게 한다. 마을 부두의 Boat와 바다의 Buoy, 해 지도(SeaWorld)의 배와 구름에 붙어 있다.
    /// 처음 놓인 자리를 기준으로 위아래로 오르내리고, 좌우로 기울고, 조금씩 밀린다. 충돌체가 없는 배경 모델에만 쓴다.
    /// 애니메이션 클립으로 만들지 않은 이유: 클립은 몇 초마다 똑같이 반복돼서 파도에 흔들리는 것처럼 보이지 않는다.
    /// </summary>
    public class FloatBob : MonoBehaviour
    {
        [Tooltip("위아래로 움직이는 거리(유닛)")]
        [SerializeField, Min(0f)] private float height = 0.22f; // 배 밑이 물 위로 드러나지 않을 만큼만
        [Tooltip("기울어지는 각도(도)")]
        [SerializeField, Min(0f)] private float tilt = 2.6f; // 긴 배는 조금만 기울어도 양 끝이 많이 움직인다
        [Tooltip("좌우로 밀리는 거리(유닛)")]
        [SerializeField, Min(0f)] private float drift = 0.15f; // 부두에 묶여 있으니 살짝만
        [Tooltip("흔들리는 빠르기. 클수록 파도가 급하다")]
        [SerializeField, Min(0f)] private float speed = 0.6f; // 큰 배는 느리게, 작은 부표는 빠르게

        [Tooltip("켜면 게임이 멈춰도 움직인다. 해 지도는 게임을 멈춘 채 열려서 켜 둔다")]
        [SerializeField] private bool whilePaused; // 마을의 배는 메뉴를 열면 같이 멈춰야 해서 기본은 꺼 둔다

        private Vector3 startPosition; // 처음 놓인 자리. 여기서 벗어난 만큼만 계산해 배가 떠내려가지 않게 한다
        private Quaternion startRotation; // 처음 방향
        private float seed; // 물건마다 다른 숫자. 배와 부표가 같은 박자로 움직이지 않게 한다

        #region Awake - 처음 자리 기억하기
        /// <summary>
        /// 씬에 놓인 자리와 방향을 적어 두고, x 자리로 박자를 정한다. Unity가 씬을 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            startPosition = transform.localPosition;
            startRotation = transform.localRotation;
            seed = startPosition.x * 1.37f;
        }
        #endregion

        #region Update - 흔들기
        /// <summary>
        /// 매 프레임 높이, 기울기, 좌우 자리를 따로따로 정한다. Unity가 호출한다.
        /// 셋이 서로 다른 줄(row)의 값을 쓰는 이유: 같은 값을 쓰면 올라갈 때마다 똑같은 쪽으로 기울어 기계처럼 보인다.
        /// </summary>
        private void Update()
        {
            float time = (whilePaused ? Time.unscaledTime : Time.time) * speed; // 보통은 메뉴를 열어 게임이 멈추면 배도 멈춘다
            transform.localPosition = startPosition + new Vector3(Wave(time * 0.6f, 20f) * drift, Wave(time, 0f) * height, 0f);
            transform.localRotation = startRotation * Quaternion.Euler(0f, 0f, Wave(time * 0.85f, 10f) * tilt);
        }
        #endregion

        #region Wave - 불규칙한 물결 값
        /// <summary>
        /// 부드럽지만 반복되지 않는 값을 -1~1 근처로 돌려준다. Update가 높이, 기울기, 밀림에 한 번씩 부른다.
        /// PerlinNoise를 쓰는 이유: Random은 매번 뚝뚝 끊기고, Sin은 똑같이 반복된다. PerlinNoise는 이웃한 값끼리 이어져서 파도처럼 부드럽다.
        /// 0~1 사이 값이 나오므로 0.5를 빼서 가운데를 0으로 맞추고, 값이 가운데에 몰려 있어 2보다 크게 곱한다.
        /// </summary>
        private float Wave(float time, float row)
        {
            return Mathf.Clamp((Mathf.PerlinNoise(time, seed + row) - 0.5f) * 3f, -1f, 1f);
        }
        #endregion
    }
}
