using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 스킬을 고르는 판. 왼쪽은 스킬 목록, 오른쪽은 네 칸(좌클릭, 우클릭, Shift, R)이다.
    /// 목록에서 "장착"을 누르고 칸을 누르면 들어간다. 아무것도 고르지 않고 칸을 누르면 그 칸을 비운다.
    /// 출항 창(StageSelect) 안에 있다. 배운 스킬만 보여 주고, 새 스킬은 서점(BookShop)에서 산다.
    /// 배운 스킬과 칸의 내용은 SkillLoadout이 기억하고, 여기서는 보여 주고 눌린 것만 전달한다.
    /// </summary>
    public class SkillBoard : MonoBehaviour
    {
        /// <summary>목록의 한 줄. 스킬 하나를 보여 준다</summary>
        private class Row
        {
            public MaceSkill Skill; // 이 줄의 스킬
            public HudPanel Panel; // 줄의 바탕. 고르면 색이 바뀐다
            public Text Label; // 버튼 글자("장착", "취소")
            public Text Place; // 지금 들어 있는 칸 이름
        }

        public const float Width = 1080f; // 판의 가로 길이. 창이 이보다 크게 잡는다
        private const float Height = 660f; // 판의 세로 길이
        private const float RowWidth = 690f; // 목록 한 줄의 가로 길이
        private const float RowHeight = 100f; // 한 줄의 세로 길이
        private const float RowStep = 110f; // 줄 사이의 거리. 여섯 줄이 판에 꼭 맞는다
        private const float SlotSize = 160f; // 네 칸 한 변의 길이

        private static readonly Color RowColor = new Color(0.1f, 0.17f, 0.31f, 0.9f); // 보통 줄
        private static readonly Color PickedColor = new Color(0.2f, 0.42f, 0.66f, 0.95f); // 고른 줄

        private Row[] rows; // 스킬마다 한 줄
        private readonly Text[] slotTexts = new Text[SkillLoadout.KeyNames.Length]; // 칸마다 스킬 이름
        private readonly Image[] slotIcons = new Image[SkillLoadout.KeyNames.Length]; // 칸마다 스킬 그림
        private Text hint; // 다음에 할 일을 알려 주는 글
        private MaceSkill picked; // 칸에 넣으려고 고른 스킬. 없으면 null

        #region Create - 판 만들기
        /// <summary>
        /// place 자리에 판을 만든다. skills는 게임에 나오는 스킬 전부다. StageSelect가 창을 만들 때 호출한다.
        /// </summary>
        public static SkillBoard Create(Transform parent, Vector2 place, MaceSkill[] skills)
        {
            RectTransform rect = HudParts.NewRect("SkillBoard", parent, HudParts.Middle, place, new Vector2(Width, Height));
            SkillBoard board = rect.gameObject.AddComponent<SkillBoard>();
            board.rows = new Row[skills.Length];
            for (int i = 0; i < skills.Length; i++) board.rows[i] = board.NewRow(skills[i]);
            board.BuildSlots();
            return board;
        }
        #endregion

        #region NewRow - 스킬 한 줄 만들기
        /// <summary>
        /// 이름, 설명, SP와 재사용 시간, 버튼이 있는 줄을 만든다. Create가 스킬마다 호출한다. 세로 자리는 Refresh가 정한다.
        /// </summary>
        private Row NewRow(MaceSkill skill)
        {
            var row = new Row { Skill = skill };
            row.Panel = HudParts.NewPanel(skill.DisplayName, transform, HudParts.Middle, Vector2.zero, new Vector2(RowWidth, RowHeight), RowColor, 8f);
            Transform box = row.Panel.transform; // 아래 글자들의 부모
            HudParts.NewText("Name", box, HudParts.Middle, new Vector2(-215f, 26f), new Vector2(220f, 38f), 30, skill.DisplayName, TextAnchor.MiddleLeft);
            HudParts.NewText("Cost", box, HudParts.Middle, new Vector2(20f, 26f), new Vector2(240f, 30f), 20, $"SP {skill.SpCost:0}  재사용 {skill.Cooldown:0.##}초", TextAnchor.MiddleLeft).color = new Color(0.7f, 0.85f, 1f);
            HudParts.NewText("About", box, HudParts.Middle, new Vector2(-90f, -20f), new Vector2(470f, 44f), 20, skill.Description, TextAnchor.MiddleLeft);
            row.Place = HudParts.NewText("Place", box, HudParts.Middle, new Vector2(245f, 34f), new Vector2(170f, 24f), 18, "");
            row.Place.color = HudParts.Exp;
            Button button = HudParts.NewButton("Pick", box, HudParts.Middle, new Vector2(245f, -10f), new Vector2(170f, 56f), "장착", () => Press(row));
            row.Label = button.GetComponentInChildren<Text>();
            return row;
        }
        #endregion

        #region BuildSlots - 네 칸 만들기
        /// <summary>
        /// 오른쪽에 네 칸을 전투 화면(GameHud)과 같은 2x2 순서로 만들고, 아래에 안내 글을 둔다. Create가 호출한다.
        /// </summary>
        private void BuildSlots()
        {
            float step = SlotSize + 14f; // 칸 사이의 거리
            float left = Width * 0.5f - SlotSize * 1.5f - 14f; // 왼쪽 줄의 가운데
            HudParts.NewText("SlotTitle", transform, HudParts.Middle, new Vector2(left + step * 0.5f, 300f), new Vector2(320f, 44f), 28, "전투에서 쓸 스킬");
            for (int i = 0; i < slotTexts.Length; i++)
            {
                int slot = i; // 버튼마다 자기 칸 번호를 기억하게 따로 담는다
                var place = new Vector2(left + step * (i % 2), 180f - step * (i / 2)); // 이 칸의 가운데
                Button button = HudParts.NewButton("Slot" + SkillLoadout.KeyNames[i], transform, HudParts.Middle, place, Vector2.one * SlotSize, "", () => PressSlot(slot));
                slotIcons[i] = HudParts.NewImage("Icon", button.transform, Vector2.one * (SlotSize - 50f));
                slotTexts[i] = HudParts.NewText("Name", button.transform, HudParts.Middle, new Vector2(0f, -8f), new Vector2(SlotSize - 16f, 40f), 28, "");
                HudParts.NewText("Key", button.transform, HudParts.Middle, new Vector2(0f, SlotSize * 0.5f - 20f), new Vector2(SlotSize - 20f, 28f), 22, SkillLoadout.KeyNames[i], TextAnchor.MiddleLeft).color = HudParts.Exp;
            }
            hint = HudParts.NewText("Hint", transform, HudParts.Middle, new Vector2(left + step * 0.5f, -190f), new Vector2(330f, 150f), 22, "");
        }
        #endregion

        #region Show - 열 때 새로 보여 주기
        /// <summary>
        /// 고른 것을 지우고 지금 상태로 그린다. 서점에서 새로 배운 스킬도 이때 나타난다. 창이 열릴 때마다 StageSelect가 호출한다.
        /// </summary>
        public void Show()
        {
            picked = null;
            Refresh();
        }
        #endregion

        #region Press - 줄의 버튼을 눌렀을 때
        /// <summary>
        /// 이 스킬을 고른다. 이미 고른 스킬이면 취소한다. 줄의 버튼이 호출한다.
        /// </summary>
        private void Press(Row row)
        {
            picked = picked == row.Skill ? null : row.Skill;
            Refresh();
        }
        #endregion

        #region PressSlot - 칸을 눌렀을 때
        /// <summary>
        /// 고른 스킬을 이 칸에 넣는다. 고른 것이 없으면 칸을 비운다. 네 칸의 버튼이 호출한다.
        /// 비울 수 있게 한 이유: Shift 칸은 비워 두어야 물고기를 든 채로 달릴 수 있다.
        /// </summary>
        private void PressSlot(int slot)
        {
            SkillLoadout.Assign(slot, picked);
            picked = null;
            Refresh();
        }
        #endregion

        #region Refresh - 지금 상태로 그리기
        /// <summary>
        /// 줄과 칸의 글자, 색을 SkillLoadout에 맞춰 모두 다시 넣는다. 무언가 눌릴 때마다 호출된다.
        /// 바뀐 것만 고치지 않는 이유: 눌렀을 때만 불려서 느려지지 않고, 빠뜨린 곳이 없어 화면과 실제가 어긋나지 않는다.
        /// </summary>
        private void Refresh()
        {
            float y = (Height - RowHeight) * 0.5f; // 다음 줄의 높이. 위에서부터 내려간다
            foreach (Row row in rows)
            {
                bool learned = SkillLoadout.IsLearned(row.Skill); // 배운 스킬인지
                row.Panel.gameObject.SetActive(learned);
                if (!learned) continue; // 숨긴 줄의 자리는 다음 줄이 채운다
                row.Panel.rectTransform.anchoredPosition = new Vector2((RowWidth - Width) * 0.5f, y);
                y -= RowStep;
                row.Panel.SetStyle(picked == row.Skill ? PickedColor : RowColor, HudParts.Line, 0f, 8f);
                row.Label.text = picked == row.Skill ? "취소" : "장착";
                int slot = SkillLoadout.SlotOf(row.Skill); // 들어 있는 칸. 없으면 -1
                row.Place.text = slot >= 0 ? $"{SkillLoadout.KeyNames[slot]}에 장착됨" : "";
            }
            for (int i = 0; i < slotTexts.Length; i++)
            {
                MaceSkill skill = SkillLoadout.SkillAt(i); // 이 칸의 스킬
                bool pictured = HudParts.SetSprite(slotIcons[i], skill != null ? skill.Icon : null); // 그림이 있는지
                slotTexts[i].text = skill == null ? (i == SkillLoadout.ShiftSlot ? "달리기" : "빈 칸") : pictured ? "" : skill.DisplayName;
                slotTexts[i].color = skill == null ? new Color(1f, 1f, 1f, 0.45f) : Color.white; // 빈 칸은 흐리게
            }
            hint.text = picked != null ? $"{picked.DisplayName} 스킬을 넣을 칸을 눌러 주세요" : "장착을 누르고 칸을 고르세요.\n칸만 누르면 비워져요.";
        }
        #endregion
    }
}
