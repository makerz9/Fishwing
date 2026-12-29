using System;
using Fishwing.Character;
using Fishwing.Core;
using Fishwing.Player;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 스테이지 선택 창. 부두(TownPlace)에서 F를 누르면 열리고, 스테이지를 누르면 그 씬으로 넘어간다.
    /// 스테이지를 늘리려면 Inspector의 Stages에 한 줄을 더하고, 그 씬을 빌드 목록(Scenes In Build)에 넣는다. 코드는 고치지 않아도 된다.
    /// 여는 동안 게임을 멈추고(GamePause) 플레이어 입력을 끈다. 메뉴(PauseMenu)와 같은 방식이라, 입력이 꺼져 있는 동안에는 메뉴가 겹쳐 열리지 않는다.
    /// </summary>
    public class StageSelect : MonoBehaviour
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

        private const int Sorting = 15; // 그리는 순서. GameHud(5)보다 앞, 메뉴(20)보다 뒤
        private const float RowStep = 100f; // 버튼 사이의 거리(1080 기준 픽셀)

        private GameObject window; // 창 전체. 닫혀 있으면 꺼 둔다
        private PlayerInputReader input; // 창이 열린 동안 끌 플레이어 입력
        private bool opening; // F를 눌러 다음 Update에서 열 차례인지
        private bool closing; // 닫은 뒤 다음 프레임에 시간을 풀 차례인지

        #region Awake - 창과 버튼 만들기
        /// <summary>
        /// 스테이지 수에 맞춰 창과 버튼을 만들어 숨겨 둔다. Unity가 시작할 때 한 번 호출한다.
        /// 클릭을 받는 EventSystem은 PauseMenu가 만들어 둔 것을 같이 쓴다.
        /// </summary>
        private void Awake()
        {
            window = new GameObject("StageSelect", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            HudParts.SetUpCanvas(window, Sorting);

            HudPanel dim = HudParts.NewPanel("Dim", window.transform, HudParts.Middle, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.1f, 0.6f), 0f);
            dim.rectTransform.anchorMin = Vector2.zero; // 화면 전체를 덮는다
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true; // 창 뒤쪽이 눌리지 않게

            float height = 240f + RowStep * (stages.Length + 1); // 제목과 닫기 버튼까지 넣은 창 높이
            HudPanel box = HudParts.NewPanel("Box", dim.transform, HudParts.Middle, Vector2.zero, new Vector2(560f, height), HudParts.Back, 12f);
            float y = height * 0.5f - 80f; // 다음에 놓을 것의 높이. 위에서부터 내려간다
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, y), new Vector2(480f, 70f), 50, "어디로 나갈까요?");
            y -= 110f;
            Vector2 size = new Vector2(440f, 84f); // 버튼 크기
            foreach (Stage stage in stages)
            {
                Stage picked = stage; // 버튼마다 자기 스테이지를 기억하게 따로 담는다
                HudParts.NewButton(picked.title, box.transform, HudParts.Middle, new Vector2(0f, y), size, picked.title, () => Depart(picked));
                y -= RowStep;
            }
            HudParts.NewButton("Close", box.transform, HudParts.Middle, new Vector2(0f, y), size, "마을에 남기", Close);
            window.SetActive(false);
        }
        #endregion

        #region Open - 창 열기 예약
        /// <summary>
        /// 다음 Update에서 창을 연다. TownPlace.Interact가 F를 눌렀을 때 호출한다.
        /// 바로 열지 않는 이유: 이 함수는 F 키의 입력 알림 안에서 불리는데, 그 안에서 입력을 끄면 처리 중인 입력을 도중에 끊게 된다.
        /// </summary>
        public void Open(PlayerCharacter player)
        {
            input = player.GetComponent<PlayerInputReader>();
            opening = true;
        }
        #endregion

        #region Update - 열기, 닫기 마무리, Esc 키
        /// <summary>
        /// 예약해 둔 열기와 닫기를 처리하고, 열려 있으면 Esc로 닫는다. Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// 닫을 때 한 프레임 늦게 입력을 켜는 이유: 같은 프레임에 켜면 PauseMenu도 그 Esc를 보고 메뉴를 열어 버린다.
        /// </summary>
        private void Update()
        {
            if (closing)
            {
                closing = false;
                input.enabled = true;
                GamePause.Release(this);
            }
            if (opening)
            {
                opening = false;
                if (!input.enabled) return; // 그사이 메뉴가 열렸으면 겹쳐 열지 않는다
                input.enabled = false;
                GamePause.Request(this);
                window.SetActive(true);
                return;
            }
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            if (window.activeSelf && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }
        #endregion

        #region Close - 창 닫기
        /// <summary>
        /// 창을 숨기고 다음 프레임에 시간과 입력을 되돌린다. "마을에 남기" 버튼과 Esc가 호출한다.
        /// </summary>
        private void Close()
        {
            window.SetActive(false);
            closing = true;
        }
        #endregion

        #region Depart - 스테이지로 떠나기
        /// <summary>
        /// 고른 스테이지의 씬을 연다. 스테이지 버튼이 호출한다. 멈춘 시간은 씬이 바뀌며 OnDisable이 푼다.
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

        #region OnDisable - 정리
        /// <summary>
        /// 창이 열린 채 씬이 바뀌어도 멈춘 시간을 풀어 준다. 이유: 풀지 않으면 다음 씬이 멈춘 채 시작한다.
        /// </summary>
        private void OnDisable() => GamePause.Release(this);
        #endregion
    }
}
