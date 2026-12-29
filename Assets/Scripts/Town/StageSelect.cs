using System;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fishwing.Town
{
    /// <summary>
    /// 스테이지 선택 창. 부두(TownPlace)에서 F를 누르면 열리고, 스테이지를 누르면 그 씬으로 넘어간다.
    /// 스테이지를 늘리려면 Inspector의 Stages에 한 줄을 더하고, 그 씬을 빌드 목록(Scenes In Build)에 넣는다. 코드는 고치지 않아도 된다.
    /// 전투에서 쓸 스킬도 여기서 마지막으로 바꿀 수 있다(SkillBoard). 여닫기와 시간 멈춤은 TownWindow가 맡는다.
    /// </summary>
    public class StageSelect : TownWindow
    {
        /// <summary>창에 나오는 스테이지 한 줄</summary>
        [Serializable]
        public class Stage
        {
            public string title; // 버튼에 보일 이름
            public string scene; // 누르면 여는 씬 이름
        }

        [Tooltip("위에서부터 버튼으로 나온다")]
        [SerializeField] private Stage[] stages = { new Stage { title = "1. 앞바다", scene = "PlayerMovementTest" } }; // 지금은 전투 씬이 하나뿐이다

        [Tooltip("스킬 목록(Assets/Data/Skills/SkillCatalog). 비우면 스킬 판 없이 스테이지만 나온다")]
        [SerializeField] private SkillCatalog catalog; // 서점과 같은 목록을 쓴다

        private const float RowStep = 100f; // 버튼 사이의 거리(1080 기준 픽셀)
        private const float BoxWidth = 480f; // 스테이지 상자의 가로 길이
        private const float Gap = 20f; // 두 상자 사이의 거리

        private SkillBoard board; // 전투에서 쓸 스킬을 고르는 판. 목록이 없으면 null

        #region Build - 창과 버튼 만들기
        /// <summary>
        /// 왼쪽에 스테이지 버튼, 오른쪽에 스킬 판을 만든다. TownWindow.Awake가 한 번 호출한다.
        /// 스킬 판을 여기에도 두는 이유: 전투가 시작되면 스킬을 바꿀 수 없어서, 떠나기 직전에 확인하고 바꿀 수 있어야 한다.
        /// </summary>
        protected override void Build(Transform parent)
        {
            float boardWidth = SkillBoard.Width + 60f; // 스킬 상자의 가로 길이
            float stageX = 0f; // 스테이지 상자의 가로 자리. 스킬 판이 있으면 왼쪽으로 비켜 둘이 함께 가운데에 온다
            if (catalog != null)
            {
                SkillLoadout.Begin(catalog.StartSlots);
                stageX = -(boardWidth + Gap) * 0.5f;
                HudPanel skillBox = HudParts.NewPanel("SkillBox", parent, HudParts.Middle, new Vector2((BoxWidth + Gap) * 0.5f, 0f), new Vector2(boardWidth, 720f), HudParts.Back, 12f);
                board = SkillBoard.Create(skillBox.transform, Vector2.zero, catalog.Skills);
            }

            float height = 240f + RowStep * (stages.Length + 1); // 제목과 닫기 버튼까지 넣은 창 높이
            HudPanel box = HudParts.NewPanel("Box", parent, HudParts.Middle, new Vector2(stageX, 0f), new Vector2(BoxWidth, height), HudParts.Back, 12f);
            float y = height * 0.5f - 80f; // 다음에 놓을 것의 높이. 위에서부터 내려간다
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, y), new Vector2(420f, 70f), 46, "어디로 나갈까요?");
            y -= 110f;
            Vector2 size = new Vector2(400f, 84f); // 버튼 크기
            foreach (Stage stage in stages)
            {
                Stage picked = stage; // 버튼마다 자기 스테이지를 기억하게 따로 담는다
                HudParts.NewButton(picked.title, box.transform, HudParts.Middle, new Vector2(0f, y), size, picked.title, () => Depart(picked));
                y -= RowStep;
            }
            HudParts.NewButton("Close", box.transform, HudParts.Middle, new Vector2(0f, y), size, "마을에 남기", Close);
        }
        #endregion

        #region OnOpened - 열 때 스킬 새로 보여 주기
        /// <summary>
        /// 서점에서 새로 배운 스킬이 바로 보이게 판을 새로 그린다. 창이 열리기 직전에 TownWindow가 호출한다.
        /// </summary>
        protected override void OnOpened()
        {
            if (board != null) board.Show();
        }
        #endregion

        #region Depart - 스테이지로 떠나기
        /// <summary>
        /// 고른 스테이지의 씬을 연다. 스테이지 버튼이 호출한다. 멈춘 시간은 씬이 바뀌며 TownWindow.OnDisable이 푼다.
        /// 빌드 목록에 없는 씬이면 경고만 남긴다. 이유: 그대로 열면 에러가 나고 창에 갇힌 것처럼 보인다.
        /// </summary>
        private void Depart(Stage stage)
        {
            if (!Application.CanStreamedLevelBeLoaded(stage.scene))
            {
                Debug.LogWarning($"'{stage.scene}' 씬이 빌드 목록에 없어 열 수 없습니다. File > Build Profiles의 Scene List에 넣어 주세요.", this);
                return;
            }
            SceneManager.LoadScene(stage.scene);
        }
        #endregion
    }
}
