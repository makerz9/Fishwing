using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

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

        private const float SwapTime = 0.3f; // 두 칸이 자리를 바꾸는 시간(초). 도는 길이 눈에 보일 만큼은 길어야 한다. 무기는 누른 순간 이미 바뀌어서 기다리지 않아도 된다
#if DOTWEEN
        private const Ease SwapEase = Ease.InOutSine; // 빨라지고 느려지는 모양. 천천히 출발해 부드럽게 도착한다
#endif
        private const float SwapBulge = 66f; // 돌 때 위아래로 벌어지는 거리. 두 반지름의 합(약 123)의 절반보다 커야 한가운데에서 서로 떨어진다
        private const float StoredSize = 0.92f; // 쟁여둔 동그라미의 크기. 무기 동그라미의 몇 배인지
        private const float StoredIconSize = 0.8f; // 쟁여둔 그림의 크기. 무기 그림의 몇 배인지

        private HudPanel weaponCircle, storedCircle; // 자리를 바꾸는 연출에서 움직일 두 동그라미
        private Graphic[] fading; // 연출 동안 비웠다가 서서히 나타날 글자와 게이지
        private bool storedInFront; // 지금 쟁여둔 동그라미를 무기보다 앞에 그리는지. 연출의 앞 절반에만 true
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
            HudPanel stored = HudParts.NewPanel("StoredFish", parent, HudParts.BottomRight, StoredPlace, size * StoredSize, HudParts.Back, Circle);
            RectTransform arcPlace = HudParts.NewRect("Durability", parent, HudParts.BottomRight, WeaponPlace, size);
            HudPanel weapon = HudParts.NewPanel("Weapon", parent, HudParts.BottomRight, WeaponPlace, size, WeaponBack, Circle);

            WeaponView view = weapon.gameObject.AddComponent<WeaponView>();
            view.weaponCircle = weapon;
            view.storedCircle = stored;
            view.arc = arcPlace.gameObject.AddComponent<HudArc>();
            view.arc.raycastTarget = false;
            view.storedIcon = HudParts.NewImage("Icon", stored.transform, Vector2.one * IconSize * StoredIconSize);
            view.storedEmpty = HudParts.NewText("Empty", stored.transform, HudParts.Middle, new Vector2(12f, 14f), new Vector2(80f, 28f), 20, "빈 칸"); // 무기에 가리지 않게 오른쪽 위로
            Text key = HudParts.NewText("Key", stored.transform, HudParts.Middle, new Vector2(22f, 40f), new Vector2(44f, 22f), 18, "Tab"); // 누를 키
            key.color = HudParts.Exp; // 스킬 칸의 키와 같은 색
            view.icon = HudParts.NewImage("Icon", weapon.transform, Vector2.one * IconSize);
            view.emptyText = HudParts.NewText("Empty", weapon.transform, HudParts.Middle, Vector2.zero, new Vector2(100f, 34f), 26, "");
            view.title = HudParts.NewBareText("WeaponName", parent, HudParts.BottomRight, new Vector2(-198f, 238f), new Vector2(112f, 34f), 28);
            view.wear = HudParts.NewBareText("DurabilityText", parent, HudParts.BottomRight, new Vector2(-161f, 38f), new Vector2(230f, 30f), 24);
            view.fading = new Graphic[] { view.storedEmpty, key, view.emptyText, view.title, view.arc, view.wear };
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

        #region PlaySwap / Pose - 자리 바꾸는 연출
        /// <summary>
        /// 들고 있던 칸은 위로, 쟁여둔 칸은 아래로 돌아 서로의 자리로 가게 한다. GameHud가 교체된 순간 호출한다.
        /// 여기서 첫 자세(Pose)를 바로 잡는 이유: 같은 프레임에 두 칸의 그림이 먼저 바뀐다. 동그라미도 같이 옮겨 놓아야 그림이 제자리에서 휙 바뀌지 않고 원래 있던 곳에서 출발한다.
        /// 시간은 DOTween이 잰다. DOVirtual.Float가 0에서 1로 가는 숫자를 매 프레임 Pose에 넘긴다. 자리, 크기, 색을 따로 트윈하지 않는 이유: 숫자 하나로 움직여야 모두 같은 순간에 맞아떨어진다.
        /// SetUpdate(true)는 맞는 순간의 멈칫함에도 끊기지 않게, SetLink는 씬이 바뀌어 이 UI가 사라지면 같이 멈추게 한다.
        /// </summary>
        public void PlaySwap()
        {
            Pose(0f);
#if DOTWEEN
            DOTween.Kill(this); // 연달아 누르면 앞의 연출을 멈추고 처음부터 다시 돈다. 둘이 같이 돌면 자리가 떨린다
            DOVirtual.Float(0f, 1f, SwapTime, Pose).SetEase(SwapEase).SetUpdate(true).SetId(this).SetLink(gameObject);
#else
            Pose(1f); // DOTween이 설치되지 않은 PC에서는 움직임 없이 바로 바뀐 모습만 보여 준다
#endif
        }

        /// <summary>
        /// 연출이 done(0 = 막 바뀜, 1 = 끝)만큼 진행된 모습으로 두 동그라미의 자리, 크기, 색을 정한다. PlaySwap이 처음에 한 번, 그 뒤로는 DOTween이 매 프레임 호출한다.
        /// 자리: 두 칸의 한가운데를 중심으로 시계 방향으로 반 바퀴 돈다. 일직선으로 가면 두 동그라미가 겹친 채 지나가서 바뀐 것이 안 보인다.
        /// 색과 크기: 떠난 칸의 모습에서 도착할 칸의 모습으로 서서히 바뀐다. 이제 무기인 쪽은 쟁여둔 칸의 옅은 색에서 시작해 짙어진다.
        /// 앞뒤: 가장 멀리 떨어진 절반에서 바꾼다. 이유: 겹쳐 있을 때 바꾸면 앞뒤가 뒤집히는 것이 눈에 띈다.
        /// 글자와 게이지는 자리에 맞춰 놓인 것이라 같이 돌면 어색해서, 비웠다가 서서히 나타나게 한다.
        /// </summary>
        private void Pose(float done)
        {
            Vector2 middle = (WeaponPlace + StoredPlace) * 0.5f; // 도는 중심
            Vector2 toStored = StoredPlace - middle; // 중심에서 쟁여둔 칸까지
            Vector2 up = new Vector2(-toStored.y, toStored.x).normalized * SwapBulge; // 두 칸을 잇는 선에서 위로 벌어지는 방향과 거리
            float angle = (1f - done) * Mathf.PI; // 180도(무기 자리)에서 0도(쟁여둔 자리)로
            Vector2 offset = toStored * Mathf.Cos(angle) + up * Mathf.Sin(angle); // 위로 도는 칸의 자리
            storedCircle.rectTransform.anchoredPosition = middle + offset;
            weaponCircle.rectTransform.anchoredPosition = middle - offset; // 언제나 중심의 반대쪽

            storedCircle.SetFill(Color.Lerp(WeaponBack, HudParts.Back, done));
            weaponCircle.SetFill(Color.Lerp(HudParts.Back, WeaponBack, done));
            storedCircle.transform.localScale = Vector3.one * Mathf.Lerp(1f / StoredSize, 1f, done);
            weaponCircle.transform.localScale = Vector3.one * Mathf.Lerp(StoredSize, 1f, done);
            storedIcon.transform.localScale = Vector3.one * Mathf.Lerp(StoredSize / StoredIconSize, 1f, done); // 두 칸은 동그라미에 대한 그림의 비율이 달라서 그림도 따로 맞춘다
            icon.transform.localScale = Vector3.one * Mathf.Lerp(StoredIconSize / StoredSize, 1f, done);

            bool front = done < 0.5f; // 떠나는 무기가 아직 앞에 있어야 하는지
            if (front != storedInFront)
            {
                storedInFront = front;
                storedCircle.transform.SetSiblingIndex(front ? weaponCircle.transform.GetSiblingIndex() : 0); // 같은 부모 안에서 번호가 클수록 앞에 그려진다. 0은 맨 뒤
            }
            foreach (Graphic part in fading) part.canvasRenderer.SetAlpha(done); // 글자색은 그대로 두고 투명도만 바꾼다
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
