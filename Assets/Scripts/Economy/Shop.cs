using System;
using System.Collections.Generic;
using Fishwing.Character;
using Fishwing.Core;
using Fishwing.Data;
using Fishwing.Enemy;
using Fishwing.Player;
using Fishwing.Weapon;
using UnityEngine;

namespace Fishwing.Economy
{
    /// <summary>
    /// 상점. 가까이에서 F를 누르면 게임이 멈추고 상점 창이 열린다. 마우스로 카드를 눌러 사고, F를 다시 누르면 닫힌다.
    /// - 물고기 무기: 가격은 표의 Cost. 사면 창이 닫히고 바로 찌에 붙는다(FishingCatch.Take). 들고 있던 물고기는 사라진다.
    /// - 체력 회복, 든 물고기 수리(닳은 만큼 비싸다), 든 물고기 팔기(닳은 만큼 싸고, 절반 이하로 닳으면 못 판다).
    /// 골드는 플레이어의 Wallet이 세고, 게임을 멈추는 것은 GamePause에 부탁한다. F를 누른 것은 PlayerCharacter가 IInteractable을 통해 알려 준다.
    /// 프리팹은 Assets/Prefabs/Shop.prefab. 맵 아무 곳에나 놓으면 된다. 충돌체는 트리거라 지나다닐 수 있다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))] // PlayerCharacter가 F를 누를 때 충돌체로 상점을 찾는다
    public class Shop : MonoBehaviour, IInteractable
    {
        /// <summary>
        /// 상점 창의 카드 하나. Refresh가 만들고 OnGUI가 그린다.
        /// </summary>
        private class Card
        {
            public string Title; // 카드 이름
            public string Detail; // 카드 가운데의 짧은 설명
            public string Note; // 마우스를 올렸을 때 아래쪽에 보여 줄 긴 설명
            public string Price; // 가격 글자
            public string Blocked; // 살 수 없는 이유. 살 수 있으면 null
            public Sprite Image; // 물고기 그림. 없으면 null
            public Action Use; // 눌렀을 때 할 일
        }

        [Header("파는 물고기")]
        [Tooltip("파는 물고기 프리팹(Assets/Prefabs/Enemies). 이름, 그림, 가격은 프리팹에 든 표 데이터에서 읽는다")]
        [SerializeField] private EnemyBase[] fishForSale = new EnemyBase[0]; // 적과 무기가 같은 프리팹이라 따로 상품을 만들지 않는다

        [Header("회복")]
        [Tooltip("체력 회복 가격(골드)")]
        [SerializeField, Min(0)] private int healPrice = 5; // 청새치 한 마리를 쓰러뜨린 보상과 같다
        [Tooltip("한 번에 회복하는 체력")]
        [SerializeField, Min(1f)] private float healAmount = 30f; // 청새치에게 한 번 맞는 것(20)보다 조금 많이

        [Header("든 물고기")]
        [Tooltip("수리 가격 = 표의 Cost x 닳은 비율 x 이 값(올림). 1이면 새로 사는 것과 같은 값이라 수리할 이유가 없다")]
        [SerializeField, Range(0f, 1f)] private float repairRatio = 0.5f; // 마음에 드는 물고기를 계속 쓰는 쪽이 새로 사는 것보다 싸게
        [Tooltip("판매 가격 = 표의 Cost x 남은 비율 x 이 값(내림). 1보다 크면 사서 바로 팔아 돈을 벌 수 있다")]
        [SerializeField, Range(0f, 1f)] private float sellRatio = 1f; // 기획: 판매가 = Cost x 남은 내구도 비율
        [Tooltip("내구도가 이 비율 이하로 남으면 팔 수 없다")]
        [SerializeField, Range(0f, 1f)] private float sellMinimum = 0.5f; // 기획: 절반 이하면 판매 불가. 다 쓴 물고기를 버리듯 파는 것을 막는다

