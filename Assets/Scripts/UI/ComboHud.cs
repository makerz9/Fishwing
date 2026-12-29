using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보 UI를 화면 왼쪽 위에 띄우는 기능. 콤보가 오르면 커졌다 작아지고, 남은 시간이 절반 아래면 바가 떨리고, 끊기면 요소가 물고기 뼈처럼 따로따로 튄다. 오를 때마다 폭죽이 터지고, 둘레에는 물이 돈다.
    /// ComboCounter가 Show(콤보가 오름), SetTime(남은 시간), Break(끊김)로 부른다. 콤보 규칙은 모르고 받은 글자만 보여 준다.
    /// 글자와 모양은 ComboBoard가 만들고, 떠다니기, 커지기, 떨림은 ComboHudMotion(DOTween)이 맡는다. 여기서는 언제 무엇을 할지만 정한다.
    /// 씬에 없으면 스스로 만들어진다. Inspector 값을 저장하려면 빈 오브젝트에 이 컴포넌트를 직접 붙인다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class ComboHud : MonoBehaviour
    {
        [Header("자리")]
        [Tooltip("화면 왼쪽 위에서 콤보 UI 가운데까지의 거리. 1920x1080 화면 기준")]
        [SerializeField] private Vector2 position = new Vector2(190f, 305f); // x = 오른쪽으로, y = 아래로. 맨 위의 스킬과 무기 안내 글자를 피한 자리
        [Tooltip("콤보 UI의 크기 배율")]
        [SerializeField, Min(0.1f)] private float size = 0.85f; // 그림에서 표시한 네모와 비슷한 크기. 글자를 하나씩 고치지 않고 통째로 키우거나 줄이려고

        [Header("둥둥 떠다니기")]
        [Tooltip("위아래로 움직이는 거리. 0 = 가만히 있음")]
        [SerializeField, Min(0f)] private float floatDistance = 7f; // 크면 글자를 읽기 어렵다
        [Tooltip("좌우로 기우는 각도(도)")]
        [SerializeField, Min(0f)] private float floatAngle = 2f; // 물 위에 뜬 것처럼 살짝 흔들리게

        [Header("버프 갱신")]
        [Tooltip("콤보가 오를 때 커지는 배율. 1.3 = 130%")]
        [SerializeField, Min(1f)] private float popScale = 1.3f; // 싸우는 중에도 눈에 들어올 만큼
        [Tooltip("커졌다가 돌아오는 시간(초)")]
        [SerializeField, Min(0.05f)] private float popTime = 0.3f; // 다음 타격(빠르면 0.3초 뒤) 전에 끝나게

        [Header("제한시간 바")]
        [Tooltip("남은 시간이 이 비율보다 적으면 바가 떨린다. 0.5 = 절반")]
        [SerializeField, Range(0f, 1f)] private float shakeBelow = 0.5f; // 기획 값
        [Tooltip("바가 떨리는 거리")]
        [SerializeField, Min(0f)] private float shakeDistance = 5f; // 바 높이(약 30)보다 훨씬 작아야 남은 길이가 읽힌다

        [Header("색")]
        [Tooltip("이 콤보에서 숫자와 COMBO가 빨강이 된다. 1콤보는 보라이고 그 사이의 색을 차례로 지난다. 클수록 천천히 바뀐다")]
        [SerializeField, Min(2)] private int redCombo = 10; // 폭죽이 최대가 되는 콤보와 같게. 한 콤보에 색이 하나쯤 바뀐다

        [Header("폭죽")]
        [Tooltip("콤보가 오를 때마다 터지는 폭죽 수. x = 1콤보, y = 콤보가 가장 높을 때")]
        [SerializeField] private Vector2 burstCount = new Vector2(3f, 6f); // 둘레 세 곳에서 시작해 온 둘레로
        [Tooltip("폭죽 하나의 불꽃 수. x = 1콤보, y = 콤보가 가장 높을 때")]
        [SerializeField] private Vector2 sparkCount = new Vector2(12f, 20f); // 커진 폭죽이 성기어 보이지 않게 수도 늘린다
        [Tooltip("폭죽의 크기 배율. x = 1콤보, y = 콤보가 가장 높을 때")]
        [SerializeField] private Vector2 burstSize = new Vector2(1f, 2.2f); // 처음에는 작게, 나중에는 불꽃놀이처럼

        [Header("도는 물")]
        [Tooltip("이 콤보에서 물이 가장 빠르고 거세진다. 클수록 천천히 빨라진다")]
        [SerializeField, Min(2)] private int stormCombo = 10; // 색과 함께 최대가 되게
        [Tooltip("물이 도는 속도(도/초). x = 1콤보, y = 콤보가 가장 높을 때. 음수면 반대로 돈다")]
        [SerializeField] private Vector2 waterSpeed = new Vector2(110f, 400f); // 한 바퀴에 3초쯤에서 1초 안쪽까지
        [Tooltip("콤보가 가장 높을 때 물이 거세지는 정도. 0 = 늘 잔잔함, 1 = 굵게 출렁이고 물방울이 많이 튐")]
        [SerializeField, Range(0f, 2f)] private float waterPower = 1f; // 속도와 따로 두어 빠르지만 잔잔하게도 만들 수 있게

        [Header("콤보가 끊길 때")]
        [Tooltip("숫자, COMBO, 게이지, 콤보 명, 버프가 튀는 방식")]
        [SerializeField] private PieceThrow pieceThrow = new PieceThrow(); // 물고기 뼈처럼 튀는 속도와 튕김

        private const float ThrowTime = 3f; // 끊긴 뒤 판을 없앨 때까지 시간(초). 요소가 화면 아래로 다 빠지고도 남는다
        private const float VanishTime = 0.4f; // 물이 사라지는 시간(초)
        private const int Sorting = 10; // 다른 캔버스보다 앞에 그리는 순서
        private Font font; // 콤보 글꼴(검은고딕). Assets/Fonts/Resources에 있다
        private ComboBoard board; // 지금 보이는 콤보 판. 콤보가 없으면 null
        private bool shaking; // 바가 떨리는 중인지. 매 프레임 다시 시작하지 않게

        #region Find - 콤보 UI 찾기
        /// <summary>
        /// 씬에 있는 ComboHud를 찾고, 없으면 새로 만든다. ComboCounter가 시작할 때 한 번 호출한다.
        /// 먼저 찾는 이유: 씬에 직접 붙여 값을 저장해 두었으면 그것을 써야 한다.
        /// </summary>
        public static ComboHud Find()
        {
            ComboHud hud = FindAnyObjectByType<ComboHud>();
            return hud != null ? hud : new GameObject("ComboHud").AddComponent<ComboHud>();
        }
        #endregion

        #region Awake - 캔버스 준비
        /// <summary>
        /// 화면 전체를 덮는 캔버스로 설정하고 글꼴을 읽는다. Unity가 시작할 때 한 번 호출한다.
        /// 화면 높이에 맞춰 커지게(matchWidthOrHeight 1) 하는 이유: 다른 표시(OnGUI)도 높이를 기준으로 크기를 정해서, 해상도가 바뀌어도 서로 겹치지 않는다.
        /// </summary>
        private void Awake()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Sorting;
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            font = Resources.Load<Font>("ComboFont");
        }
        #endregion

        #region Show - 콤보 보여 주기
        /// <summary>
        /// 콤보 숫자, 콤보 명(title), 버프 내용(buff)을 바꾸고 판 전체를 커졌다 작아지게 하고 폭죽을 터뜨린다. 글자색과 물은 콤보 수(redCombo, stormCombo)로, 폭죽 크기는 heat(0~1)으로 정한다. 콤보가 오를 때마다 ComboCounter가 호출한다.
        /// 판이 없으면 새로 만든다. 이유: 튀는 중인 옛 판을 다시 쓰면 날아가던 글자가 갑자기 돌아온다. 새로 만들면 옛 글자가 떨어지는 위에 새 콤보가 뜬다.
        /// </summary>
        public void Show(int count, string title, Color titleColor, string buff, float heat)
        {
            if (board == null)
            {
                board = ComboBoard.Create(transform, font, position, size);
                shaking = false;
                ComboHudMotion.Float(board.FloatNode, floatDistance, floatAngle);
            }
            board.SetTexts(count, title, titleColor, buff);
            board.SetHeat(Mathf.InverseLerp(1f, redCombo, count));
            float storm = Mathf.InverseLerp(1f, stormCombo, count); // 물이 거센 정도(0~1)
            board.Water.SetFlow(Mathf.Lerp(waterSpeed.x, waterSpeed.y, storm), waterPower * storm);
            board.Sparks.Burst(Mathf.RoundToInt(Mathf.Lerp(burstCount.x, burstCount.y, heat)), Mathf.RoundToInt(Mathf.Lerp(sparkCount.x, sparkCount.y, heat)), Mathf.Lerp(burstSize.x, burstSize.y, heat));
            ComboHudMotion.Pop(board.PopNode, popScale, popTime);
        }
        #endregion

        #region SetTime - 제한시간 바 갱신
        /// <summary>
        /// 남은 시간 비율(0~1)만큼 바를 채우고, shakeBelow 아래면 떨리게 한다. paused(낚시 중)면 떨지 않는다. ComboCounter가 매 프레임 호출한다.
        /// 떨림은 켜지고 꺼지는 순간에만 부탁한다. 이유: 매 프레임 새로 시작하면 첫 움직임만 되풀이되어 떨리지 않는다.
        /// </summary>
        public void SetTime(float ratio, bool paused)
        {
            if (board == null) return;
            board.Bar.Ratio = ratio;
            bool shake = !paused && ratio < shakeBelow; // 지금 떨려야 하는지. 멈춘 동안 떨리면 아직 시간이 가는 것처럼 보인다
            if (shake == shaking) return;
            shaking = shake;
            if (shake) ComboHudMotion.StartShake(board.BarNode, shakeDistance);
            else ComboHudMotion.StopShake(board.BarNode);
        }
        #endregion

        #region Break - 요소 튀기기
        /// <summary>
        /// 숫자, COMBO, 게이지, 콤보 명, 버프를 따로따로 튀기고 물을 없앤 뒤 판을 놓아 준다. 콤보가 끊기면 ComboCounter가 호출한다.
        /// board를 바로 비우는 이유: 요소가 튀는 동안 새 콤보가 시작되면 Show가 새 판을 만들어야 한다. 옛 판은 ThrowTime 뒤에 없어진다.
        /// </summary>
        public void Break()
        {
            if (board == null) return;
            ComboHudMotion.StopShake(board.BarNode);
            ComboHudMotion.Vanish(board.WaterNode, VanishTime);
            board.Throw(pieceThrow);
            Destroy(board.gameObject, ThrowTime);
            board = null;
        }
        #endregion
    }
}
