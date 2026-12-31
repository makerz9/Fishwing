using Fishwing.Character;
using Fishwing.Core;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 장소나 물건 앞에 서면 플레이어 머리 위에 "[F] 서점 들어가기", "[F] 나무 흔들기"를 띄운다. 마을 씬의 Town 오브젝트에 하나만 붙인다.
    /// 플레이어가 F로 고를 대상과 같은 함수(PlayerCharacter.FindInteractTarget)로 찾는다. 이유: 안내에 나온 곳과 실제로 열리는 곳이 다르면 안 된다.
    /// 글과 판은 게임 화면 UI와 같은 부품(HudParts)으로 만들어 모양을 맞춘다.
    /// </summary>
    [DefaultExecutionOrder(1200)] // CameraFollow2D(1000)가 카메라를 옮긴 뒤에 자리를 잡아야 안내가 떨리지 않는다
    public class TownPrompt : MonoBehaviour
    {
        [Tooltip("플레이어 가운데에서 안내까지 높이(유닛)")]
        [SerializeField] private float height = 1.35f; // 머리를 가리지 않게

        private const int Sorting = 6; // 그리는 순서. GameHud(5)보다 앞, 메뉴(20)보다 뒤

        private PlayerCharacter player; // 가까운 장소를 물어볼 플레이어
        private Camera view; // 월드 좌표를 화면 좌표로 바꿀 카메라
        private Canvas canvas; // 화면 배율을 읽는 곳
        private HudPanel box; // 안내의 바탕 판
        private Text text; // 안내 글

        #region Awake - 안내 판 만들기
        /// <summary>
        /// 캔버스와 안내 판을 만들어 숨겨 둔다. Unity가 시작할 때 한 번 호출한다.
        /// 코드로 만드는 이유: GameHud와 같은 방식이라 씬에 UI를 하나씩 넣고 연결하지 않아도 된다.
        /// </summary>
        private void Awake()
        {
            var holder = new GameObject("TownPrompt", typeof(Canvas), typeof(CanvasScaler)); // 안내만 담는 캔버스
            HudParts.SetUpCanvas(holder, Sorting);
            canvas = holder.GetComponent<Canvas>();
            box = HudParts.NewPanel("Box", holder.transform, HudParts.BottomLeft, Vector2.zero, new Vector2(300f, 54f), HudParts.Back, 10f);
            text = HudParts.NewText("Text", box.transform, HudParts.Middle, Vector2.zero, new Vector2(280f, 46f), 28, "");
            box.gameObject.SetActive(false);
        }
        #endregion

        #region Start - 플레이어와 카메라 찾기
        /// <summary>
        /// 플레이어와 카메라를 찾는다. Unity가 첫 프레임 전에 한 번 호출한다.
        /// Awake가 아닌 이유: Awake끼리는 순서가 정해져 있지 않아서, 모두 준비된 뒤에 찾는다.
        /// </summary>
        private void Start()
        {
            player = FindAnyObjectByType<PlayerCharacter>();
            view = Camera.main;
        }
        #endregion

        #region LateUpdate - 안내 띄우기
        /// <summary>
        /// 가까운 장소가 있으면 그 글을 머리 위에 띄우고, 없거나 창이 열려 있으면 숨긴다. Unity가 매 프레임 호출한다.
        /// 화면 좌표를 scaleFactor로 나누는 이유: 캔버스는 1080 높이를 기준으로 늘어나 있어서 실제 픽셀과 단위가 다르다.
        /// </summary>
        private void LateUpdate()
        {
            if (player == null || view == null) return;
            var place = GamePause.IsPaused ? null : player.FindInteractTarget() as ITownLabel; // 지금 F를 누르면 쓰일 장소나 물건
            box.gameObject.SetActive(place != null);
            if (place == null) return;
            text.text = place.Label;
            Vector2 screen = view.WorldToScreenPoint(player.transform.position + Vector3.up * height); // 머리 위의 화면 좌표(픽셀)
            box.rectTransform.anchoredPosition = screen / canvas.scaleFactor;
        }
        #endregion
    }
}
