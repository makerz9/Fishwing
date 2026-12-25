using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 몬스터 스폰매니저. Inspector의 monsterPrefab에 지정한 몬스터를 8~10초마다 하나씩 만든다.
    /// 다른 몬스터를 넣으면 그 몬스터가 나온다. 두 종류를 같이 내보내려면 이 오브젝트를 하나 더 두고 다른 프리팹을 넣는다.
    /// 나오는 곳은 이 오브젝트의 높이에서 가로 spawnRangeX 안의 아무 곳이다. Scene 뷰에서 선택하면 선으로 보인다.
    /// 물고기 프리팹은 Assets/Prefabs/Enemies에 7종이 있다. 태어난 뒤의 행동은 몬스터 스크립트(LeapingFishEnemy)가 맡는다.
    /// </summary>
    public class SpawnManager : MonoBehaviour
    {
        [Header("무엇을")]
        [Tooltip("만들 몬스터 프리팹. 여기에 넣은 몬스터가 나온다")]
        [SerializeField] private GameObject monsterPrefab; // 종류를 코드에 적지 않고 끼워 넣어 바꾸려고

        [Header("언제")]
        [Tooltip("다음 몬스터가 나오기까지 시간(초) (최소, 최대)")]
        [SerializeField] private Vector2 spawnInterval = new Vector2(8f, 10f); // 간격을 조금씩 흔들어 박자를 외우지 못하게
        [Tooltip("켜면 시작하자마자 한 마리가 나온다. 끄면 첫 마리도 간격만큼 기다린다")]
        [SerializeField] private bool spawnOnStart = true; // 시작하고 10초 가까이 빈 물만 보지 않게
        [Tooltip("동시에 살아 있을 수 있는 수. 다 차면 한 마리가 죽을 때까지 기다린다. 0이면 제한 없음")]
        [SerializeField, Min(0)] private int maxAlive = 5; // 잡지 않고 두면 끝없이 쌓이는 것을 막는다

        [Header("어디서")]
        [Tooltip("이 오브젝트 위치에서 가로로 벌어지는 범위(유닛) (왼쪽, 오른쪽)")]
        [SerializeField] private Vector2 spawnRangeX = new Vector2(-17f, 17f); // 맵 양옆 벽 안쪽

        private readonly List<GameObject> alive = new List<GameObject>(); // 이 매니저가 만든 살아 있는 몬스터. 수를 세는 데 쓴다
        private float timeLeft; // 다음 몬스터까지 남은 시간(초)

        #region Start - 첫 몬스터 준비
        /// <summary>
        /// 프리팹이 있는지 확인하고 첫 몬스터가 나올 때를 정한다. Unity가 첫 프레임 전에 한 번 호출한다.
        /// 이유: 칸이 비어 있으면 아무 일도 없이 조용해서 원인을 찾기 어렵다. 경고를 한 번 남기고 스스로 꺼진다.
        /// </summary>
        private void Start()
        {
            if (monsterPrefab == null)
            {
                Debug.LogWarning("SpawnManager의 Monster Prefab이 비어 있어 몬스터가 나오지 않습니다. Inspector에서 넣어 주세요.", this);
                enabled = false;
                return;
            }
            timeLeft = spawnOnStart ? 0f : NextInterval();
        }
        #endregion

        #region Update - 시간 재고 만들기
        /// <summary>
        /// 남은 시간을 줄이고 다 되면 Spawn을 부른다. Unity가 매 프레임 호출한다.
        /// 이유: 코루틴 대신 남은 시간을 직접 세면, 자리가 다 찼을 때 시계를 멈췄다가 이어 가기 쉽다.
        /// 자리가 난 순간 바로 나오지 않고 남은 시간만큼은 쉬게 된다.
        /// </summary>
        private void Update()
        {
            alive.RemoveAll(m => m == null); // 죽어서 Destroy된 몬스터는 null로 보인다
            if (maxAlive > 0 && alive.Count >= maxAlive) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft > 0f) return;
            Spawn();
            timeLeft = NextInterval();
        }
        #endregion

        #region Spawn - 몬스터 하나 만들기
        /// <summary>
        /// 범위 안 아무 곳에 monsterPrefab을 하나 만들고 alive에 적어 둔다. Update가 호출한다.
        /// 이유: 여기서는 위치만 정한다. 헤엄칠 깊이나 체력은 몬스터가 스스로 정해야(LeapingFishEnemy.Start) 어떤 몬스터를 넣어도 돌아간다.
        /// </summary>
        private void Spawn()
        {
            Vector3 position = transform.position + Vector3.right * Random.Range(spawnRangeX.x, spawnRangeX.y); // 나올 자리
            alive.Add(Instantiate(monsterPrefab, position, Quaternion.identity));
        }
        #endregion

        #region NextInterval - 다음 간격 뽑기
        /// <summary>
        /// spawnInterval 안에서 다음 간격(초)을 뽑는다. Start와 Update가 호출한다.
        /// 이유: 두 곳에서 같은 방법으로 뽑아야 첫 마리와 그다음 간격이 어긋나지 않는다.
        /// </summary>
        private float NextInterval() => Random.Range(spawnInterval.x, spawnInterval.y);
        #endregion

        #region OnDrawGizmosSelected - 나오는 범위 보여 주기
        /// <summary>
        /// 선택했을 때 Scene 뷰에 나오는 범위를 선으로 그린다. Unity 에디터가 호출하며 게임 화면에는 안 나온다.
        /// 이유: 숫자만 보고는 물속인지, 벽을 넘는지 알기 어렵다.
        /// </summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Vector3 left = transform.position + Vector3.right * spawnRangeX.x; // 범위 왼쪽 끝
            Vector3 right = transform.position + Vector3.right * spawnRangeX.y; // 범위 오른쪽 끝
            Gizmos.DrawLine(left, right);
            Gizmos.DrawWireSphere(left, 0.3f);
            Gizmos.DrawWireSphere(right, 0.3f);
        }
        #endregion
    }
}
