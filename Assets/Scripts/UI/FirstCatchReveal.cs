using Fishwing.Combat;
using Fishwing.Core;
using Fishwing.Data;
using Fishwing.Player;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Fishwing.UI
{
    /// <summary>
    /// 생선 첫 획득 화면. 어떤 생선을 처음 얻으면 게임을 멈추고, 생선 그림을 찌 자리에서 화면 가운데로 크게 키우며 이름과 설명을 보여 준다.
    /// 순서: 하얗게 번쩍임 > 생선이 커지며 날아옴(뒤에 어두운 막과 도는 빛줄기) > 이름 띠가 펼쳐짐 > 설명 > 클릭이나 Space로 닫음.
    /// - 언제: FishingCatch.Caught(낚시 성공)를 듣는다. 상점처럼 낚시가 아닌 방법으로 얻을 때는 TryShow를 부르면 된다.
    /// - 처음인지: FishDiscovery에 물어본다. 게임을 껐다 켜도 기억한다.
    /// - 글과 그림: 표(FishWeaponData)의 image, type, concept, flavorText를 읽는다. 그래서 생선이 늘어도 이 코드는 그대로다.
    /// 찌(FishingCatch)와 같은 오브젝트에 붙인다. 없으면 FishingCatch가 시작할 때 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingCatch))]
    public class FirstCatchReveal : MonoBehaviour
    {
        private enum State { Closed, Open, Closing }

        [Header("언제")]
        [Tooltip("켜면 생선마다 처음 한 번만 나온다. 끄면 얻을 때마다 나온다(시험용)")]
        [SerializeField] private bool onlyFirstTime = true; // 연출을 다듬을 때 꺼 두면 같은 생선으로 계속 볼 수 있다

        [Header("시간 (초)")]
        [Tooltip("생선이 찌 자리에서 가운데까지 커지는 시간")]
        [SerializeField, Min(0.05f)] private float zoomTime = 0.45f; // 길면 답답하고 짧으면 커지는 게 안 보인다
        [Tooltip("이 시간이 지나야 닫을 수 있다")]
        [SerializeField, Min(0f)] private float minShowTime = 0.9f; // 낚시 직후 누르던 버튼 때문에 보자마자 닫히지 않게
        [Tooltip("닫을 때 흐려지는 시간")]
        [SerializeField, Min(0.05f)] private float closeTime = 0.2f; // 이 사이에 입력을 다시 켜서, 게임이 이어질 때 마우스 위치가 준비돼 있다

        [Header("생선 그림")]
        [Tooltip("다 커졌을 때 그림이 들어갈 칸의 크기(화면 높이 1080 기준 픽셀). 비율을 지키며 칸 안에 맞춘다")]
        [SerializeField] private Vector2 portraitSize = new Vector2(820f, 430f); // 긴 장어도 둥근 복어도 화면을 넘지 않게
        [Tooltip("처음 나타날 때 크기(다 커졌을 때의 비율)")]
        [SerializeField, Range(0f, 1f)] private float startScale = 0.2f; // 작을수록 더 크게 확대되는 느낌
        [Tooltip("빛줄기가 도는 빠르기(도/초)")]
        [SerializeField] private float raySpeed = 18f;

        [Header("색")]
        [SerializeField] private Color dimColor = new Color(0.02f, 0.04f, 0.1f, 0.82f); // 뒤의 게임 화면을 덮는 막
        [SerializeField] private Color bladeColor = new Color(0.3f, 0.65f, 1f); // 날카로움 계열의 빛줄기와 이름 띠
        [SerializeField] private Color maceColor = new Color(1f, 0.5f, 0.2f); // 둔기 계열
        [SerializeField] private Color whipColor = new Color(0.35f, 0.85f, 0.45f); // 채찍 계열
        [SerializeField] private Color badgeColor = new Color(1f, 0.85f, 0.2f); // "처음 획득!" 글자

        private const int DrawOnTop = -100; // OnGUI가 그려지는 순서. 작을수록 앞이라 체력바와 안내 글자를 덮는다
        private const int RayTextureSize = 256; // 빛줄기 그림 한 변(픽셀). 흐릿한 그림이라 작아도 티가 안 난다
        private const int RayCount = 12; // 빛줄기 수
        private const float FlashTime = 0.18f; // 처음에 하얗게 번쩍이는 시간(초)
        private const float TextFadeTime = 0.2f; // 글자가 나타나는 시간(초)

        private FishingCatch fishing; // 낚시 성공을 알려 주는 곳
        private PlayerInputReader input; // 화면이 떠 있는 동안 끌 플레이어 입력
        private Texture2D rays; // 코드로 만든 빛줄기 그림
        private GUIStyle style; // 글자 모양. 크기와 정렬만 바꿔 가며 같이 쓴다

        private State state; // 닫힘, 열림, 닫히는 중
        private float age; // 화면이 열린 뒤 지난 시간(초)
        private float closingAge; // 닫히기 시작한 뒤 지난 시간(초)
        private FishWeaponData fish; // 보여 줄 생선의 표
        private string fishName; // 보여 줄 한글 이름. 표의 name은 영어라 따로 받는다
        private Vector2 startPoint; // 생선이 날아오기 시작하는 곳(OnGUI 좌표, 픽셀)

        public bool IsShowing => state != State.Closed; // 화면이 떠 있는지

        #region Awake / OnEnable - 낚시 성공 듣기
        /// <summary>
        /// 같은 찌의 FishingCatch를 찾는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake() => fishing = GetComponent<FishingCatch>();

        /// <summary>
        /// 낚시 성공 알림(Caught)을 듣기 시작한다. Unity가 켜질 때 호출한다.
        /// 이유: FishingCatch가 이 화면을 직접 부르지 않고 알리기만 하면, 이 컴포넌트를 꺼도 낚시는 그대로 된다.
        /// </summary>
        private void OnEnable() => fishing.Caught += OnCaught;
        #endregion

        #region OnDisable / OnDestroy - 정리
        /// <summary>
        /// 알림을 끊고, 화면이 떠 있었다면 멈춘 게임과 입력을 되돌린다. Unity가 꺼질 때 호출한다.
        /// 이유: 화면이 떠 있는 동안 씬이 바뀌면 다음 씬이 멈춘 채로 시작한다.
        /// </summary>
        private void OnDisable()
        {
            fishing.Caught -= OnCaught;
            if (state == State.Open) SetInput(true); // 닫히는 중이면 이미 켜져 있다
            state = State.Closed;
            GamePause.Release(this);
        }

        /// <summary>
        /// 코드로 만든 그림을 지운다. 이유: new Texture2D로 만든 그림은 Unity가 알아서 치워 주지 않는다.
        /// </summary>
        private void OnDestroy()
        {
            if (rays != null) Destroy(rays);
        }
        #endregion

        #region OnCaught - 낚시 성공
        /// <summary>
        /// 낚은 생선의 표와 한글 이름으로 화면을 연다. FishingCatch.Caught에서 호출된다.
        /// </summary>
        private void OnCaught(IFishable caught) => TryShow(caught.WeaponData, caught.DisplayName);
        #endregion

        #region TryShow - 화면 열기
        /// <summary>
        /// 처음 얻은 생선이면 게임을 멈추고 화면을 연다. 열었으면 true. 낚시(OnCaught)가 호출하고, 상점에서 살 때도 부를 수 있다.
        /// 표가 없는 생선은 번호와 설명이 없어서 보여 주지 않는다. 이미 떠 있으면 무시하고 기록도 하지 않아, 다음에 얻을 때 나온다.
        /// </summary>
        public bool TryShow(FishWeaponData data, string koreanName)
        {
            if (!isActiveAndEnabled || data == null || state != State.Closed) return false;
            if (onlyFirstTime && !FishDiscovery.IsNew(data.Id)) return false;
            FishDiscovery.MarkFound(data.Id);

            fish = data;
            fishName = koreanName;
            startPoint = BobberOnScreen();
            age = closingAge = 0f;
            state = State.Open;
            GamePause.Request(this);
            SetInput(false);
            return true;
        }
        #endregion

        #region BobberOnScreen - 찌의 화면 위치
        /// <summary>
        /// 찌가 화면 어디에 보이는지 OnGUI 좌표로 구한다. TryShow가 호출한다.
        /// 세로를 뒤집는 이유: 카메라의 화면 좌표는 아래가 0이고 OnGUI는 위가 0이다.
        /// </summary>
        private Vector2 BobberOnScreen()
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector2(Screen.width, Screen.height) * 0.5f;
            Vector3 point = cam.WorldToScreenPoint(transform.position);
            return new Vector2(point.x, Screen.height - point.y);
        }
        #endregion

        #region SetInput - 플레이어 입력 켜고 끄기
        /// <summary>
        /// 플레이어 입력(PlayerInputReader)을 켜거나 끈다. 화면을 열 때, 닫기 시작할 때, 꺼질 때 호출한다.
        /// 이유: 시간을 멈춰도 키 입력은 계속 들어온다. 그대로 두면 화면을 보다가 F를 눌렀을 때 방금 얻은 생선을 놓아 버린다.
        /// </summary>
        private void SetInput(bool on)
        {
            if (input == null)
            {
                var line = GetComponent<FishingLine>(); // 플레이어의 팔을 아는 찌
                if (line != null && line.Arm != null) input = line.Arm.GetComponent<PlayerInputReader>();
            }
            if (input != null) input.enabled = on;
        }
        #endregion

        #region Update - 시간 진행과 닫기
        /// <summary>
        /// 지난 시간을 세고, 클릭이나 Space, Enter를 누르면 닫기 시작하고, 다 흐려지면 게임을 이어 간다. Unity가 매 프레임 호출한다.
        /// unscaledDeltaTime을 쓰는 이유: 게임이 멈춰 있어서 Time.deltaTime은 0이다.
        /// 입력을 닫기 시작할 때 먼저 켜고 시간은 나중에 푸는 이유: 입력을 켠 바로 그 프레임에는 마우스 위치가 아직 0이라, 같이 풀면 팔이 구석으로 휙 돌아간다.
        /// </summary>
        private void Update()
        {
            if (state == State.Closed) return;
            float dt = Time.unscaledDeltaTime;
            age += dt;
            if (state == State.Open)
            {
                if (age < minShowTime || !ClosePressed()) return;
                state = State.Closing;
                SetInput(true);
                return;
            }
            closingAge += dt;
            if (closingAge < closeTime) return;
            state = State.Closed;
            GamePause.Release(this);
        }
        #endregion

        #region ClosePressed - 닫는 키
        /// <summary>
        /// 좌클릭, Space, Enter 중 하나를 이번 프레임에 눌렀는지. Update가 호출한다.
        /// 장치에서 바로 읽는 이유: 플레이어 입력은 꺼 두었다. A/D를 넣지 않은 이유: 낚시하며 연타하던 손이 화면을 바로 닫아 버린다.
        /// </summary>
        private static bool ClosePressed()
        {
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            Mouse mouse = Mouse.current;
            return (mouse != null && mouse.leftButton.wasPressedThisFrame)
                || (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame));
        }
        #endregion

        #region OnGUI - 화면 그리기
        /// <summary>
        /// 뒤에서 앞 순서로 어두운 막, 빛줄기, 생선, 이름 띠, 글자, 번쩍임을 그린다. Unity가 호출한다.
        /// 이유: 체력바와 안내 글자가 모두 OnGUI라서, Canvas로 만들면 그 글자들이 이 화면 위에 겹쳐 보인다. OnGUI끼리는 GUI.depth로 앞뒤를 정할 수 있다.
        /// Repaint 때만 그리는 이유: OnGUI는 한 프레임에 여러 번 불리는데, 누르는 버튼이 없으니 그릴 때 한 번이면 된다.
        /// </summary>
        private void OnGUI()
        {
            GUI.depth = DrawOnTop; // 어떤 때 불려도 정해 두어야 그리는 순서가 흔들리지 않는다
            if (state == State.Closed || Event.current.type != EventType.Repaint) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };

            float unit = Screen.height / 1080f; // 해상도에 맞춘 배율
            float centerX = Screen.width * 0.5f;
            float fade = state == State.Closing ? 1f - Mathf.Clamp01(closingAge / closeTime) : 1f; // 닫힐 때 전체가 흐려지는 정도
            float zoom = Mathf.Clamp01(age / zoomTime); // 생선이 커진 정도(0~1)
            float textStart = zoomTime * 0.7f; // 생선이 거의 다 커졌을 때 글자가 나오기 시작한다
            Color theme = ThemeColor(fish.Type);

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), dimColor, fade * Mathf.Clamp01(age / FlashTime));

            // 생선: 위치는 느려지며 도착하고, 크기는 살짝 넘쳤다가 돌아온다
            float arrive = 1f - (1f - zoom) * (1f - zoom);
            var target = new Vector2(centerX, 385f * unit + Mathf.Sin(age * 2f) * 8f * unit); // 다 커진 뒤에도 둥실거리게
            Vector2 center = Vector2.Lerp(startPoint, target, arrive);
            float scale = Mathf.LerpUnclamped(startScale, 1f, Overshoot(zoom));
            DrawRays(center, 1250f * unit * scale, theme, fade * zoom);
            DrawFish(center, portraitSize * (unit * scale), fade);

            // 이름 띠: 가운데에서 양옆으로 펼쳐진다
            float open = Appear(textStart);
            float bandWidth = Screen.width * open;
            var band = new Rect(centerX - bandWidth * 0.5f, 640f * unit, bandWidth, 124f * unit);
            Fill(band, Color.Lerp(theme, Color.black, 0.45f), fade * 0.95f);
            Fill(new Rect(band.x, band.y, band.width, 5f * unit), theme, fade);
            Fill(new Rect(band.x, band.yMax - 5f * unit, band.width, 5f * unit), theme, fade);

            float textWidth = Mathf.Min(1200f * unit, Screen.width * 0.9f);
            float left = centerX - textWidth * 0.5f;
            Write(new Rect(left, 60f * unit, textWidth, 70f * unit), "처음 획득!", 46f * unit, FontStyle.Bold, badgeColor, fade * open);
            Write(new Rect(left, band.y, textWidth, band.height), fishName, 80f * unit, FontStyle.Bold, Color.white, fade * open);
            Write(new Rect(left, 782f * unit, textWidth, 50f * unit), KindText(fish), 32f * unit, FontStyle.Bold, Color.Lerp(theme, Color.white, 0.35f), fade * Appear(textStart + 0.12f));
            Write(new Rect(left, 838f * unit, textWidth, 120f * unit), fish.FlavorText, 34f * unit, FontStyle.Normal, Color.white, fade * Appear(textStart + 0.24f));
            if (age >= minShowTime) // 닫을 수 있을 때만 알려 준다
                Write(new Rect(left, 985f * unit, textWidth, 45f * unit), "클릭 또는 Space로 계속", 26f * unit, FontStyle.Normal, Color.white, fade * (0.6f + 0.3f * Mathf.Sin((age - minShowTime) * 4f)));

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), Color.white, 0.8f * (1f - Mathf.Clamp01(age / FlashTime)));
        }
        #endregion

        #region Appear / Overshoot - 움직임 계산
        /// <summary>
        /// 화면이 열리고 start초가 지난 뒤부터 TextFadeTime에 걸쳐 0에서 1로 부드럽게 커지는 값. OnGUI가 띠와 글자를 차례로 나타낼 때 쓴다.
        /// </summary>
        private float Appear(float start) => Mathf.SmoothStep(0f, 1f, (age - start) / TextFadeTime);

        /// <summary>
        /// 0에서 1로 가되 끝에서 1을 조금(약 10%) 넘었다가 돌아오는 값(ease out back). OnGUI가 생선 크기에 쓴다.
        /// 이유: 딱 멈추는 것보다 한 번 튕겨야 "커졌다"는 느낌이 산다.
        /// </summary>
        private static float Overshoot(float t)
        {
            const float back = 1.70158f; // 넘치는 정도. 약 10% 넘치게 하는 널리 쓰는 값
            float left = t - 1f; // 끝까지 남은 양(-1에서 0으로)
            return 1f + (back + 1f) * left * left * left + back * left * left;
        }
        #endregion

        #region ThemeColor / KindText - 계열별 색과 글자
        /// <summary>
        /// 무기 계열에 맞는 색. 빛줄기와 이름 띠에 쓴다. 이유: 색만 보고도 어떤 계열인지 익히게 한다.
        /// </summary>
        private Color ThemeColor(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Mace: return maceColor;
                case WeaponType.Whip: return whipColor;
                default: return bladeColor;
            }
        }

        /// <summary>
        /// 이름 아래에 쓸 "계열 · 컨셉" 글자. 예: 둔기 · 철퇴. 장어는 계열과 컨셉이 둘 다 채찍이라 한 번만 쓴다.
        /// </summary>
        private static string KindText(FishWeaponData data)
        {
            string kind = data.Type == WeaponType.Mace ? "둔기" : data.Type == WeaponType.Whip ? "채찍" : "날카로움"; // 계열의 한글 이름
            return string.IsNullOrEmpty(data.Concept) || data.Concept == kind ? kind : $"{kind} · {data.Concept}";
        }
        #endregion

        #region DrawFish - 생선 그림
        /// <summary>
        /// 표의 그림을 비율을 지키며 box 크기 안에 맞춰 그린다. OnGUI가 호출한다. 그림이 없으면 글자만 나온다.
        /// textureRect로 잘라 그리는 이유: 복어처럼 한 장에 여러 모습이 든 그림은 통째로 그리면 전부 보인다.
        /// </summary>
        private void DrawFish(Vector2 center, Vector2 box, float alpha)
        {
            Sprite sprite = fish.Image;
            if (sprite == null) return;
            Rect part = sprite.textureRect; // 큰 그림 안에서 이 생선이 있는 자리(픽셀)
            Texture2D sheet = sprite.texture;
            float fit = Mathf.Min(box.x / part.width, box.y / part.height); // 가로와 세로 중 먼저 꽉 차는 쪽에 맞춘다
            var size = new Vector2(part.width, part.height) * fit;
            var uv = new Rect(part.x / sheet.width, part.y / sheet.height, part.width / sheet.width, part.height / sheet.height); // 자리를 0~1 비율로
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTextureWithTexCoords(new Rect(center.x - size.x * 0.5f, center.y - size.y * 0.5f, size.x, size.y), sheet, uv);
            GUI.color = old;
        }
        #endregion

        #region DrawRays / MakeRays - 도는 빛줄기
        /// <summary>
        /// 생선 뒤에 도는 빛줄기를 그린다. OnGUI가 호출한다.
        /// GUI.matrix를 되돌리는 이유: RotateAroundPivot은 그 뒤에 그리는 것까지 모두 돌린다.
        /// </summary>
        private void DrawRays(Vector2 center, float size, Color color, float alpha)
        {
            if (rays == null) rays = MakeRays();
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            GUIUtility.RotateAroundPivot(age * raySpeed, center);
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), rays);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        /// <summary>
        /// 가운데가 밝고 바깥으로 흐려지는 빛줄기 그림을 만든다. DrawRays가 처음 한 번 호출한다.
        /// 이유: 그림 파일 없이도 나오게 한다. 흰색으로 만들어 두면 계열마다 색만 곱해서 같이 쓸 수 있다.
        /// </summary>
        private static Texture2D MakeRays()
        {
            var texture = new Texture2D(RayTextureSize, RayTextureSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[RayTextureSize * RayTextureSize];
            float half = RayTextureSize * 0.5f;
            for (int y = 0; y < RayTextureSize; y++)
            {
                for (int x = 0; x < RayTextureSize; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half; // 가운데에서 떨어진 정도(-1~1)
                    float outside = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); // 가운데 1, 가장자리 0
                    float wave = Mathf.Sin(Mathf.Atan2(dy, dx) * RayCount) * 0.5f + 0.5f; // 각도를 따라 밝고 어두움이 번갈아 나온다
                    float ray = Mathf.SmoothStep(0f, 1f, (wave - 0.35f) / 0.3f); // 경계를 세워 물결이 아니라 줄기로 보이게
                    float light = Mathf.Clamp01(outside * ray * 0.75f + outside * outside * 0.6f); // 줄기에 가운데 둥근 빛을 더한다
                    pixels[y * RayTextureSize + x] = new Color32(255, 255, 255, (byte)(light * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
        #endregion

        #region Fill / Write - 칠하기와 글자
        /// <summary>
        /// 사각형을 color로 칠한다. alpha는 color의 투명도에 곱해진다. OnGUI가 막, 띠, 번쩍임에 쓴다.
        /// </summary>
        private static void Fill(Rect rect, Color color, float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>
        /// 그림자가 있는 글자를 쓴다. OnGUI가 모든 글자에 쓴다. 이유: 밝은 빛줄기 위에서도 읽혀야 한다.
        /// </summary>
        private void Write(Rect rect, string text, float size, FontStyle fontStyle, Color color, float alpha)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0f) return;
            style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size));
            style.fontStyle = fontStyle;
            float shadow = Mathf.Max(1f, size * 0.05f); // 그림자가 밀리는 거리(픽셀)
            style.normal.textColor = new Color(0f, 0f, 0f, 0.7f * alpha);
            GUI.Label(new Rect(rect.x + shadow, rect.y + shadow, rect.width, rect.height), text, style);
            style.normal.textColor = new Color(color.r, color.g, color.b, alpha);
            GUI.Label(rect, text, style);
        }
        #endregion
    }
}
