using Fishwing.Player;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 상점 창. F를 누르면 줄무늬 차양이 달린 진열대가 위에서 내려오고, 카드를 골라 패시브 스킬을 골드로 산다. 액티브 스킬은 서점(BookShop)에서 판다.
    /// 왼쪽에는 카드 여섯 장, 오른쪽에는 고른 스킬의 설명과 사기 버튼이 있다. 같은 스킬을 여러 번 사서 단계를 올릴 수 있다.
    /// 산 스킬은 PassiveLoadout에 적고, 능력치에 더하는 일은 PlayerCharacter, PlayerController2D, WeightHitter가 한다. 여닫기와 시간 멈춤은 TownWindow가 맡는다.
    /// 그림 파일 없이 HudPanel로 그렸다. 카드의 아이콘은 패시브 에셋의 Icon 칸에 넣으면 나온다.
    /// </summary>
    public class PassiveShop : TownWindow
    {
        /// <summary>진열대에 놓인 카드 한 장</summary>
        private class Card
        {
            public PassiveSkill Passive; // 이 카드가 파는 스킬
            public HudPanel Panel; // 카드 판. 고르면 노란 테두리가 생긴다
            public HudPanel[] Dots; // 단계를 보여 주는 동그라미. 산 만큼 주황색으로 찬다
            public Text Tag; // 아래쪽 가격표
        }

        [Tooltip("파는 패시브 목록(Assets/Data/Passives/PassiveCatalog). 앞에서부터 여섯 개를 놓는다")]
        [SerializeField] private PassiveCatalog catalog; // 물건을 바꿀 때 씬이 아니라 에셋을 고치려고

        [Header("여는 연출")]
        [Tooltip("진열대가 내려오는 시간(초)")]
        [SerializeField, Min(0f)] private float dropTime = 0.45f; // 길면 상점을 열 때마다 기다려야 한다
        [Tooltip("다 내려왔을 때 살짝 넘쳤다 돌아오는 정도. 0 = 넘치지 않음")]
        [SerializeField, Min(0f)] private float overshoot = 0.9f; // 가게 셔터가 툭 멈추는 느낌

        private const int MaxCards = 6; // 놓을 수 있는 카드 수
        private const int Columns = 3; // 한 줄에 놓는 카드 수
        private const float ShownY = -20f; // 다 내려왔을 때 진열대 가운데의 높이
        private const float HiddenY = 1100f; // 숨어 있을 때의 높이. 진열대가 화면 위로 완전히 올라간다
        private const float PickedBorder = 6f; // 고른 카드의 테두리 두께
        private static readonly Vector2 BoardSize = new Vector2(1500f, 800f); // 진열대의 크기
        private static readonly Vector2 CardSize = new Vector2(290f, 340f); // 카드의 크기
        private static readonly Color BoardColor = new Color(0.1f, 0.2f, 0.36f, 0.97f); // 진열대. 마을의 파란 상점 건물과 맞춘 남색
        private static readonly Color CardColor = new Color(0.95f, 0.93f, 0.85f); // 카드. 글자가 잘 읽히는 종이색
        private static readonly Color AwningBlue = new Color(0.2f, 0.5f, 0.85f); // 차양의 파란 줄
        private static readonly Color AwningWhite = new Color(0.96f, 0.97f, 1f); // 차양의 흰 줄
        private static readonly Color DotEmpty = new Color(0.72f, 0.7f, 0.64f); // 아직 안 산 단계

        private RectTransform board; // 진열대 전체. 내려오고 올라갈 때 이것만 움직인다
        private Card[] cards; // 놓인 카드들
        private Text goldText; // 가진 골드
        private Text nameText, aboutText, changeText; // 고른 스킬의 이름, 설명, 바뀌는 능력치
        private Button buyButton; // 사기 버튼
        private Text buyText; // 사기 버튼의 글자
        private Card picked; // 지금 고른 카드. 없으면 null

        #region Build - 창 내용 만들기
        /// <summary>
        /// 진열대, 카드, 설명 판, 차양을 만든다. TownWindow.Awake가 한 번 호출한다.
        /// 차양을 마지막에 만드는 이유: UI는 나중에 만든 자식을 앞에 그려서, 차양이 진열대 윗변을 덮어야 가게처럼 보인다.
        /// </summary>
        protected override void Build(Transform parent)
        {
            HudPanel back = HudParts.NewPanel("Board", parent, HudParts.Middle, new Vector2(0f, HiddenY), BoardSize, BoardColor, 24f);
            board = back.rectTransform;
            int count = Mathf.Min(catalog.Passives.Length, MaxCards); // 놓을 카드 수
            cards = new Card[count];
            for (int i = 0; i < count; i++)
            {
                var place = new Vector2(-560f + i % Columns * 315f, 160f - i / Columns * 365f); // 왼쪽 위부터 오른쪽으로, 한 줄이 차면 아래로
                cards[i] = NewCard(catalog.Passives[i], place);
            }
            BuildInfo();
            BuildAwning();
        }
        #endregion

        #region NewCard - 카드 한 장 만들기
        /// <summary>
        /// 이름, 아이콘 칸, 단계 동그라미, 가격표가 있는 카드를 만든다. 누르면 고른다. Build가 스킬마다 호출한다.
        /// 아이콘이 없으면 그 자리에 능력치 이름을 적는다. 이유: 그림이 준비되기 전에도 무엇을 올려 주는 카드인지 보여야 한다.
        /// </summary>
        private Card NewCard(PassiveSkill passive, Vector2 place)
        {
            var card = new Card { Passive = passive };
            Button button = HudParts.NewButton("Card_" + passive.DisplayName, board, HudParts.Middle, place, CardSize, "", () => Pick(card));
            card.Panel = button.GetComponent<HudPanel>();
            Transform root = card.Panel.transform; // 아래 것들의 부모
            Text title = HudParts.NewBareText("Title", root, HudParts.Middle, new Vector2(0f, 130f), new Vector2(260f, 48f), 34);
            title.text = passive.DisplayName;

            HudPanel frame = HudParts.NewPanel("IconFrame", root, HudParts.Middle, new Vector2(0f, 32f), Vector2.one * 128f, AwningBlue, 64f); // 동그란 아이콘 칸
            if (!HudParts.SetSprite(HudParts.NewImage("Icon", frame.transform, Vector2.one * 96f), passive.Icon))
                HudParts.NewText("Stat", frame.transform, HudParts.Middle, Vector2.zero, new Vector2(108f, 60f), 28, passive.StatName);

            card.Dots = new HudPanel[passive.MaxLevel];
            for (int i = 0; i < card.Dots.Length; i++)
            {
                float x = (i - (card.Dots.Length - 1) * 0.5f) * 34f; // 개수가 몇 개든 가운데로 모이게
                card.Dots[i] = HudParts.NewPanel("Dot", root, HudParts.Middle, new Vector2(x, -58f), Vector2.one * 22f, DotEmpty, 11f);
            }

            HudParts.NewPanel("TagBack", root, HudParts.Middle, new Vector2(0f, -120f), new Vector2(210f, 56f), HudParts.DarkText, 12f); // 가격표의 바탕
            card.Tag = HudParts.NewText("Tag", root, HudParts.Middle, new Vector2(0f, -120f), new Vector2(190f, 48f), 32, "");
            return card;
        }
        #endregion

        #region BuildInfo - 오른쪽 설명 판
        /// <summary>
        /// 고른 스킬의 이름, 설명, 바뀌는 능력치와 가진 골드, 사기와 나가기 버튼을 만든다. Build가 호출한다.
        /// </summary>
        private void BuildInfo()
        {
            HudPanel box = HudParts.NewPanel("Info", board, HudParts.Middle, new Vector2(500f, -22f), new Vector2(420f, 705f), new Color(0.04f, 0.09f, 0.2f, 0.6f), 16f);
            Transform root = box.transform; // 아래 것들의 부모
            goldText = HudParts.NewText("Gold", root, HudParts.Middle, new Vector2(0f, 300f), new Vector2(370f, 50f), 36, "", TextAnchor.MiddleRight);
            goldText.color = HudParts.Exp;
            nameText = HudParts.NewText("Name", root, HudParts.Middle, new Vector2(0f, 215f), new Vector2(370f, 60f), 42, "", TextAnchor.MiddleLeft);
            aboutText = HudParts.NewText("About", root, HudParts.Middle, new Vector2(0f, 100f), new Vector2(370f, 150f), 27, "", TextAnchor.UpperLeft);
            changeText = HudParts.NewText("Change", root, HudParts.Middle, new Vector2(0f, -65f), new Vector2(370f, 110f), 32, "", TextAnchor.MiddleLeft);
            changeText.color = HudParts.Good;
            buyButton = HudParts.NewButton("Buy", root, HudParts.Middle, new Vector2(0f, -195f), new Vector2(370f, 80f), "사기", Buy);
            buyText = buyButton.GetComponentInChildren<Text>();
            HudParts.NewButton("Close", root, HudParts.Middle, new Vector2(0f, -295f), new Vector2(370f, 66f), "나가기", Close);
        }
        #endregion

        #region BuildAwning - 줄무늬 차양과 간판
        /// <summary>
        /// 진열대 위에 파랑과 흰색 줄이 번갈아 나오는 차양과 간판을 만든다. Build가 마지막에 호출한다.
        /// 줄마다 둥근 판을 쓰는 이유: 아래쪽 모서리가 둥글어서 천막 끝처럼 물결 모양이 된다. 위쪽의 둥근 모서리는 가로대로 가린다.
        /// </summary>
        private void BuildAwning()
        {
            const int stripes = 13; // 줄의 수. 홀수라야 양 끝이 모두 파란색이 된다
            float width = (BoardSize.x + 80f) / stripes; // 줄 하나의 폭. 진열대보다 양쪽으로 조금 튀어나온다
            float top = BoardSize.y * 0.5f; // 진열대 윗변의 높이
            for (int i = 0; i < stripes; i++)
                HudParts.NewPanel("Stripe", board, HudParts.Middle, new Vector2((i - (stripes - 1) * 0.5f) * width, top + 5f), new Vector2(width, 110f), i % 2 == 0 ? AwningBlue : AwningWhite, 40f);
            HudParts.NewPanel("Rail", board, HudParts.Middle, new Vector2(0f, top + 45f), new Vector2(BoardSize.x + 100f, 46f), HudParts.DarkText, 14f);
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
            Refresh("어서 오세요!", "패시브 스킬은 사 두기만 하면 늘 효과가 나요. 카드를 눌러 살펴보세요.");
#if DOTWEEN
            board.DOKill();
            board.anchoredPosition = new Vector2(0f, HiddenY);
            board.DOAnchorPosY(ShownY, dropTime).SetEase(Ease.OutBack, overshoot).SetUpdate(true).SetLink(board.gameObject);
#else
            board.anchoredPosition = new Vector2(0f, ShownY);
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
        /// 누른 카드의 설명을 보여 준다. 카드의 버튼이 호출한다.
        /// 누르자마자 사지 않는 이유: 설명을 보려고 눌렀다가 골드를 써 버리면 되돌릴 수 없다(서점과 같다).
        /// </summary>
        private void Pick(Card card)
        {
            Select(card);
            SkillBoardMotion.Punch(card.Panel.transform);
            Refresh(card.Passive.DisplayName, card.Passive.Description);
        }

        /// <summary>
        /// 고른 카드를 기억하고 그 카드에만 노란 테두리를 두른다. null이면 모두 지운다. Pick과 OnOpened가 호출한다.
        /// </summary>
        private void Select(Card card)
        {
            picked = card;
            foreach (Card each in cards) each.Panel.SetStyle(CardColor, HudParts.Exp, each == card ? PickedBorder : 0f, 18f);
        }
        #endregion

        #region Buy - 고른 스킬 사기
        /// <summary>
        /// 다음 단계의 값을 내고 스킬을 한 단계 올린다. 사기 버튼이 호출한다. 골드가 모자라면 카드를 흔들어 알려 준다.
        /// 최대 HP나 SP가 오르면 오른 만큼 바로 채우는 이유: 최대치만 오르면 방금 샀는데 막대가 줄어든 것처럼 보인다.
        /// 산 뒤에도 카드를 고른 채로 두는 이유: 이어서 다음 단계를 살 수 있다.
        /// </summary>
        private void Buy()
        {
            if (picked == null || PassiveLoadout.IsMax(picked.Passive)) return;
            PassiveSkill passive = picked.Passive; // 사려는 스킬
            int price = passive.PriceAt(PassiveLoadout.LevelOf(passive)); // 다음 단계의 가격
            int before = Visitor.Wallet.Gold; // 사기 전 골드. 여기서부터 줄어드는 것을 보여 준다
            if (!Visitor.Wallet.TrySpend(price))
            {
                Refresh(passive.DisplayName, $"{price - before:N0} 골드가 모자라요. 물고기를 잡거나 팔아서 모아 오세요.");
                BookShopMotion.Shake(picked.Panel.rectTransform);
                return;
            }
            float maxHP = Visitor.MaxHP, maxSP = Visitor.MaxSP; // 사기 전 최대치
            PassiveLoadout.Upgrade(passive);
            Visitor.Heal(Visitor.MaxHP - maxHP);
            Visitor.RestoreSP(Visitor.MaxSP - maxSP);
            int level = PassiveLoadout.LevelOf(passive); // 방금 오른 단계
            Refresh(passive.DisplayName, $"{level}단계를 샀어요! 바로 효과가 나요.");
            BookShopMotion.CountGold(goldText, before, Visitor.Wallet.Gold);
            SkillBoardMotion.Punch(picked.Panel.transform);
            SkillBoardMotion.Punch(picked.Dots[level - 1].transform); // 새로 찬 동그라미가 눈에 띄게
        }
        #endregion

        #region Refresh - 글자 새로 넣기
        /// <summary>
        /// 설명 판의 글, 골드, 사기 버튼과 모든 카드의 단계, 가격표를 지금 상태로 다시 적는다. 열 때와 무언가 눌릴 때마다 호출된다.
        /// </summary>
        private void Refresh(string title, string about)
        {
            int gold = Visitor.Wallet.Gold; // 지금 가진 골드
            nameText.text = title;
            aboutText.text = about;
            goldText.text = BookShop.GoldText(gold);
            buyButton.gameObject.SetActive(picked != null);
            changeText.text = "";
            if (picked != null)
            {
                PassiveSkill passive = picked.Passive; // 고른 스킬
                int level = PassiveLoadout.LevelOf(passive); // 지금 단계
                bool max = PassiveLoadout.IsMax(passive); // 더 살 수 없는지
                string now = level > 0 ? passive.AmountText(level) : "+0"; // 지금 오른 양
                changeText.text = passive.StatName + "\n" + (max ? $"{now} (최대)" : $"{now}  >  {passive.AmountText(level + 1)}");
                buyText.text = max ? "모두 샀어요" : $"{passive.PriceAt(level)} 골드로 사기";
                buyText.color = !max && gold < passive.PriceAt(level) ? HudParts.Danger : Color.white; // 못 사면 빨갛게
            }
            foreach (Card card in cards)
            {
                int level = PassiveLoadout.LevelOf(card.Passive); // 이 카드의 단계
                for (int i = 0; i < card.Dots.Length; i++) card.Dots[i].SetFill(i < level ? HudParts.Hp : DotEmpty);
                bool max = PassiveLoadout.IsMax(card.Passive); // 다 샀는지
                card.Tag.text = max ? "최대" : $"{card.Passive.PriceAt(level)} 골드";
                card.Tag.color = !max && gold < card.Passive.PriceAt(level) ? HudParts.Danger : Color.white; // 고르기 전에도 살 수 있는 것이 보이게
            }
        }
        #endregion
    }
}
