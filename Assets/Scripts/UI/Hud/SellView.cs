using System;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.UI
{
    /// <summary>
    /// 판매 화면: 판매대 위의 안내 글자(ShowSign)와, 판매대에서 왼쪽 위 코인 칸으로 날아가는 코인(FlyCoins).
    /// 판매대(SellStand)가 만들고 부른다. 가격이나 골드는 모르고, 받은 글자와 숫자를 보여 주기만 한다.
    /// 자체 캔버스를 쓰는 이유: 코인은 GameHud의 코인 칸 앞을 지나가야 하고, 안내 글자는 판매대를 따라 움직여야 해서 GameHud의 고정된 칸들과 따로 둔다.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class SellView : MonoBehaviour
    {
        private const int Sorting = 6; // 그리는 순서. GameHud(5)보다 앞, 콤보 UI(10)와 메뉴(20)보다 뒤
        private const float SignHeight = 1.3f; // 접시보다 위에 글자를 띄우는 높이(유닛)
        private const int MaxCoins = 10; // 한 번에 날리는 코인 수의 한도. 비싼 생선도 화면을 덮지 않게
        private const float CoinSize = 36f; // 코인 지름(1080 기준 픽셀)
        private const float CoinTime = 0.6f; // 코인 하나가 튀어 올라 도착할 때까지(초)
        private const float CoinGap = 0.05f; // 다음 코인이 출발하는 간격(초). 줄지어 들어가야 숫자가 차오르는 것이 보인다
        private const float BurstDistance = 150f; // 코인이 처음에 흩어지는 거리(1080 기준 픽셀)
        private static readonly Color BlockedColor = new Color(1f, 0.55f, 0.5f); // 팔 수 없는 이유 글자

        private RectTransform area; // 화면 전체. 코인 칸까지의 자리를 계산할 때 높이를 읽는다
        private Canvas canvas; // 화면 배율을 읽는 곳
        private RectTransform sign; // 판매대를 따라다니는 안내의 자리
        private HudPanel signBox; // 안내 글자의 바탕. 떨리는 연출은 자리(sign)가 아니라 이것에 준다
        private Text signText; // 안내 글자

        #region Create - 만들기
        /// <summary>
        /// 판매 화면을 새로 만든다. SellStand.Start가 호출한다. 판매대마다 하나씩 가져서, 판매대가 여럿이어도 안내가 섞이지 않는다.
        /// </summary>
        public static SellView Create() => new GameObject("SellView").AddComponent<SellView>();
        #endregion

        #region Awake - 캔버스와 안내 글자
        /// <summary>
        /// 캔버스를 준비하고 안내 글자를 만들어 숨겨 둔다. Unity가 만들어질 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            HudParts.SetUpCanvas(gameObject, Sorting);
            canvas = GetComponent<Canvas>();
            area = GetComponent<RectTransform>();
            sign = HudParts.NewRect("Sign", transform, HudParts.BottomLeft, Vector2.zero, Vector2.zero);
            signBox = HudParts.NewPanel("Box", sign, HudParts.Middle, Vector2.zero, new Vector2(160f, 46f), HudParts.Back, 8f);
            signText = HudParts.NewText("Text", signBox.transform, HudParts.Middle, Vector2.zero, new Vector2(560f, 42f), 26, "");
            HideSign();
        }
        #endregion

        #region ShowSign / HideSign - 안내 글자
        /// <summary>
        /// 월드 위치 place 위에 text를 띄운다. blocked면 붉게, sellable이면 노랗게, 둘 다 아니면 희게 쓴다. SellStand가 매 프레임 호출한다.
        /// </summary>
        public void ShowSign(Vector2 place, string text, bool blocked, bool sellable)
        {
            Camera view = Camera.main; // 월드 위치를 화면 위치로 바꿀 카메라
            if (view == null) return;
            sign.gameObject.SetActive(true);
            sign.anchoredPosition = ToCanvas(view, place + Vector2.up * SignHeight);
            signText.color = blocked ? BlockedColor : sellable ? HudParts.Exp : Color.white;
            if (signText.text == text) return;
            signText.text = text;
            signBox.rectTransform.sizeDelta = new Vector2(Mathf.Min(600f, signText.preferredWidth + 36f), 46f); // 바탕을 글자 길이에 맞춘다
        }

        /// <summary>
        /// 안내를 숨긴다. 팔리는 중이거나 판매대가 꺼질 때 SellStand가 호출한다.
        /// </summary>
        public void HideSign() => sign.gameObject.SetActive(false);
        #endregion

        #region ShakeSign - 팔 수 없다고 알리기
        /// <summary>
        /// 안내를 좌우로 떤다. 팔 수 없는데 F를 누르면 SellStand가 호출한다.
        /// 바탕(signBox)만 떠는 이유: 자리(sign)는 매 프레임 판매대에 맞춰지므로 떨림이 지워진다.
        /// </summary>
        public void ShakeSign()
        {
#if DOTWEEN
            signBox.transform.DOKill(true); // 연달아 누르면 앞의 떨림을 끝낸 자리에서 시작해야 옆으로 밀려나지 않는다
            signBox.transform.DOPunchPosition(Vector3.right * 14f, 0.3f, 12, 0.5f).SetUpdate(true).SetLink(signBox.gameObject);
#endif
        }
        #endregion

        #region FlyCoins - 코인 날리기
        /// <summary>
        /// 월드 위치 place에서 코인을 튀겨 코인 칸으로 날린다. 하나가 닿을 때마다 arrived에 그 코인이 나르는 골드를 넘긴다. SellStand가 생선이 사라진 순간 호출한다.
        /// 코인 수는 가격만큼이고 MaxCoins를 넘지 않는다. 나누어떨어지지 않는 골드는 앞의 코인들이 1씩 더 나른다. 이유: 모두 더하면 언제나 정확히 가격이 되어야 한다.
        /// </summary>
        public void FlyCoins(Vector2 place, int price, Action<int> arrived)
        {
#if DOTWEEN
            Camera view = Camera.main; // 월드 위치를 화면 위치로 바꿀 카메라
            if (view != null)
            {
                int count = Mathf.Min(price, MaxCoins); // 날릴 코인 수
                Vector2 from = ToCanvas(view, place); // 튀어나오는 자리
                Vector2 to = new Vector2(GameHud.CoinPlace.x, area.rect.height + GameHud.CoinPlace.y); // 코인 칸. 왼쪽 위 기준의 자리를 왼쪽 아래 기준으로 바꾼다
                for (int i = 0; i < count; i++)
                {
                    int amount = price / count + (i < price % count ? 1 : 0); // 이 코인이 나르는 골드
                    Vector2 side = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-70f, 70f)) * Vector2.up; // 위쪽 부채꼴 안의 한 방향
                    Vector2 burst = from + side * (BurstDistance * UnityEngine.Random.Range(0.6f, 1f)); // 먼저 튀어 오를 자리
                    RectTransform coin = NewCoin(from);
                    DOVirtual.Float(0f, 1f, CoinTime, t => CoinPose(coin, from, burst, to, t))
                        .SetEase(Ease.Linear) // 빠르기는 CoinPose가 정한다
                        .SetDelay(i * CoinGap)
                        .SetLink(coin.gameObject)
                        .OnComplete(() =>
                        {
                            Destroy(coin.gameObject);
                            arrived(amount);
                        });
                }
                return;
            }
