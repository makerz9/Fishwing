using Fishwing.Core;
using Fishwing.Player;
using Fishwing.Stages;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.UI
{
    /// <summary>
    /// 해역 클리어 화면. 게임을 멈추고 미션 세 개와 받은 별을 보여 준 뒤, 버튼이나 Enter로 마을로 돌아간다.
    /// 돈, 물고기, 별을 모두 가지고 돌아간다(StageLoader.GoToTown). 모두 비우는 게임오버 화면(GameOverScreen)과 다르다.
    /// 메인 미션을 끝내면 MissionTracker가 Open으로 연다. 미션 글과 별 그림은 SeaChart 에셋에서 읽는다.
    /// 게임오버처럼 씬을 따로 두지 않은 이유: 싸우던 바다가 뒤에 보여야 방금 깬 느낌이 이어지고, 빌드 목록에 씬을 더하지 않아도 된다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    public class StageClearScreen : MonoBehaviour
    {
        private const int Sorting = 25; // 그리는 순서. 콤보 UI(10)와 메뉴 버튼(20)보다 앞
        private const float FadeTime = 0.6f; // 화면이 나타나는 시간(초). 이 동안은 넘길 수 없다. 싸우며 연타하던 클릭으로 바로 넘어가지 않게
        private const float RowTop = 90f; // 첫 미션 줄의 높이
        private const float RowStep = 88f; // 미션 줄 사이의 거리
        private static readonly Color NoStar = new Color(0.45f, 0.55f, 0.85f, 0.5f); // 못 받은 별. 지도(SeaMap)와 같은 색

        private CanvasGroup group; // 화면 전체의 투명도와 버튼 잠금
        private bool leaving; // 마을로 떠나는 중인지. 버튼과 Enter를 같이 눌러도 한 번만 떠나게

        #region Open - 화면 열기
        /// <summary>
        /// 게임과 입력을 멈추고 화면을 만든다. MissionTracker가 한 번 호출한다. hadStars는 이번 전투 전에 이미 갖고 있던 별, opensNew는 이번 별로 새 해역이 열렸는지다.
        /// 입력을 끄는 이유: 시간을 멈춰도 키 입력은 들어와서, 화면을 보는 동안 물고기를 놓거나 메뉴(PauseMenu)가 열릴 수 있다.
        /// </summary>
        public static void Open(SeaChart chart, SeaChart.Stage stage, bool[] hadStars, bool opensNew, PlayerInputReader input)
        {
            StageClearScreen screen = new GameObject("StageClear").AddComponent<StageClearScreen>();
            GamePause.Request(screen);
            input.enabled = false;
            screen.Build(chart, stage, hadStars, opensNew);
        }
        #endregion

        #region Build - 화면 만들기
        /// <summary>
        /// 어두운 막 위에 제목, 미션 세 줄, 안내, 버튼을 만든다. Open이 호출한다.
        /// </summary>
        private void Build(SeaChart chart, SeaChart.Stage stage, bool[] hadStars, bool opensNew)
        {
            HudParts.SetUpCanvas(gameObject, Sorting);
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;

            HudPanel dim = HudParts.NewPanel("Dim", transform, HudParts.Middle, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.1f, 0.6f), 0f);
            dim.rectTransform.anchorMin = Vector2.zero; // 화면 전체를 덮는다
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true; // 뒤의 메뉴 버튼이 눌리지 않게

            HudPanel box = HudParts.NewPanel("Box", transform, HudParts.Middle, Vector2.zero, new Vector2(820f, 700f), new Color(0.04f, 0.09f, 0.2f, 0.9f), 16f);
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, 270f), new Vector2(760f, 90f), 68, "해역 클리어!").color = HudParts.Exp;
            HudParts.NewText("Stage", box.transform, HudParts.Middle, new Vector2(0f, 195f), new Vector2(760f, 50f), 34, stage.title);
            for (int i = 0; i < StageStars.PerStage; i++) BuildRow(box.transform, chart, stage, i, hadStars[i]);

            string news = $"모은 별 {chart.TotalStars()} / {chart.Stages.Length * StageStars.PerStage}"; // 아래쪽 안내
            if (opensNew) news += "   새 해역이 열렸어요!";
            HudParts.NewText("News", box.transform, HudParts.Middle, new Vector2(0f, -185f), new Vector2(760f, 46f), 32, news);
            HudParts.NewButton("ToTown", box.transform, HudParts.Middle, new Vector2(0f, -275f), new Vector2(440f, 88f), "마을로 돌아가기", Leave);
        }

        /// <summary>
        /// 미션 한 줄: 별, 미션 글, 이번에 새로 받았는지. Build가 메인부터 차례로 호출한다.
        /// 이번에 못 이뤘어도 전에 받은 별이면 밝게 그린다. 이유: 별은 한 번 받으면 사라지지 않는데, 어둡게 보이면 잃은 것 같다.
        /// </summary>
        private static void BuildRow(Transform parent, SeaChart chart, SeaChart.Stage stage, int index, bool had)
        {
            float y = RowTop - index * RowStep; // 이 줄의 높이
            bool has = StageStars.Has(stage.id, index); // 지금 가진 별인지
            Image star = HudParts.NewImage("Star" + index, parent, Vector2.one * 70f);
            star.rectTransform.anchoredPosition = new Vector2(-340f, y);
            HudParts.SetSprite(star, chart.Star);
            star.color = has ? Color.white : NoStar;
            HudParts.NewText("Mission" + index, parent, HudParts.Middle, new Vector2(-30f, y), new Vector2(520f, 76f), 32, stage.missions[index].Text, TextAnchor.MiddleLeft);
            Text state = HudParts.NewText("State" + index, parent, HudParts.Middle, new Vector2(310f, y), new Vector2(150f, 50f), 28, !has ? "아직" : had ? "받은 별" : "새 별!");
            state.color = has && !had ? HudParts.Exp : Color.white;
#if DOTWEEN
            if (!has || had) return;
            star.transform.localScale = Vector3.zero; // 새로 받은 별만 하나씩 튀어나온다
            star.transform.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetDelay(FadeTime + index * 0.25f).SetUpdate(true).SetLink(star.gameObject); // SetUpdate(true): 게임이 멈춰 있어도 움직인다
#endif
        }
        #endregion

        #region Update - 나타나기와 Enter
        /// <summary>
        /// 화면을 서서히 보이게 하고, 다 보이면 Enter로도 떠날 수 있게 한다. Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// Space를 쓰지 않는 이유: 점프하던 손이 화면을 보기도 전에 넘겨 버린다(GameOverScreen과 같은 이유).
        /// </summary>
        private void Update()
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / FadeTime);
            if (group.alpha < 1f) return;
            group.interactable = true;
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) Leave();
        }
        #endregion

        #region Leave / OnDisable - 마을로 돌아가기
        /// <summary>
        /// 모은 것을 가지고 마을로 돌아간다. 버튼과 Enter가 호출한다. 마을 씬을 열 수 없으면 화면이 그대로 남는다.
        /// </summary>
        private void Leave()
        {
            if (!leaving) leaving = StageLoader.GoToTown();
        }

        /// <summary>
        /// 씬이 바뀌며 사라질 때 멈춘 시간을 푼다. Unity가 호출한다. 이유: 풀지 않으면 마을이 멈춘 채로 시작한다.
        /// </summary>
        private void OnDisable() => GamePause.Release(this);
        #endregion
    }
}
