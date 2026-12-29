using System;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.UI
{
    /// <summary>
    /// 판매 화면: C를 누르는 동안 머리 위에 뜨는 물고기 칸과 차오르는 흰 테두리(ShowHold), 팔 수 없을 때 메시지(ShowMessage), 왼쪽 위 코인 칸으로 날아가는 코인(FlyCoins).
    /// FishSeller가 만들고 부른다. 가격이나 규칙은 모르고, 받은 것을 보여 주기만 한다.
    /// 자체 캔버스를 쓰는 이유: 코인은 GameHud의 코인 칸 앞을 지나가야 하고, 칸은 플레이어를 따라 움직여야 해서 GameHud의 고정된 칸들과 따로 둔다.
    /// </summary>
    [DefaultExecutionOrder(100)] // 카메라가 움직인 뒤에 자리를 잡아야 칸이 머리 위에서 떨리지 않는다
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public class SellView : MonoBehaviour
    {
        private const int Sorting = 6; // 그리는 순서. GameHud(5)보다 앞, 콤보 UI(10)와 메뉴(20)보다 뒤
        private const float BoxHeight = 1.65f; // 플레이어 기준점에서 칸 가운데까지 높이(유닛). 머리와 팔을 가리지 않게
        private const float BoxSize = 93f; // 테두리까지 포함한 칸 크기(1080 기준 픽셀)
        private const float BoxRadius = 16f; // 칸 바깥 모서리의 둥글기. 0이면 각진 네모
        private const float RingWidth = 7f; // 차오르는 테두리의 두께
        private const float MessageTime = 1.5f; // 메시지가 떠 있는 시간(초)
        private const int MaxCoins = 10; // 한 번에 날리는 코인 수의 한도. 비싼 생선도 화면을 덮지 않게
        private const float CoinSize = 36f; // 코인 지름(1080 기준 픽셀)
        private const float CoinTime = 0.6f; // 코인 하나가 튀어 올라 도착할 때까지(초)
        private const float CoinGap = 0.04f; // 다음 코인이 출발하는 간격(초). 줄지어 들어가야 숫자가 차오르는 것이 보인다
        private const float BurstDistance = 170f; // 코인이 처음에 흩어지는 거리(1080 기준 픽셀)
        private static readonly Color InnerColor = new Color(0.2f, 0.27f, 0.4f); // 칸 안쪽 색. 비치지 않아야 뒤에 깔린 테두리 그림이 가려진다
        private static readonly Color MessageColor = new Color(1f, 0.55f, 0.5f); // 메시지 글자

        private RectTransform area; // 화면 전체. 코인 칸까지의 자리를 계산할 때 높이를 읽는다
        private Canvas canvas; // 화면 배율을 읽는 곳
        private Transform player; // 칸이 따라다닐 플레이어
        private RectTransform follow; // 플레이어 머리 위의 자리. 칸과 메시지의 부모
        private GameObject box; // 판매 칸 전체
        private Image ring; // 차오르는 흰 테두리
        private Texture2D ringTexture; // 테두리에 쓰려고 직접 만든 둥근 네모 그림. 사라질 때 같이 지운다
        private Image fish; // 팔려는 물고기 그림
        private Text label; // 칸 위의 "판매 +7"
        private HudPanel messageBox; // 메시지의 바탕
        private Text messageText; // 메시지 글자
        private float messageLeft; // 메시지가 사라질 때까지 남은 시간(초)

        #region Create - 만들기
        /// <summary>
        /// owner의 머리 위를 따라다니는 판매 화면을 만든다. FishSeller.Start가 한 번 호출한다.
        /// </summary>
        public static SellView Create(Transform owner)
        {
            SellView view = new GameObject("SellView").AddComponent<SellView>();
            view.player = owner;
            return view;
        }
        #endregion

        #region Awake - 칸과 메시지 만들기
        /// <summary>
        /// 캔버스를 준비하고 판매 칸과 메시지를 만들어 숨겨 둔다. Unity가 만들어질 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            HudParts.SetUpCanvas(gameObject, Sorting);
            canvas = GetComponent<Canvas>();
            area = GetComponent<RectTransform>();
            follow = HudParts.NewRect("Follow", transform, HudParts.BottomLeft, Vector2.zero, Vector2.zero);
            BuildBox();
            messageBox = HudParts.NewPanel("Message", follow, HudParts.Middle, Vector2.zero, new Vector2(460f, 52f), HudParts.Back, 8f);
            messageText = HudParts.NewText("Text", messageBox.transform, HudParts.Middle, Vector2.zero, new Vector2(440f, 46f), 28, "");
            messageText.color = MessageColor;
            box.SetActive(false);
            messageBox.gameObject.SetActive(false);
        }
        #endregion

        #region BuildBox - 판매 칸
        /// <summary>
        /// 옅은 바탕 > 흰 테두리 > 안쪽 판 > 물고기 그림 순서로 겹쳐 만든다. Awake가 호출한다.
        /// 테두리는 사실 칸 전체를 덮는 흰 둥근 네모다. 안쪽 판이 가운데를 가려서 가장자리만 남는다. 이유: Image의 Filled는 네모 전체를 부채꼴로 채우는 기능이라, 이렇게 가리면 선을 직접 그리지 않아도 테두리가 돌아가며 찬다.
        /// 그림(Sprite)을 만들어 넣는 이유: Image는 그림이 없으면 Filled로 바꿔도 채우기가 되지 않고, 둥근 모서리도 그림에 있어야 나온다(RoundedSprite).
        /// 안쪽 판의 둥글기를 테두리 두께만큼 줄이는 이유: 바깥과 똑같이 둥글면 모서리에서 테두리가 두꺼워 보인다.
        /// </summary>
        private void BuildBox()
        {
            Vector2 size = Vector2.one * BoxSize;
            RectTransform root = HudParts.NewRect("SellBox", follow, HudParts.Middle, Vector2.zero, size);
            box = root.gameObject;
            HudParts.NewPanel("Track", root, HudParts.Middle, Vector2.zero, size, HudParts.Back, BoxRadius); // 아직 안 찬 자리

            ring = HudParts.NewImage("Ring", root, size);
            HudParts.SetSprite(ring, RoundedSprite());
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top; // 위쪽 가운데에서 시작

            HudParts.NewPanel("Inner", root, HudParts.Middle, Vector2.zero, size - Vector2.one * (RingWidth * 2f), InnerColor, BoxRadius - RingWidth);
            fish = HudParts.NewImage("Fish", root, size - Vector2.one * (RingWidth * 2f + 10f));
            label = HudParts.NewText("Label", root, HudParts.Middle, new Vector2(0f, BoxSize * 0.5f + 22f), new Vector2(240f, 36f), 28, "");
        }
        #endregion

        #region RoundedSprite - 둥근 네모 그림 만들기
        /// <summary>
        /// 모서리가 둥근 흰 네모 그림을 만든다. BuildBox가 테두리에 쓴다.
        /// 다른 칸에 쓰는 HudPanel로 하지 않는 이유: HudPanel은 둥글게 그릴 수 있지만 돌아가며 채우는 기능(Filled)이 없다. 그건 Image에만 있다.
        /// 점마다 모서리 원의 중심까지 거리를 재서 반지름보다 멀면 투명하게 한다. 경계의 한 픽셀은 반쯤 투명하게 해서 계단처럼 보이지 않게 한다.
        /// </summary>
        private Sprite RoundedSprite()
        {
            const int pixels = 256; // 그림 한 변의 픽셀 수. 칸보다 커야 4K 화면에서도 흐리지 않다
            float radius = BoxRadius / BoxSize * pixels; // 그림 안에서의 둥글기. HudPanel로 그린 바탕과 모양이 겹치게 같은 비율로
            float straight = pixels * 0.5f - radius; // 가운데에서 모서리 원의 중심까지 거리
            var colors = new Color32[pixels * pixels]; // 점마다의 색. 한꺼번에 넣어야 빠르다
            for (int y = 0; y < pixels; y++)
            {
                for (int x = 0; x < pixels; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - pixels * 0.5f) - straight); // 모서리 원의 중심에서 옆으로 벗어난 거리. 곧은 변에서는 0
                    float dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - pixels * 0.5f) - straight); // 위아래로 벗어난 거리
                    float inside = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f); // 1이면 안쪽, 0이면 바깥쪽
                    colors[y * pixels + x] = new Color32(255, 255, 255, (byte)(inside * 255f));
                }
            }
            ringTexture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; // Clamp: 반대쪽 가장자리 색이 번져 들어오지 않게
            ringTexture.SetPixels32(colors);
            ringTexture.Apply();
            return Sprite.Create(ringTexture, new Rect(0f, 0f, pixels, pixels), Vector2.one * 0.5f);
        }

        /// <summary>
        /// 만든 그림을 지운다. Unity가 이 화면이 사라질 때 호출한다. 이유: 코드로 만든 그림은 오브젝트가 사라져도 메모리에 남아서, 다시 시작할 때마다 쌓인다.
        /// </summary>
        private void OnDestroy()
        {
            if (ring != null) Destroy(ring.sprite);
            Destroy(ringTexture);
        }
        #endregion

        #region LateUpdate - 머리 위 따라가기
        /// <summary>
        /// 칸과 메시지를 플레이어 머리 위로 옮기고, 시간이 다 된 메시지를 숨긴다. Unity가 매 프레임 호출한다.
        /// </summary>
        private void LateUpdate()
        {
            Camera view = Camera.main; // 월드 위치를 화면 위치로 바꿀 카메라
            if (view != null && player != null) follow.anchoredPosition = ToCanvas(view, (Vector2)player.position + Vector2.up * BoxHeight);
            if (messageLeft <= 0f) return;
            messageLeft -= Time.deltaTime;
            if (messageLeft <= 0f) messageBox.gameObject.SetActive(false);
        }
        #endregion

        #region ShowHold / HideHold - 판매 칸
        /// <summary>
        /// 물고기 그림과 글자, 테두리가 찬 정도(filled, 0~1)를 보여 준다. FishSeller가 C를 누르는 동안 매 프레임 호출한다.
        /// </summary>
        public void ShowHold(Sprite sprite, string text, float filled, bool counterClockwise)
        {
            box.SetActive(true);
            messageLeft = 0f; // 앞의 메시지와 겹치지 않게
            messageBox.gameObject.SetActive(false);
            HudParts.SetSprite(fish, sprite);
            label.text = text;
            ring.fillClockwise = !counterClockwise;
            ring.fillAmount = filled;
        }

        /// <summary>
        /// 판매 칸을 숨긴다. C를 떼거나 다 팔았을 때 FishSeller가 호출한다.
        /// </summary>
        public void HideHold() => box.SetActive(false);
        #endregion

        #region ShowMessage - 팔 수 없다고 알리기
        /// <summary>
        /// 머리 위에 text를 잠깐 띄우고 좌우로 떤다. 많이 닳은 물고기를 팔려고 하면 FishSeller가 호출한다.
        /// </summary>
        public void ShowMessage(string text)
        {
            messageText.text = text;
            messageBox.gameObject.SetActive(true);
            messageLeft = MessageTime;
#if DOTWEEN
            messageBox.transform.DOKill(true); // 연달아 누르면 앞의 떨림을 끝낸 자리에서 시작해야 옆으로 밀려나지 않는다
            messageBox.transform.DOPunchPosition(Vector3.right * 14f, 0.3f, 12, 0.5f).SetUpdate(true).SetLink(messageBox.gameObject);
#endif
        }
        #endregion

        #region FlyCoins - 코인 날리기
        /// <summary>
        /// 월드 위치 place에서 코인을 튀겨 코인 칸으로 날린다. 하나가 닿을 때마다 arrived에 그 코인이 나르는 골드를 넘긴다. FishSeller가 물고기가 사라진 순간 호출한다.
        /// 코인 수는 price(화면 숫자가 오를 만큼)와 같고 MaxCoins를 넘지 않는다. 나누어떨어지지 않는 골드는 앞의 코인들이 1씩 더 나른다. 이유: 모두 더하면 언제나 정확히 가격이 되어야 한다.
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
                    Vector2 side = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-110f, 110f)) * Vector2.up; // 흩어질 방향. 아래쪽만 빼고 고르게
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
        /// 월드 위치를 이 캔버스의 왼쪽 아래 기준 자리로 바꾼다. LateUpdate와 FlyCoins가 호출한다.
        /// scaleFactor로 나누는 이유: 캔버스는 1080 높이를 기준으로 커지고 줄어들어서, 실제 화면 픽셀과 UI의 자리 단위가 다르다.
        /// </summary>
        private Vector2 ToCanvas(Camera view, Vector2 world) => (Vector2)view.WorldToScreenPoint(world) / canvas.scaleFactor;
        #endregion
    }
}