        private const int Columns = 5; // 한 줄에 놓는 카드 수
        private const float CardWidth = 300f, CardHeight = 330f, CardGap = 20f; // 카드 크기와 간격(픽셀, 화면 높이 1080 기준)
        private const float HeaderHeight = 110f, FooterHeight = 90f, PanelPadding = 30f; // 창의 제목 줄, 설명 줄, 테두리 여백(픽셀, 1080 기준)
        private const float SignHeight = 3f; // 안내 글자를 띄우는 높이(유닛, 상점 바닥에서)
        private static readonly Color PanelColor = new Color(0.12f, 0.1f, 0.14f, 0.95f); // 창 바탕
        private static readonly Color CardColor = new Color(0.24f, 0.21f, 0.28f); // 카드 바탕
        private static readonly Color HoverColor = new Color(0.38f, 0.33f, 0.46f); // 마우스를 올린 카드
        private static readonly Color GoldColor = new Color(1f, 0.82f, 0.2f); // 가격 글자
        private static readonly Color BlockedColor = new Color(0.95f, 0.45f, 0.4f); // 살 수 없는 이유 글자

        private readonly List<Card> cards = new List<Card>(); // 지금 창에 보이는 카드들
        private PlayerCharacter visitor; // 창을 연 캐릭터. 골드와 체력을 여기서 읽는다
        private PlayerCharacter player; // 씬의 플레이어. 가까이 왔는지 볼 때 쓴다
        private PlayerInputReader input; // 마우스 위치와 클릭
        private FishingCatch fishing; // 든 물고기. 사고, 고치고, 팔 때 쓴다
        private bool open; // 창이 열려 있는지
        private bool nearby; // F를 누르면 이 상점이 열리는 거리인지
        private int hovered = -1; // 마우스가 올라간 카드 번호. 없으면 -1
        private int pressed = -1; // 마우스를 누르기 시작한 카드 번호. 없으면 -1
        private string message; // 방금 한 일을 알리는 글자
        private GUIStyle style; // 글자 모양. 매번 새로 만들지 않으려고 보관한다

        public bool CanInteract => isActiveAndEnabled;

        #region Start - 플레이어 찾기
        /// <summary>
        /// 안내 글자를 띄울 때 거리를 볼 플레이어를 찾는다. Unity가 첫 프레임 전에 호출한다.
        /// </summary>
        private void Start() => player = FindAnyObjectByType<PlayerCharacter>();
        #endregion

        #region Interact - 열고 닫기
        /// <summary>
        /// 닫혀 있으면 열고, 열려 있으면 닫는다. 플레이어가 가까이에서 F를 누르면 PlayerCharacter가 호출한다.
        /// 힘겨루기나 스킬 도중, 다른 화면이 게임을 멈춘 동안에는 열지 않는다. 이유: 도중에 물고기를 바꾸면 하던 동작이 꼬인다.
        /// </summary>
        public void Interact(PlayerCharacter character)
        {
            if (open) Close();
            else Open(character);
        }
        #endregion

        #region Open - 창 열기
        /// <summary>
        /// 게임을 멈추고 이동을 막은 뒤 카드를 만든다. Interact가 호출한다.
        /// 이동도 막는 이유: 시간이 멈춰도 점프 키는 기억되어서, 창을 닫는 순간 캐릭터가 뛰어오른다.
        /// </summary>
        private void Open(PlayerCharacter character)
        {
            fishing = FindAnyObjectByType<FishingCatch>(); // 실행 중에 자동으로 붙기도 해서 열 때마다 찾는다
            if (GamePause.IsPaused || character.IsDead || (fishing != null && fishing.IsBusy)) return;
            visitor = character;
            input = character.GetComponent<PlayerInputReader>();
            open = true;
            hovered = pressed = -1;
            message = fishing != null && fishing.HasFish ? "물고기를 사면 지금 든 물고기와 바뀝니다" : "물고기를 사면 바로 낚싯줄에 달립니다"; // 든 물고기가 사라지는 것을 미리 알린다
            input.MoveLocked = true;
            GamePause.Request(this);
            Refresh();
        }
        #endregion

        #region Close - 창 닫기
        /// <summary>
        /// 이동과 시간을 풀고 창을 닫는다. F를 다시 누르거나, 물고기를 사거나, 상점이 꺼질 때 호출한다.
        /// </summary>
        private void Close()
        {
            if (!open) return;
            open = false;
            if (input != null) input.MoveLocked = false;
            GamePause.Release(this);
        }
        #endregion

        #region OnDisable - 꺼지면 닫기
        /// <summary>
        /// 열린 채로 꺼지거나 씬이 바뀌면 창을 닫는다. 이유: 닫지 않으면 게임이 멈춘 채로 남는다.
        /// </summary>
        private void OnDisable() => Close();
        #endregion

