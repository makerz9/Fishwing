using System.Collections.Generic;
using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 몬스터 스폰매니저. Inspector의 monsters 목록에 넣은 물고기 중 하나를 8~10초마다 확률에 따라 골라 만든다.
    /// 물고기마다 프리팹과 스폰 확률을 따로 정한다. 물고기 프리팹은 Assets/Prefabs/Enemies에 7종이 있다.
    /// 나오는 곳은 이 오브젝트의 높이에서 가로 spawnRangeX 안의 아무 곳이다. Scene 뷰에서 선택하면 선으로 보인다.
    /// 특정 물고기를 잡는 미션이면 MissionTracker가 Favor로 그 물고기를 부탁하고, 오래 안 나왔을 때 대신 내보낸다.
    /// 태어난 뒤의 행동은 몬스터 스크립트(LeapingFishEnemy)가 맡는다.
    /// </summary>
    public class SpawnManager : MonoBehaviour
    {
        /// <summary>목록 한 줄: 어떤 물고기가 얼마나 자주 나오는지. Serializable을 붙여야 Inspector에 펼쳐진다</summary>
        [System.Serializable]
        private class MonsterEntry
        {
            [Tooltip("만들 물고기 프리팹")]
            public GameObject prefab; // 종류를 코드에 적지 않고 끼워 넣어 바꾸려고
            [Tooltip("스폰 확률(%). 모두 더해 100이 아니면 비율로 나눈다. 0이면 나오지 않는다")]
            [Range(0f, 100f)] public float chance = 10f; // 물고기마다 따로 정한다
        }

        [Header("무엇을")]
        [Tooltip("나올 물고기 목록. +를 눌러 줄을 더하고 프리팹과 확률을 정한다")]
        [SerializeField] private List<MonsterEntry> monsters = new List<MonsterEntry>(); // 프리팹과 확률을 한 줄에 묶어야 순서가 어긋나지 않는다

        [Tooltip("미션 물고기가 이 수만큼 잇달아 안 나오면 다음에는 꼭 나온다. 특정 물고기를 잡는 미션에서만 쓴다")]
        [SerializeField, Min(0)] private int favorAfter = 4; // 귀상어는 확률이 10%라 운이 나쁘면 몇 분씩 안 나온다. 4면 적어도 다섯 마리에 하나는 나온다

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
        private readonly List<GameObject> favored = new List<GameObject>(); // 미션이 부탁한 물고기의 프리팹. 비어 있으면 확률대로만 나온다
        private int sinceFavored; // 미션 물고기가 안 나온 채로 만든 수
        private float timeLeft; // 다음 몬스터까지 남은 시간(초)

        #region Start - 첫 몬스터 준비
        /// <summary>
        /// 목록에 나올 수 있는 물고기가 있는지 확인하고 첫 몬스터가 나올 때를 정한다. Unity가 첫 프레임 전에 한 번 호출한다.
        /// 이유: 목록이 비어 있거나 확률이 모두 0이면 아무 일도 없이 조용해서 원인을 찾기 어렵다. 경고를 한 번 남기고 스스로 꺼진다.
        /// </summary>
        private void Start()
        {
            if (PickMonster() == null)
            {
                Debug.LogWarning("SpawnManager의 Monsters에 나올 물고기가 없습니다. Inspector에서 프리팹을 넣고 확률을 0보다 크게 해 주세요.", this);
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
            alive.RemoveAll(m => m == null || !m.activeSelf); // 죽어서 Destroy된 몬스터는 null로 보인다. 쟁여둔 물고기(꺼진 오브젝트)도 빼야 쟁여둔 만큼 적이 덜 나오지 않는다
            if (maxAlive > 0 && alive.Count >= maxAlive) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft > 0f) return;
            Spawn();
            timeLeft = NextInterval();
        }
        #endregion

        #region Favor / PickNext - 미션 물고기 챙기기
        /// <summary>
        /// fish를 적어도 favorAfter + 1마리에 하나는 나오게 한다. 특정 물고기를 잡는 미션이면 MissionTracker.Attach가 전투를 시작할 때 한 번 호출한다.
        /// 목록(monsters)에서 같은 표를 쓰는 프리팹을 찾는 이유: 미션 에셋이 프리팹을 따로 알지 않아도 된다. 확률이 0인 물고기도 목록에만 있으면 나온다.
        /// 확률을 직접 올리지 않는 이유: 확률은 아무리 올려도 안 나오는 판이 생긴다. 세어서 내보내면 반드시 나온다.
        /// </summary>
        public void Favor(FishWeaponData[] fish)
        {
            favored.Clear();
            foreach (var m in monsters)
            {
                EnemyBase enemy = m.prefab != null ? m.prefab.GetComponent<EnemyBase>() : null; // 이 프리팹이 어떤 물고기인지 읽을 곳
                if (enemy != null && enemy.WeaponData != null && System.Array.IndexOf(fish, enemy.WeaponData) >= 0) favored.Add(m.prefab);
            }
        }

        /// <summary>
        /// 이번에 나올 물고기를 정한다. 보통은 확률대로(PickMonster)이고, 미션 물고기가 favorAfter마리 동안 안 나왔으면 그 물고기로 바꾼다. Spawn이 호출한다.
        /// </summary>
        private GameObject PickNext()
        {
            GameObject picked = PickMonster(); // 확률대로 고른 물고기
            if (favored.Count == 0) return picked;
            if (!favored.Contains(picked) && sinceFavored >= favorAfter) picked = favored[Random.Range(0, favored.Count)];
            sinceFavored = favored.Contains(picked) ? 0 : sinceFavored + 1;
            return picked;
        }
        #endregion

        #region Spawn - 몬스터 하나 만들기
        /// <summary>
        /// PickNext가 고른 물고기를 범위 안 아무 곳에 하나 만들고 alive에 적어 둔다. Update가 호출한다.
        /// 이유: 여기서는 위치만 정한다. 헤엄칠 깊이나 체력은 몬스터가 스스로 정해야(LeapingFishEnemy.Start) 어떤 몬스터를 넣어도 돌아간다.
        /// </summary>
        private void Spawn()
        {
            GameObject prefab = PickNext(); // 이번에 나올 물고기
            if (prefab == null) return; // 플레이 중에 목록을 비우거나 확률을 모두 0으로 바꾼 경우
            Vector3 position = transform.position + Vector3.right * Random.Range(spawnRangeX.x, spawnRangeX.y); // 나올 자리
            alive.Add(Instantiate(prefab, position, Quaternion.identity));
        }
        #endregion

        #region PickMonster - 확률대로 고르기
        /// <summary>
        /// 목록에서 확률에 따라 프리팹 하나를 고른다. 나올 수 있는 것이 없으면 null. Start가 목록을 확인할 때, PickNext가 만들 물고기를 정할 때 호출한다.
        /// 방법: 확률만큼 긴 막대를 한 줄로 이어 붙이고, 전체 길이 안에서 아무 점이나 찍어 그 점이 놓인 막대의 물고기를 고른다.
        /// 이유: 전체 합 안에서 뽑으므로 합이 100이 아니어도 돌아간다. 한 마리의 확률만 바꿀 때 나머지를 다시 맞추지 않아도 된다.
        /// </summary>
        private GameObject PickMonster()
        {
            float total = 0f; // 나올 수 있는 물고기의 확률 합 = 막대 전체 길이
            foreach (var m in monsters)
                if (CanSpawn(m)) total += m.chance;

            float point = Random.Range(0f, total); // 막대 위에 찍은 점
            GameObject picked = null; // 지금까지 지나온 마지막 물고기. 점이 맨 끝에 찍혀도 빈손이 되지 않게 기억한다
            foreach (var m in monsters)
            {
                if (!CanSpawn(m)) continue;
                picked = m.prefab;
                point -= m.chance; // 막대 하나를 지나간다
                if (point < 0f) break; // 이 막대 안에 점이 있었다
            }
            return picked;
        }

        /// <summary>
        /// 이 줄의 물고기가 나올 수 있는지. PickMonster가 합을 구할 때와 고를 때 같은 기준을 쓰려고 호출한다.
        /// </summary>
        private static bool CanSpawn(MonsterEntry m) => m.prefab != null && m.chance > 0f;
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
