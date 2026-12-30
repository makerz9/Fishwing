using System.Collections.Generic;
using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Item
{
    /// <summary>
    /// 게임에 나오는 아이템 목록(Assets/02.Data/ScriptableData/Item/ItemCatalog). 상점(ItemShop)이 여기에서 진열할 것을 뽑는다.
    /// 목록은 CSV를 가져올 때 CsvDataImporter가 표에 맞춰 채운다. 이유: 표에 한 줄을 더했는데 목록에 넣는 것을 잊어 상점에 안 나오는 일이 없다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/데이터/아이템 목록", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        [Tooltip("CSV를 가져오면 표의 순서대로 자동으로 채워진다")]
        [SerializeField] private ItemData[] items = new ItemData[0]; // 직접 고쳐도 다음에 CSV를 가져오면 표대로 돌아간다

        [Header("등급별로 나올 확률")]
        [Tooltip("일반이 나올 비율. 세 값의 합이 100이 아니어도 된다")]
        [SerializeField, Min(0f)] private float commonWeight = 70f; // 카드 한 장마다 이 비율로 등급을 먼저 정한다
        [Tooltip("희귀가 나올 비율")]
        [SerializeField, Min(0f)] private float rareWeight = 25f; // 대부분의 방문에서 한 장쯤 보이게
        [Tooltip("전설이 나올 비율")]
        [SerializeField, Min(0f)] private float legendaryWeight = 5f; // 여섯 장 중에 가끔 보여야 전설답다

        #region SetItems - 표에 맞추기
        /// <summary>
        /// 목록을 통째로 바꾼다. 에디터에서 CsvDataImporter가 아이템 표를 읽은 뒤에만 호출한다.
        /// </summary>
        public void SetItems(List<ItemData> all) => items = all.ToArray();
        #endregion

        #region Pick / Weight - 등급 확률로 진열할 것 뽑기
        /// <summary>
        /// 서로 다른 아이템을 count개까지 무작위로 뽑아 돌려준다. 목록이 더 짧으면 있는 만큼만 준다. ItemShop이 마을에 올 때마다 호출한다.
        /// 아이템마다 무게(Weight)를 주고, 무게의 합 안에서 숫자를 하나 뽑아 걸린 것을 고른다. 무게가 클수록 걸리는 구간이 넓다.
        /// 뽑은 것을 남은 목록에서 빼는 이유: 다시 뽑아 겹치는지 확인할 필요 없이, 한 번에 겹치지 않게 뽑힌다.
        /// </summary>
        public List<ItemData> Pick(int count)
        {
            var pool = new List<ItemData>(items); // 아직 안 뽑힌 아이템. 에셋의 목록은 그대로 둔다
            var picked = new List<ItemData>(); // 뽑힌 아이템
            while (picked.Count < count && pool.Count > 0)
            {
                float total = 0f; // 남은 아이템의 무게 합
                foreach (ItemData item in pool) total += Weight(item, pool);
                float roll = Random.Range(0f, total); // 앞에서부터 무게를 빼 나가다 0보다 작아지는 곳이 당첨이다
                int index = 0; // 당첨된 아이템의 번호
                while (index < pool.Count - 1 && (roll -= Weight(pool[index], pool)) >= 0f) index++;
                picked.Add(pool[index]);
                pool.RemoveAt(index);
            }
            return picked;
        }

        /// <summary>
        /// 이 아이템이 뽑힐 무게. 등급의 비율을 pool에 남은 같은 등급의 수로 나눈다. Pick이 호출한다.
        /// 나누는 이유: 나누지 않으면 일반 아이템의 종류를 늘릴 때마다 희귀와 전설이 점점 안 나온다.
        /// </summary>
        private float Weight(ItemData item, List<ItemData> pool)
        {
            int same = 0; // 같은 등급의 수. 자기 자신도 센다
            foreach (ItemData other in pool)
                if (other.Tier == item.Tier) same++;
            float weight = item.Tier == ItemTier.Legendary ? legendaryWeight : item.Tier == ItemTier.Rare ? rareWeight : commonWeight;
            return weight / same;
        }
        #endregion
    }
}