        #region Update - 가까이 왔는지, 무엇을 눌렀는지
        /// <summary>
        /// 닫혀 있으면 플레이어가 F를 누를 거리인지 보고, 열려 있으면 마우스로 누른 카드를 쓴다. Unity가 매 프레임 호출한다(시간이 멈춰도 호출된다).
        /// 같은 카드에서 누르고 뗐을 때만 쓰는 이유: 휘두르려고 좌클릭을 누른 채 창을 열어도 물건이 사지지 않는다.
        /// GUI.Button을 쓰지 않는 이유: 이 프로젝트는 새 Input System만 켜 두어서 OnGUI가 클릭을 받지 못한다. 그래서 PlayerInputReader로 읽는다.
        /// </summary>
        private void Update()
        {
            if (!open)
            {
                nearby = player != null && ReferenceEquals(player.FindInteractTarget(), this);
                return;
            }
            hovered = CardAt(input.AimScreenPosition);
            if (input.SwingBurstPressed) pressed = hovered;
            if (pressed < 0 || input.SwingBurstHeld) return;
            int clicked = pressed; // 누르기 시작한 카드
            pressed = -1;
            if (clicked == hovered && cards[clicked].Blocked == null) cards[clicked].Use();
        }
        #endregion

        #region Refresh - 카드 만들기
        /// <summary>
        /// 지금 골드, 체력, 든 물고기에 맞춰 카드를 모두 다시 만든다. 창을 열 때와 무엇을 살 때마다 호출한다.
        /// 이유: 창이 열린 동안에는 시간이 멈춰 있어, 카드 내용은 무엇을 샀을 때만 바뀐다.
        /// </summary>
        private void Refresh()
        {
            cards.Clear();
            foreach (EnemyBase fish in fishForSale)
                if (fish != null && fish.WeaponData != null) cards.Add(FishCard(fish));
            cards.Add(HealCard());
            cards.Add(RepairCard());
            cards.Add(SellCard());
        }
        #endregion

        #region FishCard - 물고기 카드
        /// <summary>
        /// 물고기 한 마리의 카드를 만든다. 이름과 스탯은 프리팹에 든 표에서 읽는다. Refresh가 호출한다.
        /// </summary>
        private Card FishCard(EnemyBase fish)
        {
            FishWeaponData data = fish.WeaponData; // 이 물고기의 표
            return new Card
            {
                Title = fish.DisplayName,
                Detail = $"{TypeName(data.Type)}  데미지 {data.Damage:0.#}\n무게 {data.Weight:0.#}  내구도 {data.MaxHp:0.#}",
                Note = data.FlavorText,
                Price = $"{data.Cost} 골드",
                Blocked = fishing == null ? "낚싯대가 없음" : NotEnough(data.Cost),
                Image = data.Image,
                Use = () => BuyFish(fish),
            };
        }
        #endregion

        #region BuyFish - 물고기 사기
        /// <summary>
        /// 골드를 내고 물고기를 새로 만들어 찌에 붙인다. 물고기 카드를 누르면 호출된다.
        /// 창을 먼저 닫는 이유: 산 물고기를 바로 휘둘러 보게 하고, 획득 화면처럼 이어서 뜨는 창과 겹치지 않게 한다.
        /// 낚았을 때와 같은 길(FishingCatch.Take)로 붙이므로 데미지, 무게, 내구도가 낚은 물고기와 똑같다.
        /// </summary>
        private void BuyFish(EnemyBase prefab)
        {
            if (!visitor.Wallet.TrySpend(prefab.WeaponData.Cost)) return;
            Close();
            EnemyBase fish = Instantiate(prefab, transform.position, Quaternion.identity); // 바로 찌에 붙어서 적으로 움직일 틈이 없다
            fishing.Take(fish, fish);
        }
        #endregion

        #region HealCard - 회복 카드
        /// <summary>
        /// 체력 회복 카드를 만든다. 체력이 가득하면 살 수 없다. Refresh가 호출한다.
        /// </summary>
        private Card HealCard() => new Card
        {
            Title = "체력 회복",
            Detail = $"체력 +{healAmount:0}\n지금 {visitor.CurrentHP:0}/{visitor.MaxHP:0}",
            Note = "신선한 회 한 접시. 먹으면 기운이 난다.",
            Price = $"{healPrice} 골드",
            Blocked = visitor.CurrentHP >= visitor.MaxHP ? "체력이 가득함" : NotEnough(healPrice),
            Use = () =>
            {
                if (!visitor.Wallet.TrySpend(healPrice)) return;
                visitor.Heal(healAmount);
                message = "체력을 회복했습니다";
                Refresh();
            },
        };
        #endregion

