using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.UI
{
    /// <summary>
    /// 화면 오른쪽 아래의 무기 표시: 든 물고기의 그림과 이름, 둘레의 내구도 게이지, 그 뒤에 겹쳐 놓은 쟁여둔 생선 칸.
    /// GameHud가 만들고(Create) 든 물고기의 값을 넣는다(Show). 쟁여둔 생선은 SetStored로 넣는다.
    /// </summary>
    public class WeaponView : MonoBehaviour
    {
        private const float Circle = 128f; // 동그라미 지름. 바꾸면 HudArc의 Radius도 맞춰야 한다
        private const float IconSize = 100f; // 물고기 그림이 들어갈 크기
        private static readonly Color WeaponBack = new Color(0.2f, 0.27f, 0.4f); // 무기 동그라미 색. 비치지 않아야 뒤에 겹친 쟁여둔 생선이 비쳐 보이지 않는다
        private static readonly Vector2 WeaponPlace = new Vector2(-161f, 154f); // 화면 오른쪽 아래에서 무기 동그라미 가운데까지
        private static readonly Vector2 StoredPlace = new Vector2(-75f, 207f); // 쟁여둔 생선 동그라미 가운데까지. 무기의 오른쪽 위 뒤

        private const float SwapTime = 0.15f; // 두 칸이 자리를 바꾸는 시간(초). 길면 바꾸자마자 때릴 때 답답하다

        private RectTransform weaponCircle, storedCircle; // 자리를 바꾸는 연출에서 움직일 두 동그라미
        private float swapLeft; // 연출이 끝날 때까지 남은 시간(초)
        private Image icon; // 든 물고기 그림
        private Text emptyText; // 그림이 없을 때 보여 줄 글자
        private Text title; // 무기 이름
        private HudArc arc; // 내구도 게이지
        private Text wear; // 내구도 숫자
        private Image storedIcon; // 쟁여둔 생선 그림
        private Text storedEmpty; // 쟁여둔 생선이 없을 때 글자
        private string shownTitle; // 지금 보이는 이름
        private int shownWear = -1; // 지금 보이는 내구도 숫자

        #region Create - 무기 표시 만들기
        /// <summary>
        /// 쟁여둔 생선, 내구도 게이지, 무기 동그라미, 글자 순서로 만든다. GameHud가 한 번 호출한다.
        /// 순서가 중요한 이유: UI는 나중에 만든 것이 앞에 그려진다. 쟁여둔 생선이 무기 뒤로 가야 어느 쪽을 들고 있는지 구분된다.
        /// </summary>
        public static WeaponView Create(Transform parent)
        {
            Vector2 size = Vector2.one * Circle;
            HudPanel stored = HudParts.NewPanel("StoredFish", parent, HudParts.BottomRight, StoredPlace, size * 0.92f, HudParts.Back, Circle);
            RectTransform arcPlace = HudParts.NewRect("Durability", parent, HudParts.BottomRight, WeaponPlace, size);
            HudPanel weapon = HudParts.NewPanel("Weapon", parent, HudParts.BottomRight, WeaponPlace, size, WeaponBack, Circle);

            WeaponView view = weapon.gameObject.AddComponent<WeaponView>();
            view.weaponCircle = weapon.rectTransform;
            view.storedCircle = stored.rectTransform;
            view.arc = arcPlace.gameObject.AddComponent<HudArc>();
            view.arc.raycastTarget = false;
            view.storedIcon = HudParts.NewImage("Icon", stored.transform, Vector2.one * IconSize * 0.8f);
            view.storedEmpty = HudParts.NewText("Empty", stored.transform, HudParts.Middle, new Vector2(12f, 14f), new Vector2(80f, 28f), 20, "빈 칸"); // 무기에 가리지 않게 오른쪽 위로
            HudParts.NewText("Key", stored.transform, HudParts.Middle, new Vector2(22f, 40f), new Vector2(44f, 22f), 18, "Tab").color = HudParts.Exp; // 누를 키. 스킬 칸의 키와 같은 색
            view.icon = HudParts.NewImage("Icon", weapon.transform, Vector2.one * IconSize);
            view.emptyText = HudParts.NewText("Empty", weapon.transform, HudParts.Middle, Vector2.zero, new Vector2(100f, 34f), 26, "");
            view.title = HudParts.NewBareText("WeaponName", parent, HudParts.BottomRight, new Vector2(-198f, 238f), new Vector2(112f, 34f), 28);
            view.wear = HudParts.NewBareText("DurabilityText", parent, HudParts.BottomRight, new Vector2(-161f, 38f), new Vector2(230f, 30f), 24);
            return view;
        }
        #endregion

        #region Show - 든 물고기 보여 주기
        /// <summary>
        /// 무기 이름과 그림, 남은 내구도를 보여 준다. 물고기를 들지 않았으면 weaponName에 null을 넣는다. max가 0이면 닳지 않는 무기라 게이지를 숨긴다. GameHud가 매 프레임 호출한다.
        /// </summary>
        public void Show(string weaponName, Sprite sprite, float durability, float max)
        {
            bool held = weaponName != null; // 물고기를 들고 있는지
            if (icon.sprite != sprite || shownTitle != (weaponName ?? ""))
            {
                shownTitle = weaponName ?? "";
                title.text = shownTitle;
                emptyText.text = HudParts.SetSprite(icon, sprite) ? "" : held ? "생선" : "빈 찌";
            }
            bool wears = held && max > 0f; // 내구도를 보여 줄지
            arc.enabled = wears;
            wear.enabled = wears;
            if (!wears) return;
            arc.Ratio = durability / max;
            int now = Mathf.CeilToInt(durability) * 100000 + Mathf.CeilToInt(max); // 두 숫자를 하나로 묶어 바뀌었는지 한 번에 비교한다
            if (now == shownWear) return;
            shownWear = now;
            wear.text = $"{Mathf.CeilToInt(durability)} / {Mathf.CeilToInt(max)}";
        }
        #endregion

        #region PlaySwap / Update - 자리 바꾸는 연출
        /// <summary>
        /// 두 동그라미가 서로의 자리에서 출발해 제자리로 미끄러지게 한다. GameHud가 교체된 순간 호출한다.
        /// 이유: 두 칸이 모두 비어 있으면 그림이 바뀌지 않아서, 움직임이 없으면 키가 안 먹은 것처럼 보인다.
        /// </summary>
        public void PlaySwap() => swapLeft = SwapTime;

        /// <summary>
        /// 연출이 남아 있으면 두 동그라미를 제자리 쪽으로 옮긴다. Unity가 매 프레임 호출한다.
        /// SmoothStep을 쓰는 이유: 같은 빠르기로 가다 딱 멈추는 것보다 부드럽게 도착한다.
        /// </summary>
        private void Update()
        {
            if (swapLeft <= 0f) return;
            swapLeft = Mathf.Max(0f, swapLeft - Time.unscaledDeltaTime);
            float away = Mathf.SmoothStep(0f, 1f, swapLeft / SwapTime); // 제자리에서 떨어진 정도(1 = 상대 자리, 0 = 제자리)
            weaponCircle.anchoredPosition = Vector2.Lerp(WeaponPlace, StoredPlace, away);
            storedCircle.anchoredPosition = Vector2.Lerp(StoredPlace, WeaponPlace, away);
        }
        #endregion

        #region SetStored - 쟁여둔 생선 보여 주기
        /// <summary>
        /// 쟁여둔 생선의 그림을 넣는다. 쟁여둔 것이 없으면(has가 false) "빈 칸", 있는데 그림이 없으면 "생선"이라고 적는다. GameHud가 매 프레임 호출한다.
        /// </summary>
        public void SetStored(bool has, Sprite sprite)
        {
            storedEmpty.enabled = !HudParts.SetSprite(storedIcon, sprite);
            storedEmpty.text = has ? "생선" : "빈 칸"; // 같은 글자를 다시 넣으면 Text가 무시해서 매 프레임 불러도 느려지지 않는다
        }
        #endregion
    }
}
