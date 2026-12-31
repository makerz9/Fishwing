using System.Collections;
using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.Economy;
using Fishwing.GameFlow;
using Fishwing.Item;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fishwing.Character
{
    /// <summary>
    /// 플레이어 캐릭터의 공용 부모. 피아, 원양, 부부가 상속받는다.
    /// 지금까지 만든 이동(PlayerController2D), 휘두르기(PlayerArmAim), 피격(PlayerHurt)을 모든 캐릭터가 같이 쓰게 묶는다.
    /// 그 코드를 여기로 옮기지 않고 컴포넌트째 쓰는 이유: 맞춰 둔 조작감과 씬에 저장된 Inspector 값이 그대로 남는다.
    /// 달리기는 스킬(RunSkill)이라 스킬 칸에 넣었을 때만, 그 칸의 키로 달린다(UpdateRun). 마을에서도 전투와 똑같다.
    /// 캐릭터의 기본 스킬(PlayerData의 Start Skills)은 Awake가 스킬 칸(SkillLoadout)에 넣는다.
    /// SP(스테미나)도 여기서 관리한다. 달리기와 다른 스킬(MaceSkillSlots)이 쓰고, 안 쓴 지 spRegenDelay초가 지나면 다시 찬다.
    /// 체력이 0이 되면 조작을 멈추고 화면을 어둡게 한 뒤 게임오버 씬을 연다. 이번 판의 기록은 RunRecord에 적어 게임오버 화면(GameOverScreen)으로 넘긴다.
    /// 스탯은 PlayerStats 칸의 데이터에서 읽는다. 칸이 비어 있으면 아래 default 값을 쓴다. 상점에서 산 아이템(ItemBag)이 있으면 그만큼 더한다.
    /// </summary>
    [RequireComponent(typeof(PlayerController2D), typeof(PlayerArmAim), typeof(PlayerHurt))]
    [RequireComponent(typeof(PlayerStats), typeof(PlayerInputReader))]
    public abstract class PlayerCharacter : CharacterBase, IAttackable
    {
        [Tooltip("PlayerStats 칸이 비어 있을 때 쓰는 최대 체력")]
        [SerializeField, Min(1f)] private float defaultMaxHP = 100f; // 데이터 없이 시험할 때도 시작하자마자 쓰러지지 않게
        [Tooltip("PlayerStats 칸이 비어 있을 때 쓰는 최대 SP")]
        [SerializeField, Min(1f)] private float defaultMaxSP = 100f; // 데이터 없이 시험할 때도 달리고 스킬을 쓸 수 있게
        [Tooltip("PlayerStats 칸이 비어 있을 때 1초에 회복하는 SP")]
        [SerializeField, Min(0f)] private float defaultSpRegen = 10f; // PlayerData의 기본값과 같다
        [Tooltip("SP를 마지막으로 쓴 뒤 다시 차기 시작할 때까지 시간(초)")]
        [SerializeField, Min(0f)] private float spRegenDelay = 1f; // 바로 차면 쉬지 않고 계속 쓸 수 있어서 SP가 의미 없어진다
        [Tooltip("보호막 아이템이 있을 때, 마지막으로 맞은 뒤 보호막이 생기기까지 시간(초)")]
        [SerializeField, Min(0f)] private float shieldDelay = 3f; // 표의 설명에 적은 3초. 여러 개를 모아도 시간은 그대로고 양만 늘어난다
        [Tooltip("F 키로 상호작용할 수 있는 거리(유닛)")]
        [SerializeField, Min(0f)] private float interactRadius = 1.5f; // 바로 옆에 붙지 않아도 말을 걸 수 있게

        [Header("물에 빠졌을 때")]
        [Tooltip("잃는 체력. 최대 체력의 비율이다(0.2 = 20%)")]
        [SerializeField, Range(0f, 1f)] private float fallDamageRatio = 0.2f; // 비율이라 체력이 다른 캐릭터도 똑같이 다섯 번 빠지면 쓰러진다

        [Header("쓰러졌을 때")]
        [Tooltip("쓰러지면 여는 씬 이름. 빌드 목록(Scenes In Build)에 들어 있어야 열린다")]
        [SerializeField] private string gameOverScene = "GameOver"; // 이번 판의 기록을 보여 주는 화면
        [Tooltip("쓰러진 뒤 게임오버 화면이 나오기까지 시간(초). 이 동안 화면이 어두워진다")]
        [SerializeField, Min(0f)] private float gameOverDelay = 1.5f; // 바로 넘어가면 무엇에 맞았는지 볼 틈이 없다

        private const float DeniedFlashTime = 0.3f; // SP가 모자랄 때 막대가 빨갛게 보이는 시간(초)
        private const float TestDamage = 10f; // Inspector 메뉴로 맞아 볼 때의 데미지

        private PlayerStats stats; // 캐릭터 데이터를 넣는 칸
        private PlayerHurt hurt; // 밀려남, 깜빡임, 무적 시간을 맡는 곳
        private PlayerInputReader input; // F 키 알림과 달리기를 넣은 칸의 키를 받는 곳
        private MaceSkillSlots skills; // 찌에 달린 스킬 칸. UseSkills가 넣는다. 찌가 없는 씬이면 null이고, 그러면 달리지 못한다
        private float sinceSpent; // SP를 마지막으로 쓴 뒤 지난 시간(초)
        private float sinceHurt; // 마지막으로 맞은 뒤 지난 시간(초). shieldDelay를 넘으면 보호막이 찬다
        private float deniedLeft; // SP 막대를 빨갛게 보일 남은 시간(초)
        private bool exhausted; // 달리다 SP가 바닥났는지. 달리기 키를 뗄 때까지 다시 달리지 못한다
        private float fade; // 쓰러진 뒤 화면이 어두워진 정도(0~1)
        private ContactFilter2D interactFilter; // 상호작용 대상을 찾는 조건
        private readonly Collider2D[] near = new Collider2D[16]; // 주변 검사 결과 재사용 배열

        protected PlayerController2D Movement { get; private set; } // 이동과 점프. 자식이 캐릭터 능력을 만들 때도 쓴다
        protected PlayerArmAim Arm { get; private set; } // 휘두르는 팔. 자식이 캐릭터 능력을 만들 때 쓴다
        public Wallet Wallet { get; private set; } // 골드 지갑. 적이 보상을 넣고 상점이 꺼내 쓴다
        protected PlayerData Data => PlayerStats.Read(stats); // 지금 캐릭터 데이터. 없으면 null

        public abstract string DisplayName { get; } // 화면에 보여 줄 한글 이름. 게임오버 화면에 나온다
        protected abstract int DataId { get; } // 이 캐릭터의 표 번호(1000번대). 다른 캐릭터의 데이터를 넣었는지 확인하는 용도

        // 아래 능력치는 모두 "표의 값 + 상점에서 산 아이템(ItemBag)"다. 읽을 때마다 더하므로 사자마자 바뀐다
        public override float MaxHP => (Data != null ? Data.MaxHP : defaultMaxHP) + ItemBag.Bonus(ItemStat.MaxHP);
        protected override float HpRegen => Data != null ? Data.HpRegen : 0f;
        public float MaxShield => ItemBag.Bonus(ItemStat.Shield); // 보호막의 최대치. 아이템이 없으면 0이고, 있으면 GameHud가 체력 막대에 이어 붙인다
        public float Shield { get; private set; } // 지금 보호막. 체력보다 먼저 깎인다
        public bool IsSafe { get; set; } // 켜면 맞아도, 물에 빠져도 다치지 않는다. 해역을 깬 뒤 화면이 뜰 때까지 MissionTracker가 켠다
        public float CurrentSP { get; private set; } // 지금 SP. TrySpendSP와 달리기로만 줄어든다
        public bool SpDenied => deniedLeft > 0f; // 방금 SP가 모자라 스킬이 나가지 않았는지. GameHud가 SP 막대를 빨갛게 할 때 읽는다
        public Sprite Portrait => Data != null ? Data.Portrait : null; // 초상화. 없으면 null이고 GameHud가 이름을 대신 보여 준다
        public float MaxSP => (Data != null ? Data.MaxSP : defaultMaxSP) + ItemBag.Bonus(ItemStat.MaxSP);
        private float SpRegen => (Data != null ? Data.SpRegen : defaultSpRegen) + ItemBag.Bonus(ItemStat.SpRegen);
        public float AttackPower => (Data != null ? Data.AttackPower : 0f) + ItemBag.Bonus(ItemStat.AttackPower); // 0이면 무기 데미지만 들어간다

        #region Awake - 공용 컴포넌트 찾기
        /// <summary>
        /// 공용 컴포넌트를 찾고, 넣은 데이터가 이 캐릭터의 것인지 확인한 뒤 기본 스킬, 체력, SP를 채우고, 새 판의 기록을 시작한다. Unity가 시작할 때 한 번 호출한다.
        /// base.Awake()를 마지막에 부르는 이유: stats를 찾은 뒤라야 데이터의 최대 체력으로 채울 수 있다.
        /// </summary>
        protected override void Awake()
        {
            stats = GetComponent<PlayerStats>();
            hurt = GetComponent<PlayerHurt>();
            input = GetComponent<PlayerInputReader>();
            Movement = GetComponent<PlayerController2D>();
            Arm = GetComponent<PlayerArmAim>();
            Wallet = GetComponent<Wallet>();
            if (Wallet == null) Wallet = gameObject.AddComponent<Wallet>(); // 지갑을 붙이지 않은 예전 씬에서도 골드를 벌 수 있게
            if (GetComponent<FishSeller>() == null) gameObject.AddComponent<FishSeller>(); // 씬에 안 붙였어도 C로 팔 수 있게. 값을 저장하려면 직접 붙인다
            interactFilter = new ContactFilter2D { useTriggers = true }; // 상점처럼 통과할 수 있는 대상은 트리거로 만든다

            if (Data != null && Data.Id != DataId)
                Debug.LogWarning($"{GetType().Name}(id {DataId})에 다른 캐릭터의 데이터가 들어 있습니다: {Data.DisplayName}(id {Data.Id})", this);
            if (Data != null) SkillLoadout.Begin(Data.StartSkills); // 이미 스킬이 정해졌으면(마을에서 고른 뒤 전투로 왔을 때) 바뀌지 않는다
            CurrentSP = MaxSP;
            RunRecord.Begin(DisplayName);
            Damaged += RunRecord.AddDamageTaken; // 자기 자신의 이벤트라 같이 사라지므로 연결을 풀지 않아도 된다
            base.Awake();
            GameHud.Open(this); // 씬에 UI를 넣지 않아도 화면 UI와 메뉴가 나오게
        }
        #endregion

        #region Update - 회복과 달리기
        /// <summary>
        /// 체력 회복(CharacterBase)에 더해 달리기, SP 회복, 보호막을 처리한다. Unity가 매 프레임 호출한다.
        /// 이유: 달리기를 먼저 해야 이번 프레임에 SP를 썼는지 알고 회복할지 정할 수 있다.
        /// </summary>
        protected override void Update()
        {
            base.Update();
            deniedLeft -= Time.deltaTime;
            UpdateRun(Time.deltaTime);
            RegenSP(Time.deltaTime);
            sinceHurt += Time.deltaTime;
            if (sinceHurt >= shieldDelay) Shield = MaxShield;
        }
        #endregion

        #region Reduce / OnHurt - 아이템으로 막고 회복하기
        /// <summary>
        /// 피해 감소만큼 뺀 뒤 보호막으로 막고, 남은 데미지를 돌려준다. 보호막을 기다리는 시간도 처음부터 다시 센다. CharacterBase.TakeDamage가 체력을 깎기 전에 호출한다.
        /// 피해 감소를 먼저 빼는 이유: 보호막이 줄어든 피해만 막으면 되어서, 두 아이템을 같이 모을수록 이득이 된다.
        /// 아무리 줄여도 1은 남기는 이유: 피해 감소를 많이 모으면 어떤 공격에도 다치지 않게 된다.
        /// </summary>
        protected override float Reduce(float damage)
        {
            sinceHurt = 0f;
            damage = Mathf.Max(Mathf.Min(1f, damage), damage - ItemBag.Bonus(ItemStat.DamageReduce));
            float blocked = Mathf.Min(Shield, damage); // 보호막이 막은 양
            Shield -= blocked;
            return damage - blocked;
        }

        /// <summary>
        /// 맞고 살아남으면 아이템만큼 체력을 회복한다. 보호막이 다 막았어도 맞은 것으로 본다. CharacterBase.TakeDamage가 호출한다.
        /// </summary>
        protected override void OnHurt() => Heal(ItemBag.Bonus(ItemStat.HealOnHurt));
        #endregion

        #region UseSkills - 찌의 스킬 칸 받기
        /// <summary>
        /// 달리기를 찾을 스킬 칸을 받는다. 찌의 MaceSkillSlots.Start가 호출한다.
        /// 씬 이름을 확인하지 않고 받는 쪽으로 만든 이유: 찌가 있는 씬에서만 스킬이 된다는 규칙 하나로 끝나서, 실내 씬이 늘어도 고칠 것이 없다.
        /// </summary>
        public void UseSkills(MaceSkillSlots slots) => skills = slots;
        #endregion

        #region UpdateRun - 달리기
        /// <summary>
        /// 달리기 스킬을 넣은 칸의 키를 누른 채 움직이면 SP를 쓰며 달린다. 속도는 PlayerController2D가 Running을 보고 바꾼다. Update가 호출한다.
        /// 멈춰 서서 키만 누르면 SP를 쓰지 않는다.
        /// exhausted가 필요한 이유: 없으면 키를 누르고 있는 동안 SP가 조금 찰 때마다 한순간씩 달려서 덜컥거린다.
        /// </summary>
        private void UpdateRun(float dt)
        {
            MaceSkill run = HeldRunSkill(); // 지금 누르고 있는 달리기 스킬. 없으면 null
            if (run == null) exhausted = false;
            bool running = run != null && !exhausted && CurrentSP > 0f && Mathf.Abs(input.MoveX) > 0.01f;
            Movement.Running = running;
            if (!running) return;
            SpendSP(run.SpCost * dt); // 꾹 누르는 스킬의 SpCost는 1초에 쓰는 양이다
            if (CurrentSP <= 0f) exhausted = true;
        }

        /// <summary>
        /// 네 칸 중 달리기(IsHeld인 스킬)가 들어 있고 그 칸의 키를 누르고 있으면 그 스킬을, 아니면 null을 돌려준다. UpdateRun이 매 프레임 호출한다.
        /// 받은 스킬 칸이 없으면(찌가 없는 씬) 늘 null이다.
        /// </summary>
        private MaceSkill HeldRunSkill()
        {
            if (skills == null) return null;
            for (int slot = 0; slot < SkillLoadout.KeyNames.Length; slot++)
            {
                MaceSkill skill = skills.SkillAt(slot); // 이 칸에 넣은 스킬
                if (skill != null && skill.IsHeld && input.SkillHeld(slot)) return skill;
            }
            return null;
        }
        #endregion

        #region RegenSP - SP 회복
        /// <summary>
        /// SP를 안 쓴 지 spRegenDelay초가 지났으면 조금씩 채운다. Update가 호출한다.
        /// 이유: Mathf.Min으로 최대치를 막으므로 플레이 중에 최대 SP가 작은 캐릭터로 바꿔도 맞춰진다.
        /// </summary>
        private void RegenSP(float dt)
        {
            float amount = sinceSpent >= spRegenDelay ? SpRegen * dt : 0f; // 이번 프레임에 찰 양
            sinceSpent += dt;
            CurrentSP = Mathf.Min(MaxSP, CurrentSP + amount);
        }
        #endregion

        #region TrySpendSP - 스킬에 SP 쓰기
        /// <summary>
        /// SP가 amount 이상 있으면 쓰고 true, 모자라면 쓰지 않고 false를 돌려준다. MaceSkillSlots가 스킬을 시작할 때 호출한다.
        /// 이유: 확인과 쓰기를 한 함수에서 해야, 부르는 쪽이 확인을 빠뜨려 SP가 음수가 되는 일이 없다.
        /// </summary>
        public bool TrySpendSP(float amount)
        {
            if (CurrentSP < amount)
            {
                deniedLeft = DeniedFlashTime;
                return false;
            }
            if (amount > 0f) SpendSP(amount); // 공짜 스킬이 회복을 멈추지 않게
            return true;
        }
        #endregion

        #region RestoreSP - SP 돌려받기
        /// <summary>
        /// SP를 amount만큼 바로 채운다. 최대치는 넘지 않는다. 콤보를 이었을 때 ComboCounter가 호출한다.
        /// 회복을 기다리는 시간(sinceSpent)은 건드리지 않는다. 이유: 저절로 차는 것과 별개인 보상이라, 맞혔다고 저절로 차기까지 빨라지면 안 된다.
        /// </summary>
        public void RestoreSP(float amount) => CurrentSP = Mathf.Min(MaxSP, CurrentSP + amount);
        #endregion

        #region SpendSP - SP 줄이기
        /// <summary>
        /// SP를 줄이고 회복을 기다리는 시간을 처음부터 다시 센다. 달리기와 TrySpendSP가 호출한다.
        /// 이유: SP를 쓰는 곳이 모두 여기를 지나야 "마지막으로 쓴 때"가 틀리지 않는다.
        /// </summary>
        private void SpendSP(float amount)
        {
            CurrentSP = Mathf.Max(0f, CurrentSP - amount);
            sinceSpent = 0f;
        }
        #endregion

        #region OnFellOut - 물에 빠져 체력 잃기
        /// <summary>
        /// 최대 체력의 fallDamageRatio만큼 잃고, 깜빡이며 잠깐 무적이 된다. PlayerController2D.FellOut에서 호출된다. 튀어오르는 움직임은 PlayerController2D가 이미 했다.
        /// 이동 코드에서 직접 깎지 않고 이벤트로 받는 이유: 이동은 체력을 모르게 두어야 체력이 없는 곳에서도 그대로 쓸 수 있다.
        /// DamageSource를 넘기는 이유: 이 피해로 쓰러지면 게임오버 화면의 죽은 이유에 나온다.
        /// </summary>
        private void OnFellOut()
        {
            if (IsSafe) return;
            RunRecord.AddFall(); // 물에 안 빠지기 미션이 센다. 체력을 잃기 전에 적어야 이 피해로 쓰러져도 기록에 남는다
            if (LoseHP(MaxHP * fallDamageRatio, new DamageSource("바다", "물에 빠졌습니다", null, false))) hurt.ShowHurt();
        }
        #endregion

        #region OnEnable - 알림 구독
        /// <summary>
        /// 상호작용 입력을 받기 시작한다. PlayerInputReader.InteractPressed에 OnInteract를, 물에 빠진 알림(PlayerController2D.FellOut)에 OnFellOut을 연결한다.
        /// </summary>
        protected virtual void OnEnable()
        {
            input.InteractPressed += OnInteract;
            Movement.FellOut += OnFellOut;
        }
        #endregion

        #region OnDisable - 알림 구독 해제
        /// <summary>
        /// 꺼질 때 연결을 풀고 달리기를 멈춘다. 이유: OnEnable과 짝을 맞춰야 껐다 켤 때 한 번 눌러 두 번 실행되지 않는다.
        /// </summary>
        protected virtual void OnDisable()
        {
            input.InteractPressed -= OnInteract;
            Movement.FellOut -= OnFellOut;
            Movement.Running = false; // 켜진 채 남으면 SP를 쓰지 않고 계속 달린다
        }
        #endregion

        #region TryReact - 맞는 반응
        /// <summary>
        /// 밀려나고 깜빡인다. 무적 시간이거나 해역을 깬 뒤(IsSafe)면 false. CharacterBase.TakeDamage가 호출한다.
        /// 이유: 이미 있는 PlayerHurt에 맡겨야 무적 시간이 한 곳에서만 관리된다.
        /// </summary>
        protected override bool TryReact(Vector2 knock) => !IsSafe && hurt.TryHurt(knock);
        #endregion

        #region OnDied - 게임오버 시작
        /// <summary>
        /// 죽은 이유를 기록하고, 조작을 멈춘 뒤 게임오버 화면으로 넘어가기 시작한다. CharacterBase가 체력이 0일 때 호출한다.
        /// 입력과 팔만 끄고 이동(PlayerController2D)은 켜 두는 이유: 이동까지 끄면 맞고 날아가던 몸이 공중에 멈춘다.
        /// 게임오버 씬이 빌드 목록에 없으면 경고를 남기고 예전처럼 시작 위치에서 다시 일어난다. 이유: 그러지 않으면 어두운 화면에 갇힌다.
        /// </summary>
        protected override void OnDied()
        {
            RunRecord.End(LastSource, LastDamage);
            if (!Application.CanStreamedLevelBeLoaded(gameOverScene))
            {
                Debug.LogWarning($"'{gameOverScene}' 씬이 빌드 목록에 없어 게임오버 화면을 열 수 없습니다. File > Build Profiles의 Scene List에 넣어 주세요.", this);
                Movement.Respawn();
                Revive();
                CurrentSP = MaxSP;
                RunRecord.Begin(DisplayName);
                return;
            }
            input.enabled = false;
            Arm.enabled = false; // 입력을 끄면 마우스 위치가 (0, 0)이 되어, 팔이 화면 구석으로 홱 돌아간다
            StartCoroutine(OpenGameOver());
        }
        #endregion

        #region OpenGameOver - 어두워진 뒤 게임오버 씬 열기
        /// <summary>
        /// gameOverDelay초 동안 화면을 어둡게 한 뒤 게임오버 씬을 연다. OnDied가 시작한다. 어두운 막은 OnGUI가 fade를 보고 그린다.
        /// 코루틴을 쓴 이유: "조금씩 어두워지다가, 다 되면 씬 열기"를 위에서 아래로 순서대로 적을 수 있다.
        /// unscaled 시간인 이유: 맞는 순간 HitFeedback이 시간을 멈추고, 나중에 일시정지가 생겨도 여기서 멈추지 않게 한다.
        /// </summary>
        private IEnumerator OpenGameOver()
        {
            while (fade < 1f)
            {
                yield return null; // 다음 프레임까지 기다린다
                fade = gameOverDelay > 0f ? Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / gameOverDelay) : 1f;
            }
            SceneManager.LoadScene(gameOverScene);
        }
        #endregion

        #region OnInteract - 가까운 대상과 상호작용
        /// <summary>
        /// 가장 가까운 대상의 Interact를 부른다. F를 누르면 호출된다.
        /// 물고기 놓기(FishingCatch)도 F를 쓴다. 대상이 있으면 그쪽은 물고기를 놓지 않는다.
        /// </summary>
        private void OnInteract()
        {
            IInteractable target = FindInteractTarget(); // 지금 말을 걸 대상
            if (target != null) target.Interact(this);
        }
        #endregion

        #region FindInteractTarget - 가까운 대상 찾기
        /// <summary>
        /// interactRadius 안에서 가장 가까운 IInteractable을 돌려준다. 없으면 null.
        /// OnInteract 말고도 상점(Shop)이 "F" 안내를 띄울지, FishingCatch가 F로 물고기를 놓아도 되는지 정할 때 호출한다.
        /// 이유: 세 곳이 같은 함수로 찾아야 안내가 보일 때만 F가 상점에 쓰이고, 상점 앞에서 물고기를 실수로 놓지 않는다.
        /// </summary>
        public IInteractable FindInteractTarget()
        {
            Vector2 center = transform.position;
            int count = Physics2D.OverlapCircle(center, interactRadius, interactFilter, near);
            IInteractable closest = null; // 지금까지 찾은 가장 가까운 대상
            float best = float.MaxValue; // 그 대상까지 거리의 제곱
            for (int i = 0; i < count; i++)
            {
                var target = near[i].GetComponentInParent<IInteractable>(); // 충돌체가 자식에 있어도 찾게
                if (target == null || !target.CanInteract) continue;
                float distance = ((Vector2)near[i].bounds.center - center).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = target;
            }
            return closest;
        }
        #endregion

        #region OnGUI - 쓰러졌을 때 어두운 막
        /// <summary>
        /// 쓰러지면 화면 전체를 검은 막으로 점점 진하게 덮는다. Unity가 화면을 그릴 때 호출한다. 체력과 SP는 GameHud가 보여 준다.
        /// GUI.depth는 작을수록 앞에 그린다. 이유: 데미지 숫자처럼 OnGUI로 그린 글자까지 막으로 덮어야 화면 전체가 어두워진다.
        /// OnGUI로 그리는 이유: OnGUI는 Canvas로 만든 UI(GameHud, ComboHud)보다 늘 앞에 그려져서, 막 하나로 모두 덮을 수 있다.
        /// </summary>
        private void OnGUI()
        {
            if (fade <= 0f) return;
            GUI.depth = -100;
            Color before = GUI.color; // 되돌릴 원래 색
            GUI.color = new Color(0f, 0f, 0f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = before;
        }
        #endregion

        #region TestTakeDamage - Inspector에서 맞아 보기
        /// <summary>
        /// 플레이 중에 데미지를 한 번 받고 남은 체력을 Console에 쓴다. Inspector에서 컴포넌트의 점 세 개 메뉴로 실행한다.
        /// 이유: 적에게 맞을 때까지 기다리지 않고 체력과 쓰러짐을 바로 확인하려고.
        /// </summary>
        [ContextMenu("데미지 10 받아 보기 (플레이 중)")]
        private void TestTakeDamage()
        {
            if (!Application.isPlaying) return;
            bool hit = TakeDamage(TestDamage, new Vector2(-6f, 6f)); // 왼쪽 위로 밀려나 맞은 것이 보이게
            Debug.Log($"{GetType().Name}: {(hit ? "맞음" : "무적")}, 체력 {CurrentHP}/{MaxHP}", this);
        }
        #endregion
    }
}
