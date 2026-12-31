using System.Collections.Generic;
using Fishwing.Data;
using Fishwing.Item;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 상점 창. F를 누르면 줄무늬 차양이 달린 진열대가 위에서 내려오고, 카드를 골라 사기 버튼이나 스페이스바로 아이템을 산다. 카드를 한 번 누른 뒤에는 WASD로 옆 카드로 옮겨 갈 수 있다. 스킬은 서점(BookShop)에서 판다.
    /// 진열된 아이템은 하나씩뿐이라 사면 품절된다. 마을에 다시 오면 아이템 목록(ItemCatalog)에서 새로 뽑아 채운다. 희귀와 전설은 드물게 나온다. 같은 아이템을 여러 번 사 모으면 효과가 쌓인다.
    /// 왼쪽에는 카드와 설명이 있고, 화면 오른쪽은 상점 NPC가 설 자리라 비워 둔다.
    /// 산 아이템은 ItemBag에 넣고, 능력치에 더하는 일은 ItemBag의 설명에 적은 스크립트들이 한다. 여닫기와 시간 멈춤은 TownWindow가 맡는다.
    /// 그림 파일 없이 HudPanel로 그렸다. 카드의 아이콘은 아이템 에셋의 Icon 칸에 넣으면 나온다.
    /// </summary>
    public class ItemShop : TownWindow
    {
        /// <summary>진열대에 놓인 카드 한 장</summary>
        private class Card
        {
            public ItemData Item; // 이 카드가 파는 아이템
            public bool Sold; // 팔렸는지. 카드마다 하나뿐이라 한 번 사면 끝이다
            public HudPanel Panel; // 카드 판. 고르면 노란 테두리가 생긴다
            public CanvasGroup Group; // 카드 전체의 투명도. 팔리면 흐려진다
            public Text Owned; // 가진 개수("x2")
            public Text Tag; // 아래쪽 가격표
        }

        [Tooltip("아이템 목록(Assets/02.Data/ScriptableData/Item/ItemCatalog). 여기에서 여섯 개를 뽑아 놓는다")]
        [SerializeField] private ItemCatalog catalog; // 물건을 바꿀 때 씬이 아니라 표를 고치려고

        [Header("NPC")]
        [Tooltip("오른쪽 빈 자리에 설 상점 NPC 그림. 비우면 자리만 비어 있다")]
        [SerializeField] private Sprite npcImage; // 그림이 준비되면 넣는다

        [Header("여는 연출")]
        [Tooltip("진열대가 내려오는 시간(초)")]
        [SerializeField, Min(0f)] private float dropTime = 0.45f; // 길면 상점을 열 때마다 기다려야 한다
        [Tooltip("다 내려왔을 때 살짝 넘쳤다 돌아오는 정도. 0 = 넘치지 않음")]
        [SerializeField, Min(0f)] private float overshoot = 0.9f; // 가게 셔터가 툭 멈추는 느낌

        private const int MaxCards = 6; // 놓을 수 있는 카드 수
        private const int Columns = 3; // 한 줄에 놓는 카드 수
        private const float BoardX = -180f; // 진열대 가운데의 가로 자리. 오른쪽에 NPC 자리를 남기려고 왼쪽으로 치우쳐 있다
        private const float ShownY = -20f; // 다 내려왔을 때 진열대 가운데의 높이
        private const float HiddenY = 1100f; // 숨어 있을 때의 높이. 진열대가 화면 위로 완전히 올라간다
        private const float PickedBorder = 6f; // 고른 카드의 테두리 두께
        private const float IconFrameSize = 132f; // 동그란 아이콘 칸의 지름
        private const float IconBorder = 5f; // 아이콘 칸의 등급 색 테두리 두께
        private const float IconSize = 112f; // 아이콘 그림의 크기. 그림 둘레가 투명해서 칸에 거의 꽉 차게 넣는다
        private const float SoldAlpha = 0.35f; // 팔린 카드의 투명도
        private static readonly Vector2 BoardSize = new Vector2(1240f, 800f); // 진열대의 크기
        private static readonly Vector2 CardSize = new Vector2(250f, 340f); // 카드의 크기
        private static readonly Vector2 NpcPlace = new Vector2(700f, -70f); // NPC 자리의 가운데(화면 가운데 기준)
        private static readonly Vector2 NpcSize = new Vector2(460f, 900f); // NPC 자리의 크기. 그림은 비율을 지키며 이 안에 들어간다
        private static readonly Color BoardColor = new Color(0.1f, 0.2f, 0.36f, 0.97f); // 진열대. 마을의 파란 상점 건물과 맞춘 남색
        private static readonly Color CardColor = new Color(0.95f, 0.93f, 0.85f); // 카드. 글자가 잘 읽히는 종이색
        private static readonly Color IconBack = new Color(0.11f, 0.17f, 0.28f); // 아이콘 칸의 바탕. 밝은 테두리가 살아나는 남색
        private static readonly Color FlavorColor = new Color(0.72f, 0.8f, 0.92f); // 분위기 글. 효과 설명보다 흐리게 해서 구분한다
        private static readonly Color AwningBlue = new Color(0.2f, 0.5f, 0.85f); // 차양의 파란 줄
        private static readonly Color AwningWhite = new Color(0.96f, 0.97f, 1f); // 차양의 흰 줄

        public static readonly Color[] TierColors = { new Color(0.45f, 0.6f, 0.72f), new Color(0.3f, 0.72f, 0.36f), new Color(0.95f, 0.4f, 0.2f) }; // 일반, 희귀, 전설의 색. 글자를 읽지 않아도 귀한 것이 보이게. ItemTier 순서와 같다. 메뉴의 아이템 칸(ItemBoard)도 읽는다

        private RectTransform board; // 진열대 전체. 내려오고 올라갈 때 이것만 움직인다
        private Card[] cards; // 놓인 카드들
        private Text goldText; // 가진 골드
        private Text nameText, tierText, aboutText, flavorText, changeText; // 고른 아이템의 이름, 등급, 설명, 분위기 글, 바뀌는 능력치
        private Button buyButton; // 사기 버튼
        private Text buyText; // 사기 버튼의 글자
        private Card picked; // 지금 고른 카드. 없으면 null
        private int cursor = -1; // 마지막으로 고른 카드의 번호. 사고 나면 picked는 비지만, WASD는 산 자리에서 이어 간다. 아직 안 골랐으면 -1

        #region Build - 창 내용 만들기
        /// <summary>
        /// 진열할 아이템을 뽑고 진열대, 카드, 설명 판, 차양, NPC 자리를 만든다. TownWindow.Awake가 마을 씬이 열릴 때 한 번 호출한다.
        /// 여기서 뽑는 이유: 마을에 있는 동안은 창을 닫았다 열어도 물건이 그대로고, 전투에 다녀와 씬이 다시 열리면 저절로 새 물건이 들어온다.
        /// 차양을 진열대에서 마지막에 만드는 이유: UI는 나중에 만든 자식을 앞에 그려서, 차양이 진열대 윗변을 덮어야 가게처럼 보인다.
        /// </summary>
        protected override void Build(Transform parent)
        {
            Image npc = HudParts.NewImage("Npc", parent, NpcSize); // NPC 자리
            npc.rectTransform.anchoredPosition = NpcPlace;
            HudParts.SetSprite(npc, npcImage);

            HudPanel back = HudParts.NewPanel("Board", parent, HudParts.Middle, new Vector2(BoardX, HiddenY), BoardSize, BoardColor, 24f);
            board = back.rectTransform;
            List<ItemData> stock = catalog.Pick(MaxCards); // 이번에 진열할 아이템
            cards = new Card[stock.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                var place = new Vector2(-470f + i % Columns * 270f, 160f - i / Columns * 365f); // 왼쪽 위부터 오른쪽으로, 한 줄이 차면 아래로
                cards[i] = NewCard(stock[i], place);
            }
            BuildInfo();
            BuildAwning();
        }
        #endregion

        #region NewCard - 카드 한 장 만들기
        /// <summary>
        /// 이름, 아이콘 칸, 등급, 가진 개수, 가격표가 있는 카드를 만든다. 누르면 고른다. Build가 아이템마다 호출한다.
        /// 아이콘이 없으면 그 자리에 능력치 이름을 적는다. 이유: 그림이 준비되기 전에도 무엇을 올려 주는 카드인지 보여야 한다.
        /// 아이콘 칸을 어둡게 칠하는 이유: 아이템 그림은 배경 없이 등급 색 테두리만 있어서, 칸까지 등급 색이면 테두리가 묻힌다.
        /// CanvasGroup을 붙이는 이유: 팔렸을 때 카드 안의 글자와 그림을 하나씩 고치지 않고 한꺼번에 흐리게 할 수 있다.
        /// </summary>
        private Card NewCard(ItemData item, Vector2 place)
        {
            var card = new Card { Item = item };
            Button button = HudParts.NewButton("Card_" + item.DisplayName, board, HudParts.Middle, place, CardSize, "", () => Pick(card));
            card.Panel = button.GetComponent<HudPanel>();
            card.Group = button.gameObject.AddComponent<CanvasGroup>();
            Transform root = card.Panel.transform; // 아래 것들의 부모
            Text title = HudParts.NewBareText("Title", root, HudParts.Middle, new Vector2(0f, 130f), new Vector2(226f, 48f), 34);
            title.text = item.DisplayName;

            HudPanel frame = HudParts.NewPanel("IconFrame", root, HudParts.Middle, new Vector2(0f, 32f), Vector2.one * IconFrameSize, IconBack, IconFrameSize * 0.5f); // 동그란 아이콘 칸
            frame.SetStyle(IconBack, TierColors[(int)item.Tier], IconBorder, IconFrameSize * 0.5f); // 등급 색은 테두리로 보여 준다
            if (!HudParts.SetSprite(HudParts.NewImage("Icon", frame.transform, Vector2.one * IconSize), item.Icon))
                HudParts.NewText("Stat", frame.transform, HudParts.Middle, Vector2.zero, new Vector2(108f, 60f), 28, item.StatName);

            card.Owned = HudParts.NewBareText("Owned", root, HudParts.Middle, new Vector2(82f, -22f), new Vector2(70f, 40f), 32); // 아이콘 오른쪽 아래
            HudParts.NewBareText("Tier", root, HudParts.Middle, new Vector2(0f, -62f), new Vector2(200f, 36f), 26).text = item.TierName;
            HudParts.NewPanel("TagBack", root, HudParts.Middle, new Vector2(0f, -120f), new Vector2(200f, 56f), HudParts.DarkText, 12f); // 가격표의 바탕
            card.Tag = HudParts.NewText("Tag", root, HudParts.Middle, new Vector2(0f, -120f), new Vector2(180f, 48f), 32, "");
            return card;
        }
        #endregion

        #region BuildInfo - 카드 옆 설명 판
        /// <summary>
        /// 고른 아이템의 이름, 등급, 설명, 분위기 글, 바뀌는 능력치와 가진 골드, 사기와 나가기 버튼을 만든다. Build가 호출한다.
        /// </summary>
        private void BuildInfo()
        {
            HudPanel box = HudParts.NewPanel("Info", board, HudParts.Middle, new Vector2(405f, -22f), new Vector2(380f, 705f), new Color(0.04f, 0.09f, 0.2f, 0.6f), 16f);
            Transform root = box.transform; // 아래 것들의 부모
            goldText = HudParts.NewText("Gold", root, HudParts.Middle, new Vector2(0f, 300f), new Vector2(332f, 50f), 36, "", TextAnchor.MiddleRight);
            goldText.color = HudParts.Exp;
            nameText = HudParts.NewText("Name", root, HudParts.Middle, new Vector2(0f, 235f), new Vector2(332f, 56f), 42, "", TextAnchor.MiddleLeft);
            tierText = HudParts.NewText("TierName", root, HudParts.Middle, new Vector2(0f, 190f), new Vector2(332f, 34f), 27, "", TextAnchor.MiddleLeft);
            aboutText = HudParts.NewText("About", root, HudParts.Middle, new Vector2(0f, 98f), new Vector2(332f, 130f), 27, "", TextAnchor.UpperLeft);
            flavorText = HudParts.NewText("Flavor", root, HudParts.Middle, new Vector2(0f, -8f), new Vector2(332f, 70f), 22, "", TextAnchor.MiddleLeft);
            flavorText.color = FlavorColor;
            changeText = HudParts.NewText("Change", root, HudParts.Middle, new Vector2(0f, -98f), new Vector2(332f, 96f), 32, "", TextAnchor.MiddleLeft);
            changeText.color = HudParts.Good;
            buyButton = HudParts.NewButton("Buy", root, HudParts.Middle, new Vector2(0f, -195f), new Vector2(332f, 80f), "사기", Buy);
            buyText = buyButton.GetComponentInChildren<Text>();
            HudParts.NewButton("Close", root, HudParts.Middle, new Vector2(0f, -295f), new Vector2(332f, 66f), "나가기", Close);
        }
        #endregion

        #region BuildAwning - 줄무늬 차양과 간판
        /// <summary>
        /// 진열대 위에 파랑과 흰색 줄이 번갈아 나오는 차양과 간판을 만든다. Build가 마지막에 호출한다.
        /// 줄마다 둥근 판을 쓰는 이유: 아래쪽 모서리가 둥글어서 천막 끝처럼 물결 모양이 된다. 위쪽의 둥근 모서리는 가로대로 가린다.
        /// </summary>
        private void BuildAwning()
        {
            const int stripes = 11; // 줄의 수. 홀수라야 양 끝이 모두 파란색이 된다
            float width = (BoardSize.x + 50f) / stripes; // 줄 하나의 폭. 진열대보다 양쪽으로 조금 튀어나온다
            float top = BoardSize.y * 0.5f; // 진열대 윗변의 높이
            for (int i = 0; i < stripes; i++)
                HudParts.NewPanel("Stripe", board, HudParts.Middle, new Vector2((i - (stripes - 1) * 0.5f) * width, top + 5f), new Vector2(width, 110f), i % 2 == 0 ? AwningBlue : AwningWhite, 40f);
            HudParts.NewPanel("Rail", board, HudParts.Middle, new Vector2(0f, top + 45f), new Vector2(BoardSize.x + 70f, 46f), HudParts.DarkText, 14f);
            HudParts.NewPanel("Sign", board, HudParts.Middle, new Vector2(0f, top + 40f), new Vector2(300f, 84f), HudParts.DarkText, 18f, 5f);
            HudParts.NewText("SignText", board, HudParts.Middle, new Vector2(0f, top + 40f), new Vector2(260f, 64f), 46, "상점");
        }
        #endregion

        #region OnOpened - 진열대 내리기
        /// <summary>
        /// 고른 카드를 지우고 진열대를 화면 위에서 내린다. 창이 열리기 직전에 TownWindow가 호출한다.
        /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰(timeScale 0) 있어서, 없으면 진열대도 멈춰 서 내려오지 않는다.
        /// DOTween이 없으면 바로 내려온 자리에 놓는다.
        /// </summary>
        protected override void OnOpened()
        {
            Select(null);
            cursor = -1;
            Refresh("어서 오세요!", "아이템은 가지고만 있어도 효과가 나고, 같은 것을 모으면 쌓여요. 물건은 하나씩뿐이에요.");
#if DOTWEEN
            board.DOKill();
            board.anchoredPosition = new Vector2(BoardX, HiddenY);
            board.DOAnchorPosY(ShownY, dropTime).SetEase(Ease.OutBack, overshoot).SetUpdate(true).SetLink(board.gameObject);
#else
            board.anchoredPosition = new Vector2(BoardX, ShownY);
#endif
        }
        #endregion

        #region PlayClose - 진열대 올리기
        /// <summary>
        /// 진열대를 화면 위로 올리고, 다 올라가면 done을 불러 창을 닫는다. TownWindow.Close가 호출한다.
        /// 내려올 때보다 빠른 이유: 나가려고 누른 뒤에는 기다리는 시간이 더 길게 느껴진다(서점과 같다).
        /// </summary>
        protected override void PlayClose(System.Action done)
        {
#if DOTWEEN
            board.DOKill();
            board.DOAnchorPosY(HiddenY, dropTime * 0.5f).SetEase(Ease.InCubic).SetUpdate(true).SetLink(board.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }
        #endregion

        #region Pick / Select - 카드 고르기
        /// <summary>
        /// 누른 카드의 설명을 보여 준다. 카드의 버튼과 WASD(Move)가 호출한다. 이미 팔린 카드는 고를 수 없다.
        /// 누르자마자 사지 않는 이유: 설명을 보려고 눌렀다가 골드를 써 버리면 되돌릴 수 없다(서점과 같다).
        /// </summary>
        private void Pick(Card card)
        {
            if (card.Sold) return;
            Select(card);
            cursor = System.Array.IndexOf(cards, card);
            SkillBoardMotion.Punch(card.Panel.transform);
            Refresh(card.Item.DisplayName, card.Item.Description);
        }

        /// <summary>
        /// 고른 카드를 기억하고 그 카드에만 노란 테두리를 두른다. null이면 모두 지운다. Pick, Buy, OnOpened가 호출한다.
        /// </summary>
        private void Select(Card card)
        {
            picked = card;
            foreach (Card each in cards) each.Panel.SetStyle(CardColor, HudParts.Exp, each == card ? PickedBorder : 0f, 18f);
        }
        #endregion

        #region Move - WASD로 카드 옮기기
        /// <summary>
        /// 누른 방향의 카드를 고른다. TownWindow.Update가 호출한다. 고를 카드가 없으면 그대로 있다.
        /// 카드를 한 번 누르기 전에는 움직이지 않는다. 이유: 어디서 출발할지 정해지지 않았다.
        /// </summary>
        protected override void Move(int x, int y)
        {
            if (cursor < 0) return;
            int next = NextIndex(cursor, x, y, cards.Length, Columns, i => !cards[i].Sold); // 옮겨 갈 카드
            if (next >= 0) Pick(cards[next]);
        }
        #endregion

        #region Confirm - 스페이스바로 사기
        /// <summary>
        /// 스페이스바를 누르면 사기 버튼을 누른 것과 똑같이 고른 아이템을 산다. TownWindow.Update가 호출한다.
        /// Buy를 그대로 부르는 이유: 고른 카드가 없을 때와 골드가 모자랄 때의 처리가 버튼과 같아진다.
        /// </summary>
        protected override void Confirm() => Buy();
        #endregion

        #region Buy - 고른 아이템 사기
        /// <summary>
        /// 값을 내고 아이템을 하나 얻은 뒤 그 카드를 품절로 만든다. 사기 버튼과 스페이스바(Confirm)가 호출한다. 골드가 모자라면 카드를 흔들어 알려 준다.
        /// 최대 HP나 SP가 오르면 오른 만큼 바로 채우는 이유: 최대치만 오르면 방금 샀는데 막대가 줄어든 것처럼 보인다.
        /// </summary>
        private void Buy()
        {
            if (picked == null) return; // 팔린 카드는 고를 수 없으므로 따로 확인하지 않는다
            Card card = picked; // 사려는 카드
            ItemData item = card.Item; // 사려는 아이템
            int before = Visitor.Wallet.Gold; // 사기 전 골드. 여기서부터 줄어드는 것을 보여 준다
            if (!Visitor.Wallet.TrySpend(item.Price))
            {
                Refresh(item.DisplayName, $"{item.Price - before:N0} 골드가 모자라요. 물고기를 잡거나 팔아서 모아 오세요.");
                BookShopMotion.Shake(card.Panel.rectTransform);
                return;
            }
            float maxHP = Visitor.MaxHP, maxSP = Visitor.MaxSP; // 사기 전 최대치
            ItemBag.Add(item);
            Visitor.Heal(Visitor.MaxHP - maxHP);
            Visitor.RestoreSP(Visitor.MaxSP - maxSP);
            card.Sold = true;
            Select(null);
            int count = ItemBag.CountOf(item); // 이제 가진 개수
            Refresh(item.DisplayName, $"{item.PickupText}\n이제 {count}개를 가졌어요.\n{item.StatName} {item.AmountText(count)}");
            BookShopMotion.CountGold(goldText, before, Visitor.Wallet.Gold);
            SkillBoardMotion.Punch(card.Panel.transform);
        }
        #endregion

        #region OnGoldChanged - 창이 열린 채 골드가 바뀔 때
        /// <summary>
        /// 보고 있던 설명은 그대로 두고 골드 숫자와 살 수 있는지를 나타내는 글자색을 새로 적는다. TownWindow.ShowNewGold가 호출한다.
        /// CountGold를 이어서 부르는 이유: 앞서 숫자가 세어지는 중이었으면 그것을 멈춰야 옛 숫자로 되돌아가지 않는다.
        /// </summary>
        protected override void OnGoldChanged(int before)
        {
            Refresh(nameText.text, aboutText.text);
            BookShopMotion.CountGold(goldText, before, Visitor.Wallet.Gold);
        }
        #endregion

        #region Refresh - 글자 새로 넣기
        /// <summary>
        /// 설명 판의 글, 골드, 사기 버튼과 모든 카드의 개수, 가격표를 지금 상태로 다시 적는다. 열 때와 무언가 눌릴 때마다 호출된다.
        /// </summary>
        private void Refresh(string title, string about)
        {
            int gold = Visitor.Wallet.Gold; // 지금 가진 골드
            nameText.text = title;
            aboutText.text = about;
            goldText.text = BookShop.GoldText(gold);
            buyButton.gameObject.SetActive(picked != null);
            changeText.text = tierText.text = flavorText.text = "";
            if (picked != null)
            {
                ItemData item = picked.Item; // 고른 아이템
                int count = ItemBag.CountOf(item); // 이미 가진 개수
                tierText.text = item.TierName;
                tierText.color = TierColors[(int)item.Tier];
                flavorText.text = item.FlavorText;
                changeText.text = $"{item.StatName}\n{item.AmountText(count)}  >  {item.AmountText(count + 1)}"; // 사기 전 > 산 뒤
                buyText.text = $"{item.Price} 골드로 사기";
                buyText.color = gold < item.Price ? HudParts.Danger : Color.white; // 못 사면 빨갛게
            }
            foreach (Card card in cards)
            {
                int count = ItemBag.CountOf(card.Item); // 가진 개수
                card.Owned.text = count > 0 ? $"x{count}" : ""; // 처음 보는 아이템에는 적지 않는다
                card.Tag.text = card.Sold ? "품절" : $"{card.Item.Price} 골드";
                card.Tag.color = !card.Sold && gold < card.Item.Price ? HudParts.Danger : Color.white; // 고르기 전에도 살 수 있는 것이 보이게
                card.Group.alpha = card.Sold ? SoldAlpha : 1f;
            }
        }
        #endregion
    }
}
