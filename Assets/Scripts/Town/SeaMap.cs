using System;
using System.Collections.Generic;
using Fishwing.Stages;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 해 지도 화면. 가운데에 마을이 있고, 먼 해역일수록 바깥 고리에 놓인다. 출항 창(StageSelect)에서 "지도 보기"를 누르면 나온다.
    /// - 해역을 누르면 오른쪽에 미션과 별이 나오고, "출항"을 누르면 배가 그곳으로 간다. WASD로 옮겨 다니고 스페이스바로 출항할 수도 있다.
    /// - 별이 모자란 해역은 어둡고 이름이 "?"로 보이며, 필요한 별 수가 적혀 있다.
    /// 바다, 섬, 배는 SeaWorld가 3D로 만들어 카메라로 찍고, 이 스크립트는 그 위에 이름표, 별, 미션 칸을 UI로 그리고 고르기를 맡는다.
    /// 무엇을 어디에 놓을지는 SeaChart 에셋이, 받은 별은 StageStars가, 줌과 출항의 시간은 SeaMapMotion이 맡는다.
    /// </summary>
    public class SeaMap : MonoBehaviour
    {
        /// <summary>지도 위의 해역 하나를 이루는 UI</summary>
        private class Node
        {
            public SeaChart.Stage Stage; // 보여 주는 해역
            public int Index; // SeaChart.Stages에서의 번호. SeaWorld에 어느 모형인지 알려 줄 때 쓴다
            public Image Hit; // 모형을 덮는 투명한 판. 여기를 누르면 고른다
            public RectTransform Top; // 모형 위에 띄우는 것(이름표)
            public RectTransform Bottom; // 모형 앞쪽에 놓는 것(별 세 개)
            public HudPanel Label; // 이름표 바탕. 고르면 테두리가 생긴다
            public Text Name; // 이름. 잠기면 "?"
            public Image[] Stars; // 받은 별 세 개. 잠기면 숨긴다
            public RectTransform Lock; // 필요한 별 수를 적은 큰 별. 열리면 숨긴다
        }

        private static readonly Vector2 TownPlace = new Vector2(-190f, 0f); // 화면에서 마을이 보이는 자리. 줌할 때 글자와 버튼이 이곳을 중심으로 커지고 작아진다
        private const float CardX = 700f; // 미션 칸의 가운데
        private const float CardWidth = 440f; // 미션 칸의 가로 길이
        private const float LockHeight = 1.5f; // 잠금 별을 띄우는 높이(유닛). 모형의 가운데쯤이다
        private static readonly Color NoStar = new Color(0.45f, 0.55f, 0.85f, 0.5f); // 아직 못 받은 별. 금색 그림에 곱해져 어둡고 흐린 별이 된다
        private static readonly Color CardColor = new Color(0.04f, 0.09f, 0.2f, 0.8f); // 미션 칸과 이름표의 바탕

        private SeaChart chart; // 그릴 해
        private Action<SeaChart.Stage> onDepart; // 배가 도착하면 부를 일. StageSelect가 구름 줌인과 함께 전투 씬을 연다
        private Node[] nodes; // 해역들
        private Node picked; // 고른 해역
        private Text total; // 왼쪽 위의 모은 별 수
        private SeaWorld world; // 3D 바다. 지도가 켜져 있는 동안만 켠다
        private RectTransform labels; // 모형을 따라다니는 이름표와 별의 부모
        private RectTransform hud; // 제자리에 있는 글자, 버튼, 미션 칸의 부모. 줌할 때 통째로 커진다
        private CanvasGroup labelGroup, hudGroup; // 이름표와 글자를 한꺼번에 흐리게 하는 묶음. 해역에 들어갈 때 쓴다
        private RectTransform townLabel; // 마을 이름표
        private float zoom = 1f; // 지금 줌 배율. 이름표의 크기에 곱한다
        private Text cardTitle, cardState; // 미션 칸의 해역 이름과 아래쪽 안내
        private readonly Image[] cardStars = new Image[StageStars.PerStage]; // 미션 칸의 별
        private readonly Text[] cardMissions = new Text[StageStars.PerStage]; // 미션 칸의 조건
        private GameObject departButton; // 출항 버튼. 잠긴 해역에서는 숨긴다

        public bool Sailing { get; private set; } // 배가 가는 중인지. 그동안은 고르기와 돌아가기를 막는다. StageSelect도 읽는다
        public CanvasGroup Group { get; private set; } // 줌 연출이 투명도와 크기를 바꾸는 대상

        #region Create - 지도 만들기
        /// <summary>
        /// 화면을 덮는 지도를 만든다. onBack은 "마을로 돌아가기"를 눌렀을 때, onDepart는 배가 해역에 도착했을 때 부른다. StageSelect.Build가 한 번 호출한다.
        /// 바다 화면, 이름표, 글자와 버튼 순서로 만든다. 이유: UI는 나중에 만든 것이 앞에 그려진다.
        /// hud의 중심점(pivot)을 마을 자리에 두는 이유: 크기를 바꾸면 중심점을 향해 커지고 작아져서, 3D 카메라가 마을로 다가가는 줌과 맞는다.
        /// </summary>
        public static SeaMap Create(Transform parent, SeaChart chart, Action<SeaChart.Stage> onDepart, UnityEngine.Events.UnityAction onBack)
        {
            RectTransform root = HudParts.NewRect("SeaMap", parent, HudParts.Middle, Vector2.zero, new Vector2(1920f, 1080f));
            SeaMap map = root.gameObject.AddComponent<SeaMap>();
            map.Group = root.gameObject.AddComponent<CanvasGroup>();
            map.chart = chart;
            map.onDepart = onDepart;
            RawImage screen = HudParts.NewRect("Sea", root, HudParts.Middle, Vector2.zero, new Vector2(1920f, 1080f)).gameObject.AddComponent<RawImage>(); // 3D 바다가 보이는 판. 마우스를 막아 뒤쪽 버튼이 눌리지 않는다
            map.world = SeaWorld.Create(chart, screen);
            map.labels = HudParts.NewRect("Labels", root, HudParts.Middle, Vector2.zero, new Vector2(1920f, 1080f));
            map.hud = HudParts.NewRect("Hud", root, HudParts.Middle, TownPlace, new Vector2(1920f, 1080f));
            map.hud.pivot = new Vector2(0.5f + TownPlace.x / 1920f, 0.5f + TownPlace.y / 1080f);
            map.labelGroup = map.labels.gameObject.AddComponent<CanvasGroup>();
            map.hudGroup = map.hud.gameObject.AddComponent<CanvasGroup>();
            map.BuildStages();
            map.BuildTitle();
            map.BuildCard();
            HudParts.NewButton("ToTown", map.hud, HudParts.Middle, new Vector2(-750f, -460f), new Vector2(340f, 84f), "마을로 돌아가기", onBack);
            map.world.gameObject.SetActive(true);
            return map;
        }
        #endregion

        #region OnEnable / OnDisable - 3D 바다 켜고 끄기
        /// <summary>
        /// 지도와 3D 바다를 같이 켜고 끄고, 켜져 있는 동안만 별이 바뀌는 알림(StageStars.Changed)을 받는다. StageSelect가 지도를 켜고 끌 때 Unity가 호출한다.
        /// 이유: 켜 두면 지도를 보지 않는 동안에도 카메라가 계속 찍어서 마을이 느려진다. 만드는 중에는 world가 아직 없다.
        /// </summary>
        private void OnEnable()
        {
            StageStars.Changed += OnStarsChanged;
            if (world != null) world.gameObject.SetActive(true);
        }

        /// <summary>지도가 꺼질 때 3D 바다도 끈다. 씬이 닫히는 중에는 world가 먼저 지워졌을 수 있다</summary>
        private void OnDisable()
        {
            StageStars.Changed -= OnStarsChanged; // static 이벤트라 풀지 않으면 씬이 바뀐 뒤에도 지워진 지도가 불린다
            if (world != null) world.gameObject.SetActive(false);
        }
        #endregion

        #region BuildTitle - 해 이름과 모은 별
        /// <summary>
        /// 왼쪽 위의 해 이름과 모은 별 수를 만든다. Create가 호출한다. 별 수는 Refresh가 채운다.
        /// </summary>
        private void BuildTitle()
        {
            HudParts.NewText("SeaTitle", hud, HudParts.Middle, new Vector2(-740f, 460f), new Vector2(360f, 100f), 72, chart.Title, TextAnchor.MiddleLeft);
            Image star = HudParts.NewImage("TotalStar", hud, Vector2.one * 64f);
            star.rectTransform.anchoredPosition = new Vector2(-888f, 378f);
            HudParts.SetSprite(star, chart.Star);
            total = HudParts.NewText("Total", hud, HudParts.Middle, new Vector2(-690f, 376f), new Vector2(300f, 64f), 44, "", TextAnchor.MiddleLeft);
        }
        #endregion

        #region BuildStages - 이름표와 별
        /// <summary>
        /// 마을 이름표와 해역마다의 누르는 자리, 이름표, 별을 만든다. 자리는 Follow가 매 프레임 정한다. Create가 호출한다.
        /// 먼 해역(위쪽)부터 만드는 이유: 겹쳤을 때 가까운 해역의 이름표가 앞에 오고, 누르면 가까운 쪽이 골라진다.
        /// </summary>
        private void BuildStages()
        {
            nodes = new Node[chart.Stages.Length];
            for (int i = 0; i < nodes.Length; i++) nodes[i] = new Node { Stage = chart.Stages[i], Index = i };

            HudPanel label = HudParts.NewPanel("TownLabel", labels, HudParts.Middle, Vector2.zero, new Vector2(110f, 44f), CardColor, 22f);
            HudParts.NewText("Name", label.transform, HudParts.Middle, Vector2.zero, new Vector2(94f, 36f), 26, "마을");
            townLabel = label.rectTransform;

            var order = new List<Node>(nodes); // 만드는 순서. 먼 것부터
            order.Sort((a, b) => world.ModelAt(b.Index).transform.localPosition.z.CompareTo(world.ModelAt(a.Index).transform.localPosition.z));
            foreach (Node node in order) BuildNode(node);
        }

        /// <summary>
        /// 해역 하나의 누르는 자리, 이름표, 별 세 개, 잠금 표시를 만든다. 잠겼는지와 별은 나중에 Refresh가 칠한다. BuildStages가 해역마다 호출한다.
        /// 3D 모형에 충돌체를 달지 않고 투명한 UI 판을 누르게 한 이유: 모형은 판에 비친 그림이라 마우스 자리가 맞지 않고, UI 버튼이면 다른 버튼과 겹쳤을 때의 순서도 알아서 처리된다.
        /// </summary>
        private void BuildNode(Node node)
        {
            node.Hit = HudParts.NewImage("Stage_" + node.Stage.id, labels, Vector2.zero);
            node.Hit.enabled = true; // 그림이 없어도 마우스를 받게 켠다
            node.Hit.color = Color.clear;
            node.Hit.raycastTarget = true;
            var button = node.Hit.gameObject.AddComponent<Button>();
            button.targetGraphic = node.Hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // 키보드는 Move에서 직접 옮긴다
            button.onClick.AddListener(() => Pick(node));

            node.Bottom = HudParts.NewRect("Bottom", labels, HudParts.Middle, Vector2.zero, Vector2.zero);
            node.Stars = new Image[StageStars.PerStage];
            for (int i = 0; i < node.Stars.Length; i++)
            {
                node.Stars[i] = HudParts.NewImage("Star" + i, node.Bottom, Vector2.one * 46f);
                node.Stars[i].rectTransform.anchoredPosition = new Vector2((i - 1) * 46f, 0f);
                HudParts.SetSprite(node.Stars[i], chart.Star);
            }

            node.Top = HudParts.NewRect("Top", labels, HudParts.Middle, Vector2.zero, Vector2.zero);
            node.Label = HudParts.NewPanel("Label", node.Top, HudParts.Middle, Vector2.zero, new Vector2(230f, 48f), CardColor, 24f);
            node.Name = HudParts.NewText("Name", node.Label.transform, HudParts.Middle, Vector2.zero, new Vector2(240f, 38f), 26, "");

            Image need = HudParts.NewImage("Lock", node.Hit.transform, Vector2.one * 104f);
            HudParts.SetSprite(need, chart.Star);
            Text count = HudParts.NewText("Need", need.transform, HudParts.Middle, new Vector2(0f, -5f), new Vector2(70f, 60f), 46, node.Stage.needStars.ToString());
            count.color = HudParts.DarkText;
            count.GetComponent<Shadow>().enabled = false; // 짙은 글자에는 그림자가 지저분하다
            node.Lock = need.rectTransform;
        }
        #endregion

        #region BuildCard - 오른쪽 미션 칸
        /// <summary>
        /// 고른 해역의 이름, 미션 세 줄, 출항 버튼이 들어갈 칸을 만든다. 내용은 Pick이 채운다. Create가 호출한다.
        /// </summary>
        private void BuildCard()
        {
            HudPanel card = HudParts.NewPanel("Card", hud, HudParts.Middle, new Vector2(CardX, 0f), new Vector2(CardWidth, 560f), CardColor, 16f);
            card.raycastTarget = true;
            cardTitle = HudParts.NewText("CardTitle", card.transform, HudParts.Middle, new Vector2(0f, 220f), new Vector2(CardWidth - 50f, 66f), 42, "");
            for (int i = 0; i < cardStars.Length; i++)
            {
                float y = 120f - i * 90f; // 이 줄의 높이
                cardStars[i] = HudParts.NewImage("CardStar" + i, card.transform, Vector2.one * 58f);
                cardStars[i].rectTransform.anchoredPosition = new Vector2(-170f, y);
                HudParts.SetSprite(cardStars[i], chart.Star);
                cardMissions[i] = HudParts.NewText("CardMission" + i, card.transform, HudParts.Middle, new Vector2(36f, y), new Vector2(330f, 76f), 28, "", TextAnchor.MiddleLeft);
            }
            cardState = HudParts.NewText("CardState", card.transform, HudParts.Middle, new Vector2(0f, -205f), new Vector2(CardWidth - 50f, 90f), 28, "");
            departButton = HudParts.NewButton("Depart", card.transform, HudParts.Middle, new Vector2(0f, -205f), new Vector2(360f, 88f), "출항", Confirm).gameObject;
        }
        #endregion

        #region Refresh - 별과 잠금 새로 그리기
        /// <summary>
        /// 저장된 별을 읽어 해역마다 별과 잠금을 칠하고(모형과 고리는 SeaWorld가 칠한다), 갈 수 있는 가장 먼 해역을 고른다. 지도가 열릴 때마다 StageSelect가 호출한다.
        /// </summary>
        public void Refresh()
        {
            int stars = chart.TotalStars(); // 이 해에서 모은 별
            total.text = stars + " / " + nodes.Length * StageStars.PerStage;
            var opened = new bool[nodes.Length]; // 해역마다 갈 수 있는지. SeaWorld에 넘긴다
            Node farthest = nodes[0]; // 갈 수 있는 가장 먼 해역. 대개 지금 도전할 곳이라 미리 골라 둔다
            foreach (Node node in nodes)
            {
                bool open = chart.IsOpen(node.Stage); // 별이 충분한지
                opened[node.Index] = open;
                node.Name.text = open ? node.Stage.title : "?";
                node.Label.rectTransform.sizeDelta = new Vector2(open ? 64f + node.Stage.title.Length * 24f : 72f, 48f); // 이름 길이에 맞춘다
                node.Lock.gameObject.SetActive(!open);
                for (int i = 0; i < node.Stars.Length; i++)
                {
                    node.Stars[i].gameObject.SetActive(open);
                    node.Stars[i].color = StageStars.Has(node.Stage.id, i) ? Color.white : NoStar;
                }
                if (!open) continue;
                if (node.Stage.distance > farthest.Stage.distance) farthest = node;
            }
            world.SetOpen(opened);
            Pick(farthest);
        }

        /// <summary>
        /// 지도를 보는 중에 별이 바뀌면 새로 그린다. StageStars.Changed가 부른다.
        /// 배가 가는 중이면 그리지 않는다. 이유: 이미 고른 해역으로 떠났으므로 고른 표시가 바뀌면 안 된다.
        /// </summary>
        private void OnStarsChanged()
        {
            if (!Sailing) Refresh();
        }
        #endregion

        #region Pick - 해역 고르기
        /// <summary>
        /// 해역을 고르고 미션 칸을 그 내용으로 바꾼다. 해역을 누르거나(Button), WASD로 옮기거나(Move), 지도가 열릴 때(Refresh) 호출한다.
        /// 잠긴 해역도 고를 수 있게 한 이유: 별이 몇 개 더 있어야 하는지 보여 줘야 다음 목표가 된다. 이름과 미션은 숨긴다.
        /// </summary>
        private void Pick(Node node)
        {
            if (Sailing) return;
            picked = node;
            foreach (Node each in nodes) each.Label.SetStyle(CardColor, each == node ? HudParts.Exp : HudParts.Line, each == node ? 4f : 0f, 24f);
            bool open = chart.IsOpen(node.Stage); // 갈 수 있는지
            world.SetPicked(node.Index, open);
            cardTitle.text = open ? node.Stage.title : "아직 갈 수 없는 해역";
            for (int i = 0; i < cardStars.Length; i++)
            {
                cardStars[i].color = open && StageStars.Has(node.Stage.id, i) ? Color.white : NoStar;
                cardMissions[i].text = open && i < node.Stage.missions.Length ? node.Stage.missions[i].Text : "???";
            }
            cardState.text = open ? "" : "별을 " + (node.Stage.needStars - chart.TotalStars()) + "개 더 모으면 열려요";
            departButton.SetActive(open);
        }
        #endregion

        #region Move - WASD로 옮기기
        /// <summary>
        /// 누른 방향에 있는 가장 가까운 해역을 고른다. x는 오른쪽이 1, y는 아래쪽이 1이다(TownWindow와 같다). StageSelect.Move가 호출한다.
        /// 거리의 제곱을 누른 방향의 거리로 나눠 비교하는 이유: 방향에서 많이 벗어날수록 값이 급히 커져서, 왼쪽을 눌렀는데 거의 바로 아래에 있는 해역으로 가는 일이 없다.
        /// </summary>
        public void Move(int x, int y)
        {
            Node best = null; // 지금까지 찾은 가장 가까운 해역
            float bestScore = float.MaxValue; // 그 해역의 점수. 작을수록 가깝고 방향이 맞는다
            foreach (Node node in nodes)
            {
                Vector2 gap = PlaceOf(node) - PlaceOf(picked); // 화면에서 고른 해역과 떨어진 정도
                float along = gap.x * x - gap.y * y; // 누른 방향으로 떨어진 거리. 화면은 위가 +라서 y를 뒤집는다
                if (along <= 1f) continue; // 반대쪽이거나 자기 자신
                float score = (gap.x * gap.x + gap.y * gap.y) / along;
                if (score >= bestScore) continue;
                best = node;
                bestScore = score;
            }
            if (best != null) Pick(best);
        }

        /// <summary>해역이 화면에서 보이는 자리. Move가 방향을 비교할 때 쓴다</summary>
        private Vector2 PlaceOf(Node node) => world.ToScreen(world.ModelAt(node.Index).transform.localPosition);
        #endregion

        #region Confirm / CancelSail - 출항하기
        /// <summary>
        /// 고른 해역으로 배를 보내고, 도착하면 onDepart를 부른다. 출항 버튼과 스페이스바(StageSelect.Confirm)가 호출한다. 잠긴 해역이면 아무 일도 하지 않는다.
        /// </summary>
        public void Confirm()
        {
            if (Sailing || !chart.IsOpen(picked.Stage)) return;
            Sailing = true;
            Node goal = picked; // 배가 갈 해역
            SeaMapMotion.Sail(gameObject, t => world.MoveBoat(goal.Index, t), () => onDepart(goal.Stage));
        }

        /// <summary>
        /// 출항을 취소하고 배를 부두로 되돌린다. 전투 씬을 열 수 없을 때 StageSelect가 호출한다. 이유: 그대로 두면 지도에서 아무것도 누를 수 없다.
        /// </summary>
        public void CancelSail()
        {
            Sailing = false;
            world.DockBoat();
        }
        #endregion

        #region SetZoom - 줌 배율
        /// <summary>
        /// 줌 배율을 3D 카메라와 UI에 함께 넣는다. 1이면 지도 전체, 클수록 마을에 가깝다. 구름 줌 동안 SeaMapMotion.Apply가 매 프레임 호출한다.
        /// </summary>
        public void SetZoom(float value)
        {
            zoom = value;
            world.SetZoom(value);
            hud.localScale = Vector3.one * value;
        }
        #endregion

        #region SetDive - 고른 해역으로 다가가기
        /// <summary>
        /// 3D 카메라를 고른 해역 쪽으로 value배 다가가게 하고, 이름표와 미션 칸은 흐리게 지운다. 해역에 들어갈 때 SeaDive가 매 프레임 호출한다.
        /// 글자를 SetZoom처럼 키우지 않는 이유: 해역은 화면 가운데로 옮겨 가는데 미션 칸은 제자리에서 커지면 따로 논다.
        /// </summary>
        public void SetDive(float value)
        {
            world.SetZoom(value, picked.Index);
            float alpha = Mathf.Clamp01(1f - (value - 1f) * 2.5f); // 1.4배까지 다가가면 다 사라진다
            hudGroup.alpha = alpha;
            labelGroup.alpha = alpha;
        }
        #endregion

        #region Update / Follow - 이름표가 모형을 따라가기
        /// <summary>
        /// 3D 바다를 먼저 움직이고, 그 결과에 맞춰 이름표와 별을 옮긴다. 지도가 켜져 있는 동안 Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// </summary>
        private void Update()
        {
            world.Tick();
            Follow(townLabel, world.Town, true);
            foreach (Node node in nodes)
            {
                SeaModel model = world.ModelAt(node.Index); // 이 해역의 모형
                Follow(node.Top, model, true);
                Follow(node.Bottom, model, false);
                Vector3 center = model.transform.localPosition; // 모형의 가운데
                Vector2 left = world.ToScreen(center + Vector3.left * model.Radius), right = world.ToScreen(center + Vector3.right * model.Radius); // 화면에서의 양 끝
                float low = world.ToScreen(center + Vector3.back * model.Depth).y, high = node.Top.anchoredPosition.y; // 아래 끝과 위 끝
                node.Hit.rectTransform.anchoredPosition = new Vector2((left.x + right.x) * 0.5f, (low + high) * 0.5f);
                node.Hit.rectTransform.sizeDelta = new Vector2(right.x - left.x, high - low);
                node.Lock.anchoredPosition = world.ToScreen(center + Vector3.up * LockHeight) - node.Hit.rectTransform.anchoredPosition; // 판의 가운데가 아니라 모형의 가운데에 겹친다
                node.Lock.localScale = Vector3.one * zoom;
            }
        }

        /// <summary>
        /// rect를 모형의 위쪽(above) 또는 앞쪽 끝에 놓는다. Update가 이름표와 별마다 호출한다.
        /// 배율만큼 크게 하는 이유: 줌하는 동안 섬만 커지고 이름표는 그대로면 따로 노는 것처럼 보인다.
        /// </summary>
        private void Follow(RectTransform rect, SeaModel model, bool above)
        {
            Vector3 center = model.transform.localPosition; // 모형의 가운데
            Vector3 point = above ? center + Vector3.up * model.LabelHeight : center + Vector3.back * (model.Depth + 1.2f); // 붙일 곳. 1.2는 고른 테두리의 여유다
            rect.anchoredPosition = world.ToScreen(point) + new Vector2(0f, above ? 28f : -30f) * zoom;
            rect.localScale = Vector3.one * zoom;
        }
        #endregion
    }
}
