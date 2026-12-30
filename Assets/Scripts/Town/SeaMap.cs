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
    /// 무엇을 어디에 그릴지는 SeaChart 에셋이, 받은 별은 StageStars가, 움직임은 SeaMapMotion이 맡는다. 이 스크립트는 그리기와 고르기만 한다.
    /// </summary>
    public class SeaMap : MonoBehaviour
    {
        /// <summary>지도 위의 해역 하나를 이루는 UI</summary>
        private class Node
        {
            public SeaChart.Stage Stage; // 보여 주는 해역
            public Vector2 Place; // 놓인 자리. 둥실거린 뒤 돌아올 기준이고, 배가 갈 곳이다
            public RectTransform Rect; // 그림, 이름, 별을 묶은 것. 통째로 둥실거린다
            public Image Icon; // 해역 그림. 잠기면 어둡게 칠한다
            public HudPanel Label; // 이름표 바탕. 고르면 테두리가 생긴다
            public Text Name; // 이름. 잠기면 "?"
            public Image[] Stars; // 받은 별 세 개. 잠기면 숨긴다
            public GameObject Lock; // 필요한 별 수를 적은 큰 별. 열리면 숨긴다
            public HudEllipse Ring; // 이 해역이 놓인 고리
        }

        private static readonly Vector2 TownPlace = new Vector2(-190f, 0f); // 마을의 자리. 오른쪽에 미션 칸이 들어가게 왼쪽으로 옮겼다
        private const float Tilt = 0.5f; // 고리의 세로 ÷ 가로. 비스듬히 내려다보는 느낌을 만든다. 그림들도 같은 각도(30도)로 그렸다
        private const float CardX = 700f; // 미션 칸의 가운데
        private const float CardWidth = 440f; // 미션 칸의 가로 길이
        private const float BobHeight = 6f; // 그림이 물결에 오르내리는 높이
        private static readonly Color OpenRing = new Color(0.55f, 0.95f, 1f, 0.95f); // 갈 수 있는 고리
        private static readonly Color ShutRing = new Color(0.55f, 0.95f, 1f, 0.28f); // 아직 못 가는 고리
        private static readonly Color Shut = new Color(0.25f, 0.3f, 0.42f, 1f); // 잠긴 그림에 곱하는 어두운 색
        private static readonly Color NoStar = new Color(0.45f, 0.55f, 0.85f, 0.5f); // 아직 못 받은 별. 금색 그림에 곱해져 어둡고 흐린 별이 된다
        private static readonly Color CardColor = new Color(0.04f, 0.09f, 0.2f, 0.8f); // 미션 칸과 이름표의 바탕

        private SeaChart chart; // 그릴 해
        private Action<SeaChart.Stage> onDepart; // 배가 도착하면 부를 일. StageSelect가 전투 씬을 연다
        private Node[] nodes; // 해역들
        private Node picked; // 고른 해역
        private Text total; // 왼쪽 위의 모은 별 수
        private RectTransform townRect; // 마을 그림. 해역처럼 둥실거린다
        private RectTransform boat; // 출항할 때 움직이는 배
        private Text cardTitle, cardState; // 미션 칸의 해역 이름과 아래쪽 안내
        private readonly Image[] cardStars = new Image[StageStars.PerStage]; // 미션 칸의 별
        private readonly Text[] cardMissions = new Text[StageStars.PerStage]; // 미션 칸의 조건
        private GameObject departButton; // 출항 버튼. 잠긴 해역에서는 숨긴다

        public bool Sailing { get; private set; } // 배가 가는 중인지. 그동안은 고르기와 돌아가기를 막는다. StageSelect도 읽는다
        public CanvasGroup Group { get; private set; } // 줌 연출이 투명도와 크기를 바꾸는 대상

        #region Create - 지도 만들기
        /// <summary>
        /// 화면을 덮는 지도를 만든다. onBack은 "마을로 돌아가기"를 눌렀을 때, onDepart는 배가 해역에 도착했을 때 부른다. StageSelect.Build가 한 번 호출한다.
        /// 중심점(pivot)을 마을 자리에 두는 이유: 크기를 바꾸면 중심점을 향해 커지고 작아져서, 마을에서 멀어지고 마을로 다가가는 줌이 된다.
        /// </summary>
        public static SeaMap Create(Transform parent, SeaChart chart, Action<SeaChart.Stage> onDepart, UnityEngine.Events.UnityAction onBack)
        {
            RectTransform root = HudParts.NewRect("SeaMap", parent, HudParts.Middle, TownPlace, new Vector2(1920f, 1080f));
            root.pivot = new Vector2(0.5f + TownPlace.x / 1920f, 0.5f + TownPlace.y / 1080f);
            SeaMap map = root.gameObject.AddComponent<SeaMap>();
            map.Group = root.gameObject.AddComponent<CanvasGroup>();
            map.chart = chart;
            map.onDepart = onDepart;
            map.BuildSea();
            map.BuildStages();
            map.BuildCard();
            HudParts.NewButton("ToTown", root, HudParts.Middle, new Vector2(-750f, -460f), new Vector2(340f, 84f), "마을로 돌아가기", onBack);
            return map;
        }
        #endregion

        #region BuildSea - 바다, 제목, 마을
        /// <summary>
        /// 바다 그림, 해 이름, 모은 별 수, 가운데 마을을 만든다. Create가 호출한다.
        /// 바다를 화면보다 크게 만드는 이유: 가로로 더 긴 화면에서도 양옆이 비지 않게 한다. 마우스를 막아 뒤쪽 버튼도 눌리지 않는다.
        /// </summary>
        private void BuildSea()
        {
            Image sea = HudParts.NewImage("Sea", transform, new Vector2(2880f, 1620f));
            HudParts.SetSprite(sea, chart.Background);
            sea.raycastTarget = true;
            HudParts.NewText("SeaTitle", transform, HudParts.Middle, new Vector2(-740f, 460f), new Vector2(360f, 100f), 72, chart.Title, TextAnchor.MiddleLeft);
            Image star = HudParts.NewImage("TotalStar", transform, Vector2.one * 64f);
            star.rectTransform.anchoredPosition = new Vector2(-888f, 378f);
            HudParts.SetSprite(star, chart.Star);
            total = HudParts.NewText("Total", transform, HudParts.Middle, new Vector2(-690f, 376f), new Vector2(300f, 64f), 44, "", TextAnchor.MiddleLeft);
        }
        #endregion

        #region BuildStages - 고리와 해역
        /// <summary>
        /// 고리를 먼저 모두 깔고, 그 위에 마을과 해역을 먼 것(위쪽)부터 놓는다. Create가 호출한다.
        /// 순서를 맞추는 이유: UI는 나중에 만든 것이 앞에 그려진다. 가까운 해역이 먼 해역을 가려야 비스듬히 내려다보는 것처럼 보인다.
        /// </summary>
        private void BuildStages()
        {
            var rings = new Dictionary<float, HudEllipse>(); // 거리마다 고리 하나. 같은 거리의 해역은 고리를 같이 쓴다
            nodes = new Node[chart.Stages.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                SeaChart.Stage stage = chart.Stages[i]; // 놓을 해역
                if (!rings.TryGetValue(stage.distance, out HudEllipse ring))
                {
                    ring = HudParts.NewRect("Ring", transform, HudParts.Middle, TownPlace, new Vector2(stage.distance * 2f, stage.distance * 2f * Tilt)).gameObject.AddComponent<HudEllipse>();
                    ring.raycastTarget = false;
                    ring.SetWidth(4f);
                    rings.Add(stage.distance, ring);
                }
                float angle = stage.angle * Mathf.Deg2Rad; // 고리 위의 방향
                nodes[i] = new Node { Stage = stage, Ring = ring, Place = TownPlace + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * Tilt) * stage.distance };
            }

            var order = new List<Node>(nodes); // 그리는 순서. 위쪽부터
            order.Sort((a, b) => b.Place.y.CompareTo(a.Place.y));
            foreach (Node node in order)
            {
                if (townRect == null && node.Place.y < TownPlace.y) BuildTown();
                BuildNode(node);
            }
            if (townRect == null) BuildTown();

            Image ship = HudParts.NewImage("Boat", transform, new Vector2(110f, 60f)); // 맨 나중에 만들어 해역들 앞을 지나간다
            HudParts.SetSprite(ship, chart.Boat);
            boat = ship.rectTransform;
            boat.gameObject.SetActive(false);
        }

        /// <summary>가운데 마을 그림과 이름표를 만든다. BuildStages가 그리는 순서에 맞춰 한 번 호출한다</summary>
        private void BuildTown()
        {
            Image icon = HudParts.NewImage("Town", transform, new Vector2(290f, 211f));
            icon.rectTransform.anchoredPosition = TownPlace;
            HudParts.SetSprite(icon, chart.Town);
            townRect = icon.rectTransform;
            HudPanel label = HudParts.NewPanel("TownLabel", townRect, HudParts.Middle, new Vector2(0f, 122f), new Vector2(110f, 44f), CardColor, 22f);
            HudParts.NewText("Name", label.transform, HudParts.Middle, Vector2.zero, new Vector2(94f, 36f), 26, "마을");
        }

        /// <summary>
        /// 해역 하나의 그림, 이름표, 별 세 개, 잠금 표시를 만든다. 잠겼는지와 별은 나중에 Refresh가 칠한다. BuildStages가 해역마다 호출한다.
        /// </summary>
        private void BuildNode(Node node)
        {
            Image icon = HudParts.NewImage("Stage_" + node.Stage.id, transform, new Vector2(250f, 182f));
            HudParts.SetSprite(icon, node.Stage.icon);
            icon.raycastTarget = true; // 그림을 눌러 고른다
            var button = icon.gameObject.AddComponent<Button>();
            button.targetGraphic = icon;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // 키보드는 Move에서 직접 옮긴다
            button.onClick.AddListener(() => Pick(node));
            node.Icon = icon;
            node.Rect = icon.rectTransform;
            node.Rect.anchoredPosition = node.Place;

            node.Label = HudParts.NewPanel("Label", node.Rect, HudParts.Middle, new Vector2(0f, 104f), new Vector2(230f, 48f), CardColor, 24f);
            node.Name = HudParts.NewText("Name", node.Label.transform, HudParts.Middle, Vector2.zero, new Vector2(240f, 38f), 26, "");
            node.Stars = new Image[StageStars.PerStage];
            for (int i = 0; i < node.Stars.Length; i++)
            {
                node.Stars[i] = HudParts.NewImage("Star" + i, node.Rect, Vector2.one * 42f);
                node.Stars[i].rectTransform.anchoredPosition = new Vector2((i - 1) * 42f, -80f);
                HudParts.SetSprite(node.Stars[i], chart.Star);
            }
            Image need = HudParts.NewImage("Lock", node.Rect, Vector2.one * 112f);
            HudParts.SetSprite(need, chart.Star);
            Text count = HudParts.NewText("Need", need.transform, HudParts.Middle, new Vector2(0f, -5f), new Vector2(70f, 60f), 46, node.Stage.needStars.ToString());
            count.color = HudParts.DarkText;
            count.GetComponent<Shadow>().enabled = false; // 짙은 글자에는 그림자가 지저분하다
            node.Lock = need.gameObject;
        }
        #endregion

        #region BuildCard - 오른쪽 미션 칸
        /// <summary>
        /// 고른 해역의 이름, 미션 세 줄, 출항 버튼이 들어갈 칸을 만든다. 내용은 Pick이 채운다. Create가 호출한다.
        /// </summary>
        private void BuildCard()
        {
            HudPanel card = HudParts.NewPanel("Card", transform, HudParts.Middle, new Vector2(CardX, 0f), new Vector2(CardWidth, 560f), CardColor, 16f);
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
        /// 저장된 별을 읽어 해역마다 별, 잠금, 고리 밝기를 칠하고, 갈 수 있는 가장 먼 해역을 고른다. 지도가 열릴 때마다 StageSelect가 호출한다.
        /// </summary>
        public void Refresh()
        {
            int stars = chart.TotalStars(); // 이 해에서 모은 별
            total.text = stars + " / " + nodes.Length * StageStars.PerStage;
            foreach (Node node in nodes) node.Ring.color = ShutRing;
            Node farthest = nodes[0]; // 갈 수 있는 가장 먼 해역. 대개 지금 도전할 곳이라 미리 골라 둔다
            foreach (Node node in nodes)
            {
                bool open = chart.IsOpen(node.Stage); // 별이 충분한지
                node.Icon.color = open ? Color.white : Shut;
                node.Name.text = open ? node.Stage.title : "?";
                node.Label.rectTransform.sizeDelta = new Vector2(open ? 64f + node.Stage.title.Length * 24f : 72f, 48f); // 이름 길이에 맞춘다
                node.Lock.SetActive(!open);
                for (int i = 0; i < node.Stars.Length; i++)
                {
                    node.Stars[i].gameObject.SetActive(open);
                    node.Stars[i].color = StageStars.Has(node.Stage.id, i) ? Color.white : NoStar;
                }
                if (!open) continue;
                node.Ring.color = OpenRing; // 고리를 같이 쓰는 해역 중 하나라도 열렸으면 밝다
                if (node.Stage.distance > farthest.Stage.distance) farthest = node;
            }
            Pick(farthest);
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
            cardTitle.text = open ? node.Stage.title : "아직 갈 수 없는 해역";
            for (int i = 0; i < cardStars.Length; i++)
            {
                cardStars[i].color = open && StageStars.Has(node.Stage.id, i) ? Color.white : NoStar;
                cardMissions[i].text = open && i < node.Stage.missions.Length ? node.Stage.missions[i] : "???";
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
                Vector2 gap = node.Place - picked.Place; // 고른 해역에서 떨어진 정도
                float along = gap.x * x - gap.y * y; // 누른 방향으로 떨어진 거리. 화면은 위가 +라서 y를 뒤집는다
                if (along <= 1f) continue; // 반대쪽이거나 자기 자신
                float score = (gap.x * gap.x + gap.y * gap.y) / along;
                if (score >= bestScore) continue;
                best = node;
                bestScore = score;
            }
            if (best != null) Pick(best);
        }
        #endregion

        #region Confirm - 출항하기
        /// <summary>
        /// 고른 해역으로 배를 보내고, 도착하면 onDepart를 부른다. 출항 버튼과 스페이스바(StageSelect.Confirm)가 호출한다. 잠긴 해역이면 아무 일도 하지 않는다.
        /// 배 그림은 오른쪽을 보고 있어서, 왼쪽으로 갈 때는 좌우를 뒤집는다.
        /// </summary>
        public void Confirm()
        {
            if (Sailing || !chart.IsOpen(picked.Stage)) return;
            Sailing = true;
            Vector2 target = picked.Place + new Vector2(0f, -30f); // 해역 그림의 앞쪽
            boat.localScale = new Vector3(target.x < TownPlace.x ? -1f : 1f, 1f, 1f);
            boat.gameObject.SetActive(true);
            SeaMapMotion.Sail(boat, TownPlace + new Vector2(0f, -60f), target, () => onDepart(picked.Stage));
        }

        /// <summary>
        /// 출항을 취소하고 배를 숨긴다. 전투 씬을 열 수 없을 때 StageSelect가 호출한다. 이유: 그대로 두면 지도에서 아무것도 누를 수 없다.
        /// </summary>
        public void CancelSail()
        {
            Sailing = false;
            boat.gameObject.SetActive(false);
        }
        #endregion

        #region Update - 물결에 둥실거리기
        /// <summary>
        /// 마을과 해역을 조금씩 다른 때에 오르내리게 한다. 지도가 켜져 있는 동안 Unity가 매 프레임 호출한다.
        /// unscaledTime을 쓰는 이유: 창이 열린 동안 게임 시간은 멈춰 있다.
        /// </summary>
        private void Update()
        {
            townRect.anchoredPosition = TownPlace + new Vector2(0f, Mathf.Sin(Time.unscaledTime * 1.3f) * BobHeight);
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].Rect.anchoredPosition = nodes[i].Place + new Vector2(0f, Mathf.Sin(Time.unscaledTime * 1.5f + i * 2f + 1f) * BobHeight);
        }
        #endregion
    }
}
