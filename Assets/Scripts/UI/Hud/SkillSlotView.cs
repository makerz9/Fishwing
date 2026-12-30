using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 스킬 한 칸: 아이콘(없으면 이름), 누르는 키, SP 소모, 재사용 시간 가림막. GameHud가 네 칸(좌클릭, 우클릭, Shift, R)을 만들고 Show로 내용을 넣는다.
    /// 어떤 스킬인지는 모르고 받은 것만 보여 준다. 이유: 달리기처럼 MaceSkill이 아닌 것도 같은 칸에 넣을 수 있다.
    /// </summary>
    public class SkillSlotView : MonoBehaviour
    {
        public const float Size = 84f; // 칸 한 변의 길이. GameHud가 칸을 나란히 놓을 때도 쓴다
        private const float UnusableAlpha = 0.4f; // 지금 쓸 수 없는 스킬의 진하기

        private static readonly Color PlateColor = new Color(0.04f, 0.05f, 0.12f, 0.75f); // 키 이름과 SP 글자 뒤에 까는 판의 색. 밝은 그림 위에서도 글자가 읽히게

        private HudPanel frame; // 칸의 바탕과 테두리. 재사용 시간에는 테두리를 숨긴다
        private CanvasGroup content; // 아이콘과 이름을 한꺼번에 흐리게 하는 곳
        private Image icon; // 스킬 그림
        private Text title; // 그림이 없을 때 대신 보여 줄 이름
        private Text cost; // SP 소모
        private HudPanel costPlate; // SP 글자 뒤의 어두운 판. 밝은 아이콘 위에서도 숫자가 읽히게
        private HudPanel cover; // 재사용 시간 동안 아래에서부터 덮는 어두운 막
        private string shownName; // 지금 보이는 이름. 같으면 다시 넣지 않는다
        private float shownCost = -1f; // 지금 보이는 SP 소모

        #region Create - 칸 만들기
        /// <summary>
        /// 화면 오른쪽 아래에서 place만큼 떨어진 곳에 칸을 만들고, 왼쪽 위에 누르는 키(key)를 적는다. GameHud가 칸마다 한 번 호출한다.
        /// 키 이름과 SP의 판(KeyPlate, CostPlate)을 글자보다 먼저 만드는 이유: UI는 나중에 만든 것이 앞에 그려져서, 순서가 바뀌면 판이 글자를 가린다.
        /// </summary>
        public static SkillSlotView Create(string objectName, Transform parent, Vector2 place, string key)
        {
            HudPanel back = HudParts.NewPanel(objectName, parent, HudParts.BottomRight, place, Vector2.one * Size, HudParts.Back, 8f, HudParts.Border);
            SkillSlotView slot = back.gameObject.AddComponent<SkillSlotView>();
            float inner = Size - HudParts.Border * 2f; // 테두리를 뺀 안쪽 길이

            RectTransform box = HudParts.NewRect("Content", back.transform, HudParts.Middle, Vector2.zero, Vector2.one * inner);
            slot.frame = back;
            slot.content = box.gameObject.AddComponent<CanvasGroup>();
            slot.icon = HudParts.NewImage("Icon", box, Vector2.one * inner); // 그림에 바탕이 있어서 칸을 꽉 채운다
            slot.title = HudParts.NewText("Name", box, HudParts.Middle, Vector2.zero, new Vector2(inner - 6f, 30f), 22, "");

            slot.cover = HudParts.NewPanel("Cooldown", box, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f), 5f);
            slot.cover.enabled = false;
            slot.costPlate = HudParts.NewPanel("CostPlate", back.transform, HudParts.Middle, new Vector2(13f, -28f), new Vector2(50f, 20f), PlateColor, 5f);
            slot.costPlate.enabled = false; // SP가 드는 스킬이 들어올 때만 Show가 켠다
            slot.cost = HudParts.NewText("Cost", back.transform, HudParts.Middle, new Vector2(0f, -28f), new Vector2(inner - 10f, 20f), 16, "", TextAnchor.MiddleRight);
            float keyWidth = key.Length > 1 ? 50f : 20f; // 키 이름 판의 길이. R처럼 한 글자면 짧게
            HudParts.NewPanel("KeyPlate", back.transform, HudParts.Middle, new Vector2(keyWidth * 0.5f - 38f, 28f), new Vector2(keyWidth, 20f), PlateColor, 5f);
            HudParts.NewText("Key", back.transform, HudParts.Middle, new Vector2(0f, 28f), new Vector2(inner - 10f, 20f), 16, key, TextAnchor.MiddleLeft).color = HudParts.Exp;
            return slot;
        }
        #endregion

        #region Show - 내용 넣기
        /// <summary>
        /// 그림, 이름, SP 소모, 남은 재사용 시간 비율(0~1), 지금 쓸 수 있는지를 보여 준다. GameHud가 매 프레임 호출한다.
        /// 쓰는 중이거나 재사용을 기다리는 동안에는 테두리를 숨긴다. 이유: 테두리가 다시 나타나는 순간 쓸 수 있다는 것을 숫자 없이 알 수 있다.
        /// </summary>
        public void Show(Sprite sprite, string skillName, float spCost, float cooldown, bool usable)
        {
            if (icon.sprite != sprite || shownName != skillName)
            {
                shownName = skillName;
                title.text = HudParts.SetSprite(icon, sprite) ? "" : skillName; // 그림이 있으면 이름은 숨긴다
            }
            if (!Mathf.Approximately(shownCost, spCost))
            {
                shownCost = spCost;
                cost.text = spCost > 0f ? $"SP {spCost:0}" : "";
                costPlate.enabled = spCost > 0f;
            }
            content.alpha = usable ? 1f : UnusableAlpha;
            frame.SetBorder(cooldown > 0f ? 0f : HudParts.Border);
            cover.enabled = cooldown > 0f;
            cover.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(cooldown)); // 시간이 지날수록 막이 아래로 내려간다
        }
        #endregion
    }
}
