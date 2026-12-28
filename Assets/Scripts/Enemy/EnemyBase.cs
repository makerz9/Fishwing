using Fishwing.Character;
using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.Economy;
using Fishwing.GameFlow;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 모든 적(괴물고기)의 공용 부모. 어떤 물고기든 똑같이 하는 일을 둔다: 표에서 스탯 읽기, 맞기, 몸이 닿은 플레이어에게 데미지 주기, 쓰러져 뼈 조각(BoneScatter)을 남기고 사라지기, 낚여서 무기 되기, 체력바(FishHealthBar) 보여 주기.
    /// 상속 순서: CharacterBase(체력) > EnemyBase(적 공용) > LeapingFishEnemy(튀어 올라 덮치는 움직임) > MarlinEnemy(청새치) 등 물고기 7종.
    /// 새 물고기는 LeapingFishEnemy를 상속받아 DataId, DisplayName만 정하면 된다. 움직임이 다르면 이것을 바로 상속받아 Act(움직임)까지 만든다.
    /// 적과 무기는 같은 데이터(FishWeaponData)를 쓴다. 적일 때 hp는 체력, damage는 몸에 닿았을 때 주는 데미지다.
    /// 그림은 데이터의 image를 자식 Visual의 SpriteRenderer에 넣어 보여 준다. image가 비어 있으면 Visual에 원래 있던 그림을 쓴다. 크기와 충돌체는 시작할 때 그림에 맞춰 정한다.
    /// 충돌체는 둘이다: 몸통(Shape)은 땅을 밟고 플레이어를 들이받는 데, 그보다 큰 맞는 판정(hurtbox)은 플레이어의 찌와 무기에 맞고 낚이는 데 쓴다. 플레이어에게 유리한 쪽만 널널하게 하려고 나눴다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public abstract class EnemyBase : CharacterBase, IAttackable, IHittable, IFishable
    {
        private enum Phase { Free, Hooked, Caught } // 자유롭게 움직임, 힘겨루기 중, 무기가 됨. 쓰러짐은 CharacterBase의 IsDead를 본다

        [Header("데이터")]
        [Tooltip("물고기 표 에셋(3000번대). 체력, 공격력, 그림을 여기서 읽는다. 비어 있으면 아래 두 값과 Visual에 넣어 둔 그림을 쓴다")]
        [SerializeField] private FishWeaponData data; // 무기로 들었을 때와 같은 에셋이라 표만 고치면 둘 다 바뀐다
        [Tooltip("데이터 칸이 비어 있을 때 쓰는 체력")]
        [SerializeField, Min(1f)] private float defaultMaxHP = 30f; // 데이터 없이 시험할 때도 시작하자마자 쓰러지지 않게
        [Tooltip("데이터 칸이 비어 있을 때 몸이 닿으면 주는 데미지")]
        [SerializeField, Min(0f)] private float defaultAttackPower = 10f; // 데이터 없이도 맞는 것을 시험할 수 있게

        [Header("그림")]
        [Tooltip("그림 속 물고기가 오른쪽을 보면 켠다. 반대로 보이면 끈다")]
        [SerializeField] private bool spriteFacesRight = false; // striped marlin_1은 왼쪽을 본다
        [Tooltip("주둥이 끝부터 꼬리 끝까지 길이(유닛). 그림 크기를 여기에 맞춘다")]
        [SerializeField] private float bodyLength = 2.6f; // 플레이어 키(1.4)의 두 배쯤. 멀리서도 창처럼 보이게

        [Header("맞았을 때")]
        [Tooltip("플레이어에게 맞고 낚이는 판정의 크기 배율. 1 = 몸통과 같음. 플레이어를 들이받는 판정은 커지지 않는다")]
        [SerializeField, Range(1f, 2f)] private float hurtboxScale = 1.25f; // 플레이어에게 유리한 판정은 널널해야 아깝게 빗나가지 않는다
        [Tooltip("한 번 맞은 뒤 다시 맞을 때까지 시간(초)")]
        [SerializeField] private float hitGap = 0.2f; // HitDummy와 같게
        [Tooltip("맞아서 떨어질 때 받은 힘에 곱하는 값")]
        [SerializeField] private float knockScale = 0.8f; // 허수아비보다 무거워 덜 날아가게
        [SerializeField] private Color flashColor = new Color(1f, 0.55f, 0.55f); // 맞은 순간 색
        [Tooltip("맞은 순간 그림이 찌그러지는 정도. 0.3 = 길이 30% 줄고 높이 30% 늘어남, 0 = 안 찌그러짐")]
        [SerializeField, Range(0f, 0.8f)] private float squashAmount = 0.3f; // 색만 바뀌면 딱딱해 보인다. 판정 크기는 바뀌지 않는다

        [Header("공중콤보")]
        [Tooltip("맞으면 적어도 이 속도로 떠오른다(유닛/초). 0 = 맞은 방향 그대로")]
        [SerializeField, Min(0f)] private float popSpeed = 7f; // 옆으로 맞으면 0.2초 만에 떨어져서, 다시 맞을 수 있는 시간(hitGap)과 같아 이어서 때릴 수 없었다
        [Tooltip("맞아서 옆으로 밀려나는 속도에 곱하는 값. 작을수록 가까이에 떠 있다. 1 = 원래대로")]
        [SerializeField, Range(0f, 1f)] private float airDriftRatio = 0.5f; // 오래 떠 있는 만큼 멀리 날아가 버리면 따라가서 이어 칠 수 없다
        [Tooltip("떠 있는 동안 중력에 곱하는 값. 작을수록 오래 떠 있다. 1 = 원래대로")]
        [SerializeField, Range(0.1f, 1f)] private float airGravityRatio = 0.5f; // popSpeed와 합쳐 약 0.9초 떠 있는다. 한 번 더 휘두를 만한 시간

        [Header("체력바")]
        [SerializeField] private FishHealthBar healthBar = new FishHealthBar(); // 물고기 아래에 남은 체력을 보여 준다. 모양과 색은 펼쳐서 바꾼다

        [Header("낚시")]
        [Tooltip("힘겨루기에서 빨간 바가 차오르는 빠르기 배율. 클수록 낚기 어렵다")]
        [SerializeField] private float fightStrength = 1f; // 물고기마다 다르게
        [Tooltip("낚여서 버둥거리는 각도(도)")]
        [SerializeField] private float struggleAngle = 18f; // 걸려서 몸을 비트는 모습

        [Header("무기로 들었을 때")]
        [Tooltip("찌에 붙는 점. x = 꼬리 끝에서 머리 쪽으로 들어온 정도(0 꼬리 끝, 0.5 가운데, 1 주둥이 끝), y = 그림 기준점에서 위로(유닛)")]
        [SerializeField] private Vector2 gripPoint = new Vector2(0.08f, 0f); // 칼 계열은 꼬리보다 조금 안쪽을 쥔다. 물고기마다 다르게
        [Tooltip("켜면 휘두를 때와 스킬을 쓸 때 칼처럼 플레이어 바깥쪽을 본다. 끄면 늘 찌가 보는 방향을 따른다")]
        [SerializeField] private bool pointsOutward = true; // 청새치는 칼 계열이라 주둥이가 칼끝이다

        [Tooltip("다 부풀었을 때의 크기 배율. 부푸는 능력(복어)이 있을 때만 쓴다")]
        [SerializeField, Min(1f)] private float swellScale = 1.6f; // 멀리서도 몇 단계인지 짐작되게 그림과 판정이 같이 커진다

        [Header("쓰러지거나 부서질 때")]
        [Tooltip("적으로서 쓰러질 때와 무기로 쓰다 부서질 때 튀어 나올 뼈 조각 그림. fishBone을 펼쳐 원하는 조각을 끌어다 넣는다. 머리 쪽 조각부터 순서대로. 비우면 아무것도 남기지 않는다")]
        [SerializeField] private Sprite[] bonePieces = new Sprite[0]; // 물고기마다 다른 뼈를 남기려고 프리팹에서 직접 고른다
        [Tooltip("위 조각의 크기 배율. Element 번호가 같은 조각에 곱한다. 1 = 원래 크기, 2 = 두 배. 칸 수는 조각 수에 저절로 맞춰진다")]
        [SerializeField, Range(0.1f, 4f)] private float[] bonePieceSizes = new float[0]; // 자른 그림은 Unity에서 한 장씩 크기를 못 바꿔서 여기서 정한다. 조각과 한 묶음으로 만들지 않은 이유: Bone Pieces의 형식이 바뀌면 프리팹에 이미 넣어 둔 조각이 지워진다
        [SerializeField] private BoneScatter boneScatter = new BoneScatter(); // 뼈가 튀는 높이, 방향, 튕김. 펼쳐서 바꾼다

        protected const int FrontSorting = 6; // 물 밖에서 그리는 순서. 땅(0)과 허수아비(5) 앞
        private const float FlashTime = 0.12f; // 맞은 색이 남는 시간(초)
        private const float SquashTime = 0.2f; // 찌그러졌다 돌아오는 시간(초)
        private const float DieTime = 0.35f; // 쓰러져 사라지는 시간(초)
        private const float TouchDistance = 0.05f; // 플레이어와 이보다 가까우면 닿은 것(유닛)

        private Transform visual; // 그림을 가진 자식. 뒤집기를 여기에 한다
        private Color baseColor; // 원래 색
        private Vector3 visualScale; // 그림 크기를 맞춘 scale
        private CapsuleCollider2D hurtbox; // 찌와 무기에 맞는 판정. 몸통보다 크고 트리거라서 아무것도 밀지 않는다
        private Collider2D playerCollider; // 닿았는지 잴 플레이어 충돌체
        private IDamageable playerHealth; // 데미지를 받을 플레이어 캐릭터(피아, 원양, 부부). 안 붙어 있으면 null
        private Wallet playerWallet; // 쓰러질 때 골드를 줄 지갑. 캐릭터가 안 붙어 있으면 null
        private PlayerHurt playerHurt; // 캐릭터가 없을 때 밀어내기만 부탁할 곳

        private Phase phase; // 지금 자유로운지, 낚였는지
        private float phaseTime; // 낚이거나 쓰러진 뒤 지난 시간(초)
        private float sinceHit = 100f; // 마지막으로 맞은 뒤 지난 시간(초)
        private Vector2 hookedVelocity; // 낚이기 직전 속도. 풀려나면 같은 궤도로 날아가게
        private RigidbodyType2D hookedBodyType; // 낚이기 직전 물리 방식
        private float hookedRotation; // 낚이기 직전 기울기(도)
        private int hookedSorting; // 낚이기 직전 그리는 순서. 물속이었으면 물 뒤로 돌아간다
        private Vector2 hookPosition; // 낚인 자리
        private float holderAngle; // 무기로 붙은 찌의 앞 방향 보정(도). 부풀 때 다시 붙이려고 기억한다
        private float heldScale = 1f; // 무기로 든 동안의 크기 배율. 부풀면 커진다
        private Vector2 struggleOffset; // 힘겨루기로 끌려온 거리. FishingCatch가 정한다

        public int LaunchHits { get; private set; } // 맞아서 뜬 뒤 착지할 때까지 맞은 횟수. 공중콤보 보너스를 정한다(IHittable). 자식이 Land로 0으로 되돌린다
        protected float AirGravity => LaunchHits > 0 ? airGravityRatio : 1f; // 맞아서 떠 있는 동안 중력에 곱할 값. 자식이 떨어질 때 쓴다
        protected Rigidbody2D Body { get; private set; } // 움직임 물리
        protected CapsuleCollider2D Shape { get; private set; } // 땅을 밟고 플레이어를 들이받는 몸통. 맞는 판정은 hurtbox가 따로 맡는다
        protected SpriteRenderer Sprite { get; private set; } // 색과 그리는 순서를 바꿀 그림
        protected Transform Player { get; private set; } // 노리는 플레이어. 없으면 null
        protected int Facing { get; set; } = 1; // 그림이 보는 쪽(1 오른쪽, -1 왼쪽). 움직임(Act)이 정한다

        protected abstract int DataId { get; } // 이 물고기의 표 번호(3000번대). 다른 물고기의 데이터를 넣었는지 확인하는 용도
        protected virtual string AttackDescription => "몸으로 들이받았습니다"; // 지금 하는 공격을 설명하는 말. 이 공격에 죽으면 게임오버 화면에 나온다. 공격이 여러 가지인 물고기는 자식이 바꾼다
        protected virtual bool CanBeHit => true; // 지금 맞을 수 있는 상태인지. 청새치는 물속에서 맞지 않는다

        public override float MaxHP => data != null ? data.MaxHp : defaultMaxHP;
        public float AttackPower => data != null ? data.Damage : defaultAttackPower; // 몸이 곧 무기라 무기 데미지를 그대로 쓴다

        #region Awake - 준비
        /// <summary>
        /// 컴포넌트를 찾고, 넣은 데이터가 이 물고기의 것인지 확인하고, 크기를 그림에 맞춘 뒤 체력을 채운다. Unity가 시작할 때 한 번 호출한다.
        /// 이유: 데이터에서 그림만 바꿔 끼워도 길이와 판정이 그대로 맞게 실행할 때 계산한다. 체력을 채우는 것은 base.Awake()가 한다.
        /// </summary>
        protected override void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Shape = GetComponent<CapsuleCollider2D>();
            Sprite = GetComponentInChildren<SpriteRenderer>();
            visual = Sprite != null && Sprite.transform != transform ? Sprite.transform : null;
            if (Sprite != null) baseColor = Sprite.color;
            if (Sprite != null && data != null && data.Image != null) Sprite.sprite = data.Image; // FitToSprite가 새 그림의 크기를 재도록 먼저 바꾼다
            if (visual != null) visualScale = visual.localScale; // 그림이 없어 FitToSprite가 건너뛰어도 0이 되지 않게

            Body.constraints = RigidbodyConstraints2D.FreezeRotation; // 기울기는 코드로 정한다. 부딪혀 마구 돌지 않게
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 빠르게 떨어지다 발판을 뚫지 않게
            FitToSprite();
            CreateHurtbox();
            healthBar.Create(transform, Sprite); // 그림 크기가 정해진 뒤에 만들어야 아래쪽 끝을 안다

            if (data != null && data.Id != DataId)
                Debug.LogWarning($"{GetType().Name}(id {DataId})에 다른 물고기의 데이터가 들어 있습니다: {data.DisplayName}(id {data.Id})", this);
            base.Awake();
        }
        #endregion

        #region Start - 플레이어 찾기
        /// <summary>
        /// 플레이어를 찾고, 플레이어, 허수아비, 다른 적과는 몸끼리 부딪히지 않게 한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 몸이 부딪히면 꿰뚫지 못하고 플레이어를 밀어 버린다. 닿았는지는 TouchPlayer가 거리로 따로 잰다.
        /// SpawnManager가 여러 마리를 만들므로 서로도 통과해야 한다. 나중에 태어난 쪽이 먼저 있던 쪽을 모두 무시하면 모든 짝이 처리된다.
        /// </summary>
        protected virtual void Start()
        {
            var controller = FindAnyObjectByType<PlayerController2D>(); // 씬에 하나뿐인 플레이어
            if (controller != null)
            {
                Player = controller.transform;
                playerCollider = controller.GetComponent<Collider2D>();
                playerHealth = controller.GetComponent<IDamageable>();
                playerHurt = controller.GetComponent<PlayerHurt>();
                playerWallet = controller.GetComponent<Wallet>();
                if (playerCollider != null) Physics2D.IgnoreCollision(Shape, playerCollider);
            }
            foreach (var c in FindObjectsByType<Collider2D>())
                if (c != Shape && c.GetComponent<IHittable>() != null) Physics2D.IgnoreCollision(Shape, c);
        }
        #endregion

        #region FitToSprite - 그림에 크기 맞추기
        /// <summary>
        /// 그림을 bodyLength 길이로 키우고, 충돌체를 주둥이와 지느러미를 뺀 몸통 크기로 맞춘다. Awake가 호출한다.
        /// 이유: 그림마다 픽셀 크기가 달라도 게임 속 길이가 같아야 도약 거리와 판정이 그대로다.
        /// </summary>
        private void FitToSprite()
        {
            if (Sprite == null || Sprite.sprite == null || visual == null) return;
            Vector2 size = Sprite.sprite.bounds.size; // scale 1일 때 그림 크기(유닛)
            Vector3 now = visual.localScale; // 프리팹에 저장된 그림 크기
            float scale = bodyLength / Mathf.Max(0.01f, size.x * Mathf.Abs(now.x)); // 가로세로 비율은 그대로 두고 길이만 맞춘다
            visualScale = new Vector3(Mathf.Abs(now.x) * scale, Mathf.Abs(now.y) * scale, 1f);
            visual.localScale = visualScale;
            Shape.direction = CapsuleDirection2D.Horizontal;
            Shape.size = new Vector2(bodyLength * 0.8f, Mathf.Max(0.35f, size.y * visualScale.y * 0.45f)); // 주둥이 끝은 빼고, 등지느러미 높이도 빼고
            Shape.offset = Vector2.zero;
        }
        #endregion

        #region CreateHurtbox - 맞는 판정 만들기
        /// <summary>
        /// 몸통보다 hurtboxScale배 큰 트리거 캡슐을 같은 오브젝트에 붙인다. 몸통 크기가 정해진 뒤 Awake가 한 번 호출한다.
        /// 찌와 무기의 검사(WeightHitter, FishingCatch)가 이것을 찾는다. 같은 오브젝트라 몸의 이동과 기울기를 저절로 따라간다.
        /// 이유: 몸통(Shape)을 그대로 키우면 땅에서 떠 보이고 플레이어를 들이받는 판정까지 커져 불리해진다. 코드로 만드는 이유는 몸통 크기가 그림에 맞춰 실행할 때 정해지기 때문이다.
        /// </summary>
        private void CreateHurtbox()
        {
            hurtbox = gameObject.AddComponent<CapsuleCollider2D>();
            hurtbox.isTrigger = true;
            hurtbox.direction = Shape.direction;
            hurtbox.size = Shape.size * hurtboxScale;
            hurtbox.offset = Shape.offset;
        }
        #endregion

        #region OnValidate - 조각 크기 칸 맞추기
        /// <summary>
        /// 크기 칸(bonePieceSizes)의 수를 조각(bonePieces)의 수와 같게 하고, 새로 생긴 칸은 1(원래 크기)로 채운다. Unity가 에디터에서 Inspector 값이 바뀔 때와 스크립트를 다시 읽을 때 호출한다. 게임을 빌드하면 불리지 않는다.
        /// 이유: 두 목록의 칸 수를 손으로 맞추면 틀리기 쉽고, 새 칸이 0이면 조각이 보이지 않는다.
        /// </summary>
        private void OnValidate()
        {
            int before = bonePieceSizes.Length; // 늘리기 전 칸 수
            if (before == bonePieces.Length) return;
            System.Array.Resize(ref bonePieceSizes, bonePieces.Length); // 앞쪽 값은 그대로 두고 뒤만 늘리거나 줄인다
            for (int i = before; i < bonePieceSizes.Length; i++) bonePieceSizes[i] = 1f;
        }
        #endregion

        #region Update - 맞은 색과 찌그러짐
        /// <summary>
        /// 체력 회복(CharacterBase)에 더해 맞은 색과 찌그러진 그림을 원래대로 되돌린다. Unity가 매 프레임 호출한다.
        /// 이유: 색은 물리와 상관없어서 화면 프레임마다 부드럽게 바꾼다. 쓰러진 뒤의 색은 DeadStep이 정하므로 건드리지 않는다.
        /// </summary>
        protected override void Update()
        {
            base.Update();
            bool squashing = sinceHit < SquashTime; // 지난 프레임까지 찌그러져 있었는지. 다 돌아온 프레임까지 한 번 더 맞춰야 크기가 정확히 돌아온다
            sinceHit += Time.deltaTime;
            if (Sprite != null && !IsDead) Sprite.color = Color.Lerp(flashColor, baseColor, sinceHit / FlashTime);
            if (squashing && !IsDead) Squash();
        }
        #endregion

        #region Squash - 찌그러뜨리기
        /// <summary>
        /// 맞은 뒤 지난 시간에 맞춰 그림의 길이는 줄이고 높이는 늘린다. 맞은 직후에만 Update가 매 프레임 호출한다.
        /// 멈칫하는 동안(HitFeedback)에는 시간이 멈춰 가장 찌그러진 모습으로 머문다. 이유: 그 한 장면이 보여야 묵직하게 맞은 것 같다.
        /// 보던 쪽(scale.x의 부호)은 그대로 둔다. 방향은 SetPose가 정하기 때문이다.
        /// </summary>
        private void Squash()
        {
            if (visual == null) return;
            float amount = squashAmount * Mathf.Clamp01(1f - sinceHit / SquashTime); // 지금 찌그러진 정도
            float side = Mathf.Sign(visual.localScale.x); // 보던 쪽(1 또는 -1)
            visual.localScale = new Vector3(visualScale.x * side * (1f - amount), visualScale.y * (1f + amount), 1f);
        }
        #endregion

        #region LateUpdate - 체력바 갱신
        /// <summary>
        /// 체력바(FishHealthBar)를 물고기 아래로 옮기고 남은 체력을 보여 준다. Unity가 매 프레임 Update 뒤에 호출한다.
        /// 이유: 이번 프레임에 물고기가 다 움직인 뒤에 옮겨야 바가 한 박자 늦게 따라오지 않는다. 무기가 되면 이 컴포넌트가 꺼져서 저절로 멈춘다.
        /// </summary>
        private void LateUpdate()
        {
            if (!IsDead) healthBar.Follow(transform, Sprite, CurrentHP / Mathf.Max(1f, MaxHP));
        }
        #endregion

        #region FixedUpdate - 상태 나누기
        /// <summary>
        /// 쓰러졌으면 사라지고, 낚였으면 버둥거리고, 자유로우면 물고기마다 다른 움직임(Act)을 한다. Unity가 물리 틱마다 호출한다.
        /// 이유: 낚인 동안 Act를 부르지 않으므로 자식의 타이머가 저절로 멈춘다. 그래서 풀려나면 하던 움직임이 그대로 이어진다.
        /// 물리로 움직이므로 물리 틱에 맞춰야 프레임이 달라도 같은 곳에 떨어진다.
        /// </summary>
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            phaseTime += dt;
            if (IsDead) DeadStep();
            else if (phase == Phase.Hooked) HookedStep();
            else if (phase == Phase.Free) Act(dt);
        }
        #endregion

        #region Act - 물고기마다 다른 움직임
        /// <summary>
        /// 자유로울 때의 움직임과 공격을 자식이 만든다. FixedUpdate가 물리 틱마다 호출한다.
        /// 몸으로 공격하는 동안에는 여기서 TouchPlayer를 불러야 플레이어가 맞는다.
        /// </summary>
        protected abstract void Act(float dt);
        #endregion

        #region TryHit - 찌에 맞기
        /// <summary>
        /// 찌에 맞았을 때 데미지를 받는다. WeightHitter가 IHittable을 통해 호출한다.
        /// 이유: 하는 일은 TakeDamage와 같고 이름만 다르다. 그래도 IHittable을 IDamageable과 합치지 않는다.
        /// 플레이어도 IDamageable이라, 합치면 휘두른 찌가 지나가며 플레이어 자신을 때린다. "찌에 맞는 대상"이라는 표시가 따로 필요하다.
        /// 정말 맞았으면 준 데미지를 RunRecord에 적는다. 여기서 적는 이유: 허수아비를 때린 것은 기록에 들어가지 않는다.
        /// </summary>
        public bool TryHit(Vector2 launch, float damage)
        {
            if (!TakeDamage(damage, launch)) return false;
            RunRecord.AddDamageDealt(damage);
            LaunchHits++;
            return true;
        }
        #endregion

        #region Land - 착지
        /// <summary>
        /// 땅이나 물에 닿았다고 알려 공중콤보를 끝낸다. 자식의 Act가 착지를 알았을 때 호출한다(LeapingFishEnemy의 GroundStep, BackToWater).
        /// 이유: 땅에 닿았는지는 움직임을 만드는 자식이 이미 검사하고 있어서 여기서 또 검사하지 않는다. EnemyBase를 바로 상속받는 새 물고기도 이것을 불러야 공중콤보가 끝난다.
        /// </summary>
        protected void Land() => LaunchHits = 0;
        #endregion

        #region TryReact - 맞는 반응
        /// <summary>
        /// 맞을 수 있는 상태면 색을 바꾸고 밀려난다. 아니면 false. CharacterBase.TakeDamage가 체력을 깎기 전에 호출한다.
        /// 옆으로 맞아도 popSpeed만큼은 떠오르고 옆으로는 덜 밀려나게 해서 공중콤보를 이을 시간을 준다.
        /// 이유: hitGap 동안 다시 맞지 않아야 한 번 휘둘렀을 때 여러 번 맞지 않는다. 낚인 동안에도 맞지 않는다.
        /// </summary>
        protected override bool TryReact(Vector2 knock)
        {
            if (phase != Phase.Free || !CanBeHit || sinceHit < hitGap) return false;
            sinceHit = 0f;
            Vector2 velocity = knock * knockScale; // 밀려날 속도
            velocity.x *= airDriftRatio;
            velocity.y = Mathf.Max(velocity.y, popSpeed);
            OnKnocked(velocity);
            return true;
        }
        #endregion

        #region OnKnocked - 밀려나기
        /// <summary>
        /// velocity 속도로 밀려난다. TryReact가 호출한다. 맞으면 하던 일이 바뀌는 물고기는 자식이 덧붙인다(청새치는 땅으로 떨어진다).
        /// 이유: 힘을 더하지 않고 속도를 바로 정해야, 날아오던 중에 맞아도 때린 방향으로 시원하게 날아간다.
        /// </summary>
        protected virtual void OnKnocked(Vector2 velocity) => Body.linearVelocity = velocity;
        #endregion

        #region OnDied - 쓰러지기 시작
        /// <summary>
        /// 잡은 적으로 기록하고, 플레이어에게 골드를 주고, 뼈 조각을 튀기고(DropBones), 충돌을 끄고 천천히 떠가게 한다. CharacterBase가 체력이 0일 때 호출하고, 그 뒤로는 DeadStep이 사라지는 모습을 만든다.
        /// 이유: 충돌이 켜져 있으면 사라지는 동안에도 찌가 걸린다.
        /// </summary>
        protected override void OnDied()
        {
            RunRecord.AddKill(DisplayName, Sprite != null ? Sprite.sprite : null); // 게임오버 화면의 "잡은 적"
            if (playerWallet != null) playerWallet.EarnFromKill(data, transform.position); // 낚여서 무기가 된 물고기는 쓰러진 것이 아니라서 여기를 지나지 않는다
            phaseTime = 0f;
            Body.gravityScale = 0f;
            Body.linearVelocity *= 0.3f;
            Shape.enabled = false;
            hurtbox.enabled = false;
            healthBar.Hide();
            DropBones();
        }
        #endregion

        #region DropBones - 뼈 조각 튀기기
        /// <summary>
        /// 프리팹에 지정한 뼈 조각(bonePieces)을 물고기가 있던 자리에서 튀어 오르게 한다(BoneScatter). 적으로서 쓰러지면 OnDied가, 무기로 쓰다 부서지거나 터지면 FishingCatch(IFishable)가 한 번 호출한다.
        /// 조각이 나왔으면 물고기 그림을 바로 숨긴다. 이유: 물고기가 뼈로 부서진 것처럼 보여야 하는데, 줄어드는 그림(DeadStep)이 겹치면 둘 다 보인다. 조각을 지정하지 않은 물고기는 예전처럼 줄어들며 사라진다.
        /// 방향을 물리(Body.rotation)가 아니라 transform에서 읽는 이유: 무기가 되면 물리가 꺼지고 찌를 따라 돌기 때문에, transform만 적일 때와 무기일 때 모두 맞다.
        /// </summary>
        public void DropBones()
        {
            if (Sprite == null) return;
            Vector2 head = transform.right * Facing; // 머리가 향하는 방향. 무기일 때 Facing은 늘 1이다(BecomeWeapon)
            if (boneScatter.Scatter(bonePieces, bonePieceSizes, transform.position, head, bodyLength * heldScale, Sprite.sharedMaterial)) Sprite.gameObject.SetActive(false); // 날개처럼 그림에 딸린 자식까지 같이 숨긴다
        }
        #endregion

        #region DeadStep - 쓰러져 사라지기
        /// <summary>
        /// 줄어들며 흐려지다 오브젝트째 사라진다. FixedUpdate가 호출한다.
        /// 이유: 새로 나오는 것은 SpawnManager가 맡는다. 혼자 되살아나면 스폰 간격과 최대 수가 맞지 않는다.
        /// </summary>
        private void DeadStep()
        {
            float t = Mathf.Clamp01(phaseTime / DieTime); // 사라진 정도(0~1)
            if (visual != null && t < 1f)
            {
                float side = Mathf.Sign(visual.localScale.x); // 보던 쪽을 유지한다. visualScale에는 좌우 반전이 없다
                visual.localScale = new Vector3(visualScale.x * side, visualScale.y, 1f) * (1f - t);
            }
            if (Sprite != null) Sprite.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
            if (phaseTime >= DieTime) Destroy(gameObject);
        }
        #endregion

        #region TouchPlayer - 몸으로 들이받기
        /// <summary>
        /// 몸이 플레이어에 닿았으면 DamageCalculator.Touch가 계산한 데미지(AttackPower, 치명타면 표의 배율만큼 더 크게)를 주고 knock 속도로 밀어낸다. 자식의 Act가 공격하는 동안 호출한다.
        /// 매 틱 불러도 된다. 무적 시간(PlayerHurt)에는 플레이어 쪽에서 무시한다.
        /// 이유: 몸끼리 충돌은 꺼 두었으므로 충돌체 사이 거리로 닿았는지 잰다.
        /// 플레이어에 캐릭터(피아 등)가 붙어 있지 않으면 체력이 없으므로 예전처럼 밀어내기만 한다.
        /// </summary>
        protected void TouchPlayer(Vector2 knock)
        {
            if (playerCollider == null || Shape.Distance(playerCollider).distance > TouchDistance) return;
            if (playerHealth != null)
            {
                DamageResult damage = DamageCalculator.Touch(this, data); // 이번에 줄 데미지와 치명타 여부
                var source = new DamageSource(DisplayName, AttackDescription, Sprite != null ? Sprite.sprite : null, damage.IsCritical); // 이 공격에 죽으면 게임오버 화면에 나올 내용
                playerHealth.TakeDamage(damage.Amount, knock, source);
            }
            else if (playerHurt != null) playerHurt.TryHurt(knock);
        }
        #endregion

        #region SetPose - 방향과 기울기
        /// <summary>
        /// 그림을 보는 쪽(Facing)으로 뒤집고 angle도(위가 +)만큼 머리를 든다. 자식의 Act가 매 물리 틱에 호출한다.
        /// 이유: 몸통(루트)을 돌려야 충돌체도 같이 기울어 꿰뚫는 판정이 그림과 맞는다. 뒤집기는 그림에만 한다.
        /// </summary>
        protected void SetPose(float angle)
        {
            Body.rotation = angle * Facing;
            if (visual == null) return;
            float flip = (Facing > 0) == spriteFacesRight ? 1f : -1f; // 그림을 좌우로 뒤집을지
            visual.localScale = new Vector3(Mathf.Abs(visual.localScale.x) * flip, visual.localScale.y, 1f);
        }
        #endregion

        #region IFishable - 낚이기
        public bool CanBeHooked => !IsDead && phase == Phase.Free;
        public float FightStrength => fightStrength;
        public abstract string DisplayName { get; } // 화면에 보여 줄 한글 이름. 표의 name은 영어라 자식이 정한다
        public FishWeaponData WeaponData => data; // 적일 때 쓰던 에셋을 그대로 넘긴다. 적과 무기의 값이 따로 놀지 않게
        public bool PointsOutward => pointsOutward;
        public float HeadReach => bodyLength * (1f - gripPoint.x) * heldScale;
        public float BodyRadius => Shape.size.y * 0.5f * heldScale; // 적일 때의 몸통 굵기를 그대로 쓴다. 무기 판정을 키우는 배율은 WeightHitter에 따로 있다. 그림에 맞춰 정해지므로 물고기마다 따로 적지 않아도 된다

        /// <summary>
        /// 속도와 기울기를 기억하고 그 자리에 멈춘다. FishingCatch가 빈 찌에 맞은 순간 호출한다.
        /// 이유: 실패하면 "원래 궤도대로" 이어 가야 하므로 날던 속도까지 그대로 보관한다. 물속에 있었어도 힘겨루기가 보이게 물 앞에 그린다.
        /// </summary>
        public void Hook()
        {
            hookedVelocity = Body.linearVelocity;
            hookedBodyType = Body.bodyType;
            hookedRotation = Body.rotation;
            hookedSorting = Sprite != null ? Sprite.sortingOrder : 0;
            hookPosition = Body.position;
            struggleOffset = Vector2.zero;
            phase = Phase.Hooked;
            phaseTime = 0f;
            Body.bodyType = RigidbodyType2D.Kinematic;
            Body.linearVelocity = Vector2.zero;
            if (Sprite != null) Sprite.sortingOrder = FrontSorting;
        }

        /// <summary>
        /// 걸린 자리에서 offset만큼 옮겨진 곳에 있는다. FishingCatch가 힘겨루기 동안 매 프레임 호출한다.
        /// </summary>
        public void Struggle(Vector2 offset) => struggleOffset = offset;

        /// <summary>
        /// 걸린 자리로 돌아가 낚이기 직전 속도로 이어 간다. FishingCatch가 힘겨루기에 지면 호출한다.
        /// 이유: 자식의 상태와 타이머는 낚인 동안 멈춰 있었으므로, 물리 값만 되돌리면 같은 궤도로 이어진다.
        /// </summary>
        public void Escape()
        {
            if (phase != Phase.Hooked) return;
            phase = Phase.Free;
            Body.position = hookPosition;
            transform.position = hookPosition;
            Body.bodyType = hookedBodyType;
            Body.linearVelocity = hookedVelocity;
            Body.rotation = hookedRotation;
            if (Sprite != null) Sprite.sortingOrder = hookedSorting;
        }

        /// <summary>
        /// 적으로서의 동작(움직임, 공격, 맞기, 물리)을 모두 멈추고 holder(찌)에 붙는다. 머리가 찌의 앞 방향을 보게 돌리고, 붙는 점(gripPoint)이 찌 가운데에 오게 옮긴다. FishingCatch가 낚시에 성공하면 호출한다.
        /// 이유: 찌는 크기가 작게 줄어 있으므로 그만큼 키워서 붙여야 원래 크기로 보인다. 이 컴포넌트도 끄므로 SpawnManager는 이 물고기를 계속 센다(놓으면 사라진다).
        /// </summary>
        public void BecomeWeapon(Transform holder, float forwardAngle)
        {
            phase = Phase.Caught;
            Body.linearVelocity = Vector2.zero;
            Body.simulated = false;
            Shape.enabled = false;
            hurtbox.enabled = false;
            healthBar.Hide(); // 낚은 뒤의 내구도는 FishingCatch가 센다
            transform.SetParent(holder, false);
            holderAngle = forwardAngle;
            FitToHolder();
            Facing = 1;
            if (visual != null)
            {
                float flip = spriteFacesRight ? 1f : -1f; // 머리가 오른쪽(+X)을 보게
                visual.localScale = new Vector3(Mathf.Abs(visualScale.x) * flip, visualScale.y, 1f);
                visual.localRotation = Quaternion.identity;
            }
            if (Sprite != null)
            {
                Sprite.color = baseColor;
                var holderSprite = holder.GetComponent<SpriteRenderer>(); // 찌 그림. 같은 순서로 그린다
                Sprite.sortingOrder = holderSprite != null ? holderSprite.sortingOrder : 11;
            }
            enabled = false;
        }

        /// <summary>
        /// 부푼 정도(0~1)만큼 그림과 판정을 키운다. FishTraits가 복어의 단계가 바뀔 때 호출한다. 무기가 되기 전에는 아무것도 하지 않는다.
        /// 이유: 붙는 점(꼬리)은 그대로 두고 커져야 찌에서 떨어져 보이지 않으므로, 크기를 바꾼 뒤 FitToHolder로 다시 붙인다.
        /// </summary>
        public void SetSwell(float amount)
        {
            if (phase != Phase.Caught) return;
            heldScale = Mathf.Lerp(1f, swellScale, amount);
            Sprite frame = SwellFrame(Mathf.Clamp01(amount)); // 이 단계의 그림. 없으면 크기만 바뀐다
            if (frame != null && Sprite != null) Sprite.sprite = frame;
            FitToHolder();
        }
        #endregion

        #region SwellFrame - 부푼 단계의 그림
        /// <summary>
        /// 부푼 정도(0~1)에 맞는 그림을 돌려준다. SetSwell이 호출한다. 부푸는 그림이 따로 있는 물고기(BlowfishEnemy)만 새로 만든다.
        /// 이유: 부모는 어떤 물고기가 부푸는지 몰라도 되고, 그림이 없으면(null) 크기만 커진다.
        /// </summary>
        protected virtual Sprite SwellFrame(float amount) => null;
        #endregion

        #region FitToHolder - 찌에 맞춰 붙이기
        /// <summary>
        /// 붙는 점(gripPoint)이 찌 가운데에 오도록 크기, 방향, 위치를 정한다. BecomeWeapon과 SetSwell이 호출한다.
        /// 이유: 부풀어 커질 때도 같은 계산을 다시 해야 꼬리가 찌에 붙어 있다.
        /// </summary>
        private void FitToHolder()
        {
            Vector3 parentScale = transform.parent.lossyScale; // 찌의 크기. 이만큼 되돌려 키운다
            transform.localScale = new Vector3(heldScale / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)), heldScale / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
            transform.localRotation = Quaternion.Euler(0f, 0f, -holderAngle); // 찌는 앞 방향에 holderAngle을 더해 돌므로 빼야 오른쪽(+X)이 앞이 된다
            // 붙는 점을 물고기 기준(오른쪽 = 머리)으로 구한 뒤, 그 점이 찌 자리에 오도록 물고기를 반대로 민다
            float middle = 0f; // 물고기 기준점에서 그림 가운데까지 거리. 그림의 기준점이 가운데가 아닐 때 보정한다
            if (Sprite != null && Sprite.sprite != null) middle = Sprite.sprite.bounds.center.x * Mathf.Abs(visualScale.x) * (spriteFacesRight ? 1f : -1f);
            Vector3 grip = new Vector3(middle + bodyLength * (gripPoint.x - 0.5f), gripPoint.y, 0f); // 붙는 점
            transform.localPosition = transform.localRotation * -Vector3.Scale(grip, transform.localScale);
        }
        #endregion

        #region HookedStep - 낚여서 버둥거리기
        /// <summary>
        /// 걸린 자리(+끌려온 거리)에 머물며 몸을 비튼다. FixedUpdate가 호출한다.
        /// 이유: 멈춰 있기만 하면 힘겨루기처럼 보이지 않는다. 점점 빨리 비틀어 버티는 느낌을 낸다.
        /// </summary>
        private void HookedStep()
        {
            Body.MovePosition(hookPosition + struggleOffset);
            float speed = 18f + Mathf.Min(phaseTime, 3f) * 4f; // 비트는 빠르기
            Body.rotation = hookedRotation + Mathf.Sin(phaseTime * speed) * struggleAngle;
        }
        #endregion
    }
}
