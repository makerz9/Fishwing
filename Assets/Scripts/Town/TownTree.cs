using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 마을의 오렌지 나무. 때리거나 F로 흔들면 휘청이며(TownWobble) 오렌지(TownFruit)를 떨어뜨린다. 떨어진 오렌지는 낚싯대로 쳐서 날릴 수 있다.
    /// </summary>
    public class TownTree : TownWobble
    {
        [Header("열매")]
        [SerializeField] private Sprite fruit; // 오렌지 그림. 비우면 흔들리기만 한다
        [SerializeField] private Material fruitMaterial; // 오렌지의 재질. 플레이어와 같은 것을 써야 밝기가 같다
        [Tooltip("한 번 흔들 때 떨어지는 수")]
        [SerializeField, Min(0)] private int perShake = 2;
        [Tooltip("다시 떨어뜨릴 때까지 시간(초)")]
        [SerializeField, Min(0f)] private float dropGap = 0.6f; // 연속 공격 한 번에 오렌지가 쏟아지지 않게

        private float nextDrop; // 이 시각(게임 시간, 초)부터 다시 떨어뜨린다

        #region Shake - 흔들고 떨어뜨리기
        /// <summary>
        /// 나무를 흔들고, 때가 됐으면 잎이 보이는 높이에서 오렌지를 떨어뜨린다. 맞거나(OnHit) F를 누르면(Use) 호출된다.
        /// 나무의 실제 자리가 아니라 맞는 자리(Area)에서 떨어뜨리는 이유: 오렌지는 플레이어와 같은 깊이(z = 0)에 있어야 땅에 닿고 때릴 수 있다. 맞는 자리는 화면에 보이는 나무와 겹쳐 있다.
        /// </summary>
        protected override void Shake(float strength)
        {
            base.Shake(strength);
            if (fruit == null || Time.time < nextDrop) return;
            nextDrop = Time.time + dropGap;
            Bounds leaves = Area.GetComponent<BoxCollider2D>().bounds; // 화면에 보이는 나무
            for (int i = 0; i < perShake; i++)
            {
                var from = new Vector2(Random.Range(leaves.min.x, leaves.max.x), Mathf.Lerp(leaves.min.y, leaves.max.y, Random.Range(0.5f, 0.75f))); // 줄기가 아니라 잎에서
                TownFruit.Drop(fruit, fruitMaterial, from, new Vector2(Random.Range(-1.5f, 1.5f), 1f));
            }
        }
        #endregion
    }
}
