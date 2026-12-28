using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 맞은 자리에 데미지와 속도 배율(%)을 띄우는 기능. 빠르게 때릴수록 글자가 크고 붉어지고, 치명타는 노란색으로 "치명타!"를 붙인다.
    /// WeightHitter가 대상을 맞힌 순간 Show로 부른다. 처음 부를 때 스스로 만들어지므로 씬에 붙이지 않아도 된다.
    /// </summary>
    public class DamageNumbers : MonoBehaviour
    {
        /// <summary>
        /// 떠 있는 숫자 하나. Show가 만들고 OnGUI가 그린다.
        /// </summary>
        private struct Entry
        {
            public Vector2 Position; // 맞은 자리(월드)
            public string Text; // 보여 줄 글자
            public float Heat; // 배율이 최대에 가까운 정도(0~1). 크기와 색을 정한다
            public bool Critical; // 치명타였는지. 색을 정한다
            public Color? Tint; // 정해 둔 글자색. ShowText로 띄운 글자만 있다. 있으면 Heat와 Critical 대신 이 색을 쓴다
            public float Age; // 나타난 뒤 지난 시간(초)
        }

        private const float LifeTime = 0.8f; // 숫자가 떠 있는 시간(초). 읽을 만큼 길고 다음 타격을 가리지 않을 만큼 짧게
        private const float RiseHeight = 1.2f; // 사라질 때까지 떠오르는 높이(유닛)
        private const float StartHeight = 0.6f; // 맞은 자리보다 위에서 시작하는 높이(유닛). 대상을 가리지 않게
        private static readonly Color SlowColor = Color.white; // 100%일 때 색
        private static readonly Color FastColor = new Color(1f, 0.35f, 0.1f); // 최대 배율일 때 색
        private static readonly Color CriticalColor = new Color(1f, 0.9f, 0.1f); // 치명타 색. 속도 색(흰색~주황색)과 헷갈리지 않게

        private static DamageNumbers instance; // 씬에 하나만 두는 숫자 담당
        private readonly List<Entry> entries = new List<Entry>(); // 지금 떠 있는 숫자들
        private GUIStyle style; // 글자 모양. 매번 새로 만들지 않으려고 보관한다

        #region Show - 숫자 띄우기
        /// <summary>
        /// position에 데미지와 배율을 띄운다. WeightHitter의 Hit이 정말 맞았을 때만 호출한다.
        /// ratio는 속도 배율이고 치명타 배율은 들어 있지 않다. heat(0~1)는 배율이 최대에 가까운 정도, critical은 치명타였는지다.
        /// combo는 콤보 배율, airHits는 몇 번째 공중콤보인지다. 보너스가 있을 때만 글자를 덧붙인다.
        /// 이유: 담당 오브젝트가 없으면 여기서 만들어서, 이미 저장한 씬에서도 메뉴를 누르지 않고 바로 보인다.
        /// </summary>
        public static void Show(Vector2 position, float damage, float ratio, float heat, bool critical, float combo = 1f, int airHits = 0)
        {
            if (instance == null) instance = new GameObject("DamageNumbers").AddComponent<DamageNumbers>();
            instance.entries.Add(new Entry
            {
                Position = position + Vector2.up * StartHeight,
                Text = $"{damage:0.#}  ({ratio * 100f:0}%" + (combo > 1f ? $" x{combo:0.0}" : "") + ")" + (airHits > 0 ? $"  공중 {airHits}!" : "") + (critical ? "  치명타!" : ""),
                Heat = Mathf.Clamp01(heat),
                Critical = critical,
            });
        }
        #endregion

        #region ShowText - 글자 띄우기
        /// <summary>
        /// position에 데미지가 아닌 글자를 color 색으로 띄운다. 적을 쓰러뜨려 골드를 받을 때 Wallet이 호출한다.
        /// 데미지 숫자보다 한 칸 위에서 시작하는 이유: 마지막 타격의 숫자와 같은 순간에 떠서 겹치면 둘 다 읽을 수 없다.
        /// </summary>
        public static void ShowText(Vector2 position, string text, Color color)
        {
            if (instance == null) instance = new GameObject("DamageNumbers").AddComponent<DamageNumbers>();
            instance.entries.Add(new Entry { Position = position + Vector2.up * (StartHeight * 2f), Text = text, Heat = 0.4f, Tint = color });
        }
        #endregion

        #region Update - 시간 지난 숫자 지우기
        /// <summary>
        /// 숫자의 나이를 먹이고 다 된 것을 지운다. Unity가 매 프레임 호출한다.
        /// 이유: 맞는 순간 HitFeedback이 시간을 멈추므로 unscaled 시간으로 세야 숫자가 같이 멈추지 않는다.
        /// </summary>
        private void Update()
        {
            for (int i = entries.Count - 1; i >= 0; i--) // 지우면서 돌기 때문에 뒤에서부터
            {
                Entry entry = entries[i];
                entry.Age += Time.unscaledDeltaTime;
                if (entry.Age >= LifeTime) entries.RemoveAt(i);
                else entries[i] = entry; // 구조체라 고친 값을 다시 넣어야 한다
            }
        }
        #endregion

        #region OnGUI - 숫자 그리기
        /// <summary>
        /// 떠 있는 숫자를 맞은 자리 위에 그린다. Unity가 호출한다.
        /// 이유: 정식 UI를 만들기 전이라 다른 안내 글자처럼 OnGUI로 그린다. 하늘 배경에서도 읽히게 검은 그림자를 먼저 그린다.
        /// OnGUI는 y가 아래로 커지고 화면 좌표는 위로 커져서 세로를 뒤집는다.
        /// </summary>
        private void OnGUI()
        {
            Camera view = Camera.main; // 월드 위치를 화면 위치로 바꿀 카메라
            if (view == null || entries.Count == 0 || Event.current.type != EventType.Repaint) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false };
            foreach (Entry entry in entries)
            {
                float t = entry.Age / LifeTime; // 지난 비율(0~1)
                Vector2 world = entry.Position + Vector2.up * (RiseHeight * t);
                Vector3 screen = view.WorldToScreenPoint(world);
                style.fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height / 1080f * Mathf.Lerp(30f, 58f, entry.Heat)));
                float alpha = Mathf.Clamp01((1f - t) * 2f); // 앞 절반은 또렷하게, 뒤 절반에 사라진다
                var rect = new Rect(screen.x - 300f, Screen.height - screen.y - 50f, 600f, 100f);
                Color color = entry.Tint ?? (entry.Critical ? CriticalColor : Color.Lerp(SlowColor, FastColor, entry.Heat));

                style.normal.textColor = new Color(0f, 0f, 0f, alpha);
                GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), entry.Text, style);
                style.normal.textColor = new Color(color.r, color.g, color.b, alpha);
                GUI.Label(rect, entry.Text, style);
            }
        }
        #endregion
    }
}
