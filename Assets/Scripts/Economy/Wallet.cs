using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.GameFlow;
using UnityEngine;

namespace Fishwing.Economy
{
    /// <summary>
    /// 플레이어의 지갑. 재화(골드)를 센다. 화면에는 GameHud가 왼쪽 위에 보여 준다.
    /// - 버는 곳: 적(EnemyBase)이 쓰러질 때 EarnFromKill, 판매대(SellStand)에서 물고기를 팔 때 Earn.
    /// - 쓰는 곳: 상점(Shop)이 TrySpend로 쓴다. 상점은 지금 빼 두어서(#55) 골드는 모이기만 한다.
    /// 플레이어에 붙인다. 없으면 PlayerCharacter가 시작할 때 붙인다. 씬을 다시 시작하면 처음 골드로 돌아간다.
    /// </summary>
    [DisallowMultipleComponent] // 지갑이 둘이면 번 돈과 쓰는 돈이 따로 논다
    public class Wallet : MonoBehaviour
    {
        [Tooltip("시작할 때 가진 골드")]
        [SerializeField, Min(0)] private int startGold = 0; // 상점을 바로 시험하고 싶으면 올린다
        [Tooltip("적을 쓰러뜨렸을 때 받는 골드 = 물고기 표의 Cost x 이 값(올림). 0.5면 같은 물고기 두 마리 값으로 하나를 산다")]
        [SerializeField, Range(0f, 2f)] private float killRatio = 0.5f; // 물고기마다 보상을 따로 적지 않고 표의 가격 하나로 정하려고

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f); // 골드 글자 색

        public int Gold { get; private set; } // 지금 가진 골드. Earn과 TrySpend로만 바뀐다

        #region Awake - 시작 골드
        /// <summary>
        /// 시작 골드를 넣는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake() => Gold = startGold;
        #endregion

        #region EarnFromKill - 적을 쓰러뜨린 보상
        /// <summary>
        /// 쓰러진 물고기의 가격(Cost)에 비례한 골드를 받고, 그 자리에 "+5 골드"를 띄운다. EnemyBase가 쓰러질 때 호출한다.
        /// 올림(CeilToInt)하는 이유: 싼 물고기도 적어도 1골드는 준다. 데이터가 없는 물고기는 가격을 몰라서 주지 않는다.
        /// </summary>
        public void EarnFromKill(FishWeaponData fish, Vector2 position)
        {
            int reward = fish != null ? Mathf.CeilToInt(fish.Cost * killRatio) : 0; // 이번에 받을 골드
            if (reward <= 0) return;
            Earn(reward);
            DamageNumbers.ShowText(position, $"+{reward} 골드", GoldColor);
        }
        #endregion

        #region Earn - 골드 받기
        /// <summary>
        /// 골드를 더하고, 게임오버 화면의 "번 골드"(RunRecord)에도 적는다. EarnFromKill과 판매대(SellStand)가 호출한다.
        /// </summary>
        public void Earn(int amount)
        {
            amount = Mathf.Max(0, amount); // 음수로 불러 돈이 줄어들지 않게
            Gold += amount;
            RunRecord.AddExtra("번 골드", amount);
        }
        #endregion

        #region TrySpend - 골드 쓰기
        /// <summary>
        /// 골드가 충분하면 쓰고 true, 모자라면 그대로 두고 false를 돌려준다. 상점(Shop)이 물건을 줄 때 호출한다.
        /// 이유: 확인과 쓰기를 한 함수에서 해야 골드가 음수가 되는 일이 없다(PlayerCharacter.TrySpendSP와 같은 방식).
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            Gold -= amount;
            return true;
        }
        #endregion
    }
}
