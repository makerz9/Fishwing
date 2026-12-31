using Fishwing.Character;
using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.GameFlow;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;

namespace Fishwing.Economy
{
    /// <summary>
    /// 든 물고기 팔기. 전투 중 어디서나 C를 1초 동안 꾹 누르면 지금 든 물고기가 골드로 바뀐다. 게임은 멈추지 않는다.
    /// 이 물고기를 무기로 계속 쓸지, 더 닳기 전에 팔지 고민하게 만드는 기능이다.
    /// - 누르는 동안: 머리 위 칸(SellView)에 물고기가 보이고 흰 테두리가 차오른다. 중간에 떼면 취소된다.
    /// - 다 차면: 물고기가 사라지고, 그 자리에서 동전이 튀어 왼쪽 위 코인 칸으로 날아간다.
    /// - 가격: 표의 Cost x 남은 HP 비율. Cost가 10이고 75% 남았으면 7.5. 지갑(Wallet)은 소수까지 갖고 화면에는 정수만 보인다.
    /// - HP가 절반 이하면 팔 수 없고 메시지를 띄운다. 쟁여둔 물고기는 팔지 않는다. 팔려면 Tab으로 꺼내 들어야 한다.
    /// 플레이어에 붙인다. 없으면 PlayerCharacter가 시작할 때 붙인다. Inspector 값을 저장하려면 직접 붙인다.
    /// </summary>
    [DisallowMultipleComponent] // 둘이면 한 번 눌러 두 번 판다
    [RequireComponent(typeof(PlayerCharacter), typeof(PlayerInputReader))]
    public class FishSeller : MonoBehaviour
    {
        [Tooltip("팔 때까지 C를 누르고 있어야 하는 시간(초)")]
        [SerializeField, Min(0.1f)] private float holdTime = 1f; // 실수로 스쳐 눌러 무기를 잃지 않게
        [Tooltip("남은 HP가 이 비율 이하면 팔 수 없다")]
        [SerializeField, Range(0f, 1f)] private float sellMinimum = 0.5f; // 다 쓴 물고기를 버리듯 파는 것을 막는다
        [Tooltip("켜면 테두리가 반시계 방향으로, 끄면 시계 방향으로 차오른다")]
        [SerializeField] private bool counterClockwise = true;
        [Tooltip("팔 수 없을 때 띄우는 메시지")]
        [SerializeField] private string blockedMessage = "너무 손상되어서 팔 수 없습니다!";

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f); // 가격 글자 색. Wallet의 골드 글자와 같은 색

        private PlayerCharacter player; // 지갑과 쓰러졌는지
        private PlayerInputReader input; // C를 누르고 있는지
        private FishingCatch fishing; // 든 물고기와 남은 HP
        private GameHud hud; // 코인이 도착할 때까지 숫자를 늦게 올릴 화면
        private SellView view; // 머리 위 칸, 메시지, 날아가는 코인
        private Component target; // 지금 팔려고 누르고 있는 물고기. 누르는 중이 아니면 null
        private float progress; // 차오른 정도(0~1)
        private bool waitRelease; // C를 뗄 때까지 기다리는 중인지. 계속 누르고 있어도 다음 물고기가 이어서 팔리지 않게

        #region Start - 연결할 것 찾기
        /// <summary>
        /// 입력, 낚시, 화면 UI를 찾고 판매 화면을 만든다. Unity가 첫 프레임 전에 호출한다.
        /// Awake가 아닌 이유: FishingCatch와 GameHud는 다른 스크립트의 Awake가 만들기도 해서, 모든 Awake가 끝난 뒤에 찾아야 놓치지 않는다.
        /// </summary>
        private void Start()
        {
            player = GetComponent<PlayerCharacter>();
            input = GetComponent<PlayerInputReader>();
            fishing = FindAnyObjectByType<FishingCatch>();
            hud = FindAnyObjectByType<GameHud>();
            view = SellView.Create(transform);
        }
        #endregion

