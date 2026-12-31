using Fishwing.Character;
using Fishwing.Data;
using Fishwing.GameFlow;
using Fishwing.Item;
using Fishwing.Player;
using Fishwing.UI;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 콤보의 종류. 이번 타격을 어떻게 이었는지에 따라 정해지고, 콤보 UI에 이름으로 뜬다. ComboCounter.FindKind가 정한다.
    /// </summary>
    public enum ComboKind
    {
        Chain, // 연속 공격: 같은 공격으로 이어서 맞혔다
        Air, // 공중 공격: 띄운 적이 땅에 닿기 전에 또 맞혔다
        Mix, // 믹스 공격: 땅에 있는 적을 바로 앞과 다른 공격(휘두르기, 스킬)으로 맞혔다
    }

    /// <summary>
    /// 콤보를 세고, 이어서 때리면 SP를 돌려주고 팔 힘과 데미지를 올려 주는 기능. 쉬지 않고 이어서 때리도록 유도한다.
    /// - 콤보: 맞힌 뒤 comboTime(2초) 안에 또 맞히면 1씩 오르고, 시간이 지나면 0으로 돌아간다. 버프(SP, 팔 힘, 데미지)는 모두 buffCombo(3)번째 타격부터 붙는다.
    /// - 종류(ComboKind): 연속 공격, 공중 공격, 믹스 공격. 공중 공격이 가장 우선이다. 다른 공격으로 바꿔 가며 이으면 SP를 더 많이 받는다.
    /// - SP 회복: 콤보가 오를 때마다 SP를 돌려준다(PlayerCharacter.RestoreSP). 스킬을 또 쓸 수 있어서 스킬과 휘두르기가 끊기지 않고 이어진다.
    /// - 데미지: 콤보가 오를 때마다 데미지 배율에 damagePerCombo를 더한다. 0이면 올리지 않는다.
    /// - 팔 힘: 콤보가 오르면 PlayerArmAim.StrengthBoost를 키워 팔이 더 빨리 돈다.
    /// - 띄우기: launchCombo(3)번째 타격부터 맞은 적을 위로 높이 띄운다(Launch). 그 전에는 맞은 방향으로 밀려나기만 한다.
    /// - 공중콤보: 띄운 적이 땅에 닿기 전에 또 때리면 고정 데미지가 5씩 더 붙는다. 몇 번째인지는 맞는 쪽(IHittable.LaunchHits)이 센다.
    /// WeightHitter가 때리기 전에 보너스를 읽고(NextDamageRatio, Launch, AirDamage), 정말 맞으면 Register로 알린다. 계산은 DamageCalculator가 한다.
    /// 콤보 UI는 ComboHud가 그린다. 여기서는 콤보가 오르고, 시간이 흐르고, 끊긴 것만 알린다.
    /// 찌에 없으면 WeightHitter가 붙인다. Inspector 값을 저장하려면 찌에 직접 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingLine))]
    public class ComboCounter : MonoBehaviour
    {
        [Header("콤보")]
        [Tooltip("맞힌 뒤 이 시간(초) 안에 또 맞혀야 콤보가 이어진다")]
        [SerializeField, Min(0.1f)] private float comboTime = 2f; // 기획 값. 짧을수록 쉬지 않고 때려야 한다
        [Tooltip("이 콤보부터 버프(SP 회복, 팔 힘, 데미지 배율, 공중 데미지)를 준다. 1 = 첫 타격부터")]
        [SerializeField, Min(1)] private int buffCombo = 3; // 첫 타격부터 주면 이어 치지 않아도 보상을 받아 너무 쉽다
        [Tooltip("같은 공격으로 콤보가 1 오를 때마다 돌려받는 SP. 0 = 회복 없음")]
        [SerializeField, Min(0f)] private float spPerCombo = 2.5f; // 5였을 때는 SP가 거의 닳지 않아 스킬을 끝없이 쓸 수 있었다
        [Tooltip("바로 앞과 다른 공격으로 이었을 때 대신 돌려받는 SP. 공중 공격이어도 공격을 바꿨으면 이만큼 받는다")]
        [SerializeField, Min(0f)] private float spPerMix = 5f; // 같은 공격만 되풀이하는 것보다 휘두르기와 스킬을 섞는 쪽이 이득이 되게 두 배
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
        [Tooltip("콤보 UI를 보여 준다. 자리와 움직임은 ComboHud에서 바꾼다")]
        [SerializeField] private bool showLabel = true; // 언제 끊기는지 보여야 이어 갈 마음이 든다
        [Tooltip("이 콤보에서 연출이 가장 화려해진다. 콤보 UI의 폭죽과 때릴 때의 불꽃, 흔들림이 여기까지 점점 커진다. 글자색과 물은 ComboHud에서 따로 정한다")]
        [SerializeField, Min(2)] private int heatCount = 10; // 물고기 한 마리를 잡는 동안 닿을 만하면서도 바로 끝나지 않게

        private const float SameAttackTime = 0.15f; // 이 시간(초) 안에 이어서 맞은 것은 한 번의 공격으로 본다. 한 대상이 다시 맞기까지의 시간(hitGap 0.2)보다 짧아야 진짜 다음 공격을 놓치지 않는다
        private const float SkillMemory = 0.3f; // 스킬이 끝난 뒤에도 이 시간(초) 동안은 그 스킬로 때린 것으로 본다. 남은 힘으로 스친 것까지 휘두르기로 치면 스킬 하나로 저절로 믹스 공격이 된다
        private static readonly string[] KindNames = { "연속 공격", "공중 공격", "믹스 공격" }; // 화면에 띄울 콤보 명. ComboKind 순서와 같다
        private static readonly Color[] KindColors = { new Color(0.45f, 0.14f, 0.6f), new Color(0.05f, 0.42f, 0.85f), new Color(0.88f, 0.3f, 0f) }; // 콤보 명의 색(보라, 파랑, 주황). 읽지 않아도 종류가 구분되고, 흰 외곽선 안에서 읽히게 진한 색으로

        private PlayerArmAim arm; // 팔 힘을 올려 줄 팔. FishingLine이 찾은 것을 쓴다
        private PlayerCharacter character; // SP를 돌려받을 캐릭터(피아, 원양, 부부). 안 붙어 있으면 null
        private float timeLeft; // 콤보가 끊길 때까지 남은 시간(초)
        private float sinceRaise = 100f; // 콤보가 마지막으로 오른 뒤 지난 시간(초)
        private float sinceSkill = 100f; // 마지막으로 스킬을 쓰고 있던 때부터 지난 시간(초)
        private MaceSkillSlots slots; // 지금 쓰는 스킬을 읽는 곳. 안 붙어 있으면 null이고 모든 공격을 휘두르기로 본다
        private MaceSkill lastSkill; // 마지막으로 쓴 스킬
        private MaceSkill lastAttack; // 바로 앞 타격의 공격. null이면 휘두르기. 이번 공격과 다르면 믹스 공격이다
        private FishingCatch fishing; // 낚시 중인지 읽는 곳. 안 붙어 있으면 null이고 시간이 멈추지 않는다
        private ComboHud hud; // 콤보 UI. showLabel이 꺼져 있으면 null

        public int Count { get; private set; } // 지금 콤보. 0이면 끊긴 상태
        public float Heat => Mathf.InverseLerp(1f, heatCount, Count); // 콤보가 높은 정도(0~1). 불꽃, 흔들림, 멈칫함이 이만큼 커진다. WeightHitter가 읽고, 콤보 UI에도 넘긴다
        private float ComboTime => comboTime + ItemBag.Bonus(ItemStat.Combo); // 콤보가 이어지는 시간(초). 상점에서 산 아이템만큼 길어진다
        private MaceSkill Attack => sinceSkill < SkillMemory ? lastSkill : null; // 지금 하고 있는 공격. null이면 휘두르기
        private int NextCount => Count > 0 && sinceRaise < SameAttackTime ? Count : Count + 1; // 지금 맞히면 몇 콤보가 되는지. 같은 공격이면 오르지 않는다
        public float NextDamageRatio => 1f + Bonus(NextCount, damagePerCombo, maxDamageBonus); // 지금 맞히면 데미지에 곱할 값. WeightHitter가 때리기 직전에 읽는다

        #region Start - 팔, 캐릭터, 스킬 칸, 낚시, 콤보 UI 찾기
        /// <summary>
        /// FishingLine이 찾아 둔 팔을 가져오고, 팔이 붙은 플레이어에서 캐릭터를 찾는다. 스킬 칸, 낚시, 콤보 UI도 준비한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 팔은 FishingLine의 Awake가 끝나야 알 수 있어서 Awake가 아니라 Start에서 찾는다.
        /// </summary>
        private void Start()
        {
            arm = GetComponent<FishingLine>().Arm;
            if (arm != null) character = arm.GetComponent<PlayerCharacter>();
            slots = GetComponent<MaceSkillSlots>();
            fishing = GetComponent<FishingCatch>();
            if (showLabel) hud = ComboHud.Find();
        }
        #endregion

        #region OnDisable - 콤보 지우기
        /// <summary>
        /// 꺼질 때 콤보를 0으로 하고 팔 힘을 되돌린다. Unity가 호출한다.
        /// 이유: 올려 둔 팔 힘은 PlayerArmAim에 남아 있어서, 여기서 되돌리지 않으면 계속 세진 채로 있다.
        /// </summary>
        private void OnDisable() => SetCount(0);
        #endregion

        #region Update - 남은 시간과 스킬 세기
        /// <summary>
        /// 지금 쓰는 스킬을 기억하고, 남은 시간을 줄여 콤보 UI에 알리고, 다 되면 콤보를 끊는다. Unity가 매 프레임 호출한다.
        /// Time.deltaTime으로 세는 이유: 맞는 순간의 멈칫함(HitFeedback)이나 첫 획득 화면으로 게임이 멈춘 동안에는 때릴 수 없으므로 콤보 시간도 같이 멈춰야 공평하다.
        /// 낚시 힘겨루기(QTE) 중에도 멈춘다. 이유: 힘겨루기가 콤보 시간만큼 길어서, 멈추지 않으면 낚을 때마다 콤보가 끊긴다.
        /// </summary>
        private void Update()
        {
            sinceRaise += Time.deltaTime;
            sinceSkill += Time.deltaTime;
            if (slots != null && slots.Current != null)
            {
                lastSkill = slots.Current;
                sinceSkill = 0f;
            }
            if (Count == 0) return;
            bool paused = fishing != null && fishing.IsFighting; // 낚시 중이라 시간이 멈췄는지
            if (!paused) timeLeft -= Time.deltaTime;
            if (hud != null) hud.SetTime(timeLeft / ComboTime, paused);
            if (timeLeft <= 0f) SetCount(0);
        }
        #endregion

        #region Register - 맞힌 것 알리기
        /// <summary>
        /// 콤보를 올리고, 종류를 정해 SP를 돌려주고, 남은 시간을 다시 채운 뒤 콤보 UI에 알린다. WeightHitter의 Hit이 대상을 정말 맞혔을 때만 호출한다.
        /// airHits는 때리기 전에 대상이 공중에서 맞은 횟수다. 0보다 크면 공중콤보다.
        /// 한 번 휘둘러 여럿을 맞히거나 충격파가 같이 맞아도 콤보는 1만 오른다(NextCount). 이유: 맞은 수만큼 오르면 적이 뭉친 곳에서 한 번 휘두른 것으로 최대가 되어, 이어서 때릴 이유가 없어진다.
        /// </summary>
        public void Register(int airHits)
        {
            timeLeft = ComboTime;
            int next = NextCount; // 이번 타격까지 센 콤보
            if (next == Count) return;
            bool mixed = Count > 0 && Attack != lastAttack; // 바로 앞과 다른 공격으로 이었는지
            ComboKind kind = FindKind(airHits, mixed); // 이번 콤보의 종류
            lastAttack = Attack;
            sinceRaise = 0f;
            SetCount(next);
            RunRecord.AddCombo(Count); // 콤보 미션이 가장 높은 값을 읽는다
            float sp = next < buffCombo ? 0f : mixed ? spPerMix : spPerCombo; // 이번에 돌려받을 SP. 아직 buffCombo 전이면 0이다. 종류가 아니라 공격을 바꿨는지로 정해서, 공중에서 섞어도 손해가 없다
            if (character != null) character.RestoreSP(sp);
            if (hud != null) hud.Show(Count, KindNames[(int)kind], KindColors[(int)kind], BuffText(sp, airHits), Heat);
        }
        #endregion

        #region FindKind - 콤보 종류 정하기
        /// <summary>
        /// 이번 타격이 연속, 공중, 믹스 공격 중 무엇인지 정한다. Register가 콤보를 올리기 전에 호출한다.
        /// 공중을 먼저 보는 이유: 띄운 적을 떨어지기 전에 또 맞히는 것이 공격을 바꾸는 것보다 어려워서, 해냈을 때 이름으로 알아줘야 한다.
        /// </summary>
        private static ComboKind FindKind(int airHits, bool mixed)
        {
            if (airHits > 0) return ComboKind.Air;
            return mixed ? ComboKind.Mix : ComboKind.Chain;
        }
        #endregion

        #region BuffText - 버프 내용 쓰기
        /// <summary>
        /// 이번 타격으로 받은 것을 한 줄로 쓴다. 예: "+5 SP  팔 힘 +30%  데미지 +5". Register가 콤보 UI에 넘길 때 호출한다.
        /// 0인 것은 빼는 이유: 받지 않은 버프까지 적으면 무엇을 받았는지 한눈에 안 들어온다. buffCombo 전에는 모두 0이라 빈 줄이다.
        /// </summary>
        private string BuffText(float sp, int airHits)
        {
            string text = character != null && sp > 0f ? $"+{sp:0.#} SP" : ""; // 앞에서부터 이어 붙일 글자
            float strength = Bonus(Count, strengthPerCombo, maxStrengthBonus); // 팔 힘 보너스
            if (strength > 0f) text += $"  팔 힘 +{strength * 100f:0}%";
            if (AirDamage(airHits) > 0f) text += $"  데미지 +{AirDamage(airHits):0.#}";
            float damage = Bonus(Count, damagePerCombo, maxDamageBonus); // 콤보 데미지 배율 보너스. 기본은 꺼져 있다
            if (damage > 0f) text += $"  데미지 x{1f + damage:0.0}";
            return text.Trim();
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
        /// 0번이면(땅에 있거나 스스로 뛰어오른 적) 0, 1번이면 5, 2번이면 10이다. 이유: 첫 타격은 띄우는 것이고, 그 다음부터가 공중콤보다. 콤보가 buffCombo보다 낮으면 언제나 0이다.
        /// </summary>
        public float AirDamage(int launchHits) => NextCount < buffCombo ? 0f : Mathf.Min(launchHits * airDamagePerHit, maxAirDamage);
        #endregion

        #region Bonus - 콤보 보너스 계산
        /// <summary>
        /// count 콤보일 때의 보너스를 max까지만 구한다. 데미지(NextDamageRatio)와 팔 힘(SetCount)이 같이 쓴다.
        /// buffCombo부터 한 단계씩 세는 이유: 3콤보에서 갑자기 세 단계가 한꺼번에 붙지 않고 +10%부터 시작한다.
        /// </summary>
        private float Bonus(int count, float perCombo, float max) => Mathf.Min(Mathf.Max(0, count - buffCombo + 1) * perCombo, max);
        #endregion

        #region SetCount - 콤보 바꾸기
        /// <summary>
        /// 콤보를 바꾸고 팔 힘을 거기에 맞춘다. 0이 되면 콤보 UI의 요소를 튀겨 없앤다. Register, Update, OnDisable이 호출한다.
        /// 이유: 콤보가 바뀌는 곳을 하나로 모아야 콤보는 끊겼는데 팔 힘이나 UI만 남는 일이 없다.
        /// </summary>
        private void SetCount(int value)
        {
            Count = value;
            if (arm != null) arm.StrengthBoost = 1f + Bonus(Count, strengthPerCombo, maxStrengthBonus);
            if (Count == 0 && hud != null) hud.Break();
        }
        #endregion
    }
}
