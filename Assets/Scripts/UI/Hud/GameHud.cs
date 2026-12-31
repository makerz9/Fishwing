using Fishwing.Character;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.UI
{
    /// <summary>
    /// 플레이 화면의 UI 전체. 왼쪽 위 코인과 조작키, 오른쪽 위 퀘스트, 왼쪽 아래 초상화와 HP/SP/EXP, 오른쪽 아래 스킬 네 칸과 무기를 만들고 매 프레임 값을 넣는다.
    /// 콤보는 ComboHud, 메뉴 버튼과 메뉴 창은 PauseMenu가 따로 맡는다. 이유: 콤보 판은 요소를 튀기고, 메뉴는 클릭을 받아야 해서 하는 일이 다르다.
    /// 값은 각 기능(PlayerCharacter, Wallet, MaceSkillSlots, FishingCatch)에서 읽기만 한다. 그 스크립트들은 이 UI를 몰라도 된다.
    /// 플레이어(PlayerCharacter)가 시작할 때 Open으로 연다. 씬에 없으면 스스로 만들어진다. Inspector 값을 저장하려면 빈 오브젝트에 이 컴포넌트를 직접 붙인다.
    /// 레벨과 EXP는 아직 기능이 없어 빈 모습만 보여 준다. 기능이 생기면 SetExp로 넣는다. 퀘스트 칸에는 전투 중에 미션 진행도(MissionTracker)가, 마을에서는 시연용 키 안내(DemoKeys)가 SetQuest로 들어간다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class GameHud : MonoBehaviour
    {
        [Header("그림")]
        [Tooltip("코인 아이콘. 비우면 노란 동그라미에 G를 그린다")]
        [SerializeField] private Sprite coinIcon; // 그림이 준비되면 넣는 자리

        public static readonly Vector2 CoinPlace = new Vector2(54f, -46f); // 화면 왼쪽 위에서 코인 아이콘 가운데까지. 판매 코인(SellView)이 여기로 날아온다
        private const int Sorting = 5; // 그리는 순서. 콤보 UI(10)와 메뉴(20)보다 뒤

        private PlayerCharacter player; // HP, SP, 골드, 초상화를 읽는 곳
        private FishingCatch fishing; // 든 물고기와 내구도, 쟁여둔 물고기를 읽는 곳
        private MaceSkillSlots skills; // 스킬 칸과 재사용 시간을 읽는 곳

        private Text coinText; // 골드 숫자
        private Transform coinMark; // 코인 아이콘. 코인이 들어올 때 튕긴다
        private int heldGold; // 이미 받았지만 코인이 아직 날아오는 중이라 숫자에서 빼 둔 골드
        private Text questText; // 퀘스트 내용
        private Image portrait; // 캐릭터 초상화
        private Text portraitName; // 초상화가 없을 때 보여 줄 이름
        private HudBar hpBar, spBar, expBar; // 체력(보호막 포함), SP, 경험치 막대
        private Text levelText; // 레벨 숫자
        private SkillSlotView leftSlot, rightSlot, shiftSlot, rSlot; // 스킬 네 칸
        private WeaponView weapon; // 무기, 내구도, 쟁여둔 생선
        private int shownSwaps; // 지금까지 화면에 보여 준 교체 횟수. 늘어났을 때만 연출을 낸다
        private int shownGold = -1; // 지금 보이는 골드. 바뀔 때만 글자를 만든다

        #region Open - 화면 UI 열기
        /// <summary>
        /// 씬에 있는 GameHud를 찾고, 없으면 새로 만들어 owner의 값을 보여 주게 한다. 메뉴(PauseMenu)와 시연용 키(DemoKeys)도 같이 준비한다. PlayerCharacter.Awake가 호출한다.
        /// 먼저 찾는 이유: 씬에 직접 붙여 코인 그림을 넣어 두었으면 그것을 써야 한다.
        /// </summary>
        public static void Open(PlayerCharacter owner)
        {
            GameHud hud = FindAnyObjectByType<GameHud>();
            if (hud == null) hud = new GameObject("GameHud").AddComponent<GameHud>();
            hud.player = owner;
            PauseMenu.Open(owner);
            DemoKeys.Attach(hud, owner);
        }
        #endregion

        #region Awake - 화면 만들기
        /// <summary>
        /// 캔버스를 준비하고 네 모서리의 UI를 만든다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            HudParts.SetUpCanvas(gameObject, Sorting);
            BuildCoin();
            BuildControls();
            BuildQuest();
            BuildStatus();
            BuildSkills();
            weapon = WeaponView.Create(transform);
        }
        #endregion

        #region BuildCoin - 코인 (왼쪽 위)
        /// <summary>
        /// 코인 아이콘과 골드 숫자 판을 만든다. Awake가 호출한다. 아이콘 그림이 없으면 노란 동그라미에 G를 적는다.
        /// </summary>
        private void BuildCoin()
        {
            HudPanel box = HudParts.NewPanel("Coin", transform, HudParts.TopLeft, new Vector2(334f, -46f), new Vector2(456f, 56f), HudParts.Back, 6f);
            coinText = HudParts.NewText("Amount", box.transform, HudParts.Middle, Vector2.zero, new Vector2(420f, 48f), 36, "", TextAnchor.MiddleLeft);
            Vector2 size = Vector2.one * 56f; // 아이콘 크기
            if (coinIcon != null)
            {
                RectTransform place = HudParts.NewRect("CoinIcon", transform, HudParts.TopLeft, CoinPlace, size);
                coinMark = place;
                HudParts.SetSprite(HudParts.NewImage("Icon", place, size), coinIcon);
                return;
            }
            HudPanel coin = HudParts.NewPanel("CoinIcon", transform, HudParts.TopLeft, CoinPlace, size, HudParts.Exp, 28f);
            coinMark = coin.transform;
            HudParts.NewText("Letter", coin.transform, HudParts.Middle, Vector2.zero, size, 32, "G");
        }
        #endregion

        #region BuildControls - 조작키 안내 (왼쪽 위)
        /// <summary>
        /// 코인 오른쪽에 조작키를 두 줄로 적는다. 윗줄은 움직임과 물고기, 아랫줄은 공격과 메뉴다. Awake가 호출한다. 키를 바꾸면(FishwingControls 에셋) 여기 글자도 고쳐야 한다.
        /// 코인 아래가 아니라 오른쪽인 이유: 코인 아래에는 콤보(ComboHud)가 뜨고, 그 아래까지 내리면 싸우는 자리를 가린다.
        /// 줄마다 글자를 따로 만드는 이유: 한 덩어리로 두면 화면에 맞춰 줄어들 때 줄이 아무 데서나 바뀐다.
        /// </summary>
        private void BuildControls()
        {
            HudPanel box = HudParts.NewPanel("Controls", transform, HudParts.TopLeft, new Vector2(938f, -52f), new Vector2(720f, 68f), HudParts.Back, 6f);
            Vector2 line = new Vector2(692f, 30f); // 한 줄의 크기
            HudParts.NewText("Move", box.transform, HudParts.Middle, new Vector2(0f, 15f), line, 22, "A/D 이동   Space 점프   F 상호작용   Tab 쟁여두기   C 꾹 판매", TextAnchor.MiddleLeft);
            HudParts.NewText("Attack", box.transform, HudParts.Middle, new Vector2(0f, -15f), line, 22, "마우스 휘두르기   휠 줄 길이   좌클릭/우클릭/Shift/R 스킬   Esc 메뉴", TextAnchor.MiddleLeft);
        }
        #endregion

        #region BuildQuest - 퀘스트 (오른쪽 위)
        /// <summary>
        /// 메뉴 버튼 아래에 퀘스트 판을 만든다. Awake가 호출한다. 내용은 SetQuest로 받고, 받기 전에는 없다고 적는다.
        /// </summary>
        private void BuildQuest()
        {
            HudPanel box = HudParts.NewPanel("Quest", transform, HudParts.TopRight, new Vector2(-134f, -289f), new Vector2(236f, 330f), HudParts.Back, 6f);
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, 135f), new Vector2(204f, 36f), 28, "퀘스트").color = HudParts.Exp;
            questText = HudParts.NewText("Body", box.transform, HudParts.Middle, new Vector2(0f, -18f), new Vector2(204f, 256f), 22, "", TextAnchor.UpperLeft);
            SetQuest(null);
        }
        #endregion

        #region BuildStatus - 초상화, HP, SP, EXP (왼쪽 아래)
        /// <summary>
        /// 초상화, 체력(보호막 포함)과 SP 막대, 그 아래 레벨과 경험치 막대를 만든다. Awake가 호출한다.
        /// SP 막대를 체력보다 짧게 한 이유: 구상안의 모양이고, 색을 보지 않아도 둘을 구분할 수 있다.
        /// </summary>
        private void BuildStatus()
        {
            HudPanel frame = HudParts.NewPanel("Portrait", transform, HudParts.BottomLeft, new Vector2(119f, 189f), Vector2.one * 138f, HudParts.Back, 8f);
            portrait = HudParts.NewImage("Image", frame.transform, Vector2.one * 124f);
            portraitName = HudParts.NewText("Name", frame.transform, HudParts.Middle, Vector2.zero, new Vector2(120f, 48f), 40, "");

            hpBar = HudBar.Create("HP", transform, HudParts.BottomLeft, new Vector2(372f, 214f), new Vector2(344f, 38f), HudParts.Hp);
            hpBar.AddExtra(HudParts.Shield); // 보호막은 따로 막대를 두지 않고 체력 옆에 이어서 채운다
            spBar = HudBar.Create("SP", transform, HudParts.BottomLeft, new Vector2(343f, 173f), new Vector2(286f, 26f), HudParts.Sp);

            expBar = HudBar.Create("EXP", transform, HudParts.BottomLeft, new Vector2(334f, 96f), new Vector2(420f, 10f), HudParts.Exp);
            levelText = HudParts.NewBareText("Level", transform, HudParts.BottomLeft, new Vector2(84f, 96f), new Vector2(68f, 34f), 26, TextAnchor.MiddleLeft);
            SetExp(1, 0f, 100f);
        }
        #endregion

        #region BuildSkills - 스킬 네 칸 (오른쪽 아래)
        /// <summary>
        /// 위에 좌클릭과 우클릭, 아래에 Shift와 R 칸을 두 줄로 만든다. Awake가 호출한다. 그림은 스킬 에셋이 갖고 있어서 ShowSkill이 넣는다.
        /// </summary>
        private void BuildSkills()
        {
            const float right = -306f, bottom = 112f; // 오른쪽 아래 칸(R)의 가운데
            float step = SkillSlotView.Size + 8f; // 칸 사이의 거리
            leftSlot = SkillSlotView.Create("SkillLeft", transform, new Vector2(right - step, bottom + step), SkillLoadout.KeyNames[0]);
            rightSlot = SkillSlotView.Create("SkillRight", transform, new Vector2(right, bottom + step), SkillLoadout.KeyNames[1]);
            shiftSlot = SkillSlotView.Create("SkillShift", transform, new Vector2(right - step, bottom), SkillLoadout.KeyNames[2]);
            rSlot = SkillSlotView.Create("SkillR", transform, new Vector2(right, bottom), SkillLoadout.KeyNames[3]);
        }
        #endregion

        #region Start - 무기와 초상화 연결
        /// <summary>
        /// 찌에서 낚시와 스킬 칸을 찾고 초상화를 넣는다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: FishingCatch는 FishingLine의 Awake가 붙이기도 해서, 모든 Awake가 끝난 Start에서 찾아야 놓치지 않는다.
        /// </summary>
        private void Start()
        {
            fishing = FindAnyObjectByType<FishingCatch>();
            if (fishing != null) skills = fishing.GetComponent<MaceSkillSlots>();
            if (player == null) return;
            portraitName.text = HudParts.SetSprite(portrait, player.Portrait) ? "" : player.DisplayName;
        }
        #endregion

        #region Update - 값 갱신
        /// <summary>
        /// 지금 골드, 체력, SP, 스킬, 무기를 읽어 화면에 넣는다. Unity가 매 프레임 호출한다.
        /// 이벤트로 받지 않고 매번 읽는 이유: SP와 재사용 시간은 거의 매 프레임 바뀐다. 글자는 각 부품이 숫자가 바뀔 때만 다시 만들어서 느려지지 않는다.
        /// </summary>
        private void Update()
        {
            if (player == null) return;
            int gold = Mathf.Max(0, player.Wallet.Gold - heldGold); // 보여 줄 골드. 코인이 아직 안 온 만큼은 뺀다
            if (gold != shownGold)
            {
                shownGold = gold;
                coinText.text = shownGold.ToString("N0"); // 1,234처럼 쉼표를 넣는다
            }
            hpBar.SetExtra(player.Shield, player.MaxShield); // 보호막 아이템이 없으면 둘 다 0이라 체력만 보인다
            hpBar.SetValue(player.CurrentHP, player.MaxHP, HudParts.Hp);
            spBar.SetValue(player.CurrentSP, player.MaxSP, player.SpDenied ? HudParts.Danger : HudParts.Sp);
            ShowSkill(leftSlot, 0);
            ShowSkill(rightSlot, 1);
            ShowSkill(shiftSlot, 2);
            ShowSkill(rSlot, 3);
            ShowWeapon();
        }
        #endregion

        #region HoldGold / ReleaseGold - 코인이 닿을 때 숫자 올리기
        /// <summary>
        /// 방금 받은 골드를 숫자에서 잠시 빼 둔다. 생선을 판 순간 FishSeller가 호출한다.
        /// 이유: 골드는 지갑에 바로 들어가지만, 숫자는 날아온 코인이 닿을 때 올라야 코인이 돈으로 바뀐 것처럼 보인다.
        /// </summary>
        public void HoldGold(int amount) => heldGold += amount;

        /// <summary>
        /// 빼 둔 골드에서 amount만큼 숫자에 돌려주고 코인 아이콘을 튕긴다. 코인 하나가 닿을 때마다 FishSeller가 호출한다.
        /// </summary>
        public void ReleaseGold(int amount)
        {
            heldGold = Mathf.Max(0, heldGold - amount);
#if DOTWEEN
            coinMark.DOKill(true); // 코인이 잇달아 닿아도 원래 크기에서 다시 튕겨야 점점 커지지 않는다
            coinMark.DOPunchScale(Vector3.one * 0.25f, 0.18f, 1, 0f).SetUpdate(true).SetLink(coinMark.gameObject);
#endif
        }
        #endregion

        #region ShowSkill - 스킬 칸 채우기
        /// <summary>
        /// index번 칸(SkillLoadout.KeyNames 순서)의 스킬을 보여 준다. 비어 있으면 "빈 칸"이라고 흐리게 쓴다. Update가 호출한다.
        /// 찌가 없는 씬이면(skills가 null) 넣어 둔 스킬(SkillLoadout)을 흐리게 보여 준다. 그런 씬에서는 스킬을 쓸 수 없다.
        /// 달리기(IsHeld)는 낚시 힘겨루기 중에도 되어서 흐리게 하지 않는다.
        /// 스킬이 꺼져 있으면(낚시 힘겨루기) 재사용 시간을 0으로 보여 준다. 이유: 꺼진 동안에는 남은 시간이 줄지 않아서 가림막이 그대로 멈춰 있게 된다.
        /// SP가 모자라도 흐리게 한다. 이유: 눌러도 안 나가는 까닭을 화면에서 알 수 있다.
        /// </summary>
        private void ShowSkill(SkillSlotView slot, int index)
        {
            MaceSkill skill = skills != null ? skills.SkillAt(index) : SkillLoadout.SkillAt(index); // 이 칸의 스킬
            if (skill == null)
            {
                slot.Show(null, "빈 칸", 0f, 0f, false);
                return;
            }
            bool ready = skills != null && skills.enabled; // 찌로 쓰는 스킬이 나갈 수 있는 때인지
            bool usable = ready || (skills != null && skill.IsHeld); // 이 칸의 스킬을 지금 쓸 수 있는지
            slot.Show(skill.Icon, skill.DisplayName, skill.SpCost, ready ? skills.CooldownRatio(index) : 0f, usable && skill.CanAfford(player.CurrentSP));
        }
        #endregion

        #region ShowWeapon - 무기 채우기
        /// <summary>
        /// 쟁여둔 물고기의 그림과, 든 물고기의 이름, 그림, 내구도를 보여 준다. 복어는 이름 뒤에 부푼 단계가 붙는다. Update가 호출한다.
        /// </summary>
        private void ShowWeapon()
        {
            var stored = fishing != null ? fishing.StoredData : null; // 쟁여둔 물고기의 표. 없으면 null
            if (fishing != null && fishing.SwapCount != shownSwaps)
            {
                shownSwaps = fishing.SwapCount;
                weapon.PlaySwap();
            }
            weapon.SetStored(fishing != null && fishing.HasStored, stored != null ? stored.Image : null);
            if (fishing == null || !fishing.HasFish)
            {
                weapon.Show(null, null, 0f, 0f);
                return;
            }
            var data = fishing.HeldData; // 든 물고기의 표. 데이터가 없는 물고기면 null
            weapon.Show(fishing.HeldTitle, data != null ? data.Image : null, fishing.Durability, data != null ? data.MaxHp : 0f);
        }
        #endregion

        #region SetExp / SetQuest - 밖에서 넣는 값
        /// <summary>
        /// 레벨과 경험치를 보여 준다. 경험치 기능이 생기면 그쪽에서 호출한다. 지금은 BuildStatus가 레벨 1로 한 번 부른다.
        /// </summary>
        public void SetExp(int level, float exp, float needed)
        {
            levelText.text = $"Lv {level}";
            expBar.SetValue(exp, needed, HudParts.Exp, false);
        }

        /// <summary>
        /// 퀘스트 내용을 적는다. null이면 없다고 적는다. 전투의 미션(MissionTracker)과 시연용 안내(DemoKeys)가 호출한다.
        /// </summary>
        public void SetQuest(string body) => questText.text = string.IsNullOrEmpty(body) ? "진행 중인 퀘스트가 없어요" : body;
        #endregion
    }
}
