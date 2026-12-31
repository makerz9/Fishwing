using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 서점 창. F를 누르면 책장 매대가 화면 아래에서 올라오고, 꽂힌 스킬북을 골라 골드로 산다. 책을 한 번 누른 뒤에는 WASD로 옆 책으로 옮겨 가고 스페이스바로 살 수 있다. 스킬만 팔고, 아이템은 상점(ItemShop)에서 판다.
    /// 그리는 순서는 책장(bookshelf) → 책 → 턱(bookshelffence)이다. 턱이 책보다 앞에 있어야 책 아래쪽이 가려져 매대에 꽂힌 것처럼 보인다.
    /// 캐릭터가 처음부터 가진 스킬(PlayerData의 Start Skills)은 꽂지 않는다. 그래서 매대는 캐릭터마다 다르다.
    /// 산 책은 책장에서 빠져나오고 그 자리는 품절로 비어 있다. 움직임은 BookShopMotion이 맡는다.
    /// 배운 스킬은 SkillLoadout에 적고, 네 칸에 넣는 것은 출항 창(StageSelect)에서 한다. 여닫기와 시간 멈춤은 TownWindow가 맡는다.
    /// </summary>
    public class BookShop : TownWindow
    {
        /// <summary>매대에 꽂힌 책 한 권</summary>
        private class Book
        {
            public MaceSkill Skill; // 이 책으로 배우는 스킬
            public RectTransform Cover; // 책. 고르면 위로 올라온다
            public Vector2 Home; // 꽂혀 있을 때의 자리
            public Text Tag; // 턱에 붙은 가격표
        }

        [Tooltip("파는 스킬 목록(Assets/02.Data/ScriptableData/Skill/Resources/SkillCatalog). 캐릭터의 기본 스킬을 빼고 앞에서부터 여섯 개를 꽂는다")]
        [SerializeField] private SkillCatalog catalog; // 출항 창과 같은 목록을 쓴다

        [Header("그림")]
        [Tooltip("책장 그림(Imported/bookshelf_cut)")]
        [SerializeField] private Sprite shelfImage; // 책 뒤에 그린다
        [Tooltip("위 칸의 턱(bookshelffence_0)")]
        [SerializeField] private Sprite upperFence; // 책 앞에 그린다
        [Tooltip("아래 칸의 턱(bookshelffence_1)")]
        [SerializeField] private Sprite lowerFence; // 책 앞에 그린다

        [Header("올라오는 연출")]
        [Tooltip("매대가 올라오는 시간(초)")]
        [SerializeField, Min(0f)] private float riseTime = 0.55f; // 길면 서점을 열 때마다 기다려야 한다
        [Tooltip("다 올라왔을 때 살짝 넘쳤다 돌아오는 정도. 0 = 넘치지 않음")]
        [SerializeField, Min(0f)] private float overshoot = 1.1f; // 묵직한 가구가 툭 멈추는 느낌
        [Tooltip("고른 책이 올라오는 높이(책장 그림의 픽셀)")]
        [SerializeField] private float liftHeight = 22f; // 어느 책을 골랐는지 보이게

        [Header("구매 연출")]
        [Tooltip("산 책이 책장 가운데로 나오는 시간(초)")]
        [SerializeField, Min(0f)] private float pullTime = 0.4f; // 길면 여러 권 살 때 답답하다
        [Tooltip("산 책이 가운데에 머무는 시간(초)")]
        [SerializeField, Min(0f)] private float showTime = 0.35f; // 무엇을 샀는지 알아볼 시간

        // 아래 숫자는 모두 책장 그림(1436 x 1095)의 픽셀이다. 왼쪽 위가 (0, 0)이라 그림판에서 잰 값을 그대로 쓸 수 있다
        private static readonly Vector2 ShelfSize = new Vector2(1436f, 1095f); // 책장 그림의 크기
        private static readonly Vector2[] BookPlaces = // 책의 가운데. 위 칸 셋, 아래 칸 셋
        {
            new Vector2(376f, 325f), new Vector2(719f, 325f), new Vector2(1062f, 325f),
            new Vector2(350f, 670f), new Vector2(718f, 670f), new Vector2(1086f, 670f),
        };
        private static readonly float[] TagHeights = { 461f, 814f }; // 위, 아래 턱의 가운데 높이. 가격표를 붙인다
        private static readonly Vector2 IconPlace = new Vector2(12f, -22f); // 책 가운데에서 아이콘 칸까지. 이름표와 같은 줄에 맞추고, 턱에 가려지지 않게 이름표 바로 아래에 둔다
        private const float IconSize = 104f; // 아이콘 칸 한 변의 길이
        private const int Columns = 3; // 한 줄에 꽂는 책 수
        private const float ShelfScale = 0.92f; // 화면에 보일 때의 배율. 위에 설명 판을 놓을 자리를 남긴다
        private const float ShelfY = -165f; // 다 올라왔을 때 책장 가운데의 높이. 바닥이 화면 아래에 닿는다
        private const float HiddenY = -1080f; // 숨어 있을 때의 높이. 책장이 화면 아래로 완전히 내려간다

        private RectTransform shelf; // 책장, 책, 턱을 한꺼번에 움직이는 부모
        private Book[] books; // 꽂힌 책들. 처음 열기 전에는 null
        private Text goldText; // 가진 골드
        private Text nameText, aboutText; // 고른 책의 이름과 설명
        private Button buyButton; // 사기 버튼
        private Text buyText; // 사기 버튼의 글자
        private Book picked; // 지금 고른 책. 없으면 null
        private int cursor = -1; // 마지막으로 고른 책의 번호. 사고 나면 picked는 비지만, WASD는 산 자리에서 이어 간다. 아직 안 골랐으면 -1

        #region Build - 창 내용 만들기
        /// <summary>
        /// 빈 책장과 설명 판을 만든다. TownWindow.Awake가 한 번 호출한다. 책은 처음 열 때 Stock이 꽂는다.
        /// </summary>
        protected override void Build(Transform parent)
        {
            shelf = HudParts.NewRect("Shelf", parent, HudParts.Middle, new Vector2(0f, HiddenY), ShelfSize);
            shelf.localScale = Vector3.one * ShelfScale;
            HudParts.SetSprite(HudParts.NewImage("Bookshelf", shelf, ShelfSize), shelfImage);
            BuildInfo(parent);
        }
        #endregion

        #region Stock - 매대에 책 꽂기
        /// <summary>
        /// 캐릭터가 처음부터 가진 스킬을 뺀 책과 턱, 가격표를 만든다. 서점을 처음 열 때 OnOpened가 한 번 호출한다.
        /// Build가 아니라 여기서 하는 이유: Build는 Awake에서 불려서, 캐릭터의 기본 스킬이 아직 정해지지 않았을 수 있다.
        /// 만드는 순서가 곧 그리는 순서다. 이유: UI는 나중에 만든 자식을 앞에 그린다.
        /// </summary>
        private void Stock()
        {
            MaceSkill[] forSale = System.Array.FindAll(catalog.Skills, s => !SkillLoadout.IsStarter(s)); // 팔 스킬
            if (forSale.Length > BookPlaces.Length) Debug.LogWarning($"서점에 팔 스킬이 {forSale.Length}개인데 자리는 {BookPlaces.Length}개뿐이라 뒤의 스킬은 꽂지 못합니다.", this);
            int count = Mathf.Min(forSale.Length, BookPlaces.Length); // 꽂을 책 수. 자리는 여섯 개뿐이다
            books = new Book[count];
            for (int i = 0; i < count; i++) books[i] = NewBook(forSale[i], BookPlaces[i]);
            AddFence(upperFence, new Vector2(714.1f, 441.2f), 0.803f);
            AddFence(lowerFence, new Vector2(717.9f, 893.8f), 0.815f);
            for (int i = 0; i < count; i++)
                books[i].Tag = HudParts.NewText("Tag", shelf, HudParts.Middle, OnShelf(new Vector2(BookPlaces[i].x, TagHeights[i / Columns])), new Vector2(260f, 56f), 36, "");
        }
        #endregion

        #region OnShelf - 그림의 픽셀을 UI 자리로 바꾸기
        /// <summary>
        /// 책장 그림에서 잰 픽셀(왼쪽 위가 0, 아래로 +)을 책장 가운데 기준의 UI 자리(위로 +)로 바꾼다. 책, 턱, 가격표를 놓을 때 쓴다.
        /// </summary>
        private static Vector2 OnShelf(Vector2 pixel) => new Vector2(pixel.x - ShelfSize.x * 0.5f, ShelfSize.y * 0.5f - pixel.y);
        #endregion

        #region NewBook - 책 한 권 만들기
        /// <summary>
        /// 스킬의 잔상 색으로 표지를 칠한 책을 만든다. 누르면 고른다. Stock이 책마다 호출한다.
        /// 표지 가운데의 아이콘 칸에는 스킬 에셋의 Icon이 들어간다. 없으면 빈 칸만 보인다. 이유: 나중에 에셋에 그림을 넣기만 하면 되고, 같은 그림이 출항 창과 전투 화면에도 나온다.
        /// </summary>
        private Book NewBook(MaceSkill skill, Vector2 pixel)
        {
            var size = new Vector2(196f, 250f); // 책의 크기
            var book = new Book { Skill = skill, Home = OnShelf(pixel) };
            Button button = HudParts.NewButton("Book_" + skill.DisplayName, shelf, HudParts.Middle, book.Home, size, "", () => Pick(book));
            HudPanel cover = button.GetComponent<HudPanel>(); // 표지
            Color color = Color.Lerp(skill.TrailColor, new Color(0.1f, 0.1f, 0.25f), 0.25f); // 잔상 색 그대로는 너무 밝아 흰 글자가 안 읽힌다
            color.a = 1f;
            var ink = new Color(0.01f, 0.01f, 0.12f); // 책장 그림의 외곽선과 같은 남색
            cover.SetStyle(color, ink, 7f, 14f);
            book.Cover = cover.rectTransform;
            HudPanel spine = HudParts.NewPanel("Spine", cover.transform, HudParts.Middle, new Vector2(-73f, 0f), new Vector2(24f, 236f), Color.Lerp(color, ink, 0.35f), 4f); // 왼쪽 책등
            spine.raycastTarget = false;
            HudParts.NewPanel("Label", cover.transform, HudParts.Middle, new Vector2(12f, 72f), new Vector2(142f, 62f), new Color(1f, 0.96f, 0.86f), 8f);
            Text title = HudParts.NewText("Title", cover.transform, HudParts.Middle, new Vector2(12f, 72f), new Vector2(132f, 54f), 28, skill.DisplayName);
            title.color = HudParts.DarkText;
            title.GetComponent<Shadow>().enabled = false;
            HudPanel frame = HudParts.NewPanel("IconFrame", cover.transform, HudParts.Middle, IconPlace, Vector2.one * IconSize, Color.Lerp(color, ink, 0.35f), 10f); // 아이콘 칸. 그림이 없어도 자리가 보인다
            HudParts.SetSprite(HudParts.NewImage("Icon", frame.transform, Vector2.one * (IconSize - 6f)), skill.Icon);
            return book;
        }
        #endregion

        #region AddFence - 턱 붙이기
        /// <summary>
        /// 책 앞에 턱을 붙인다. pixel은 책장 그림에서 턱 그림의 가운데가 올 자리, scale은 책장에 맞춘 배율이다. Stock이 책을 다 만든 뒤 호출한다.
        /// 배율이 따로 있는 이유: 턱 그림이 책장 그림보다 크게 그려져 있어서, 책장에 이미 그려진 턱과 폭이 같아지게 줄여야 한다.
        /// </summary>
        private void AddFence(Sprite sprite, Vector2 pixel, float scale)
        {
            Vector2 size = sprite != null ? sprite.rect.size * scale : Vector2.zero; // 턱의 크기
            Image image = HudParts.NewImage("Fence", shelf, size);
            image.rectTransform.anchoredPosition = OnShelf(pixel);
            HudParts.SetSprite(image, sprite);
        }
        #endregion

        #region BuildInfo - 위쪽 설명 판
        /// <summary>
        /// 화면 위에 고른 책의 이름과 설명, 가진 골드, 사기와 나가기 버튼을 만든다. Build가 호출한다.
        /// 출항 안내(Hint)를 설명과 따로 두는 이유: 책을 고르면 설명은 바뀌지만, 배운 스킬을 어디서 넣는지는 언제 봐도 있어야 한다.
        /// </summary>
        private void BuildInfo(Transform parent)
        {
            HudPanel box = HudParts.NewPanel("Info", parent, HudParts.Middle, new Vector2(0f, 412f), new Vector2(1240f, 240f), HudParts.Back, 12f);
            Transform root = box.transform; // 아래 것들의 부모
            nameText = HudParts.NewText("Name", root, HudParts.Middle, new Vector2(-190f, 78f), new Vector2(780f, 52f), 42, "", TextAnchor.MiddleLeft);
            aboutText = HudParts.NewText("About", root, HudParts.Middle, new Vector2(-190f, 0f), new Vector2(780f, 100f), 26, "", TextAnchor.MiddleLeft);
            Text hint = HudParts.NewText("Hint", root, HudParts.Middle, new Vector2(-190f, -84f), new Vector2(780f, 36f), 24, "스킬은 출항 전에 설정할 수 있습니다.", TextAnchor.MiddleLeft); // 책을 골라도 바뀌지 않는 안내
            hint.color = new Color(0.7f, 0.85f, 1f); // 설명과 구분되는 옅은 하늘색
            goldText = HudParts.NewText("Gold", root, HudParts.Middle, new Vector2(420f, 68f), new Vector2(320f, 44f), 32, "", TextAnchor.MiddleRight);
            goldText.color = HudParts.Exp;
            buyButton = HudParts.NewButton("Buy", root, HudParts.Middle, new Vector2(420f, 2f), new Vector2(320f, 64f), "사기", Buy);
            buyText = buyButton.GetComponentInChildren<Text>();
            HudParts.NewButton("Close", root, HudParts.Middle, new Vector2(420f, -68f), new Vector2(320f, 54f), "나가기", Close);
        }
        #endregion

        #region OnOpened - 매대 올리기
        /// <summary>
        /// 고른 책을 지우고, 팔린 책은 빼 둔 채로 매대를 화면 아래에서 올린다. 창이 열리기 직전에 TownWindow가 호출한다.
        /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰(timeScale 0) 있어서, 없으면 매대도 멈춰 서 올라오지 않는다.
        /// DOTween이 없으면 바로 올라온 자리에 놓는다.
        /// </summary>
        protected override void OnOpened()
        {
            if (books == null) Stock();
            picked = null;
            cursor = -1;
            foreach (Book book in books)
            {
                BookShopMotion.Finish(book.Cover); // 지난번 구매 연출이 남아 있으면 끝낸다
                book.Cover.gameObject.SetActive(!IsSold(book.Skill));
                Lift(book, 0f, true);
            }
            Refresh("스킬북을 골라 주세요", "액티브 스킬을 배울 수 있어요. 책을 누르면 설명이 나와요.");
#if DOTWEEN
            shelf.DOKill();
            shelf.anchoredPosition = new Vector2(0f, HiddenY);
            shelf.DOAnchorPosY(ShelfY, riseTime).SetEase(Ease.OutBack, overshoot).SetUpdate(true).SetLink(shelf.gameObject);
#else
            shelf.anchoredPosition = new Vector2(0f, ShelfY);
#endif
        }
        #endregion

        #region PlayClose - 매대 내리기
        /// <summary>
        /// 매대를 화면 아래로 내리고, 다 내려가면 done을 불러 창을 닫는다. TownWindow.Close가 호출한다.
        /// 올라올 때보다 빠르게 내리는 이유: 나가려고 누른 뒤에는 기다리는 시간이 더 길게 느껴진다.
        /// </summary>
        protected override void PlayClose(System.Action done)
        {
#if DOTWEEN
            shelf.DOKill();
            shelf.DOAnchorPosY(HiddenY, riseTime * 0.5f).SetEase(Ease.InCubic).SetUpdate(true).SetLink(shelf.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }
        #endregion

        #region Pick - 책 고르기
        /// <summary>
        /// 누른 책을 위로 올리고 설명을 보여 준다. 먼저 고른 책은 다시 꽂는다. 책의 버튼과 WASD(Move)가 호출한다.
        /// 누르자마자 사지 않는 이유: 설명을 보려고 눌렀다가 골드를 써 버리면 되돌릴 수 없다.
        /// </summary>
        private void Pick(Book book)
        {
            if (IsSold(book.Skill)) return; // 빠져나오는 중인 책을 눌렀을 때
            if (picked != null) Lift(picked, 0f, false);
            picked = book;
            cursor = System.Array.IndexOf(books, book);
            Lift(book, liftHeight, false);
            MaceSkill skill = book.Skill; // 고른 스킬
            Refresh(skill.DisplayName, $"{skill.Description}\n{skill.CostText}");
        }
        #endregion

        #region Lift - 책 올리고 내리기
        /// <summary>
        /// 책을 꽂힌 자리에서 height만큼 위로 움직인다. 0이면 다시 꽂는다. instant면 움직임 없이 바로 옮긴다. Pick과 OnOpened가 호출한다.
        /// </summary>
        private static void Lift(Book book, float height, bool instant)
        {
            float y = book.Home.y + height; // 옮길 높이
#if DOTWEEN
            book.Cover.DOKill(true); // 흔들리던 중이면 제자리로 돌려놓고 움직인다
            if (!instant)
            {
                book.Cover.DOAnchorPosY(y, 0.2f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(book.Cover.gameObject);
                return;
            }
#endif
            book.Cover.anchoredPosition = new Vector2(book.Home.x, y);
        }
        #endregion

        #region Move - WASD로 책 옮기기
        /// <summary>
        /// 누른 방향의 책을 고른다. TownWindow.Update가 호출한다. 팔린 책은 건너뛰고, 고를 책이 없으면 그대로 있다. 상점(ItemShop)과 조작을 맞췄다.
        /// 책을 한 번 누르기 전에는 움직이지 않는다. 이유: 어디서 출발할지 정해지지 않았다.
        /// </summary>
        protected override void Move(int x, int y)
        {
            if (cursor < 0) return;
            int next = NextIndex(cursor, x, y, books.Length, Columns, i => !IsSold(books[i].Skill)); // 옮겨 갈 책
            if (next >= 0) Pick(books[next]);
        }
        #endregion

        #region Confirm - 스페이스바로 사기
        /// <summary>
        /// 스페이스바를 누르면 사기 버튼을 누른 것과 똑같이 고른 책을 산다. TownWindow.Update가 호출한다. 상점(ItemShop)과 조작을 맞췄다.
        /// Buy를 그대로 부르는 이유: 고른 책이 없거나 이미 배운 스킬일 때, 골드가 모자랄 때의 처리가 버튼과 같아진다.
        /// </summary>
        protected override void Confirm() => Buy();
        #endregion

        #region Buy - 고른 책 사기
        /// <summary>
        /// 고른 책의 값을 내고 스킬을 배운 뒤, 책을 꺼내는 연출을 낸다. 사기 버튼과 스페이스바(Confirm)가 호출한다. 골드가 모자라면 책과 가격표를 흔들어 알려 준다.
        /// 연출보다 먼저 배우는 이유: 연출 도중에 Esc로 나가도 골드만 내고 스킬을 못 받는 일이 없다.
        /// </summary>
        private void Buy()
        {
            if (picked == null || SkillLoadout.IsLearned(picked.Skill)) return;
            Book book = picked; // 사려는 책
            MaceSkill skill = book.Skill; // 사려는 스킬
            int before = Visitor.Wallet.Gold; // 사기 전 골드. 여기서부터 줄어드는 것을 보여 준다
            if (!Visitor.Wallet.TrySpend(skill.Price))
            {
                Refresh(skill.DisplayName, $"{skill.Price - before:N0} 골드가 모자라요. 물고기를 잡거나 팔아서 모아 오세요.");
                BookShopMotion.Shake(book.Cover);
                BookShopMotion.Finish(book.Tag.rectTransform); // 앞의 흔들림이 끝나며 흰색으로 되돌리므로, 빨갛게 칠하기 전에 끝낸다
                book.Tag.color = HudParts.Danger;
                BookShopMotion.Shake(book.Tag.rectTransform, () => book.Tag.color = Color.white);
                return;
            }
            SkillLoadout.Learn(skill);
            picked = null; // 팔린 책은 더 고를 수 없다
            Refresh($"{skill.DisplayName} 스킬을 배웠어요!", "부두에서 출항하기 전에 좌클릭, 우클릭, Shift, R 중 원하는 칸에 넣어 주세요.");
            BookShopMotion.CountGold(goldText, before, Visitor.Wallet.Gold);
            SkillBoardMotion.Punch(book.Tag.transform); // 가격표가 품절로 바뀐 것이 눈에 띄게
            BookShopMotion.TakeOut(book.Cover, book.Home, pullTime, showTime, () => book.Cover.gameObject.SetActive(false));
        }
        #endregion

        #region IsSold / GoldText - 품절 확인, 골드 글자
        /// <summary>
        /// 이미 산 책인지. OnOpened, Pick, Refresh가 호출한다. 가격이 0인 스킬은 산 것이 아니므로 책을 그대로 꽂아 두고 설명을 읽게 한다.
        /// </summary>
        private static bool IsSold(MaceSkill skill) => skill.Price > 0 && SkillLoadout.IsLearned(skill);

        /// <summary>
        /// 골드를 "1,250 골드"처럼 적는다. Refresh와 BookShopMotion.CountGold가 같은 모양으로 쓰려고 한곳에 둔다.
        /// </summary>
        public static string GoldText(int gold) => $"{gold:N0} 골드";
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
        /// 설명 판의 글과 골드, 사기 버튼, 가격표를 지금 상태로 다시 적는다. 열 때와 무언가 눌릴 때마다 호출된다.
        /// </summary>
        private void Refresh(string title, string about)
        {
            int gold = Visitor.Wallet.Gold; // 지금 가진 골드
            nameText.text = title;
            aboutText.text = about;
            goldText.text = GoldText(gold);
            bool canBuy = picked != null && !SkillLoadout.IsLearned(picked.Skill); // 고른 책이 아직 안 배운 것인지
            buyButton.gameObject.SetActive(picked != null);
            buyText.text = canBuy ? $"{picked.Skill.Price} 골드로 사기" : "배운 스킬";
            buyText.color = canBuy && gold < picked.Skill.Price ? HudParts.Danger : Color.white; // 못 사면 빨갛게
            foreach (Book book in books)
                book.Tag.text = IsSold(book.Skill) ? "품절" : SkillLoadout.IsLearned(book.Skill) ? "배움" : $"{book.Skill.Price} 골드";
        }
        #endregion
    }
}