        #region RepairCard - 수리 카드
        /// <summary>
        /// 든 물고기의 내구도를 가득 채우는 카드를 만든다. 많이 닳았을수록 비싸다. Refresh가 호출한다.
        /// </summary>
        private Card RepairCard()
        {
            bool has = HoldsWearingFish(out FishWeaponData data, out float left); // 고칠 물고기가 있는지
            int price = has ? Mathf.CeilToInt(data.Cost * (1f - left) * repairRatio) : 0;
            return new Card
            {
                Title = "물고기 수리",
                Detail = has ? $"{fishing.HeldName}\n내구도 {fishing.Durability:0.#}/{data.MaxHp:0.#}" : "든 물고기의\n내구도를 가득 채움",
                Note = "상처를 싸매고 얼음을 채운다. 많이 닳았을수록 비싸다.",
                Price = has ? $"{price} 골드" : "-",
                Blocked = !has ? "든 물고기가 없음" : left >= 1f ? "닳지 않았음" : NotEnough(price),
                Image = has ? data.Image : null,
                Use = () =>
                {
                    if (!visitor.Wallet.TrySpend(price)) return;
                    fishing.Repair();
                    message = $"{fishing.HeldName} 수리 완료";
                    Refresh();
                },
            };
        }
        #endregion

        #region SellCard - 판매 카드
        /// <summary>
        /// 든 물고기를 파는 카드를 만든다. 남은 내구도만큼 값을 쳐 주고, sellMinimum 이하면 팔 수 없다. Refresh가 호출한다.
        /// 내림(FloorToInt)하는 이유: 반올림하면 사서 조금 쓰고 같은 값에 되팔 수 있다.
        /// </summary>
        private Card SellCard()
        {
            bool has = HoldsWearingFish(out FishWeaponData data, out float left); // 팔 물고기가 있는지
            int price = has ? Mathf.FloorToInt(data.Cost * left * sellRatio + 0.001f) : 0; // 0.001은 소수 계산 오차로 1골드가 깎이지 않게
            return new Card
            {
                Title = "물고기 판매",
                Detail = has ? $"{fishing.HeldName}\n내구도 {fishing.Durability:0.#}/{data.MaxHp:0.#}" : "든 물고기를 팔아\n골드를 받음",
                Note = $"싱싱할수록 비싸게 산다. 내구도가 {sellMinimum * 100f:0}% 이하면 사지 않는다.",
                Price = has ? $"+{price} 골드" : "-",
                Blocked = !has ? "든 물고기가 없음" : left <= sellMinimum ? "너무 닳았음" : null,
                Image = has ? data.Image : null,
                Use = () =>
                {
                    message = $"{fishing.HeldName} 판매, +{price} 골드";
                    fishing.Release();
                    visitor.Wallet.Earn(price);
                    Refresh();
                },
            };
        }
        #endregion

        #region HoldsWearingFish - 내구도가 있는 물고기를 들었는지
        /// <summary>
        /// 내구도가 있는 물고기를 들고 있으면 true와 함께 표(data)와 남은 비율(left, 0~1)을 돌려준다. 수리와 판매 카드가 호출한다.
        /// </summary>
        private bool HoldsWearingFish(out FishWeaponData data, out float left)
        {
            data = fishing != null ? fishing.HeldData : null;
            left = data != null && data.MaxHp > 0f ? Mathf.Clamp01(fishing.Durability / data.MaxHp) : 0f;
            return data != null;
        }
        #endregion

        #region NotEnough - 골드가 모자란지
        /// <summary>
        /// 골드가 모자라면 카드에 적을 이유를, 충분하면 null을 돌려준다. 카드를 만드는 함수들이 호출한다.
        /// </summary>
        private string NotEnough(int price) => visitor.Wallet.Gold < price ? "골드가 모자람" : null;
        #endregion

