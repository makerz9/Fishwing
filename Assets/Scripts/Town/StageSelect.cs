using Fishwing.Stages;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 출항 창. 부두(TownPlace)에서 F를 누르면 열린다. 화면이 둘이다.
    /// - 출항 준비: 왼쪽에 "지도 보기", 오른쪽에 스킬 할당 화면(SkillBoard).
    /// - 해 지도(SeaMap): "지도 보기"를 누르면 구름(SeaClouds)을 뚫고 올라가며 나온다. 해역을 골라 출항하고, "마을로 돌아가기"를 누르면 구름을 뚫고 내려와 출항 준비로 돌아온다.
    /// 해역 목록은 SeaChart 에셋(Assets/02.Data/ScriptableData/Stage/Resources/FirstSea)에서 고친다. 줌은 SeaMapMotion이, 여닫기와 시간 멈춤은 TownWindow가 맡는다.
    /// 고른 맵과 해역 번호는 StageLoader에 적어 두고, 전투 씬이 읽는다.
    /// </summary>
    public class StageSelect : TownWindow
    {
        [Tooltip("스킬 목록(Assets/02.Data/ScriptableData/Skill/Resources/SkillCatalog). 비우면 스킬 할당 없이 지도만 볼 수 있다")]
        [SerializeField] private SkillCatalog catalog; // 서점과 같은 목록을 쓴다

        private const float BoxWidth = 480f; // 왼쪽 상자의 가로 길이
        private const float Gap = 20f; // 두 상자 사이의 거리

        private CanvasGroup ready; // 출항 준비 화면 전체. 줌아웃할 때 한꺼번에 작아지며 사라진다
        private SkillBoard board; // 스킬 할당 화면. 스킬 목록(catalog)이 없으면 null
        private SeaMap map; // 해 지도. 지도 에셋이 없으면 null
        private SeaClouds clouds; // 두 화면 사이에서 뚫고 지나가는 구름. 지도 에셋이 없으면 null
        private bool onMap; // 지도를 보고 있는지. 아니면 출항 준비 화면이다
        private bool zooming; // 줌 연출 중인지. 그동안은 키와 버튼을 모두 무시한다

        #region Build - 두 화면 만들기
        /// <summary>
        /// 출항 준비 화면과 해 지도를 겹쳐 만들고 지도는 숨겨 둔다. TownWindow.Awake가 한 번 호출한다.
        /// 지도 에셋을 이름으로 찾는 이유: 마을 씬을 고치지 않아도 되고, 에디터 메뉴(SeaStarsMenu)도 같은 에셋을 쓴다.
        /// 스킬 화면의 바닷물만 바깥(parent)에 만들게 하는 이유: 출항할 때는 준비 화면이 투명해서, 안에 있으면 물도 보이지 않는다.
        /// </summary>
        protected override void Build(Transform parent)
        {
            ready = HudParts.NewRect("Ready", parent, HudParts.Middle, Vector2.zero, new Vector2(1920f, 1080f)).gameObject.AddComponent<CanvasGroup>();
            var chart = Resources.Load<SeaChart>(SeaChart.First); // 첫물해
            BuildBox(chart);
            if (catalog != null)
                board = SkillBoard.Create(ready.transform, new Vector2((BoxWidth + Gap) * 0.5f, 0f), catalog.Skills, "전투가 시작되면 바꿀 수 없어요.\n정했으면 왼쪽에서 지도를 펼쳐 주세요.", false, parent);
            if (chart == null)
            {
                Debug.LogWarning($"해 지도 에셋 '{SeaChart.First}'를 찾지 못했습니다. Resources 폴더에 있는지 확인해 주세요.", this);
                return;
            }
            map = SeaMap.Create(parent, chart, Depart, CloseMap);
            map.gameObject.SetActive(false);
            clouds = SeaClouds.Create(parent, chart.Clouds); // 나중에 만들어서 두 화면을 모두 가린다
        }

        /// <summary>
        /// 왼쪽 상자를 만든다. 작은 지도 그림, "지도 보기", "마을에 남기"가 들어간다. Build가 호출한다.
        /// </summary>
        private void BuildBox(SeaChart chart)
        {
            float boxX = catalog != null ? -(SkillBoard.Width + Gap) * 0.5f : 0f; // 스킬 화면이 있으면 왼쪽으로 비켜 둘이 함께 가운데에 온다
            HudPanel box = HudParts.NewPanel("Box", ready.transform, HudParts.Middle, new Vector2(boxX, 0f), new Vector2(BoxWidth, SkillBoard.Height), new Color(0.04f, 0.09f, 0.2f, 0.8f), 12f);
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, 300f), new Vector2(420f, 70f), 46, "출항 준비");
            if (chart != null)
            {
                Image sea = HudParts.NewImage("Sea", box.transform, new Vector2(400f, 225f)); // 지도를 누르기 전에 무엇이 나올지 보여 주는 작은 그림
                sea.rectTransform.anchoredPosition = new Vector2(0f, 125f);
                HudParts.SetSprite(sea, chart.Background);
                HudParts.SetSprite(HudParts.NewImage("Town", sea.transform, new Vector2(250f, 182f)), chart.Town);
                HudParts.NewText("SeaName", box.transform, HudParts.Middle, new Vector2(0f, -25f), new Vector2(400f, 50f), 34, chart.Title);
            }
            HudParts.NewButton("OpenMap", box.transform, HudParts.Middle, new Vector2(0f, -140f), new Vector2(400f, 100f), "지도 보기", OpenMap);
            HudParts.NewButton("Close", box.transform, HudParts.Middle, new Vector2(0f, -260f), new Vector2(400f, 84f), "마을에 남기", Back);
        }
        #endregion

        #region OnOpened - 열 때 처음 모습으로
        /// <summary>
        /// 늘 출항 준비 화면부터 보이게 하고, 서점에서 새로 배운 스킬이 바로 보이게 할당 화면을 새로 그린다. 창이 열리기 직전에 TownWindow가 호출한다.
        /// </summary>
        protected override void OnOpened()
        {
            onMap = false;
            if (map != null)
            {
                SeaMapMotion.Apply(ready, map.Group, clouds, 0f);
                map.gameObject.SetActive(false);
            }
            ready.blocksRaycasts = true;
            if (board != null) board.Show();
        }
        #endregion

        #region OpenMap / CloseMap / Zoom - 지도 펼치고 접기
        /// <summary>
        /// 별과 잠금을 새로 그린 지도를 켜고 줌아웃한다. "지도 보기" 버튼과 스페이스바(Confirm)가 호출한다.
        /// </summary>
        private void OpenMap()
        {
            if (zooming || onMap || map == null) return;
            map.gameObject.SetActive(true);
            map.Refresh();
            Zoom(true);
        }

        /// <summary>
        /// 마을로 줌인하며 출항 준비 화면으로 돌아온다. "마을로 돌아가기" 버튼과 Esc(Back)가 호출한다. 배가 떠났으면 무시한다.
        /// </summary>
        private void CloseMap()
        {
            if (zooming || !onMap || map.Sailing) return;
            Zoom(false);
        }

        /// <summary>
        /// 줌 연출을 하고 끝나면 도착한 화면만 누를 수 있게 한다. OpenMap과 CloseMap이 호출한다.
        /// 준비 화면을 끄지 않고 클릭만 막는(blocksRaycasts) 이유: 오브젝트를 끄면 스킬 네모에 마우스가 떠났다는 알림이 오지 않아, 돌아왔을 때 커진 채로 남는다.
        /// </summary>
        private void Zoom(bool outward)
        {
            zooming = true;
            ready.blocksRaycasts = false;
            map.Group.blocksRaycasts = false;
            SeaMapMotion.Zoom(ready, map.Group, clouds, outward, () =>
            {
                zooming = false;
                onMap = outward;
                ready.blocksRaycasts = !outward;
                map.Group.blocksRaycasts = outward;
                if (!outward) map.gameObject.SetActive(false);
            });
        }
        #endregion

        #region Back / Confirm / Move - 키보드
        /// <summary>
        /// 지도에서는 출항 준비로 돌아가고, 출항 준비에서는 창을 닫는다. Esc(TownWindow)와 "마을에 남기" 버튼이 호출한다.
        /// 연출 중에는 무시한다. 이유: 물이 차오르거나 줌하는 중에 창이 닫히면 마을에서 움직이다가 갑자기 씬이 바뀌거나 화면이 튄다.
        /// </summary>
        protected override void Back()
        {
            if (zooming) return;
            if (onMap) CloseMap();
            else Close();
        }

        /// <summary>스페이스바. 출항 준비에서는 지도를 펼치고, 지도에서는 고른 해역으로 출항한다. TownWindow가 호출한다</summary>
        protected override void Confirm()
        {
            if (zooming) return;
            if (onMap) map.Confirm();
            else OpenMap();
        }

        /// <summary>WASD. 지도에서 고른 해역을 옮긴다. TownWindow가 호출한다</summary>
        protected override void Move(int x, int y)
        {
            if (onMap && !zooming) map.Move(x, y);
        }
        #endregion

        #region Depart - 해역으로 떠나기
        /// <summary>
        /// 바닷물로 화면을 덮고 고른 해역의 씬을 연다. 배가 해역에 도착하면 SeaMap이 호출한다. 멈춘 시간은 씬이 바뀌며 TownWindow.OnDisable이 푼다.
        /// 빌드 목록에 없는 씬이면 경고를 남기고 지도로 돌아간다. 연출보다 먼저 확인하는 이유: 다 나온 뒤에 실패하면 물에 덮인 화면에 갇힌다.
        /// </summary>
        private void Depart(SeaChart.Stage stage)
        {
            if (!Application.CanStreamedLevelBeLoaded(stage.scene))
            {
                Debug.LogWarning($"'{stage.scene}' 씬이 빌드 목록에 없어 열 수 없습니다. File > Build Profiles의 Scene List에 넣어 주세요.", this);
                map.CancelSail();
                return;
            }
            StageLoader.Selected = stage.map; // 씬을 열기 전에 적어 둬야 전투 씬이 열리자마자 읽는다
            StageLoader.StageId = stage.id; // 전투가 끝나고 별을 적을 해역
            if (board != null) board.Depart(() => SceneManager.LoadScene(stage.scene), false);
            else SceneManager.LoadScene(stage.scene);
        }
        #endregion
    }
}
