using System;
using System.Collections.Generic;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 스킬 할당 화면. 출항 창(StageSelect)과 일시정지 메뉴(PauseMenu)의 오른쪽에 있다. 왼쪽 위는 칸에 넣지 않은 스킬 목록(네모, 스크롤), 그 아래는 설명, 오른쪽은 전투 키 네 칸이다.
    /// - 넣기: 목록의 네모를 칸으로 끌어다 놓는다.
    /// - 바꾸기: 칸의 스킬을 다른 칸으로 끌면 서로 자리를 바꾼다. 밀려난 스킬이 새 자리로 날아가는 것이 보인다.
    /// - 빼기: 칸의 스킬을 칸 밖에 놓는다. 목록의 맨 뒤로 날아간다.
    /// - 고르기: 네모를 누르거나 집으면 외곽선이 하얘지고, 옮겨도 그 스킬을 따라다닌다. 마우스를 올린 네모는 살짝 커진다.
    /// 목록은 얻은 순서대로다. 칸에 넣은 스킬은 목록에서 빠지고 뒤의 스킬들이 당겨진다. 순서는 SkillLoadout이 기억한다.
    /// 스킬은 한 번에 한 곳에만 보인다. 끌고 있는 동안에만 목록에 빈자리가 남아, 칸 밖에 놓으면 그 자리로 돌아온다. 이유: 두 곳에 같이 보이면 옮긴 것이 아니라 복사한 것처럼 느껴진다.
    /// 해 지도(SeaMap)에서 출항하면 바닷물이 화면을 덮은 뒤 전투 씬이 열린다(Depart).
    /// 전투 중의 메뉴에서는 보기만 하고 옮길 수 없다(locked).
    /// 마우스 알림은 SkillTile이, 움직임은 SkillBoardMotion이, 배운 스킬과 칸의 내용은 SkillLoadout이 맡는다.
    /// </summary>
    public class SkillBoard : MonoBehaviour
    {
        /// <summary>네모 하나. 목록의 스킬과 전투 칸이 같은 모양을 쓴다</summary>
        private class Tile
        {
            public MaceSkill Skill; // 목록의 네모가 보여 주는 스킬. 전투 칸은 SkillLoadout에서 읽어서 쓰지 않는다
            public HudPanel Panel; // 바탕. 테두리 색으로 상태를 보여 준다
            public HudPanel Ring; // 꽂힐 때 바깥으로 퍼지는 테두리. 전투 칸에만 있다
            public Image Icon; // 스킬 그림
            public Text Name; // 스킬 이름. 그림이 있으면 비운다
            public Text Key; // 키 이름. 전투 칸에만 쓰고 목록의 네모에서는 비워 둔다
            public SkillTile Mouse; // 이 네모의 마우스 알림. 마우스가 올라간 네모를 찾을 때 비교한다
            public MaceSkill Shown; // 지금 그려진 스킬. 비어 있으면 null. 빈자리는 커지지 않게 하려고 기억한다
            public float Size = 1f; // 지금의 크기 배율. 튕긴 뒤 돌아갈 크기이고, 바뀔 때만 움직이려고 기억한다
        }

        /// <summary>네모에서 떨어져 나와 움직이는 스킬 그림</summary>
        private class Ghost
        {
            public RectTransform Rect; // 움직일 대상
            public HudPanel Panel; // 바탕
            public Image Icon; // 스킬 그림
            public Text Name; // 스킬 이름. 그림이 없을 때 보인다
        }

        public const float Width = 1140f; // 화면의 가로 길이. StageSelect와 PauseMenu가 자리를 잡을 때 읽는다
        public const float Height = 720f; // 세로 길이. 메뉴의 아이템 칸(ItemBoard)이 높이를 맞출 때 읽는다
        private const int Columns = 4; // 목록 한 줄의 네모 수
        private const float TileSize = 150f; // 네모 한 변의 길이. 목록과 전투 칸이 같아야 끌어다 놓을 때 자연스럽다
        private const float IconSize = TileSize - 12f; // 네모 안의 스킬 그림. 그림에 바탕이 있어서 테두리 안쪽을 거의 채워야 네모 속의 네모로 보이지 않는다
        private const float TileStep = 164f; // 네모 사이의 거리
        private const float ListX = -205f; // 왼쪽 부분(목록과 설명)의 가운데
        private const float ListWidth = 670f; // 목록이 보이는 부분의 가로 길이
        private const float ListHeight = 336f; // 목록이 보이는 부분의 세로 길이. 두 줄이 보이고 나머지는 스크롤한다
        private const float ListY = 105f; // 목록의 가운데 높이
        private const float SlotX = 375f; // 전투 칸 네 개의 가운데
        private const float SlotY = 109f; // 전투 칸 네 개의 가운데 높이. 목록의 네모와 줄이 맞는다
        private const float HoverSize = 1.08f; // 마우스를 올린 네모의 크기 배율. 1.09를 넘으면 옆 네모와 겹친다
        private const float SelectedBorder = 6f; // 고른 스킬의 외곽선 두께. 평소(4)보다 두꺼워야 밝은 스킬 색 사이에서도 하얀색이 눈에 띈다
        private const float SnapTime = 0.08f; // 놓은 스킬이 칸 가운데에 붙는 시간(초). 이미 칸 위라서 짧다
        private const float ReturnTime = 0.18f; // 칸 밖에 놓은 스킬이 목록으로 돌아가는 시간(초). 어디로 가는지 눈으로 따라갈 수 있을 만큼
        private const float SwapTime = 0.28f; // 밀려난 스킬이 새 자리로 날아가는 시간(초). 짧으면 자리가 바뀐 것이 아니라 그림만 바뀐 것처럼 보인다
        private const float CheckStep = 0.12f; // 출항할 때 칸이 하나씩 빛나는 간격(초)

        private const string GuideTitle = "스킬을 끌어서 칸에 놓으세요"; // 평소의 설명 칸 제목
        private const string GuideAbout = "네모에 마우스를 올리면 설명이 나와요. 칸에 있는 스킬을 밖으로 끌면 빠져요."; // 평소의 설명 칸 내용

        private const string LockedTitle = "배운 스킬이에요"; // 옮길 수 없을 때의 설명 칸 제목
        private const string LockedAbout = "네모에 마우스를 올리면 설명이 나와요."; // 옮길 수 없을 때의 설명 칸 내용

        private static readonly Color TileColor = new Color(0.12f, 0.2f, 0.36f, 1f); // 네모 바탕
        private static readonly Color BoxColor = new Color(0.06f, 0.11f, 0.22f, 0.9f); // 설명 칸과 스크롤 막대의 바탕
        private static readonly Color Faint = new Color(1f, 1f, 1f, 0.4f); // 빈 칸의 글자와 테두리, 나누는 선
        private static readonly Color HoleColor = new Color(0.06f, 0.11f, 0.22f, 0.45f); // 스킬이 빠져나간 목록 자리의 바탕
        private static readonly Color HoleLine = new Color(1f, 1f, 1f, 0.12f); // 그 자리의 테두리. 돌아올 자리만 옅게 보인다
        private static readonly Color Water = new Color(0.03f, 0.2f, 0.38f, 1f); // 화면을 덮는 바닷물

        private MaceSkill[] allSkills; // 게임에 나오는 스킬 전부. 목록의 순서를 SkillLoadout에 물을 때 넘긴다
        private Tile[] tiles; // 목록의 네모. 스킬마다 하나씩 있고, 안 배웠거나 칸에 넣은 것은 숨긴다
        private Text emptyText; // 목록이 비었을 때의 안내. 배운 스킬을 모두 칸에 넣으면 보인다
        private readonly Tile[] slots = new Tile[SkillLoadout.KeyNames.Length]; // 전투 칸 네 개
        private ScrollRect scroll; // 목록을 위아래로 움직이는 기능
        private Text infoName, infoCost, infoAbout; // 설명 칸의 이름, SP와 재사용 시간, 설명
        private Ghost ghost; // 마우스를 따라다니는 스킬. 한 번에 하나뿐이라 돌려 쓴다
        private Ghost pushed; // 칸에서 밀려나 새 자리로 날아가는 스킬. 끌던 스킬과 동시에 움직여서 하나가 더 필요하다
        private RectTransform water; // 출항할 때 올라와 화면을 덮는 물
        private bool locked; // 보기만 하는 화면인지. 켜지면 집을 수 없다
        private SkillTile hovered; // 마우스가 올라간 네모. 없으면 null
        private MaceSkill selected; // 고른 스킬. 없으면 null. 네모가 아니라 스킬을 기억해서, 다른 칸으로 옮겨도 하얀 외곽선이 따라간다
        private SkillTile dragged; // 지금 끌고 있는 네모. 없으면 null
        private MaceSkill held; // ghost가 보여 주고 있는 스킬. 손을 뗀 뒤 날아가는 동안에도 남아 있어, 도착할 때까지 그 자리를 비워 둔다
        private MaceSkill moving; // pushed가 보여 주고 있는 스킬. 없으면 null

        public bool Departing { get; private set; } // 출항 연출 중인지. 그동안은 아무것도 바꿀 수 없다

        #region Create - 화면 만들기
        /// <summary>
        /// place 자리에 화면을 만든다. skills는 게임에 나오는 스킬 전부, hint는 전투 칸 아래에 적을 안내다. StageSelect.Build와 PauseMenu.Awake가 한 번 호출한다.
        /// locked를 켜면 보기만 하는 화면이 된다. 이유: 전투는 시작할 때 스킬을 복사해 가서(MaceSkillSlots), 전투 중에 옮기면 화면과 실제 키가 달라진다.
        /// cover는 바닷물을 만들 곳이다. 비우면 parent다. StageSelect는 지도에서 떠날 때 이 화면이 숨어 있어서, 물만 바깥에 만들게 한다.
        /// 끌고 있는 스킬(ghost)과 물을 맨 나중에, 창(parent)에 바로 만드는 이유: UI는 나중에 만든 것이 앞에 그려져서, 무엇에도 가려지지 않는다.
        /// </summary>
        public static SkillBoard Create(Transform parent, Vector2 place, MaceSkill[] skills, string hint, bool locked = false, Transform cover = null)
        {
            HudPanel box = HudParts.NewPanel("SkillBoard", parent, HudParts.Middle, place, new Vector2(Width, Height), new Color(0.04f, 0.09f, 0.2f, 0.8f), 12f);
            SkillBoard board = box.gameObject.AddComponent<SkillBoard>();
            board.locked = locked;
            board.BuildList(skills);
            board.BuildInfo();
            board.BuildSlots(hint);
            board.pushed = NewGhost(parent); // 먼저 만들어서 끌고 있는 스킬보다 뒤에 그려진다
            board.ghost = NewGhost(parent);
            board.BuildWater(cover != null ? cover : parent);
            return board;
        }
        #endregion

        #region BuildList - 스크롤되는 스킬 목록
        /// <summary>
        /// 제목, 스크롤되는 목록(HudParts.NewScroll), 네모들을 만든다. Create가 호출한다. 네모의 자리와 목록의 길이는 Refresh가 정한다.
        /// 스크롤은 휠과 오른쪽 막대로 한다. 네모를 끄는 것은 SkillTile이 먼저 받아서 스크롤과 섞이지 않는다.
        /// </summary>
        private void BuildList(MaceSkill[] skills)
        {
            HudParts.NewText("ListTitle", transform, HudParts.Middle, new Vector2(ListX - 170f, 316f), new Vector2(330f, 56f), 38, "스킬 목록", TextAnchor.MiddleLeft);
            scroll = HudParts.NewScroll(transform, new Vector2(ListX, ListY), new Vector2(ListWidth, ListHeight), BoxColor);
            emptyText = HudParts.NewText("ListEmpty", transform, HudParts.Middle, new Vector2(ListX, ListY), new Vector2(ListWidth - 60f, 60f), 26, "배운 스킬이 모두 칸에 있어요");
            emptyText.color = Faint;
            allSkills = skills;
            tiles = new Tile[skills.Length];
            for (int i = 0; i < skills.Length; i++)
            {
                tiles[i] = NewTile("Skill_" + skills[i].DisplayName, scroll.content, new Vector2(0.5f, 1f), Vector2.zero, skills[i], -1);
                tiles[i].Skill = skills[i];
            }
        }
        #endregion

        #region BuildInfo - 아래 설명 칸
        /// <summary>
        /// 목록과 나누는 선, 그 아래 설명 칸을 만든다. Create가 호출한다. 글은 Describe가 넣는다.
        /// </summary>
        private void BuildInfo()
        {
            HudParts.NewPanel("Divider", transform, HudParts.Middle, new Vector2(ListX, -88f), new Vector2(ListWidth, 3f), Faint, 0f);
            Transform box = HudParts.NewPanel("Info", transform, HudParts.Middle, new Vector2(ListX, -220f), new Vector2(ListWidth, 230f), BoxColor, 12f).transform; // 아래 글자들의 부모
            infoName = HudParts.NewText("InfoName", box, HudParts.Middle, new Vector2(0f, 74f), new Vector2(ListWidth - 50f, 50f), 36, "", TextAnchor.MiddleLeft);
            infoCost = HudParts.NewText("InfoCost", box, HudParts.Middle, new Vector2(0f, 30f), new Vector2(ListWidth - 50f, 34f), 24, "", TextAnchor.MiddleLeft);
            infoCost.color = new Color(0.7f, 0.85f, 1f);
            infoAbout = HudParts.NewText("InfoAbout", box, HudParts.Middle, new Vector2(0f, -30f), new Vector2(ListWidth - 50f, 80f), 27, "", TextAnchor.MiddleLeft);
        }
        #endregion

        #region BuildSlots - 전투 칸 네 개
        /// <summary>
        /// 오른쪽에 네 칸을 전투 화면(GameHud)과 같은 2x2 순서로 만든다. Create가 호출한다.
        /// 퍼지는 테두리(Ring)를 네 칸보다 먼저 만드는 이유: 칸 뒤에 그려져야 옆 칸의 글자를 덮지 않는다.
        /// </summary>
        private void BuildSlots(string hint)
        {
            HudParts.NewText("SlotTitle", transform, HudParts.Middle, new Vector2(SlotX, 316f), new Vector2(330f, 44f), 28, "전투에서 쓸 스킬");
            var rings = new HudPanel[slots.Length]; // 칸마다 하나씩 나눠 줄 테두리
            for (int i = 0; i < slots.Length; i++)
            {
                rings[i] = HudParts.NewPanel("Ring", transform, HudParts.Middle, SlotPlace(i), Vector2.one * TileSize, Color.clear, 12f, 8f);
                rings[i].gameObject.SetActive(false);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = NewTile("Slot" + SkillLoadout.KeyNames[i], transform, HudParts.Middle, SlotPlace(i), null, i);
                slots[i].Ring = rings[i];
                slots[i].Key.text = SkillLoadout.KeyNames[i];
            }
            HudParts.NewText("SlotHint", transform, HudParts.Middle, new Vector2(SlotX, -220f), new Vector2(330f, 150f), 22, hint);
        }

        /// <summary>index번 칸의 가운데 자리. 0, 1은 윗줄이고 2, 3은 아랫줄이다. BuildSlots가 쓴다</summary>
        private static Vector2 SlotPlace(int index) => new Vector2(SlotX + (index % 2 - 0.5f) * TileStep, SlotY + (0.5f - index / 2) * TileStep);
        #endregion

        #region NewTile - 네모 하나 만들기
        /// <summary>
        /// 스킬 그림, 이름, 키 이름이 들어갈 네모를 만들고 마우스 알림(SkillTile)을 붙인다. 목록의 네모는 slot이 -1이다. BuildList와 BuildSlots가 호출한다.
        /// </summary>
        private Tile NewTile(string objectName, Transform parent, Vector2 corner, Vector2 place, MaceSkill skill, int slot)
        {
            var tile = new Tile();
            tile.Panel = HudParts.NewPanel(objectName, parent, corner, place, Vector2.one * TileSize, TileColor, 12f);
            tile.Panel.raycastTarget = true; // 마우스를 받아야 하는 판
            tile.Mouse = tile.Panel.gameObject.AddComponent<SkillTile>();
            tile.Mouse.SetUp(this, skill, slot);
            tile.Icon = HudParts.NewImage("Icon", tile.Panel.transform, Vector2.one * IconSize);
            tile.Name = HudParts.NewText("Name", tile.Panel.transform, HudParts.Middle, new Vector2(0f, -6f), new Vector2(TileSize - 20f, 44f), 28, "");
            tile.Key = HudParts.NewText("Key", tile.Panel.transform, HudParts.Middle, new Vector2(0f, TileSize * 0.5f - 22f), new Vector2(TileSize - 24f, 28f), 22, "", TextAnchor.MiddleLeft);
            tile.Key.color = HudParts.Exp;
            return tile;
        }
        #endregion

        #region NewGhost / BuildWater - 움직이는 스킬과 바닷물
        /// <summary>
        /// 네모 밖에서 움직일 스킬 그림을 하나 만들고 숨긴다. Create가 끄는 것(ghost)과 밀려나는 것(pushed)을 하나씩 만든다.
        /// raycastTarget을 켜지 않는 이유: 마우스 바로 아래에 있어서, 마우스를 받으면 그 밑의 칸에 놓을 수 없다.
        /// </summary>
        private static Ghost NewGhost(Transform parent)
        {
            var made = new Ghost();
            made.Panel = HudParts.NewPanel("Ghost", parent, HudParts.Middle, Vector2.zero, Vector2.one * TileSize, TileColor, 12f);
            made.Rect = made.Panel.rectTransform;
            made.Icon = HudParts.NewImage("Icon", made.Rect, Vector2.one * IconSize);
            made.Name = HudParts.NewText("Name", made.Rect, HudParts.Middle, new Vector2(0f, -6f), new Vector2(TileSize - 20f, 44f), 28, "");
            made.Rect.gameObject.SetActive(false);
            return made;
        }

        /// <summary>
        /// 움직일 그림에 skill을 그리고 place(화면 픽셀)에 띄운다. 집을 때(StartDrag)와 밀려날 때(Push) 호출한다.
        /// </summary>
        private static void Lift(Ghost target, MaceSkill skill, Vector3 place, Color line, float border)
        {
            target.Rect.position = place;
            target.Panel.SetStyle(TileColor, line, border, 12f);
            target.Name.text = HudParts.SetSprite(target.Icon, skill.Icon) ? "" : skill.DisplayName;
            target.Rect.gameObject.SetActive(true);
        }

        /// <summary>
        /// 날아가던 스킬을 모두 바로 도착시킨다. 새로 집거나(StartDrag), 출항하거나(Depart), 창을 다시 열 때(Show) 호출한다.
        /// </summary>
        private void FinishFlights()
        {
            SkillBoardMotion.Finish(ghost.Rect);
            SkillBoardMotion.Finish(pushed.Rect);
        }

        /// <summary>
        /// 화면보다 큰 물을 만들어 숨겨 둔다. Create가 호출한다.
        /// raycastTarget을 켜는 이유: 물이 차오르는 동안 뒤의 버튼이 눌리지 않게 막는다.
        /// </summary>
        private void BuildWater(Transform parent)
        {
            HudPanel panel = HudParts.NewPanel("Water", parent, HudParts.Middle, Vector2.zero, new Vector2(4000f, 1300f), Water, 60f);
            panel.raycastTarget = true;
            water = panel.rectTransform;
            HudParts.NewText("Go", water, HudParts.Middle, Vector2.zero, new Vector2(900f, 140f), 90, "출항!");
            water.gameObject.SetActive(false);
        }
        #endregion

        #region Show - 열 때 새로 보여 주기
        /// <summary>
        /// 지금 상태로 그리고, 목록과 칸이 하나씩 튀어나오게 한다. 서점에서 새로 배운 스킬도 이때 나타난다. 창이 열릴 때마다 StageSelect와 PauseMenu가 호출한다.
        /// 끌던 것을 지우는 이유: 끄는 도중에 Esc로 창을 닫으면 손을 뗐다는 알림이 오지 않아, 다시 열었을 때 그대로 떠 있다.
        /// </summary>
        public void Show()
        {
            FinishFlights();
            ghost.Rect.gameObject.SetActive(false);
            pushed.Rect.gameObject.SetActive(false);
            dragged = null;
            held = null;
            moving = null;
            hovered = null;
            selected = null;
            Describe(null);
            Refresh(true);
            scroll.verticalNormalizedPosition = 1f; // 목록의 맨 위부터
            float delay = 0f; // 다음 네모가 나타날 때까지의 시간. 하나마다 조금씩 늦춘다
            foreach (Tile tile in tiles)
                if (tile.Panel.gameObject.activeSelf) SkillBoardMotion.Appear(tile.Panel.transform, delay += 0.03f);
            foreach (Tile slot in slots) SkillBoardMotion.Appear(slot.Panel.transform, delay += 0.03f);
        }
        #endregion

        #region Describe - 설명 띄우기
        /// <summary>
        /// 아래 설명 칸에 스킬의 이름, SP, 재사용 시간, 설명을 넣는다. null이면 사용법을 보여 준다. Show, Hover, Select, StartDrag가 호출한다.
        /// 끄는 중에는 들고 있는 스킬의 설명을 그대로 둔다.
        /// </summary>
        private void Describe(MaceSkill skill)
        {
            if (dragged != null) return;
            infoName.text = skill != null ? skill.DisplayName : locked ? LockedTitle : GuideTitle;
            infoCost.text = skill != null ? skill.CostText : "";
            infoAbout.text = skill != null ? skill.Description : locked ? LockedAbout : GuideAbout;
        }
        #endregion

        #region Hover / Unhover - 마우스 올리기
        /// <summary>
        /// 마우스가 올라간 네모를 키우고 설명을 띄운다. 스킬이 아직 돌아오는 중인 목록 자리는 비어 보이므로 설명도 띄우지 않는다. SkillTile이 호출한다.
        /// </summary>
        public void Hover(SkillTile tile)
        {
            hovered = tile;
            Describe(IsHole(tile) ? null : tile.Skill);
            Resize();
        }

        /// <summary>
        /// 마우스가 떠난 네모를 원래 크기로 돌린다. 고른 스킬이 있으면 그 설명으로 돌아가고, 없으면 글이 깜빡거리지 않게 마지막 설명을 둔다. SkillTile이 호출한다.
        /// 지금 네모인지 확인하는 이유: 옆 네모로 바로 넘어갔을 때 떠났다는 알림이 늦게 와도 새 네모가 작아지지 않는다.
        /// </summary>
        public void Unhover(SkillTile tile)
        {
            if (hovered != tile) return;
            hovered = null;
            if (selected != null) Describe(selected);
            Resize();
        }
        #endregion

        #region Select - 스킬 고르기
        /// <summary>
        /// 누른 네모의 스킬을 골라 외곽선을 하얗게 한다. 빈 칸을 누르면 고른 것을 푼다. SkillTile이 호출한다.
        /// </summary>
        public void Select(SkillTile tile)
        {
            if (Departing) return;
            selected = IsHole(tile) ? null : tile.Skill;
            Describe(selected);
            Refresh();
        }

        /// <summary>스킬이 떠나 있어 비어 보이는 목록 자리인지. Hover와 Select가 보이지 않는 스킬을 다루지 않으려고 확인한다</summary>
        private bool IsHole(SkillTile tile) => tile.Slot < 0 && IsFlying(tile.Skill);
        #endregion

        #region Resize - 마우스를 올린 네모 키우기
        /// <summary>
        /// 네모마다 있어야 할 크기를 정하고, 달라진 것만 움직인다. Hover, Unhover, Refresh가 호출한다.
        /// 스킬이 있는 네모만 키우고, 끄는 중에는 빈 칸도 키운다. 이유: 커지는 것이 "집을 수 있다, 여기에 놓을 수 있다"는 표시가 된다.
        /// </summary>
        private void Resize()
        {
            foreach (Tile tile in tiles) SetSize(tile);
            foreach (Tile slot in slots) SetSize(slot);
        }

        /// <summary>네모 하나의 크기를 맞춘다. Resize가 호출한다</summary>
        private void SetSize(Tile tile)
        {
            bool usable = tile.Shown != null || dragged != null && tile.Mouse.Slot >= 0; // 집거나 놓을 수 있는 네모인지
            float size = tile.Mouse == hovered && usable ? HoverSize : 1f; // 있어야 할 크기
            if (Mathf.Approximately(size, tile.Size)) return;
            tile.Size = size;
            SkillBoardMotion.Grow(tile.Panel.transform, size);
        }
        #endregion

        #region StartDrag / Drag - 집어서 끌기
        /// <summary>
        /// 네모의 스킬을 집는다. 보기만 하는 화면(locked)이면 아무 일도 하지 않는다. 여기서만 막아도 되는 이유: 집지 않으면 놓기(Drop, EndDrag)도 일어나지 않는다. 빈 칸은 집을 것이 없어 무시한다. 끌기 시작할 때 SkillTile이 호출한다. mouse는 화면 픽셀이다.
        /// 먼저 FinishFlights를 부르는 이유: ghost는 하나뿐이라, 앞의 스킬이 아직 움직이는 중이면 그것부터 끝내야 한다.
        /// </summary>
        public void StartDrag(SkillTile tile, Vector2 mouse)
        {
            if (Departing || locked) return;
            FinishFlights();
            if (tile.Skill == null) return;
            MaceSkill skill = tile.Skill; // 집은 스킬
            Describe(skill);
            dragged = tile;
            held = skill;
            selected = skill; // 집은 것도 고른 것으로 본다. 놓은 뒤에도 어디에 넣었는지 하얗게 보인다
            Lift(ghost, skill, mouse, Color.white, SelectedBorder);
            Refresh();
        }

        /// <summary>
        /// 집은 스킬이 마우스를 따라오게 한다. 마우스가 움직일 때마다 SkillTile이 호출한다.
        /// 마우스 픽셀을 그대로 position에 넣는 이유: 캔버스가 Screen Space - Overlay라서 UI의 position이 곧 화면 픽셀이다.
        /// </summary>
        public void Drag(Vector2 mouse)
        {
            if (dragged != null) ghost.Rect.position = mouse;
        }
        #endregion

        #region Drop / Push / EndDrag - 놓기
        /// <summary>
        /// 집은 스킬을 slot번 칸에 넣고, 칸 가운데로 빨려 들어가 꽂히는 모습을 보여 준다. 그 칸에 다른 스킬이 있었으면 Push가 새 자리로 날려 보낸다. 칸 위에서 손을 떼면 그 칸의 SkillTile이 호출한다.
        /// 값은 바로 바꾸고 그림만 도착한 뒤에 바꾸는 이유: 움직이는 중에 출항하거나 창을 닫아도 넣은 스킬이 빠지지 않는다.
        /// </summary>
        public void Drop(int slot)
        {
            if (dragged == null) return;
            MaceSkill skill = dragged.Skill; // 넣을 스킬
            int from = SkillLoadout.SlotOf(skill); // 원래 있던 칸. 목록에서 왔으면 -1. 밀려난 스킬이 이리로 온다
            MaceSkill before = SkillLoadout.SkillAt(slot); // 이 칸에 있던 스킬. 없으면 null
            dragged = null; // 뒤따라오는 EndDrag가 "밖에 놓았다"고 여기지 않게 먼저 비운다
            SkillLoadout.Assign(slot, skill);
            bool pushing = before != null && before != skill; // 밀려난 스킬이 있는지
            if (pushing) moving = before; // 도착할 자리를 비워 그리게 Refresh보다 먼저 적는다
            Refresh();
            if (pushing) Push(before, slot, from);
            SkillBoardMotion.Fly(ghost.Rect, slots[slot].Panel.transform.position, SnapTime, () =>
            {
                Land();
                Hit(slot, 0f);
            });
        }

        /// <summary>
        /// slot번 칸에서 밀려난 스킬을 새 자리로 날려 보낸다. 칸끼리 바꿨으면 상대가 있던 칸(to)으로, 목록에서 온 스킬에 밀렸으면(to가 -1) 목록의 맨 뒤로 간다. Drop이 Refresh로 도착할 자리를 만든 뒤에 호출한다.
        /// 날아가는 동안 도착할 자리를 비워 두는(moving) 이유: 미리 보이면 같은 스킬이 두 곳에 있는 것처럼 보인다.
        /// </summary>
        private void Push(MaceSkill skill, int slot, int to)
        {
            Tile goal = to >= 0 ? slots[to] : Listed(skill); // 도착할 네모
            if (to < 0) ShowListEnd();
            Lift(pushed, skill, slots[slot].Panel.transform.position, skill.TrailColor, 4f);
            SkillBoardMotion.Fly(pushed.Rect, goal.Panel.transform.position, SwapTime, () =>
            {
                pushed.Rect.gameObject.SetActive(false);
                moving = null;
                Refresh();
                if (to >= 0) Hit(to, 0f);
                else Punch(goal);
            });
        }

        /// <summary>
        /// 칸이 아닌 곳에 놓았을 때의 처리. 칸에서 꺼낸 스킬은 빠져서 목록의 맨 뒤로, 목록에서 집은 스킬은 원래 자리로 날아간다. 끌기가 끝날 때 SkillTile이 호출한다.
        /// 뺄 수 있게 한 이유: 빼지 못하면 쓰지 않을 스킬까지 늘 칸을 차지한다.
        /// </summary>
        public void EndDrag()
        {
            if (dragged == null) return; // 칸에 놓았으면 Drop이 이미 처리했다
            bool removed = dragged.Slot >= 0; // 칸에서 뺀 것인지. 목록에서 집었다가 그냥 놓은 것이면 false
            if (removed) SkillLoadout.Assign(dragged.Slot, null);
            dragged = null;
            Refresh();
            if (removed) ShowListEnd();
            Tile home = Listed(held); // 돌아갈 목록 자리
            SkillBoardMotion.Fly(ghost.Rect, home.Panel.transform.position, ReturnTime, () =>
            {
                Land();
                Punch(home);
            });
        }

        /// <summary>
        /// 날아가던 스킬이 도착했을 때 ghost를 숨기고, 비워 둔 자리를 다시 그린다. Drop과 EndDrag의 움직임이 끝나면 호출된다.
        /// </summary>
        private void Land()
        {
            ghost.Rect.gameObject.SetActive(false);
            held = null;
            Refresh();
        }

        /// <summary>목록에서 이 스킬의 네모를 찾는다. 돌아갈 자리를 알아야 할 때 Drop과 EndDrag가 호출한다</summary>
        private Tile Listed(MaceSkill skill) => Array.Find(tiles, t => t.Skill == skill);

        /// <summary>
        /// 목록을 맨 아래까지 내린다. 스킬이 목록의 맨 뒤로 갈 때 Push와 EndDrag가 호출한다.
        /// 이유: 스킬이 많아 스크롤될 때, 가려진 맨 뒤로 날아가면 어디로 갔는지 보이지 않는다.
        /// </summary>
        private void ShowListEnd() => scroll.verticalNormalizedPosition = 0f;
        #endregion

        #region Hit / Punch - 칸이 튕기며 빛나기
        /// <summary>
        /// slot번 칸을 delay초 뒤에 튕기고 스킬 색 테두리를 퍼뜨린다. 스킬이 꽂힐 때(Drop)와 출항할 때(Depart) 호출한다.
        /// </summary>
        private void Hit(int slot, float delay)
        {
            slots[slot].Ring.SetStyle(Color.clear, SkillLoadout.SkillAt(slot).TrailColor, 8f, 12f);
            Punch(slots[slot], delay);
            SkillBoardMotion.Flash(slots[slot].Ring, delay);
        }

        /// <summary>네모를 튕기고 지금 크기로 돌아가게 한다. 방금 놓은 칸에는 마우스가 아직 올라가 있어서, 늘 1로 돌리면 커진 것이 풀려 버린다. Hit, Drop, EndDrag가 호출한다</summary>
        private static void Punch(Tile tile, float delay = 0f) => SkillBoardMotion.Punch(tile.Panel.transform, delay, tile.Size);
        #endregion

        #region Depart - 출항 연출
        /// <summary>
        /// 스킬이 든 칸을 좌클릭부터 하나씩 빛내고, 바닷물이 화면을 덮으면 done을 부른다. 스테이지를 눌렀을 때 StageSelect가 호출한다.
        /// 칸을 다시 빛내는 이유: 전투 중에는 바꿀 수 없으니, 떠나기 직전에 어떤 키에 무엇이 있는지 한 번 더 눈에 들어오게 한다.
        /// flash를 끄면 칸을 빛내지 않고 바로 물이 차오른다. 이유: 해 지도(SeaMap)에서 떠날 때는 이 화면이 보이지 않아, 빛나는 시간만큼 멈춘 것처럼 보인다.
        /// </summary>
        public void Depart(Action done, bool flash = true)
        {
            if (Departing) return;
            FinishFlights(); // 꽂히던 스킬은 바로 꽂는다
            Departing = true;
            float delay = 0f; // 다음 칸이 빛날 때까지의 시간. 빈 칸은 건너뛰어 기다리지 않는다
            for (int i = 0; flash && i < slots.Length; i++)
            {
                if (SkillLoadout.SkillAt(i) == null) continue;
                Hit(i, delay);
                delay += CheckStep;
            }
            water.anchoredPosition = new Vector2(0f, -1300f);
            water.SetAsLastSibling(); // 지도보다 앞에 그려지게
            water.gameObject.SetActive(true);
            SkillBoardMotion.Flood(water, delay + 0.15f, done);
        }
        #endregion

        #region Refresh - 지금 상태로 그리기
        /// <summary>
        /// 목록과 칸을 SkillLoadout에 맞춰 모두 다시 그린다. 집거나 놓을 때마다 호출된다. 창을 열 때(Show)는 instant를 켜서 네모가 밀리는 움직임 없이 제자리에서 시작한다.
        /// 바뀐 것만 고치지 않는 이유: 가끔만 불려서 느려지지 않고, 빠뜨린 곳이 없어 화면과 실제가 어긋나지 않는다.
        /// </summary>
        private void Refresh(bool instant = false)
        {
            IReadOnlyList<MaceSkill> spare = SkillLoadout.SpareSkills(allSkills); // 칸에 넣지 않은 스킬. 얻은 순서대로다
            foreach (Tile tile in tiles)
                if (SkillLoadout.SlotOf(tile.Skill) >= 0 || !SkillLoadout.IsLearned(tile.Skill)) Hide(tile);
            for (int i = 0; i < spare.Count; i++)
            {
                Tile tile = Listed(spare[i]); // 이 스킬의 네모
                if (tile == null) continue; // 스킬 목록 에셋에 없는 기본 스킬
                Place(tile, i, instant);
                bool away = IsFlying(tile.Skill); // 들고 있거나 아직 날아오는 중이라 여기 없는지
                Paint(tile, away ? null : tile.Skill, "", away ? HoleLine : tile.Skill.TrailColor, away ? HoleColor : TileColor);
            }
            emptyText.gameObject.SetActive(spare.Count == 0);
            int rows = (spare.Count + Columns - 1) / Columns; // 줄 수. 나머지가 있으면 한 줄 더
            scroll.content.sizeDelta = new Vector2(ListWidth, rows * TileStep); // 이 길이가 보이는 창보다 길면 스크롤된다

            for (int i = 0; i < slots.Length; i++)
            {
                MaceSkill skill = SkillLoadout.SkillAt(i); // 이 칸에 보일 스킬
                bool coming = dragged == null && IsFlying(skill); // 곧 스킬이 도착할 칸. "빈 칸"이라고 잠깐 떴다 사라지지 않게 한다
                if (IsFlying(skill)) skill = null; // 꺼내서 끌고 있거나 날아오는 중이면 비어 보여야 한다
                Color line = dragged != null ? HudParts.Exp : skill != null ? skill.TrailColor : Faint; // 끄는 중에는 놓을 수 있는 네 칸이 모두 노랗게
                Paint(slots[i], skill, coming ? "" : "빈 칸", line, TileColor);
            }
            Resize(); // 스킬이 들어오거나 빠지면 커질 수 있는 네모도 바뀐다
        }

        /// <summary>
        /// 목록의 index번째 자리에 네모를 놓는다. 이미 보이던 네모는 부드럽게 밀고, 새로 나타나는 네모는 바로 그 자리에 둔다. Refresh가 호출한다.
        /// 새 네모를 바로 두는 이유: 스킬이 날아와 꽂힐 자리라서, 네모가 움직이고 있으면 스킬이 엉뚱한 곳에 도착한다.
        /// </summary>
        private static void Place(Tile tile, int index, bool instant)
        {
            float x = (index % Columns - (Columns - 1) * 0.5f) * TileStep; // 가로 자리. 네 개가 가운데로 모인다
            var place = new Vector2(x, -TileStep * (index / Columns + 0.5f)); // 놓을 자리
            bool shown = tile.Panel.gameObject.activeSelf; // 이미 보이던 네모인지
            tile.Panel.gameObject.SetActive(true);
            SkillBoardMotion.Slide(tile.Panel.rectTransform, place, instant || !shown);
        }

        /// <summary>
        /// 목록에서 네모를 숨긴다. 안 배웠거나 칸에 넣은 스킬이다. Refresh가 호출한다.
        /// 마우스 기억(hovered)도 지우는 이유: 꺼진 오브젝트에는 마우스가 떠났다는 알림이 오지 않아서, 다시 나타날 때 혼자 커져 있다.
        /// </summary>
        private void Hide(Tile tile)
        {
            tile.Shown = null;
            if (hovered == tile.Mouse) hovered = null;
            tile.Panel.gameObject.SetActive(false);
        }

        /// <summary>이 스킬이 네모를 떠나 움직이는 중인지. 끌고 있거나, 날아가고 있거나, 밀려나고 있을 때다. Refresh가 그 자리를 비워 그릴 때 호출한다</summary>
        private bool IsFlying(MaceSkill skill) => skill != null && (skill == held || skill == moving);

        /// <summary>
        /// 네모 하나의 그림, 글자, 테두리, 바탕을 바꾼다. 스킬이 없으면 empty를 흐리게 쓰고, 고른 스킬이면 테두리를 하얗게 한다. Refresh가 네모마다 호출한다.
        /// </summary>
        private void Paint(Tile tile, MaceSkill skill, string empty, Color line, Color fill)
        {
            bool pictured = HudParts.SetSprite(tile.Icon, skill != null ? skill.Icon : null); // 그림이 있는지
            tile.Name.text = skill == null ? empty : pictured ? "" : skill.DisplayName;
            tile.Name.color = skill == null ? Faint : Color.white;
            bool chosen = skill != null && skill == selected; // 고른 스킬인지
            tile.Shown = skill;
            tile.Panel.SetStyle(fill, chosen ? Color.white : line, chosen ? SelectedBorder : 4f, 12f);
        }
        #endregion
    }
}