#endif
            arrived(price); // DOTween이나 카메라가 없으면 코인 없이 숫자만 바로 올린다
        }

        /// <summary>
        /// 코인 하나를 만든다. GameHud의 코인 아이콘과 같은 노란 동그라미에 G. 출발할 때까지는 크기가 0이라 보이지 않는다. FlyCoins가 호출한다.
        /// </summary>
        private RectTransform NewCoin(Vector2 from)
        {
            HudPanel coin = HudParts.NewPanel("Coin", transform, HudParts.BottomLeft, from, Vector2.one * CoinSize, HudParts.Exp, CoinSize);
            HudParts.NewText("Letter", coin.transform, HudParts.Middle, Vector2.zero, Vector2.one * CoinSize, 22, "G");
            coin.transform.localScale = Vector3.zero;
            return coin.rectTransform;
        }

        /// <summary>
        /// 코인이 t(0 = 출발, 1 = 도착)만큼 날아간 자리와 크기를 정한다. 트윈이 매 프레임 호출한다.
        /// 두 Lerp를 겹치는 이유: 처음에는 흩어지는 자리(burst)로 빠르게 가고, t를 세 번 곱한 값은 끝에 가서야 커져서 그때부터 코인 칸으로 빨려 들어간다. 두 움직임이 끊기지 않고 이어진다.
        /// </summary>
        private static void CoinPose(RectTransform coin, Vector2 from, Vector2 burst, Vector2 to, float t)
        {
            float away = 1f - (1f - t) * (1f - t) * (1f - t); // 흩어진 정도. 처음에 빠르고 끝에 느리다
            coin.anchoredPosition = Vector2.Lerp(Vector2.Lerp(from, burst, away), to, t * t * t);
            coin.localScale = Vector3.one * Mathf.Clamp01(t * 8f); // 처음 1/8 동안 커지며 나타난다
        }
        #endregion

        #region ToCanvas - 월드 자리를 화면 UI 자리로
        /// <summary>
        /// 월드 위치를 이 캔버스의 왼쪽 아래 기준 자리로 바꾼다. ShowSign과 FlyCoins가 호출한다.
        /// scaleFactor로 나누는 이유: 캔버스는 1080 높이를 기준으로 커지고 줄어들어서, 실제 화면 픽셀과 UI의 자리 단위가 다르다.
        /// </summary>
        private Vector2 ToCanvas(Camera view, Vector2 world) => (Vector2)view.WorldToScreenPoint(world) / canvas.scaleFactor;
        #endregion
    }
}
