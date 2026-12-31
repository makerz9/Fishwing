using Fishwing.Character;
using Fishwing.Core;
using Fishwing.Player;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 마을에서 F로 여는 창의 공용 부모. 스테이지 선택(StageSelect), 서점(BookShop), 상점(ItemShop)이 상속받는다.
    /// 열고 닫기, 시간 멈춤(GamePause), 플레이어 입력 끄기, Esc, 스페이스바, WASD를 여기서 맡고, 자식은 창에 들어갈 내용만 만든다.
    /// 이유: 여닫는 순서가 한 프레임만 어긋나도 메뉴가 겹쳐 열리거나 시간이 멈춘 채 남아서, 창마다 따로 만들지 않고 한 번만 맞춘다. 숙소도 이것을 상속하면 된다.
    /// </summary>
    public abstract class TownWindow : MonoBehaviour
    {
        private const int Sorting = 15; // 그리는 순서. GameHud(5)보다 앞, 메뉴(20)보다 뒤

        private GameObject window; // 창 전체. 닫혀 있으면 꺼 둔다
        private PlayerInputReader input; // 창이 열린 동안 끌 플레이어 입력
        private bool opening; // F를 눌러 다음 Update에서 열 차례인지
        private bool leaving; // 닫는 연출이 나오는 중인지. 그동안 닫기를 또 누르면 연출이 겹친다
        private bool closing; // 닫은 뒤 다음 프레임에 시간을 풀 차례인지

        protected PlayerCharacter Visitor { get; private set; } // 창을 연 플레이어. 서점이 지갑을 찾을 때 읽는다

        #region Awake - 창 만들기
        /// <summary>
        /// 화면을 덮는 어두운 막을 만들고, 그 위에 자식이 내용을 만들게 한 뒤 숨겨 둔다. Unity가 시작할 때 한 번 호출한다.
        /// 클릭을 받는 EventSystem은 PauseMenu가 만들어 둔 것을 같이 쓴다.
        /// </summary>
        private void Awake()
        {
            window = new GameObject(GetType().Name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            HudParts.SetUpCanvas(window, Sorting);
            HudPanel dim = HudParts.NewPanel("Dim", window.transform, HudParts.Middle, Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.1f, 0.6f), 0f);
            dim.rectTransform.anchorMin = Vector2.zero; // 화면 전체를 덮는다
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true; // 창 뒤쪽이 눌리지 않게
            Build(dim.transform);
            window.SetActive(false);
        }
        #endregion

        #region Build / OnOpened / Back / Confirm / Move / PlayClose - 자식이 채우는 곳
        /// <summary>창의 내용을 parent 아래에 만든다. Awake가 한 번 호출한다</summary>
        protected abstract void Build(Transform parent);

        /// <summary>창이 보이기 직전에 호출된다. 골드처럼 열 때마다 달라지는 내용을 새로 넣는다</summary>
        protected virtual void OnOpened() { }

        /// <summary>Esc를 눌렀을 때 할 일. 보통은 창을 닫는다. StageSelect가 출항 연출 중에 막으려고 바꿔 쓴다</summary>
        protected virtual void Back() => Close();

        /// <summary>스페이스바를 눌렀을 때 할 일. 보통은 아무 일도 하지 않는다. 상점(ItemShop)과 서점(BookShop)이 고른 것을 사려고 바꿔 쓴다</summary>
        protected virtual void Confirm() { }

        /// <summary>
        /// WASD를 눌렀을 때 할 일. x는 오른쪽이 1, 왼쪽이 -1이고 y는 아래쪽이 1, 위쪽이 -1이다. 보통은 아무 일도 하지 않는다. 상점(ItemShop)과 서점(BookShop)이 고른 것을 옮기려고 바꿔 쓴다
        /// </summary>
        protected virtual void Move(int x, int y) { }

        /// <summary>닫는 연출을 내고 끝나면 done을 부른다. 연출이 없는 창은 바로 닫힌다. 서점이 매대를 내릴 때 바꿔 쓴다</summary>
        protected virtual void PlayClose(System.Action done) => done();
        #endregion

        #region Open - 창 열기 예약
        /// <summary>
        /// 다음 Update에서 창을 연다. TownPlace.Interact가 F를 눌렀을 때 호출한다.
        /// 바로 열지 않는 이유: 이 함수는 F 키의 입력 알림 안에서 불리는데, 그 안에서 입력을 끄면 처리 중인 입력을 도중에 끊게 된다.
        /// </summary>
        public void Open(PlayerCharacter player)
        {
            Visitor = player;
            input = player.GetComponent<PlayerInputReader>();
            opening = true;
        }
        #endregion

        #region Update - 열기, 닫기 마무리, 키 입력
        /// <summary>
        /// 예약해 둔 열기와 닫기를 처리하고, 열려 있으면 Esc로 닫고, 스페이스바로 Confirm을, WASD로 Move를 부른다. Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// 닫는 연출 중(leaving)에는 키를 보지 않는다. 이유: 사라지는 상점에서 아이템이 사지면 안 된다.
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
                OnOpened();
                window.SetActive(true);
                return;
            }
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            if (!window.activeSelf || leaving || keyboard == null) return;
            if (keyboard.escapeKey.wasPressedThisFrame) Back();
            else if (keyboard.spaceKey.wasPressedThisFrame) Confirm();
            else if (keyboard.wKey.wasPressedThisFrame) Move(0, -1);
            else if (keyboard.sKey.wasPressedThisFrame) Move(0, 1);
            else if (keyboard.aKey.wasPressedThisFrame) Move(-1, 0);
            else if (keyboard.dKey.wasPressedThisFrame) Move(1, 0);
        }
        #endregion

        #region ShowNewGold - 열린 창의 골드 새로 적기
        /// <summary>
        /// 창이 열려 있는데 밖에서 골드가 바뀌면 새로 적게 한다. before는 바뀌기 전 골드다. 시연용 키(DemoKeys)가 돈을 넣은 뒤 호출한다.
        /// 창이 닫혀 있으면 아무 일도 하지 않는다. 이유: 열 때마다 OnOpened가 골드를 새로 적는다.
        /// </summary>
        public void ShowNewGold(int before)
        {
            if (window.activeSelf && !leaving) OnGoldChanged(before);
        }

        /// <summary>골드가 바뀌었을 때 할 일. 골드를 보여 주지 않는 창은 아무 일도 하지 않는다. 상점(ItemShop)과 서점(BookShop)이 바꿔 쓴다</summary>
        protected virtual void OnGoldChanged(int before) { }
        #endregion

        #region NextIndex - WASD로 옮겨 갈 자리 찾기
        /// <summary>
        /// 왼쪽 위부터 한 줄에 columns개씩 놓인 물건에서, from번의 (x, y) 방향에 있는 고를 수 있는 물건의 번호를 찾는다. 없으면 -1이다. ItemShop과 BookShop의 Move가 호출한다.
        /// 팔린 것은 건너뛴다. 이유: 거기서 멈추면 그 너머의 물건은 키보드로 고를 수 없다.
        /// 위아래로 갈 때 바로 그 칸이 팔렸으면 그 줄에서 가장 가까운 것을 고른다. 줄 끝에서 더 가면 다음 줄로 넘어가지 않고 그대로 있다.
        /// </summary>
        protected static int NextIndex(int from, int x, int y, int count, int columns, System.Func<int, bool> canPick)
        {
            int best = -1; // 지금까지 찾은 가장 가까운 물건
            int bestDistance = int.MaxValue; // 그 물건까지의 거리
            for (int i = 0; i < count; i++)
            {
                int right = i % columns - from % columns; // 오른쪽으로 몇 칸 떨어졌는지
                int down = i / columns - from / columns; // 아래로 몇 줄 떨어졌는지
                bool ahead = x != 0 ? down == 0 && right * x > 0 : down * y > 0; // 누른 방향에 있는지. 좌우는 같은 줄만 본다
                if (!ahead || !canPick(i)) continue;
                int distance = Mathf.Abs(down) * columns + Mathf.Abs(right); // 줄에 columns를 곱해서, 먼 줄보다 가까운 줄이 늘 먼저다
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }
        #endregion

        #region Close - 창 닫기
        /// <summary>
        /// 닫는 연출을 시작한다. 자식의 닫기 버튼과 Esc가 호출한다.
        /// </summary>
        protected void Close()
        {
            if (leaving) return;
            leaving = true;
            PlayClose(Finish);
        }

        /// <summary>
        /// 창을 숨기고 다음 프레임에 시간과 입력을 되돌린다. 닫는 연출(PlayClose)이 끝나면 불린다.
        /// </summary>
        private void Finish()
        {
            leaving = false;
            window.SetActive(false);
            closing = true;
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
