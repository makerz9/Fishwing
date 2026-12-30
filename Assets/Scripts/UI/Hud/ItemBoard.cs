using System.Collections.Generic;
using Fishwing.Data;
using Fishwing.Item;
using Fishwing.Town;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 일시정지 메뉴(PauseMenu)의 왼쪽에 나오는 가진 아이템 화면. 위에는 아이템 네모(한 줄에 세 개, 스크롤), 아래에는 설명 칸이 있다.
    /// 네모에 마우스를 올리면 커지면서 설명 칸에 이름, 개수, 등급, 지금 오르는 능력치, 설명이 나온다. 누르면 마우스를 떼도 남는다. 조작감은 옆의 스킬 화면(SkillBoard)과 같다. 보기만 하고 버리거나 쓰지는 않는다.
    /// 무엇을 몇 개 가졌는지는 ItemBag에서, 글과 그림은 ItemData에서, 등급 색은 ItemShop에서, 마우스 알림은 ItemTile에서 받는다. 스킬 화면과 줄이 맞게 크기를 맞췄다.
    /// </summary>
    public class ItemBoard : MonoBehaviour
    {
        /// <summary>아이템 네모 하나. 비어 있으면 Item이 null이다</summary>
        private class Tile
        {
            public ItemData Item; // 지금 보여 주는 아이템. 열 때마다 다시 정한다
            public HudPanel Panel; // 바탕. 테두리 색이 등급이고, 고르면 하얘진다
            public Image Icon; // 아이템 그림
            public Text Name; // 능력치 이름. 그림이 없을 때만 보인다
            public Text Count; // 가진 개수("x2")
        }

        public const float Width = 552f; // 화면의 가로 길이. PauseMenu가 자리를 잡을 때 읽는다
        private const int Columns = 3; // 한 줄의 네모 수
        private const int MinTiles = 6; // 아이템이 적어도 늘 보이는 네모 수(두 줄). 빈 네모가 있어야 모으는 칸으로 보인다
        private const float TileSize = 150f; // 네모 한 변의 길이. 스킬 네모와 같다
        private const float TileStep = 164f; // 네모 사이의 거리. 스킬 네모와 같다
        private const float IconSize = 122f; // 아이템 그림의 크기. 테두리 안에 여유를 둔다
        private const float HoverSize = 1.08f; // 마우스를 올린 네모의 크기 배율. 스킬 네모와 같다
        private const float ListWidth = 492f; // 목록이 보이는 부분의 가로 길이
        private const float TextWidth = ListWidth - 50f; // 설명 칸 안의 글자 폭

        private static readonly Color TileColor = new Color(0.12f, 0.2f, 0.36f, 1f); // 아이템이 있는 네모의 바탕
        private static readonly Color EmptyColor = new Color(0.06f, 0.11f, 0.22f, 0.45f); // 빈 네모의 바탕
        private static readonly Color EmptyLine = new Color(1f, 1f, 1f, 0.12f); // 빈 네모의 테두리
        private static readonly Color BoxColor = new Color(0.06f, 0.11f, 0.22f, 0.9f); // 설명 칸과 스크롤 막대의 바탕

        private readonly List<Tile> tiles = new List<Tile>(); // 만들어 둔 네모. 아이템 종류가 늘면 더 만든다
        private ScrollRect scroll; // 아이템이 두 줄을 넘을 때 움직이는 목록
        private Text infoName, infoTier, infoChange, infoAbout; // 설명 칸의 이름과 개수, 등급, 지금 오르는 능력치, 설명
        private Tile hovered; // 마우스가 올라간 네모. 없으면 null
        private ItemData selected; // 누른 아이템. 없으면 null

        #region Create - 화면 만들기
        /// <summary>
        /// place 자리에 제목, 목록, 설명 칸을 만든다. PauseMenu.Awake가 한 번 호출한다. 네모는 Show가 가진 만큼 만든다.
        /// </summary>
        public static ItemBoard Create(Transform parent, Vector2 place)
        {
            HudPanel box = HudParts.NewPanel("ItemBoard", parent, HudParts.Middle, place, new Vector2(Width, SkillBoard.Height), new Color(0.04f, 0.09f, 0.2f, 0.8f), 12f);
            ItemBoard board = box.gameObject.AddComponent<ItemBoard>();
            Transform root = box.transform; // 아래 것들의 부모
            HudParts.NewText("ItemTitle", root, HudParts.Middle, new Vector2(0f, 316f), new Vector2(ListWidth, 56f), 38, "아이템", TextAnchor.MiddleLeft);
            board.scroll = HudParts.NewScroll(root, new Vector2(0f, 105f), new Vector2(ListWidth, 336f), BoxColor);
            HudParts.NewPanel("Divider", root, HudParts.Middle, new Vector2(0f, -88f), new Vector2(ListWidth, 3f), new Color(1f, 1f, 1f, 0.4f), 0f);

            Transform info = HudParts.NewPanel("ItemInfo", root, HudParts.Middle, new Vector2(0f, -220f), new Vector2(ListWidth, 230f), BoxColor, 12f).transform; // 설명 칸
            board.infoName = HudParts.NewText("ItemName", info, HudParts.Middle, new Vector2(0f, 80f), new Vector2(TextWidth, 46f), 34, "", TextAnchor.MiddleLeft);
            board.infoTier = HudParts.NewText("ItemTier", info, HudParts.Middle, new Vector2(0f, 80f), new Vector2(TextWidth, 46f), 26, "", TextAnchor.MiddleRight);
            board.infoChange = HudParts.NewText("ItemChange", info, HudParts.Middle, new Vector2(0f, 38f), new Vector2(TextWidth, 36f), 26, "", TextAnchor.MiddleLeft);
            board.infoChange.color = HudParts.Good;
            board.infoAbout = HudParts.NewText("ItemAbout", info, HudParts.Middle, new Vector2(0f, -42f), new Vector2(TextWidth, 112f), 25, "", TextAnchor.UpperLeft);
            return board;
        }
        #endregion

        #region Show - 열 때 새로 보여 주기
        /// <summary>
        /// 지금 가진 아이템으로 네모를 채우고 하나씩 튀어나오게 한다. 메뉴가 열릴 때마다 PauseMenu가 호출한다.
        /// 여기서만 다시 읽어도 되는 이유: 메뉴가 열린 동안은 게임이 멈춰서 아이템이 늘지 않는다.
        /// </summary>
        public void Show()
        {
            IReadOnlyList<ItemData> owned = ItemBag.Owned; // 얻은 순서대로 가진 아이템
            int rows = Mathf.Max(MinTiles / Columns, (owned.Count + Columns - 1) / Columns); // 줄 수. 나머지가 있으면 한 줄 더
            scroll.content.sizeDelta = new Vector2(ListWidth, rows * TileStep); // 이 길이가 보이는 창보다 길면 스크롤된다
            while (tiles.Count < rows * Columns) tiles.Add(NewTile(tiles.Count));
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].Item = i < owned.Count ? owned[i] : null;
                SkillBoardMotion.Appear(tiles[i].Panel.transform, 0.03f * i);
            }
            hovered = null; // 마우스를 올린 채 메뉴를 닫으면 떠났다는 알림이 오지 않아 여기서 지운다
            Select(null);
            scroll.verticalNormalizedPosition = 1f; // 목록의 맨 위부터
        }
        #endregion

        #region NewTile - 네모 하나 만들기
        /// <summary>
        /// index번째 자리에 그림, 이름, 개수가 들어갈 네모를 만들고 마우스 알림(ItemTile)을 붙인다. Show가 모자란 만큼 호출한다.
        /// 아이템을 알림에 바로 묶지 않고 네모(tile)를 거쳐 읽는 이유: 네모는 계속 다시 쓰고 담긴 아이템만 바뀐다.
        /// </summary>
        private Tile NewTile(int index)
        {
            var tile = new Tile();
            var place = new Vector2((index % Columns - (Columns - 1) * 0.5f) * TileStep, -TileStep * (index / Columns + 0.5f)); // 왼쪽 위부터 오른쪽으로, 한 줄이 차면 아래로
            tile.Panel = HudParts.NewPanel("Item" + index, scroll.content, new Vector2(0.5f, 1f), place, Vector2.one * TileSize, EmptyColor, 12f);
            tile.Panel.raycastTarget = true; // 마우스를 받아야 하는 판
            tile.Panel.gameObject.AddComponent<ItemTile>().SetUp(() => Hover(tile), () => Unhover(tile), () => Select(tile.Item));
            Transform root = tile.Panel.transform; // 아래 것들의 부모
            tile.Icon = HudParts.NewImage("Icon", root, Vector2.one * IconSize);
            tile.Name = HudParts.NewText("Name", root, HudParts.Middle, Vector2.zero, new Vector2(TileSize - 20f, 44f), 28, "");
            tile.Count = HudParts.NewText("Count", root, HudParts.Middle, new Vector2(0f, -52f), new Vector2(TileSize - 24f, 36f), 30, "", TextAnchor.MiddleRight); // 오른쪽 아래. 그림보다 나중에 만들어 앞에 그려진다
            return tile;
        }
        #endregion

        #region Hover / Unhover - 마우스 올리기
        /// <summary>
        /// 마우스가 올라간 네모를 키우고 정보를 띄운다. ItemTile이 알려 준다. 빈 네모는 커지지 않고 안내 글이 나온다.
        /// </summary>
        private void Hover(Tile tile)
        {
            hovered = tile;
            Describe(tile.Item);
            if (tile.Item != null) SkillBoardMotion.Grow(tile.Panel.transform, HoverSize);
        }

        /// <summary>
        /// 마우스가 떠난 네모를 원래 크기로 돌린다. 고른 아이템이 있으면 그 정보로 돌아가고, 없으면 글이 깜빡거리지 않게 마지막 정보를 둔다(SkillBoard와 같다). ItemTile이 알려 준다.
        /// 지금 네모일 때만 글을 바꾸는 이유: 옆 네모로 바로 넘어갔을 때 떠났다는 알림이 늦게 와도 새 네모의 정보가 지워지지 않는다.
        /// </summary>
        private void Unhover(Tile tile)
        {
            if (tile.Item != null) SkillBoardMotion.Grow(tile.Panel.transform, 1f);
            if (hovered != tile) return;
            hovered = null;
            if (selected != null) Describe(selected);
        }
        #endregion

        #region Select - 눌러서 고르기
        /// <summary>
        /// 누른 아이템을 골라 테두리를 하얗게 하고, 마우스를 떼도 그 정보가 남게 한다. null이면 고른 것을 푼다. ItemTile의 누르기 알림과 Show가 호출한다.
        /// </summary>
        private void Select(ItemData item)
        {
            selected = item;
            foreach (Tile tile in tiles) Paint(tile);
            Describe(item);
        }
        #endregion

        #region Describe - 정보 띄우기
        /// <summary>
        /// 설명 칸에 아이템의 이름, 개수, 등급, 오르는 능력치, 설명을 넣는다. null이면 안내 글을 보여 준다. Hover, Unhover, Select가 호출한다.
        /// 능력치를 가진 개수만큼 합친 값으로 적는 이유: 쌓인 효과가 지금 얼마인지는 여기서만 볼 수 있다.
        /// </summary>
        private void Describe(ItemData item)
        {
            bool none = ItemBag.Owned.Count == 0; // 아이템이 하나도 없는지
            int count = item != null ? ItemBag.CountOf(item) : 0; // 가진 개수
            infoName.text = item != null ? $"{item.DisplayName} x{count}" : none ? "아직 아이템이 없어요" : "모은 아이템이에요";
            infoTier.text = item != null ? item.TierName : "";
            infoChange.text = item != null ? $"{item.StatName} {item.AmountText(count)}" : "";
            infoAbout.text = item == null ? none ? "마을의 상점에서 살 수 있어요." : "네모에 마우스를 올리면 설명이 나와요."
                : string.IsNullOrEmpty(item.FlavorText) ? item.Description : item.Description + "\n" + item.FlavorText;
            if (item != null) infoTier.color = ItemShop.TierColors[(int)item.Tier];
        }
        #endregion

        #region Paint - 네모 하나 그리기
        /// <summary>
        /// 네모의 그림, 개수, 바탕, 테두리를 담긴 아이템에 맞춘다. 테두리는 등급 색이고 고른 아이템은 하얗고 두껍다. Select가 네모마다 호출한다.
        /// 한 개일 때도 개수를 적는 이유: 어떤 네모에만 숫자가 있으면 빠진 것처럼 보인다.
        /// </summary>
        private void Paint(Tile tile)
        {
            ItemData item = tile.Item; // 이 네모의 아이템
            bool pictured = HudParts.SetSprite(tile.Icon, item != null ? item.Icon : null); // 그림이 있는지
            tile.Name.text = item == null || pictured ? "" : item.StatName;
            tile.Count.text = item != null ? $"x{ItemBag.CountOf(item)}" : "";
            bool chosen = item != null && item == selected; // 고른 아이템인지
            Color line = item == null ? EmptyLine : chosen ? Color.white : ItemShop.TierColors[(int)item.Tier]; // 테두리 색
            tile.Panel.SetStyle(item != null ? TileColor : EmptyColor, line, chosen ? 6f : 4f, 12f);
        }
        #endregion
    }
}
