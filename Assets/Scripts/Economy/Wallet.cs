using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.GameFlow;
using UnityEngine;

namespace Fishwing.Economy
{
    /// <summary>
    /// 플레이어의 지갑. 재화(골드)를 센다. 화면에는 GameHud가 왼쪽 위에 보여 준다.
    /// 물고기를 팔면 7.5처럼 소수로 들어올 수 있어서 안에서는 소수까지 세고(money), 밖에는 정수(Gold)로만 보여 준다.
    /// - 버는 곳: 적(EnemyBase)이 쓰러질 때 EarnFromKill, C로 든 물고기를 팔 때(FishSeller) Earn.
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

        private float money; // 소수까지 센 골드. 7.5를 두 번 받으면 15가 되게. Earn과 TrySpend로만 바뀐다

        public int Gold => Mathf.FloorToInt(money + 0.001f); // 보여 주고 쓸 수 있는 골드(정수). 0.001은 소수 계산 오차로 1이 모자라 보이지 않게

        #region Awake - 시작 골드
        /// <summary>
        /// 시작 골드를 넣는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake() => money = startGold;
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
        /// 골드를 더하고, 게임오버 화면의 "번 골드"(RunRecord)에도 적는다. 소수도 받는다. EarnFromKill과 FishSeller가 호출한다.
        /// 기록에는 정수가 오른 만큼만 적는 이유: 소수를 그대로 적으면 게임오버 화면이 반올림해서 플레이 화면의 숫자와 1 차이가 날 수 있다.
        /// </summary>
        public void Earn(float amount)
        {
            int before = Gold; // 받기 전에 보이던 골드
            money += Mathf.Max(0f, amount); // 음수로 불러 돈이 줄어들지 않게
            RunRecord.AddExtra("번 골드", Gold - before);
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
            money -= amount;
            return true;
        }
        #endregion
    }
}
