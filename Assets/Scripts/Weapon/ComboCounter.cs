using Fishwing.Character;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 콤보를 세고, 이어서 때리면 SP를 돌려주고 팔 힘과 데미지를 올려 주는 기능. 쉬지 않고 이어서 때리도록 유도한다.
    /// - 콤보: 맞힌 뒤 comboTime(2초) 안에 또 맞히면 1씩 오르고, 시간이 지나면 0으로 돌아간다. 보너스는 모두 두 번째 타격부터 붙는다.
    /// - SP 회복: 콤보가 오를 때마다 SP를 돌려준다(PlayerCharacter.RestoreSP). 스킬을 또 쓸 수 있어서 스킬과 휘두르기가 끊기지 않고 이어진다.
    /// - 데미지: 콤보가 오를 때마다 데미지 배율에 damagePerCombo를 더한다. 0이면 올리지 않는다.
    /// - 팔 힘: 콤보가 오르면 PlayerArmAim.StrengthBoost를 키워 팔이 더 빨리 돈다.
    /// - 띄우기: launchCombo(3)번째 타격부터 맞은 적을 위로 높이 띄운다(Launch). 그 전에는 맞은 방향으로 밀려나기만 한다.
    /// - 공중콤보: 띄운 적이 땅에 닿기 전에 또 때리면 고정 데미지가 5씩 더 붙는다. 몇 번째인지는 맞는 쪽(IHittable.LaunchHits)이 센다.
    /// WeightHitter가 때리기 전에 보너스를 읽고(NextDamageRatio, Launch, AirDamage), 정말 맞으면 Register로 알린다. 계산은 DamageCalculator가 한다.
    /// 찌에 없으면 WeightHitter가 붙인다. Inspector 값을 저장하려면 찌에 직접 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingLine))]
    public class ComboCounter : MonoBehaviour
    {
        [Header("콤보")]
        [Tooltip("맞힌 뒤 이 시간(초) 안에 또 맞혀야 콤보가 이어진다")]
        [SerializeField, Min(0.1f)] private float comboTime = 2f; // 기획 값. 짧을수록 쉬지 않고 때려야 한다
        [Tooltip("콤보가 1 오를 때마다 돌려받는 SP. 두 번째 타격부터. 0 = 회복 없음")]
        [SerializeField, Min(0f)] private float spPerCombo = 5f; // 스킬 하나가 10~20이라 서너 번 이어 치면 스킬을 한 번 더 쓸 수 있다
        [Tooltip("콤보가 1 오를 때마다 데미지 배율에 더하는 값. 0.2 = 20%")]
        [SerializeField, Min(0f)] private float damagePerCombo = 0f; // 데미지가 세지면 낚기 전에 물고기가 죽어서, SP 회복으로 콤보를 유도한다. 처음 기획 값은 0.2
        [Tooltip("콤보로 더할 수 있는 데미지 배율의 최대치. 1 = +100%(두 배)")]
        [SerializeField, Min(0f)] private float maxDamageBonus = 1f; // 속도 배율(최대 200%)과 곱해지므로 끝없이 커지지 않게 막는다. 0.2씩이면 6콤보에서 최대가 된다

        [Header("팔 힘")]
        [Tooltip("콤보가 1 오를 때마다 팔 힘에 더하는 비율. 0.1 = 10%")]
        [SerializeField, Min(0f)] private float strengthPerCombo = 0.1f; // 6콤보에서 최대가 되게
        [Tooltip("콤보로 더할 수 있는 팔 힘의 최대치. 0.5 = 1.5배")]
        [SerializeField, Min(0f)] private float maxStrengthBonus = 0.5f; // 팔 속도로는 약 1.22배. 더 올리면 조준이 달라져 오히려 맞히기 어렵다

        [Header("띄우기")]
        [Tooltip("이 콤보부터 맞은 적을 높이 띄운다. 3 = 세 번째 타격부터, 1 = 언제나")]
        [SerializeField, Min(1)] private int launchCombo = 3; // 두 번 때린 뒤의 마무리처럼 띄워야, 이어서 때린 보상으로 느껴진다
        [Tooltip("띄울 때 위로 날아가는 속도(유닛/초). 클수록 높이 뜬다. 물고기는 무거워서 이 값의 80%(EnemyBase의 Knock Scale)만 받는다")]
        [SerializeField, Min(0f)] private float popSpeed = 14f; // 물고기가 약 2유닛 높이로 0.75초쯤 뜬다. 중력은 바꾸지 않아야 떨어지는 모습이 자연스럽다
        [Tooltip("띄울 때 옆으로 밀려나는 속도에 곱하는 값. 작을수록 가까이에 뜬다. 1 = 원래대로")]
        [SerializeField, Range(0f, 1f)] private float popDrift = 0.5f; // 멀리 날아가 버리면 따라가서 이어 칠 수 없다

        [Header("공중콤보")]
        [Tooltip("띄운 적을 땅에 닿기 전에 또 때릴 때마다 더하는 고정 데미지")]
        [SerializeField, Min(0f)] private float airDamagePerHit = 5f; // 기획 값. 배율을 곱하지 않아서 약하고 빠른 무기일수록 이득이 크다
        [Tooltip("공중콤보로 더할 수 있는 고정 데미지의 최대치")]
        [SerializeField, Min(0f)] private float maxAirDamage = 50f; // 공중에서 10번 이어야 닿는 값이라 평소에는 걸리지 않는다

        [Header("표시")]
        [Tooltip("화면 오른쪽 위에 콤보와 남은 시간을 보여 준다")]
        [SerializeField] private bool showLabel = true; // 언제 끊기는지 보여야 이어 갈 마음이 든다

        private const float SameAttackTime = 0.15f; // 이 시간(초) 안에 이어서 맞은 것은 한 번의 공격으로 본다. 한 대상이 다시 맞기까지의 시간(hitGap 0.2)보다 짧아야 진짜 다음 공격을 놓치지 않는다
        private const int HeatCount = 10; // 연출이 가장 화려해지는 콤보
        private const float PopTime = 0.2f; // 콤보가 오를 때 글자가 커졌다 돌아오는 시간(초)
        private static readonly Color LabelColor = new Color(1f, 0.75f, 0.2f); // 콤보 글자색
        private static readonly Color HotColor = new Color(1f, 0.35f, 0.1f); // 콤보가 높을 때 글자색

        private PlayerArmAim arm; // 팔 힘을 올려 줄 팔. FishingLine이 찾은 것을 쓴다
        private PlayerCharacter character; // SP를 돌려받을 캐릭터(피아, 원양, 부부). 안 붙어 있으면 null
        private float timeLeft; // 콤보가 끊길 때까지 남은 시간(초)
        private float sinceRaise = 100f; // 콤보가 마지막으로 오른 뒤 지난 시간(초)
        private GUIStyle style; // 글자 모양. 매번 새로 만들지 않으려고 보관한다

        public int Count { get; private set; } // 지금 콤보. 0이면 끊긴 상태
        public float Heat => Mathf.InverseLerp(1f, HeatCount, Count); // 콤보가 높은 정도(0~1). 불꽃, 흔들림, 멈칫함이 이만큼 커진다. WeightHitter가 읽는다
        private int NextCount => Count > 0 && sinceRaise < SameAttackTime ? Count : Count + 1; // 지금 맞히면 몇 콤보가 되는지. 같은 공격이면 오르지 않는다
        public float NextDamageRatio => 1f + Bonus(NextCount, damagePerCombo, maxDamageBonus); // 지금 맞히면 데미지에 곱할 값. WeightHitter가 때리기 직전에 읽는다

        #region Start - 팔과 캐릭터 찾기
        /// <summary>
        /// FishingLine이 찾아 둔 팔을 가져오고, 팔이 붙은 플레이어에서 캐릭터를 찾는다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 팔은 FishingLine의 Awake가 끝나야 알 수 있어서 Awake가 아니라 Start에서 찾는다.
        /// </summary>
        private void Start()
        {
            arm = GetComponent<FishingLine>().Arm;
            if (arm != null) character = arm.GetComponent<PlayerCharacter>();
        }
        #endregion

        #region OnDisable - 콤보 지우기
        /// <summary>
        /// 꺼질 때 콤보를 0으로 하고 팔 힘을 되돌린다. Unity가 호출한다.
        /// 이유: 올려 둔 팔 힘은 PlayerArmAim에 남아 있어서, 여기서 되돌리지 않으면 계속 세진 채로 있다.
        /// </summary>
        private void OnDisable() => SetCount(0);
        #endregion

        #region Update - 남은 시간 세기
        /// <summary>
        /// 남은 시간을 줄이고, 다 되면 콤보를 끊는다. Unity가 매 프레임 호출한다.
        /// Time.deltaTime으로 세는 이유: 맞는 순간의 멈칫함(HitFeedback)이나 첫 획득 화면으로 게임이 멈춘 동안에는 때릴 수 없으므로 콤보 시간도 같이 멈춰야 공평하다.
        /// </summary>
        private void Update()
        {
            sinceRaise += Time.deltaTime;
            if (Count == 0) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f) SetCount(0);
        }
        #endregion

        #region Register - 맞힌 것 알리기
        /// <summary>
        /// 콤보를 올리고, 두 번째 타격부터 SP를 돌려주고, 남은 시간을 다시 채운다. WeightHitter의 Hit이 대상을 정말 맞혔을 때만 호출한다.
        /// 한 번 휘둘러 여럿을 맞히거나 충격파가 같이 맞아도 콤보는 1만 오른다(NextCount). 이유: 맞은 수만큼 오르면 적이 뭉친 곳에서 한 번 휘두른 것으로 최대가 되어, 이어서 때릴 이유가 없어진다.
        /// </summary>
        public void Register()
        {
            timeLeft = comboTime;
            int next = NextCount; // 이번 타격까지 센 콤보
            if (next == Count) return;
            sinceRaise = 0f;
            SetCount(next);
            if (Count > 1 && character != null) character.RestoreSP(spPerCombo);
        }
        #endregion

        #region Launch - 띄우는 속도 정하기
        /// <summary>
        /// 지금 맞히면 launchCombo번째 이상이 될 때, 날아갈 속도(velocity)를 위로 높이 뜨게 바꿔서 돌려준다. 아직이면 그대로 돌려준다. WeightHitter의 Hit이 때리기 직전에 호출한다.
        /// 이미 더 빠르게 위로 날아가는 타격이면 그 속도를 지킨다(Max). 이유: 올려친 것이 오히려 낮게 뜨면 안 된다.
        /// 중력을 줄이지 않고 처음 속도만 올리는 이유: 천천히 떨어지면 물속처럼 부자연스럽다.
        /// </summary>
        public Vector2 Launch(Vector2 velocity) => NextCount < launchCombo ? velocity : new Vector2(velocity.x * popDrift, Mathf.Max(velocity.y, popSpeed));
        #endregion

        #region AirDamage - 공중콤보 데미지
        /// <summary>
        /// 땅에 닿기 전까지 이미 launchHits번 맞은 대상을 또 때릴 때 더할 고정 데미지. WeightHitter의 Hit이 호출한다.
        /// 0번이면(땅에 있거나 스스로 뛰어오른 적) 0, 1번이면 5, 2번이면 10이다. 이유: 첫 타격은 띄우는 것이고, 그 다음부터가 공중콤보다.
        /// </summary>
        public float AirDamage(int launchHits) => Mathf.Min(launchHits * airDamagePerHit, maxAirDamage);
        #endregion

        #region Bonus - 콤보 보너스 계산
        /// <summary>
        /// count 콤보일 때의 보너스를 max까지만 구한다. 데미지(NextDamageRatio)와 팔 힘(SetCount)이 같이 쓴다.
        /// 첫 타격을 빼는 이유: 아직 이어서 때린 것이 아니므로 보너스가 없어야 한다.
        /// </summary>
        private static float Bonus(int count, float perCombo, float max) => Mathf.Min(Mathf.Max(0, count - 1) * perCombo, max);
        #endregion

        #region SetCount - 콤보 바꾸기
        /// <summary>
        /// 콤보를 바꾸고 팔 힘을 거기에 맞춘다. Register, Update, OnDisable이 호출한다.
        /// 이유: 콤보가 바뀌는 곳을 하나로 모아야 콤보는 끊겼는데 팔 힘만 남는 일이 없다.
        /// </summary>
        private void SetCount(int value)
        {
            Count = value;
            if (arm != null) arm.StrengthBoost = 1f + Bonus(Count, strengthPerCombo, maxStrengthBonus);
        }
        #endregion

        #region OnGUI - 콤보 표시
        /// <summary>
        /// 2콤보부터 화면 오른쪽 위(골드 아래)에 콤보, 보너스, 남은 시간 막대를 그린다. Unity가 호출한다.
        /// 콤보가 오르는 순간 글자가 커졌다가 돌아온다. 이유: 가만히 있는 숫자는 싸우는 동안 눈에 들어오지 않는다.
        /// 이유: 정식 UI를 만들기 전이라 다른 표시처럼 OnGUI로 그린다. 막대가 줄어드는 것이 보여야 언제까지 때려야 하는지 안다.
        /// </summary>
        private void OnGUI()
        {
            if (!showLabel || Count < 2 || Event.current.type != EventType.Repaint) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold, wordWrap = false };
            float unit = Screen.height / 1080f; // 해상도에 맞춘 배율
            float right = Screen.width - 16f; // 오른쪽 끝
            float pop = 1f + 0.5f * Mathf.Clamp01(1f - sinceRaise / PopTime); // 막 올랐을 때 글자 크기 배율
            Color color = Color.Lerp(LabelColor, HotColor, Heat); // 콤보가 높을수록 붉게
            DrawText($"{Count} 콤보", new Rect(0f, 60f * unit, right, 110f * unit), Mathf.Max(20, Mathf.RoundToInt(56f * unit * pop)), color);
            float ratio = 1f + Bonus(Count, damagePerCombo, maxDamageBonus); // 지금 데미지 배율
            string bonus = (spPerCombo > 0f ? $"SP +{spPerCombo:0.#}" : "") + (ratio > 1f ? $"  데미지 x{ratio:0.0}" : ""); // 켜 둔 보너스만 적는다
            DrawText(bonus, new Rect(0f, 142f * unit, right, 44f * unit), Mathf.Max(12, Mathf.RoundToInt(28f * unit)), color);

            float width = 220f * unit; // 막대의 전체 길이
            float left = width * Mathf.Clamp01(timeLeft / comboTime); // 남은 시간만큼의 길이
            Color before = GUI.color; // 되돌릴 원래 색
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(right - width, 190f * unit, width, 10f * unit), Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(right - left, 190f * unit, left, 10f * unit), Texture2D.whiteTexture);
            GUI.color = before;
        }
        #endregion

        #region DrawText - 그림자 글자 쓰기
        /// <summary>
        /// 검은 그림자를 깔고 글자를 쓴다. OnGUI가 호출한다. 이유: 밝은 하늘 배경에서도 읽혀야 한다.
        /// </summary>
        private void DrawText(string text, Rect rect, int size, Color color)
        {
            style.fontSize = size;
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }
        #endregion
    }
}