        #region Update - C를 누르는 동안 채우기
        /// <summary>
        /// C를 누르고 있으면 테두리를 채우고, 다 차면 판다(Sell). Unity가 매 프레임 호출한다.
        /// 도중에 물고기가 부서지거나 바뀌거나 쓰러지면 취소하고, C를 뗐다가 다시 눌러야 한다. 이유: 다른 물고기가 뜻하지 않게 팔리면 안 된다.
        /// 스킬을 쓰는 중(IsBusy)에는 채우기만 잠깐 멈춘다. 이유: 스킬 도중에 무기가 사라지면 동작이 꼬인다. 끝나면 이어서 차오른다.
        /// 남은 HP는 매 프레임 본다. 이유: 누르는 동안에도 때리면 닳아서, 다 차기 전에 절반 아래로 떨어질 수 있다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || fishing == null) return; // 메뉴를 열었거나 맞는 순간의 멈칫함
            if (!input.SellHeld)
            {
                waitRelease = false;
                Cancel();
                return;
            }
            if (waitRelease) return;

            Component held = fishing.HeldFish; // 지금 든 물고기
            FishWeaponData data = fishing.HeldData; // 그 물고기의 표
            if (data == null || player.IsDead || (target != null && target != held))
            {
                Stop();
                return;
            }
            float left = Mathf.Clamp01(fishing.Durability / Mathf.Max(1f, data.MaxHp)); // 남은 HP 비율
            if (left <= sellMinimum)
            {
                Stop();
                view.ShowMessage(blockedMessage);
                return;
            }

            target = held;
            if (!fishing.IsBusy) progress += dt / holdTime;
            float price = data.Cost * left; // 지금 팔면 받을 골드. 소수일 수 있다
            if (progress >= 1f) Sell(price);
            else view.ShowHold(data.Image, $"판매 +{Whole(price)}", progress, counterClockwise);
        }
        #endregion

        #region Cancel / Stop - 취소
        /// <summary>
        /// 차오르던 것을 비우고 머리 위 칸을 숨긴다. C를 떼면 Update가 호출한다.
        /// </summary>
        private void Cancel()
        {
            target = null;
            progress = 0f;
            view.HideHold();
        }

        /// <summary>
        /// 취소하고, C를 뗄 때까지 다시 시작하지 않게 한다. 팔 수 없거나 도중에 물고기가 바뀌었을 때, 그리고 다 팔았을 때 호출한다.
        /// </summary>
        private void Stop()
        {
            waitRelease = true;
            Cancel();
        }
        #endregion

        #region Sell - 팔기
        /// <summary>
        /// 든 물고기를 없애고 골드를 준 뒤, 물고기가 있던 자리에서 동전을 튀긴다. 테두리가 다 차면 Update가 호출한다.
        /// 골드를 코인보다 먼저 주는 이유: 코인이 날아가는 중에 쓰러지거나 씬이 바뀌어도 받을 돈이 사라지지 않는다. 화면 숫자만 붙잡아 두었다가(HoldGold) 코인이 닿을 때마다 올린다(ReleaseGold).
        /// 화면에 오르는 수(gained)를 지갑의 앞뒤 차이로 구하는 이유: 7.5를 두 번 받으면 7, 8로 올라 15가 된다. 가격을 그냥 내리면 14가 되어 지갑과 어긋난다.
        /// </summary>
        private void Sell(float price)
        {
            Stop();
            Vector2 place = fishing.HeldPosition; // 동전이 튈 자리. 놓기 전에 읽어야 물고기 몸 가운데다
            RunRecord.AddSale(fishing.HeldData.Id); // 팔기 미션이 센다. 놓으면 표를 읽을 수 없어서 먼저 적는다
            fishing.Release();
            int before = player.Wallet.Gold; // 받기 전에 화면에 보이던 골드
            player.Wallet.Earn(price);
            int gained = player.Wallet.Gold - before; // 화면 숫자가 오를 만큼
            if (hud != null) hud.HoldGold(gained);
            DamageNumbers.ShowText(place, $"+{Whole(price)} 골드", GoldColor);
            view.FlyCoins(place, gained, amount =>
            {
                if (hud != null) hud.ReleaseGold(amount);
            });
        }
        #endregion

        #region Whole - 정수로 보여 주기
        /// <summary>
        /// 가격의 소수점 아래를 버린다. 화면에 쓸 때만 부르고, 지갑에는 소수까지 넣는다. 0.001은 소수 계산 오차로 1이 깎여 보이지 않게 더한다.
        /// </summary>
        private static int Whole(float price) => Mathf.FloorToInt(price + 0.001f);
        #endregion
    }
}
