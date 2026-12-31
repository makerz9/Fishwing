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
    /// - 쓰는 곳: 서점(BookShop)이 스킬북을, 상점(ItemShop)이 아이템을 팔 때 TrySpend로 쓴다.
    /// 플레이어에 붙인다. 없으면 PlayerCharacter가 시작할 때 붙인다.
    /// 골드는 씬이 바뀌어도 이어진다(carried). 전투에서 번 돈을 마을의 서점에서 쓰려는 것이고, 저장하지 않으므로 게임을 껐다 켜거나 다시 시작하면(NewRun) 처음 골드로 돌아간다.
    /// </summary>
    [DisallowMultipleComponent] // 지갑이 둘이면 번 돈과 쓰는 돈이 따로 논다
    public class Wallet : MonoBehaviour
    {
        [Tooltip("게임을 켜고 처음 시작할 때 가진 골드")]
        [SerializeField, Min(0)] private int startGold = 0; // 서점을 바로 시험하고 싶으면 올린다
        [Tooltip("적을 쓰러뜨렸을 때 받는 골드 = 물고기 표의 Cost x 이 값(올림). 0.5면 같은 물고기 두 마리 값으로 하나를 산다")]
        [SerializeField, Range(0f, 2f)] private float killRatio = 0.5f; // 물고기마다 보상을 따로 적지 않고 표의 가격 하나로 정하려고

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f); // 골드 글자 색

        private const float TestGold = 100f; // Inspector 메뉴로 받아 볼 골드

        private static float? carried; // 다음 씬으로 넘길 골드. 아직 시작한 적이 없으면 null

        private float money; // 소수까지 센 골드. 7.5를 두 번 받으면 15가 되게. Earn과 TrySpend로만 바뀐다

        public int Gold => Mathf.FloorToInt(money + 0.001f); // 보여 주고 쓸 수 있는 골드(정수). 0.001은 소수 계산 오차로 1이 모자라 보이지 않게

        #region Reset - 게임을 시작할 때 비우기
        /// <summary>
        /// 플레이를 시작할 때 지난 플레이의 골드를 지운다. Unity가 첫 씬을 읽기 전에, NewRun이 다시 시작할 때 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다(GamePause와 같은 이유).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetCarried() => carried = null;
        #endregion

        #region Awake - 골드 이어받기
        /// <summary>
        /// 지난 씬의 골드를 이어받고, 처음이면 시작 골드를 넣는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake() => SetMoney(carried ?? startGold);
        #endregion

        #region SetMoney - 골드 바꾸기
        /// <summary>
        /// 골드를 바꾸고 다음 씬으로 넘길 값도 같이 적는다. Awake, Earn, TrySpend가 호출한다.
        /// 이유: 씬이 언제 바뀔지 모르므로 바뀔 때마다 적어 두면 따로 저장하는 순간을 챙기지 않아도 된다.
        /// </summary>
        private void SetMoney(float amount)
        {
            money = amount;
            carried = amount;
        }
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
            SetMoney(money + Mathf.Max(0f, amount)); // 음수로 불러 돈이 줄어들지 않게
            RunRecord.AddExtra("번 골드", Gold - before);
        }
        #endregion

        #region TrySpend - 골드 쓰기
        /// <summary>
        /// 골드가 충분하면 쓰고 true, 모자라면 그대로 두고 false를 돌려준다. 서점(BookShop)이 책을 줄 때 호출한다.
        /// 이유: 확인과 쓰기를 한 함수에서 해야 골드가 음수가 되는 일이 없다(PlayerCharacter.TrySpendSP와 같은 방식).
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || Gold < amount) return false;
            SetMoney(money - amount);
            return true;
        }
        #endregion

        #region TestEarn - Inspector에서 골드 받아 보기
        /// <summary>
        /// 플레이 중에 골드를 받는다. Inspector에서 컴포넌트의 점 세 개 메뉴로 실행한다.
        /// 이유: 적을 여러 번 잡지 않고 서점을 바로 시험하려고.
        /// </summary>
        [ContextMenu("골드 100 받아 보기 (플레이 중)")]
        private void TestEarn()
        {
            if (Application.isPlaying) Earn(TestGold);
        }
        #endregion
    }
}
