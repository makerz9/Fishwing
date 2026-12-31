using System.Collections.Generic;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.GameFlow
{
    /// <summary>
    /// 게임오버 화면에서 다음 판에 가져갈 스킬 하나를 고르는 판. 산 스킬(SkillLoadout.Keepable)을 네모로 늘어놓고, 누르면 그 스킬로 바뀐다.
    /// GameOverScreen이 Create로 만들고, 다시 시작할 때 Chosen을 읽어 NewRun에 넘긴다.
    /// 처음부터 첫 번째 스킬을 골라 두는 이유: 이 판을 못 보고 R이나 Enter를 눌러도 스킬을 잃지 않는다.
    /// 씬에 두지 않고 코드로 만드는 이유: 가져갈 스킬이 없으면 판째 필요 없고, 네모의 수도 판마다 다르다.
    /// </summary>
    public class KeepSkillPanel : MonoBehaviour
    {
        private static readonly Vector2 Place = new Vector2(-530f, -385f); // 화면 가운데에서 판까지. 다시 시작 버튼의 왼쪽, "죽은 이유" 판의 아래 빈자리
        private static readonly Vector2 Size = new Vector2(620f, 190f); // 판 크기. 더 넓으면 다시 시작 버튼을 가린다
        private const float MaxTile = 92f; // 스킬 네모의 가장 큰 크기. 스킬이 많으면 한 줄에 들어가게 줄어든다
        private const float Gap = 10f; // 네모 사이 간격
        private static readonly Color ChosenColor = new Color(1f, 0.55f, 0.15f); // 고른 네모의 바탕(주황)

        private readonly List<HudPanel> tiles = new List<HudPanel>(); // 스킬마다 네모 하나. skills와 순서가 같다
        private List<MaceSkill> skills; // 고를 수 있는 스킬
        private Text title; // 고른 스킬의 이름을 적는 곳

        public MaceSkill Chosen { get; private set; } // 지금 고른 스킬. GameOverScreen.Restart가 읽는다

        #region Create - 판 만들기
        /// <summary>
        /// 가져갈 수 있는 스킬이 있으면 screen 아래에 판을 만들어 돌려주고, 없으면 null을 돌려준다. GameOverScreen.Start가 호출한다.
        /// screen(게임오버 캔버스) 아래에 두는 이유: 그 CanvasGroup이 투명도와 클릭 잠금을 한꺼번에 바꾸므로, 화면이 다 나타나기 전에는 눌리지 않는다.
        /// </summary>
        public static KeepSkillPanel Create(Transform screen)
        {
            List<MaceSkill> keepable = SkillLoadout.Keepable(); // 산 스킬
            if (keepable.Count == 0) return null;
            HudPanel back = HudParts.NewPanel("KeepSkill", screen, HudParts.Middle, Place, Size, HudParts.Back, 12f);
            KeepSkillPanel panel = back.gameObject.AddComponent<KeepSkillPanel>();
            panel.skills = keepable;
            panel.Build();
            return panel;
        }
        #endregion

        #region Build - 글과 네모 채우기
        /// <summary>
        /// 제목과 스킬 네모를 만들고 첫 번째를 골라 둔다. Create가 호출한다.
        /// 그림이 없는 스킬은 이름을 대신 적는다(GameHud의 스킬 칸과 같은 방식).
        /// </summary>
        private void Build()
        {
            title = HudParts.NewText("Title", transform, HudParts.Middle, new Vector2(0f, 62f), new Vector2(Size.x - 40f, 40f), 28, "");
            float tile = Mathf.Min(MaxTile, (Size.x - 40f + Gap) / skills.Count - Gap); // 이번 네모 크기
            float left = -(skills.Count - 1) * (tile + Gap) * 0.5f; // 첫 네모의 x. 전체가 가운데에 오게
            for (int i = 0; i < skills.Count; i++)
            {
                int index = i; // 버튼이 기억할 번호. i를 그대로 쓰면 모든 버튼이 마지막 값을 본다
                bool hasIcon = skills[i].Icon != null; // 그림이 있는지
                Button button = HudParts.NewButton("Skill", transform, HudParts.Middle, new Vector2(left + i * (tile + Gap), -22f), Vector2.one * tile, hasIcon ? "" : skills[i].DisplayName, () => Choose(index));
                HudParts.SetSprite(HudParts.NewImage("Icon", button.transform, Vector2.one * (tile - 14f)), skills[i].Icon);
                tiles.Add(button.GetComponent<HudPanel>());
            }
            Choose(0);
        }
        #endregion

        #region Choose - 고르기
        /// <summary>
        /// index번 스킬을 고르고 그 네모에만 색과 테두리를 준다. Build가 처음에, 네모를 누르면 버튼이 호출한다.
        /// </summary>
        private void Choose(int index)
        {
            Chosen = skills[index];
            title.text = $"다음 판에 가져갈 스킬 - {Chosen.DisplayName}";
            for (int i = 0; i < tiles.Count; i++)
                tiles[i].SetStyle(i == index ? ChosenColor : HudParts.Button, HudParts.Line, i == index ? 4f : 0f, 8f);
        }
        #endregion
    }
}
