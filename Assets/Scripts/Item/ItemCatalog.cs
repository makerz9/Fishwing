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

        #region SetItems - 표에 맞추기
        /// <summary>
        /// 목록을 통째로 바꾼다. 에디터에서 CsvDataImporter가 아이템 표를 읽은 뒤에만 호출한다.
        /// </summary>
        public void SetItems(List<ItemData> all) => items = all.ToArray();
        #endregion

        #region Pick - 진열할 것 뽑기
        /// <summary>
        /// 서로 다른 아이템을 count개까지 무작위로 뽑아 돌려준다. 목록이 더 짧으면 있는 만큼만 준다. ItemShop이 마을에 올 때마다 호출한다.
        /// 뽑은 것을 앞자리와 맞바꾸며 고르는 이유: 다시 뽑아 겹치는지 확인할 필요 없이, 한 번에 겹치지 않게 뽑힌다.
        /// </summary>
        public List<ItemData> Pick(int count)
        {
            var pool = new List<ItemData>(items); // 섞을 복사본. 에셋의 순서는 그대로 둔다
            count = Mathf.Min(count, pool.Count);
            for (int i = 0; i < count; i++)
            {
                int other = Random.Range(i, pool.Count); // 아직 안 뽑힌 것 중 하나
                ItemData picked = pool[other]; // 이번에 뽑힌 것
                pool[other] = pool[i];
                pool[i] = picked;
            }
            return pool.GetRange(0, count);
        }
        #endregion
    }
}
