using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 배경 한 겹을 왼쪽으로 흘려보낸다. 배가 오른쪽으로 빠르게 달리는 것처럼 보이게 하는 연출이다.
    /// 배 맵 프리팹의 Clouds, Islands, Rocks, Waves, Sea, Water 오브젝트에 하나씩 붙어 있고, 그 자식 모델과 그림들을 옮긴다.
    /// 모든 겹의 Speed가 같아도 된다. 모델이 실제로 먼 곳(z)에 놓여 있어서, 원근 카메라(MapCamera)로 보면 먼 섬은 저절로 천천히, 가까운 바위는 빠르게 지나간다.
    /// 배가 달리는 것은 배경만 흘려서 보여 준다. 배를 진짜로 달리게 하면 플레이어, 찌, 물고기까지 모두 같이 옮겨야 한다. 배가 물 위에서 조금씩 흔들리는 것은 BoatFloat이 한다.
    /// </summary>
    public class ScrollLayer : MonoBehaviour
    {
        [Tooltip("왼쪽으로 흐르는 속도(유닛/초). 클수록 배가 빨리 달리는 것처럼 보인다. 음수면 오른쪽으로 흐른다")]
        [SerializeField] private float speed = 18f; // 배가 달리는 속도. 겹마다 따로 바꿀 수도 있다
        [Tooltip("이만큼 지나가면 처음 자리로 돌아온다(유닛). 화면에 보이는 폭보다 커야 빈 곳이 보이지 않는다. 멀리 있는 겹일수록 화면에 넓게 들어오므로 크게 준다. 바다처럼 이어 붙인 것은 한 장의 폭 x 장수로 맞춘다")]
        [SerializeField, Min(1f)] private float loopWidth = 115.2f; // 앞 물결 그림 38.4 x 3장

        private Transform[] pieces; // 옮길 자식 그림들
        private Vector3[] starts; // 각 그림의 처음 자리. 높이는 그대로 두고 x만 바꾼다
        private float moved; // 지금까지 흘러간 거리(유닛)

        #region Awake - 처음 자리 기억하기
        /// <summary>
        /// 자식 그림들과 그 처음 자리를 적어 둔다. Unity가 맵이 만들어질 때 한 번 호출한다.
        /// 이유: 매 프레임 조금씩 더해 옮기면 소수점 오차가 쌓여 바다 그림 사이에 틈이 벌어진다. 늘 처음 자리에서 다시 계산하면 틈이 생기지 않는다.
        /// </summary>
        private void Awake()
        {
            pieces = new Transform[transform.childCount];
            starts = new Vector3[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i] = transform.GetChild(i);
                starts[i] = pieces[i].localPosition;
            }
        }
        #endregion

        #region Update - 흘려보내기
        /// <summary>
        /// 흘러간 거리만큼 그림을 왼쪽으로 옮기고, 왼쪽 끝을 넘어간 그림은 오른쪽 끝에서 다시 나오게 한다. Unity가 매 프레임 호출한다.
        /// Mathf.Repeat는 값을 0~loopWidth 안에서 빙글빙글 돌린다. 절반을 더했다가 빼는 이유는 범위를 맵 가운데 기준(-절반~절반)으로 맞추려는 것이다.
        /// deltaTime을 쓰는 이유: 메뉴를 열거나 타격 순간에 게임이 멈추면 배경도 같이 멈춰야 자연스럽다.
        /// </summary>
        private void Update()
        {
            moved = Mathf.Repeat(moved + speed * Time.deltaTime, loopWidth);
            float half = loopWidth * 0.5f; // 가운데에서 끝까지 거리
            for (int i = 0; i < pieces.Length; i++)
            {
                Vector3 position = starts[i]; // 높이와 깊이는 처음 그대로
                position.x = Mathf.Repeat(starts[i].x - moved + half, loopWidth) - half;
                pieces[i].localPosition = position;
            }
        }
        #endregion
    }
}
