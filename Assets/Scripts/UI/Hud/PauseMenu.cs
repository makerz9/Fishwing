using Fishwing.Character;
using Fishwing.Core;
using Fishwing.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 오른쪽 위의 메뉴 버튼과, 누르면 게임을 멈추고 뜨는 메뉴 창(계속하기, 다시 시작, 게임 종료). Esc로도 열고 닫는다.
    /// GameHud.Open이 같이 연다. 시간은 GamePause에 부탁해 멈추고, 그동안 플레이어 입력(PlayerInputReader)은 끈다.
    /// GameHud와 캔버스를 나눈 이유: 메뉴 창은 콤보 UI(10)보다 앞에 떠야 하고, GameHud는 콤보보다 뒤에 있어야 한다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    public class PauseMenu : MonoBehaviour
    {
        private const int Sorting = 20; // 그리는 순서. 콤보 UI(10)보다 앞

        private PlayerInputReader input; // 메뉴가 열린 동안 끌 플레이어 입력
        private GameObject window; // 메뉴 창. 닫혀 있으면 꺼 둔다
        private bool resuming; // 닫는 중인지. 다음 프레임에 시간을 푼다

        private bool IsOpen => window.activeSelf; // 메뉴가 열려 있는지

        #region Open - 메뉴 준비
        /// <summary>
        /// 씬에 있는 PauseMenu를 찾고, 없으면 새로 만든다. GameHud.Open이 호출한다.
        /// </summary>
        public static void Open(PlayerCharacter owner)
        {
            PauseMenu menu = FindAnyObjectByType<PauseMenu>();
            if (menu == null) menu = new GameObject("PauseMenu").AddComponent<PauseMenu>();
            menu.input = owner.GetComponent<PlayerInputReader>();
        }
        #endregion

        #region Awake - 버튼과 창 만들기
        /// <summary>
        /// 메뉴 버튼과 메뉴 창을 만들고 창은 꺼 둔다. Unity가 시작할 때 한 번 호출한다.
        /// 어두운 막(Dim)이 클릭을 받게(raycastTarget) 하는 이유: 창 밖을 눌러도 뒤의 메뉴 버튼이 또 눌리지 않는다.
        /// </summary>
        private void Awake()
        {
            HudParts.SetUpCanvas(gameObject, Sorting);
            MakeEventSystem();
            NewButton("MenuButton", transform, HudParts.TopRight, new Vector2(-62f, -60f), new Vector2(92f, 92f), "메뉴", Show);

            HudPanel dim = HudParts.NewPanel("Window", transform, HudParts.Middle, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.1f, 0.7f), 0f, 0f);
            dim.rectTransform.anchorMin = Vector2.zero; // 화면 전체를 덮는다
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true;
            window = dim.gameObject;

            HudPanel box = HudParts.NewPanel("Box", dim.transform, HudParts.Middle, Vector2.zero, new Vector2(460f, 500f), HudParts.Back, 12f);
            Vector2 size = new Vector2(340f, 84f); // 버튼 크기
            HudParts.NewText("Title", box.transform, HudParts.Middle, new Vector2(0f, 180f), new Vector2(380f, 70f), 54, "일시정지");
            NewButton("Resume", box.transform, HudParts.Middle, new Vector2(0f, 70f), size, "계속하기", Hide);
            NewButton("Restart", box.transform, HudParts.Middle, new Vector2(0f, -40f), size, "다시 시작", Restart);
            NewButton("Quit", box.transform, HudParts.Middle, new Vector2(0f, -150f), size, "게임 종료", Application.Quit); // 에디터에서는 아무 일도 하지 않는다
            window.SetActive(false);
        }
        #endregion

        #region MakeEventSystem - 클릭을 받을 준비
        /// <summary>
        /// 씬에 EventSystem이 없으면 만든다. Awake가 호출한다.
        /// 이유: EventSystem이 없으면 버튼이 클릭을 받지 못한다. 이 프로젝트는 새 Input System만 켜져 있어 InputSystemUIInputModule을 써야 한다.
        /// </summary>
        private static void MakeEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var system = new GameObject("EventSystem", typeof(EventSystem));
            system.AddComponent<InputSystemUIInputModule>().AssignDefaultActions(); // 코드로 붙이면 마우스와 키가 연결되어 있지 않을 수 있어서 기본값을 넣는다
        }
        #endregion

        #region NewButton - 버튼 만들기
        /// <summary>
        /// 둥근 판에 글자를 올린 버튼을 만들고 누르면 action을 실행하게 한다. Awake가 호출한다.
        /// 키보드 이동(Navigation)을 끄는 이유: 켜 두면 한 번 누른 버튼이 선택된 채로 남아, 점프하려고 누른 Space에 메뉴가 또 열린다.
        /// </summary>
        private static void NewButton(string objectName, Transform parent, Vector2 corner, Vector2 place, Vector2 size, string label, UnityEngine.Events.UnityAction action)
        {
            HudPanel panel = HudParts.NewPanel(objectName, parent, corner, place, size, corner == HudParts.Middle ? HudParts.Button : HudParts.Back, 8f);
            panel.raycastTarget = true; // 클릭을 받아야 하는 판
            Button button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colors = button.colors; // 마우스를 올리거나 누를 때 어두워지는 정도
            colors.highlightedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            button.colors = colors;
            button.onClick.AddListener(action);
            HudParts.NewText("Label", panel.transform, HudParts.Middle, Vector2.zero, size - Vector2.one * 16f, Mathf.RoundToInt(Mathf.Min(size.y * 0.45f, 36f)), label);
        }
        #endregion

        #region Update - Esc 키와 닫기 마무리
        /// <summary>
        /// Esc로 메뉴를 열고 닫고, 닫은 다음 프레임에 시간을 푼다. Unity가 매 프레임 호출한다. 시간이 멈춰도 Update는 계속 불린다.
        /// 시간을 한 프레임 늦게 푸는 이유: 입력을 켠 바로 그 프레임에는 마우스 위치가 아직 0이라, 같이 풀면 팔이 구석으로 휙 돌아간다(FirstCatchReveal과 같은 방식).
        /// </summary>
        private void Update()
        {
            if (resuming)
            {
                resuming = false;
                GamePause.Release(this);
            }
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (IsOpen) Hide();
            else Show();
        }
        #endregion

        #region Show / Hide - 메뉴 열고 닫기
        /// <summary>
        /// 게임을 멈추고 메뉴 창을 연다. 메뉴 버튼과 Esc가 호출한다.
        /// 플레이어 입력이 이미 꺼져 있으면 열지 않는다. 이유: 첫 획득 화면이 떠 있거나 쓰러진 뒤라서, 닫을 때 입력을 켜 버리면 그 화면이 망가진다.
        /// </summary>
        private void Show()
        {
            if (IsOpen || input == null || !input.enabled) return;
            resuming = false;
            window.SetActive(true);
            GamePause.Request(this);
            input.enabled = false;
        }

        /// <summary>
        /// 메뉴 창을 닫고 입력을 켠다. 시간은 다음 프레임에 Update가 푼다. 계속하기 버튼과 Esc가 호출한다.
        /// </summary>
        private void Hide()
        {
            window.SetActive(false);
            input.enabled = true;
            resuming = true;
        }
        #endregion

        #region Restart - 다시 시작
        /// <summary>
        /// 지금 씬을 처음부터 다시 연다. 다시 시작 버튼이 호출한다. 멈춘 시간은 씬이 닫힐 때 OnDisable이 푼다.
        /// </summary>
        private void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        #endregion

        #region OnDisable - 정리
        /// <summary>
        /// 꺼지거나 씬이 바뀔 때 멈춘 시간을 푼다. Unity가 호출한다. 이유: 메뉴에서 다시 시작하면 다음 씬이 멈춘 채로 시작한다.
        /// </summary>
        private void OnDisable() => GamePause.Release(this);
        #endregion
    }
}