        #region TypeName - 계열의 한글 이름
        /// <summary>
        /// 무기 계열을 화면에 보일 한글로 바꾼다. FishCard가 호출한다.
        /// </summary>
        private static string TypeName(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Blade: return "칼날";
                case WeaponType.Mace: return "둔기";
                case WeaponType.Whip: return "채찍";
                default: return type.ToString(); // 표에 새 계열이 생겨도 빈칸이 되지 않게
            }
        }
        #endregion

        #region PanelRect / CardRect / CardAt - 창과 카드 자리
        /// <summary>
        /// 창 전체의 자리(픽셀). 화면 가운데에 놓는다. 그리기와 클릭이 같은 계산을 써야 보이는 곳과 눌리는 곳이 어긋나지 않는다.
        /// </summary>
        private Rect PanelRect(float unit)
        {
            int rows = (cards.Count + Columns - 1) / Columns; // 카드 줄 수
            float width = (Columns * CardWidth + (Columns - 1) * CardGap + PanelPadding * 2f) * unit;
            float height = (HeaderHeight + rows * (CardHeight + CardGap) + FooterHeight) * unit;
            return new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        }

        /// <summary>
        /// index번째 카드의 자리(픽셀). 왼쪽 위부터 오른쪽으로 채우고 다음 줄로 넘어간다.
        /// </summary>
        private Rect CardRect(Rect panel, int index, float unit) => new Rect(
            panel.x + (PanelPadding + index % Columns * (CardWidth + CardGap)) * unit,
            panel.y + (HeaderHeight + index / Columns * (CardHeight + CardGap)) * unit,
            CardWidth * unit, CardHeight * unit);

        /// <summary>
        /// 마우스 좌표(pointer)에 있는 카드 번호. 없으면 -1. Update가 호출한다.
        /// 마우스 좌표는 위로 갈수록 커지고 OnGUI는 아래로 갈수록 커져서 세로를 뒤집는다.
        /// </summary>
        private int CardAt(Vector2 pointer)
        {
            float unit = Unit;
            Rect panel = PanelRect(unit);
            var point = new Vector2(pointer.x, Screen.height - pointer.y); // OnGUI 기준으로 바꾼 마우스 자리
            for (int i = 0; i < cards.Count; i++)
                if (CardRect(panel, i, unit).Contains(point)) return i;
            return -1;
        }

        private static float Unit => Mathf.Min(Screen.height / 1080f, Screen.width / 1920f); // 해상도에 맞춘 배율. 화면이 좁아도 창이 잘리지 않게 작은 쪽을 쓴다
        #endregion

