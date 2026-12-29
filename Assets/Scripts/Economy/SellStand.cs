using Fishwing.Character;
using Fishwing.Combat;
using Fishwing.Core;
using Fishwing.Data;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Economy
{
    /// <summary>
    /// 판매대. 가까이에서 F를 누르면 낚은 생선을 골드로 바꾼다. 게임은 멈추지 않는다.
    /// - 순서: 생선이 줄에서 떨어져 판매대로 날아감 > 판매대가 눌리고 가격이 뜸 > 생선이 줄어들며 코인이 튐 > 코인이 왼쪽 위 코인 칸으로 날아가 숫자가 오름.
    /// - 파는 생선: 든 생선. 빈손이면 쟁여둔 생선. 어느 쪽인지는 FishingCatch가 정한다(SaleData).
    /// - 가격: 표의 Cost x 남은 내구도 비율. 절반 이하로 닳은 생선은 팔 수 없다.
    /// 골드는 플레이어의 Wallet에 넣고, 안내 글자와 코인은 SellView가 그린다. F를 누른 것은 PlayerCharacter가 IInteractable을 통해 알려 준다.
    /// 프리팹은 Assets/Prefabs/SellStand.prefab. 맵 아무 곳에나 놓으면 된다. 충돌체는 트리거라 지나다닐 수 있다.
    /// 움직임은 DOTween으로 만든다. DOTween이 없는 PC에서는 움직임 없이 바로 팔린다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))] // PlayerCharacter가 F를 누를 때 충돌체로 판매대를 찾는다
    public class SellStand : MonoBehaviour, IInteractable
    {
        [Header("가격")]
        [Tooltip("판매 가격 = 표의 Cost x 남은 내구도 비율 x 이 값(내림)")]
        [SerializeField, Range(0f, 3f)] private float sellRatio = 1f; // 기획: 판매가 = Cost x 남은 내구도 비율
        [Tooltip("내구도가 이 비율 이하로 남으면 팔 수 없다")]
        [SerializeField, Range(0f, 1f)] private float sellMinimum = 0.5f; // 기획: 절반 이하면 판매 불가. 다 쓴 물고기를 버리듯 파는 것을 막는다

        [Header("연출")]
        [Tooltip("생선이 떨어지는 접시. 비우면 이 오브젝트의 자리에 떨어진다")]
        [SerializeField] private Transform plate; // 눌리는 연출을 판매대 전체가 아니라 접시에만 주려고
        [Tooltip("생선이 판매대까지 날아가는 시간(초)")]
        [SerializeField, Min(0.05f)] private float flyTime = 0.45f; // 짧으면 어디로 갔는지 못 보고, 길면 기다리게 된다
        [Tooltip("날아가는 길이 위로 솟는 높이(유닛)")]
        [SerializeField, Min(0f)] private float flyHeight = 1.8f; // 일직선보다 던져 넣는 느낌이 난다
        [Tooltip("판매대에 놓인 채 멈춰 있는 시간(초). 이때 가격이 뜬다")]
        [SerializeField, Min(0f)] private float showTime = 0.25f; // 무엇이 얼마에 팔렸는지 볼 틈
        [Tooltip("생선이 줄어들어 사라지는 시간(초). 끝나면 코인이 튄다")]
        [SerializeField, Min(0.05f)] private float shrinkTime = 0.15f;

        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f); // 가격 글자 색. Wallet의 골드 글자와 같은 색

        private PlayerCharacter player; // 가까이 왔는지 볼 플레이어
        private FishingCatch fishing; // 팔 생선을 묻고 넘겨받는 곳
        private GameHud hud; // 코인이 도착할 때까지 숫자를 늦게 올릴 화면
        private SellView view; // 안내 글자와 날아가는 코인
        private bool selling; // 앞의 생선이 팔리는 중인지. F를 연달아 눌러 쟁여둔 생선까지 팔리는 것을 막는다

        public bool CanInteract => isActiveAndEnabled; // 팔 수 없을 때도 true. false면 F가 "물고기 놓기"(FishingCatch.OnInteract)로 넘어가 든 생선이 사라진다

        private Vector2 PlatePosition => plate != null ? plate.position : transform.position; // 생선이 떨어질 자리

        #region Start - 연결할 것 찾기
        /// <summary>
        /// 플레이어, 낚시, 화면 UI를 찾고 안내 글자를 준비한다. Unity가 첫 프레임 전에 호출한다.
        /// Awake가 아닌 이유: FishingCatch와 GameHud는 다른 스크립트의 Awake가 만들기도 해서, 모든 Awake가 끝난 뒤에 찾아야 놓치지 않는다.
        /// </summary>
        private void Start()
        {
            player = FindAnyObjectByType<PlayerCharacter>();
            fishing = FindAnyObjectByType<FishingCatch>();
            hud = FindAnyObjectByType<GameHud>();
            view = SellView.Create();
        }
        #endregion

        #region OnDisable - 꺼지면 안내 지우기
        /// <summary>
        /// 판매대가 꺼지면 안내 글자도 숨긴다. 이유: 글자는 다른 오브젝트(SellView)에 있어서 혼자 화면에 남는다.
        /// </summary>
        private void OnDisable()
        {
            if (view != null) view.HideSign();
        }
        #endregion

        #region LateUpdate - 안내 글자
        /// <summary>
        /// 판매대 위에 이름을 띄우고, 가까이 오면 가격이나 팔 수 없는 이유로 바꾼다. 팔리는 중에는 숨겨서 가격 글자와 겹치지 않게 한다. Unity가 매 프레임 호출한다.
        /// Update가 아닌 이유: 카메라가 움직인 뒤에 자리를 정해야 글자가 판매대에서 밀려 떨리지 않는다.
        /// 거리는 F를 누를 때와 같은 함수(FindInteractTarget)로 본다. 그래야 안내가 보일 때만 F가 통한다.
        /// </summary>
        private void LateUpdate()
        {
            if (selling || player == null)
            {
                view.HideSign();
                return;
            }
            bool near = ReferenceEquals(player.FindInteractTarget(), this); // F가 이 판매대에 통하는 거리인지
            string text = "판매대"; // 보여 줄 글자
            bool sellable = false; // 지금 팔 수 있는지. 글자색을 정한다
            if (near)
            {
                string blocked = BlockedReason(out int price); // 팔 수 없는 이유
                sellable = blocked == null;
                text = blocked ?? $"[F] {(fishing.SellsStored ? "쟁여둔 " : "")}{fishing.SaleName} 판매  +{price} 골드";
            }
            view.ShowSign(PlatePosition, text, near && !sellable, sellable);
        }
        #endregion

        #region BlockedReason - 가격과 팔 수 없는 이유
        /// <summary>
        /// 지금 팔 생선의 가격을 price에 넣고, 팔 수 없으면 이유를, 팔 수 있으면 null을 돌려준다. LateUpdate(안내)와 Interact(판매)가 호출한다.
        /// 둘이 같이 쓰는 이유: 따로 계산하면 안내에 나온 가격과 실제로 받는 가격이 달라질 수 있다.
        /// 내림(FloorToInt)하는 이유: 반올림하면 상점에서 사서 조금 쓰고 같은 값에 되팔 수 있다. 0.001은 소수 계산 오차로 1골드가 깎이지 않게 더한다.
        /// </summary>
        private string BlockedReason(out int price)
        {
            price = 0;
            FishWeaponData data = fishing != null ? fishing.SaleData : null; // 팔 생선의 표
            if (data == null) return "팔 생선이 없어요";
            float left = Mathf.Clamp01(fishing.SaleDurability / Mathf.Max(1f, data.MaxHp)); // 남은 내구도 비율(0~1)
            if (left <= sellMinimum) return $"너무 닳아서 팔 수 없어요 (내구도 {sellMinimum * 100f:0}% 넘게 필요)";
            price = Mathf.FloorToInt(data.Cost * left * sellRatio + 0.001f);
            return price > 0 ? null : "값이 나가지 않는 생선이에요";
        }
        #endregion

        #region Interact - 팔기
        /// <summary>
        /// 생선을 넘겨받고 골드를 준 뒤 연출을 시작한다. 플레이어가 가까이에서 F를 누르면 PlayerCharacter가 호출한다.
        /// 골드를 연출보다 먼저 넣는 이유: 코인이 날아가는 중에 쓰러지거나 씬이 바뀌어도 받을 돈이 사라지지 않는다. 화면의 숫자만 HoldGold로 붙잡아 두었다가 코인이 닿을 때마다 올린다.
        /// 낚시나 스킬 도중에는 TakeForSale이 null을 돌려주어 팔리지 않는다.
        /// </summary>
        public void Interact(PlayerCharacter character)
        {
            if (selling || GamePause.IsPaused || character.IsDead) return;
            if (BlockedReason(out int price) != null)
            {
                view.ShakeSign();
                return;
            }
            Transform fish = fishing.TakeForSale(); // 줄에서 떨어진 생선. 이제 이 판매대가 옮기고 없앤다
            if (fish == null) return;
            character.Wallet.Earn(price);
            if (hud != null) hud.HoldGold(price);
            Play(fish, price);
        }
        #endregion

        #region Play - 판매 연출
        /// <summary>
        /// 날아가기 > 접시에 놓이기 > 줄어들기 > 코인 순서로 이어 붙인다. Interact가 호출한다.
        /// Sequence를 쓰는 이유: 앞의 것이 끝나면 다음이 저절로 시작되어서, 시간을 바꿔도 순서가 어긋나지 않는다.
        /// 날아가는 길은 DOVirtual.Float가 주는 0~1의 숫자로 FlyPose가 계산한다. 자리와 회전이 같은 숫자를 쓰므로 언제나 같이 도착한다.
        /// SetLink는 씬이 바뀌어 판매대가 사라지면 연출도 같이 멈추게 한다.
        /// </summary>
        private void Play(Transform fish, int price)
        {
#if DOTWEEN
            selling = true;
            Vector2 from = fish.position; // 떨어진 자리
            float startAngle = fish.eulerAngles.z; // 떨어질 때의 기울기
            float endAngle = startAngle + Mathf.DeltaAngle(startAngle, 0f) + (from.x < PlatePosition.x ? -360f : 360f); // 한 바퀴 돌고 눕는다. 날아가는 쪽으로 굴러야 자연스럽다
            Vector3 size = fish.localScale; // 줄어들기 전 크기

            DOTween.Sequence()
                .Append(DOVirtual.Float(0f, 1f, flyTime, t => FlyPose(fish, from, startAngle, endAngle, t)).SetEase(Ease.InQuad)) // 접시에 가까울수록 빨라져 툭 떨어진다
                .AppendCallback(() => Land(price))
                .AppendInterval(showTime)
                .Append(DOVirtual.Float(1f, 0f, shrinkTime, t => fish.localScale = size * t).SetEase(Ease.InQuad))
                .AppendCallback(() => Finish(fish, price))
                .SetLink(gameObject);
#else
            Land(price); // DOTween이 설치되지 않은 PC에서는 날아가는 모습 없이 바로 팔린다
            Finish(fish, price);
#endif
        }

        /// <summary>
        /// 날아가기가 t(0 = 출발, 1 = 도착)만큼 진행된 자리와 기울기로 생선을 옮긴다. Play의 트윈이 매 프레임 호출한다.
        /// Sin을 더하는 이유: 0과 1에서 0이고 가운데에서 1이라, 출발과 도착은 그대로 두고 중간만 솟아오른다.
        /// </summary>
        private void FlyPose(Transform fish, Vector2 from, float startAngle, float endAngle, float t)
        {
            Vector2 place = Vector2.Lerp(from, PlatePosition, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * flyHeight);
            fish.SetPositionAndRotation(new Vector3(place.x, place.y, fish.position.z), Quaternion.Euler(0f, 0f, Mathf.Lerp(startAngle, endAngle, t)));
        }

        /// <summary>
        /// 생선이 접시에 닿은 순간. 받은 가격을 띄우고 접시를 눌렀다 튕긴다. Play가 호출한다.
        /// </summary>
        private void Land(int price)
        {
            DamageNumbers.ShowText(PlatePosition, $"+{price} 골드", GoldColor);
#if DOTWEEN
            if (plate != null) plate.DOPunchPosition(Vector3.down * 0.12f, 0.3f, 6, 0.5f).SetLink(plate.gameObject); // 아래로 밀렸다가 떨리며 제자리로
#endif
        }

        /// <summary>
        /// 생선을 없애고 코인을 튀긴다. 코인이 코인 칸에 닿을 때마다 GameHud의 숫자를 올린다. Play의 마지막에 호출된다.
        /// 여기서 다시 팔 수 있게 하는 이유: 코인이 날아가는 것까지 기다리게 하면 다음 생선을 팔 때 답답하다.
        /// </summary>
        private void Finish(Transform fish, int price)
        {
            if (fish != null) Destroy(fish.gameObject);
            selling = false;
            view.FlyCoins(PlatePosition, price, amount =>
            {
                if (hud != null) hud.ReleaseGold(amount);
            });
        }
        #endregion
    }
}