        #region OnGUI - 안내 글자와 상점 창
        /// <summary>
        /// 닫혀 있으면 상점 위에 이름과 F 안내를, 열려 있으면 상점 창을 그린다. Unity가 호출한다.
        /// GUI.depth를 낮추는 이유: 작을수록 앞에 그려져서, 다른 스크립트의 체력 막대나 안내 글자가 창을 덮지 않는다.
        /// </summary>
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return; // 클릭은 Update가 읽으므로 그릴 때만 일한다
            GUI.depth = open ? -10 : 1;
            float unit = Unit;
            if (open) DrawPanel(unit);
            else DrawSign(unit);
        }
        #endregion

        #region DrawSign - 상점 위 안내
        /// <summary>
        /// 상점 위에 "상점"을 띄우고, 가까이 오면 F 안내로 바꾼다. OnGUI가 호출한다.
        /// </summary>
        private void DrawSign(float unit)
        {
            Camera view = Camera.main; // 월드 위치를 화면 위치로 바꿀 카메라
            if (view == null || GamePause.IsPaused) return; // 다른 화면이 떠 있을 때는 가리지 않는다
            Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * SignHeight);
            var rect = new Rect(screen.x - 200f * unit, Screen.height - screen.y - 25f * unit, 400f * unit, 50f * unit);
            string text = nearby ? "[F] 상점 열기" : "상점";
            Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, 32f * unit, Color.black, TextAnchor.MiddleCenter);
            Label(rect, text, 32f * unit, nearby ? GoldColor : Color.white, TextAnchor.MiddleCenter);
        }
        #endregion

        #region DrawPanel - 상점 창
        /// <summary>
        /// 화면을 어둡게 하고 제목, 골드, 카드, 아래쪽 설명을 그린다. OnGUI가 호출한다.
        /// </summary>
        private void DrawPanel(float unit)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            Rect panel = PanelRect(unit);
            Fill(panel, PanelColor);

            float inner = PanelPadding * unit; // 창 안쪽 여백
            var header = new Rect(panel.x + inner, panel.y, panel.width - inner * 2f, HeaderHeight * unit); // 제목 줄
            Label(header, "상점", 48f * unit, Color.white, TextAnchor.MiddleLeft);
            Label(header, "F로 닫기", 26f * unit, Color.gray, TextAnchor.MiddleCenter);
            Label(header, $"골드 {visitor.Wallet.Gold}", 42f * unit, GoldColor, TextAnchor.MiddleRight);

            for (int i = 0; i < cards.Count; i++) DrawCard(CardRect(panel, i, unit), cards[i], i == hovered, unit);

            var footer = new Rect(header.x, panel.yMax - FooterHeight * unit, header.width, FooterHeight * unit); // 설명 줄
            Label(footer, hovered >= 0 && hovered < cards.Count ? cards[hovered].Note : message, 28f * unit, Color.white, TextAnchor.MiddleCenter);
        }
        #endregion

        #region DrawCard - 카드 하나
        /// <summary>
        /// 카드 하나에 이름, 그림, 설명, 가격을 그린다. 살 수 없으면 어둡게 하고 가격 아래에 이유를 적는다. DrawPanel이 호출한다.
        /// </summary>
        private void DrawCard(Rect rect, Card card, bool hover, float unit)
        {
            bool usable = card.Blocked == null; // 지금 살 수 있는지
            Fill(rect, hover && usable ? HoverColor : CardColor);
            Label(new Rect(rect.x, rect.y + 10f * unit, rect.width, 40f * unit), card.Title, 30f * unit, Color.white, TextAnchor.MiddleCenter);
            DrawSprite(new Rect(rect.x + 20f * unit, rect.y + 55f * unit, rect.width - 40f * unit, 105f * unit), card.Image);
            Label(new Rect(rect.x, rect.y + 165f * unit, rect.width, 75f * unit), card.Detail, 23f * unit, new Color(0.82f, 0.82f, 0.86f), TextAnchor.MiddleCenter);
            Label(new Rect(rect.x, rect.y + 243f * unit, rect.width, 40f * unit), card.Price, 30f * unit, GoldColor, TextAnchor.MiddleCenter);
            if (usable) return;
            Fill(rect, new Color(0f, 0f, 0f, 0.45f));
            Label(new Rect(rect.x, rect.y + 283f * unit, rect.width, 36f * unit), card.Blocked, 24f * unit, BlockedColor, TextAnchor.MiddleCenter);
        }
        #endregion

        #region DrawSprite - 물고기 그림
        /// <summary>
        /// 그림을 비율을 지키며 area 가운데에 그린다. 그림이 없으면 비워 둔다. DrawCard가 호출한다.
        /// 이유: OnGUI는 Sprite를 바로 그리지 못해서, 원본 그림에서 이 스프라이트가 차지하는 부분(0~1)을 계산해 넘긴다.
        /// </summary>
        private static void DrawSprite(Rect area, Sprite sprite)
        {
            if (sprite == null) return;
            Texture2D texture = sprite.texture; // 스프라이트가 잘려 나온 원본 그림
            Rect part = sprite.rect; // 원본에서 차지하는 부분(픽셀)
            float scale = Mathf.Min(area.width / part.width, area.height / part.height); // 자리에 다 들어가는 가장 큰 배율
            var target = new Rect(0f, 0f, part.width * scale, part.height * scale) { center = area.center };
            GUI.DrawTextureWithTexCoords(target, texture, new Rect(part.x / texture.width, part.y / texture.height, part.width / texture.width, part.height / texture.height));
        }
        #endregion

        #region Fill / Label - 사각형과 글자
        /// <summary>
        /// 사각형을 color로 칠한다. GUI.color는 다음에 그리는 것에도 남으므로 끝에 되돌린다.
        /// </summary>
        private static void Fill(Rect rect, Color color)
        {
            Color before = GUI.color; // 되돌릴 원래 색
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = before;
        }

        /// <summary>
        /// 글자를 쓴다. 창 안의 모든 글자가 여기를 지난다. 글자 모양을 하나만 만들어 크기, 색, 정렬만 바꿔 쓴다.
        /// </summary>
        private void Label(Rect rect, string text, float size, Color color, TextAnchor align)
        {
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true, padding = new RectOffset() };
            style.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            style.alignment = align;
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
        #endregion
    }
}
