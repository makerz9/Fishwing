using Fishwing.CameraSystem;
using Fishwing.Character;
using Fishwing.Combat;
using Fishwing.Core;
using Fishwing.Data;
using Fishwing.GameFlow;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon.Qte;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 낚시. 물고기를 들고 있지 않은 찌를 휘둘러 적(IFishable)을 맞히면 QTE(힘겨루기)를 시작하고, 이기면 그 물고기가 찌에 붙어 무기가 된다.
    /// - 빈 찌: 때리기(WeightHitter)만 끈다. 스킬(MaceSkillSlots)은 물고기를 들었을 때와 똑같이 나가고 데미지만 없다.
    ///   휘두르거나 스킬을 써서 잔상이 나올 때만 낚인다. 살짝 닿거나 물고기가 와서 부딪힌 것은 무시한다.
    /// - 힘겨루기: 화면이 물고기 쪽으로 줌하고, 이동과 점프가 막힌다. QTE 3종(A/D 연타, 스페이스바 연타, 노트 타이밍에 스페이스바) 중 하나가 랜덤으로 나온다.
    ///   낚는 순간 물고기에 남은 체력이 많을수록 어렵다(StepOf). 그래서 먼저 때려서 약하게 만들면 낚기 쉽다.
    ///   규칙과 화면은 Qte 폴더의 각 스크립트가 맡고, 여기서는 고르고 진행시켜 성공이면 붙이고 실패면 놓아 준다(물고기는 하던 대로 다시 움직인다).
    /// - 물고기를 든 찌: 물고기가 찌에 붙고 때리기가 켜진다. 시험용으로 F를 누르면 물고기를 놓는다. 계열 특성과 물고기별 능력은 FishTraits에 맡긴다.
    /// - 무기 값(Equip): 든 물고기의 표(FishWeaponData)에서 데미지와 치명타는 WeightHitter에, 무게는 FishingLine에 넘긴다. 몸 길이와 굵기도 WeightHitter에 넘겨 몸 전체로 때리게 한다. 내구도는 낚는 순간 물고기에 남은 체력에서 시작해 여기서 세고, 때릴 때마다 닳아 0이 되면 부서져 빈 찌로 돌아간다.
    /// - 쟁여두기(SwapStored): Tab을 누르면 든 칸과 쟁여둔 칸(한 마리)을 맞바꾼다. 한 칸이나 두 칸이 비어 있어도 바뀐다. 쟁여둔 물고기는 꺼 둔 채로 남은 내구도를 그대로 지킨다.
    /// - 첫 획득 화면: 낚으면 Caught로 알리고, FirstCatchReveal이 듣고 처음 얻은 생선을 크게 보여 준다.
    /// - 상점(Shop): 산 물고기는 Take로 바로 붙이고, Repair로 고치고, Release로 판다.
    /// - 다른 물고기 멈추기(HoldsLeaps): 힘겨루기 동안과 끝난 뒤 leapDelay초 동안 LeapingFishEnemy가 이 값을 읽고 새로 튀어오르지 않는다.
    /// - 씬 옮기기(CarryAcross): 마을과 전투를 오갈 때 든 물고기와 쟁여둔 물고기를 CarriedFish에 맡기고, 새 씬의 Start가 돌려받는다(TakeCarried).
    /// - 판매(FishSeller): C를 꾹 누르면 든 물고기의 값(HeldData, Durability)으로 가격을 정하고 Release로 없앤다.
    /// 찌(FishingLine)와 같은 오브젝트에 붙인다. 없으면 FishingLine이 시작할 때 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingLine))]
    public class FishingCatch : MonoBehaviour
    {
        private enum State { Empty, Fighting, Holding }
        private enum QtePick { Random, AlternateKeys, SpaceMash, NoteTiming } // 나올 QTE. 1번부터는 qtes 배열의 순서와 같다

        [Header("낚시 시작")]
        [Tooltip("켜면 빈 찌로 때려도 데미지가 들어간다. 끄면 빈 찌의 휘두르기와 스킬은 낚기만 한다")]
        [SerializeField] private bool emptyCanAttack = false; // 빈 찌로도 때리면 적에 닿을 때마다 낚시와 공격이 겹친다
        [Tooltip("놓친 물고기를 다시 낚을 수 있을 때까지 시간(초)")]
        [SerializeField] private float rehookDelay = 1.5f; // 풀려난 자리에 찌가 그대로 있어서 바로 다시 걸리는 것을 막는다
        [Tooltip("찌 그림보다 낚는 판정을 넓히는 거리(유닛)")]
        [SerializeField] private float hookExtraRadius = 0.1f;

        [Header("힘겨루기")]
        [Tooltip("나올 QTE. Random이면 셋 중 하나가 매번 랜덤으로 나온다. 하나만 연습하거나 값을 맞출 때 바꾼다")]
        [SerializeField] private QtePick qtePick = QtePick.Random;
        [Tooltip("QTE를 진행하는 시간(초). 셋 다 이 시간이 끝나야 성공인지 실패인지 정해진다")]
        [SerializeField, Min(1f)] private float qteTime = 2f; // 한곳에 두어야 셋의 길이가 늘 같다. 바꾸면 세 QTE의 값도 이 시간에 다시 맞춰야 한다
        [SerializeField] private AlternateKeysQte alternateKeys = new AlternateKeysQte(); // A/D 연타의 값
        [SerializeField] private SpaceMashQte spaceMash = new SpaceMashQte(); // 스페이스바 연타의 값
        [SerializeField] private NoteTimingQte noteTiming = new NoteTimingQte(); // 노트 타이밍의 값
        [Tooltip("플레이어 기준점에서 QTE를 띄울 높이(유닛)")]
        [SerializeField] private float qteHeight = 1.3f; // 머리를 가리지 않게
        [Tooltip("힘겨루기 동안 카메라 화면 크기(세로 절반, 유닛). 평소는 5.4")]
        [SerializeField] private float zoomSize = 3.4f;
        [Tooltip("한 번 누를 때 물고기가 플레이어 쪽으로 끌려오는 거리(유닛)")]
        [SerializeField] private float tugDistance = 0.35f; // 누를 때마다 당겨지는 게 보이게
        [Tooltip("팽팽한 줄이 떨리는 폭(유닛). 질 것 같을수록 세게 떤다")]
        [SerializeField] private float lineShake = 0.12f;
        [Tooltip("힘겨루기가 끝난 뒤 다른 물고기들이 다시 움직이고 튀어오를 때까지 시간(초)")]
        [SerializeField, Min(0f)] private float leapDelay = 0.5f; // 줌이 풀리고 이동 잠금이 풀리자마자 맞으면 피할 수 없다

        [Header("잡은 뒤")]
        [Tooltip("켜면 물고기를 든 동안 찌(네모) 그림을 숨긴다")]
        [SerializeField] private bool hideBobberWhenHolding = true;
        [Tooltip("켜면 F로 든 물고기를 놓는다(시험용). 놓은 물고기는 사라진다")]
        [SerializeField] private bool releaseWithInteract = true; // 다시 낚아 보려고

        [Header("무기가 된 물고기")]
        [Tooltip("표의 무게를 휘두르는 느낌에 얼마나 반영할지. 0 = 무게 무시, 0.5 = 무게 5가 약 2.2로 느껴짐, 1 = 표 그대로")]
        [SerializeField, Range(0f, 1f)] private float weightFeel = 0.5f; // 표 그대로 쓰면 무게 5인 청새치의 팔 속도가 절반 아래로 떨어져 답답하다
        [Tooltip("한 번 때릴 때 닳는 내구도 중 비율로 닳는 부분. 0.02 = 전체 내구도(표의 hp)의 2%")]
        [SerializeField, Range(0f, 1f)] private float wearRatio = 0.02f; // hp가 아주 큰 물고기도 끝없이 쓰지는 못하게
        [Tooltip("한 번 때릴 때 닳는 내구도 중 고정으로 닳는 부분. 위의 비율에 더한다. 둘 다 0이면 닳지 않는다")]
        [SerializeField, Min(0f)] private float wearFlat = 5f; // 비율만 있으면 모든 물고기의 횟수가 같아진다. 고정값이 있어야 hp가 큰 물고기를 더 오래 쓴다
        [Tooltip("켜면 때릴 때마다 닳고, 복어는 터지면 사라진다. 마을에서는 끈다")]
        [SerializeField] private bool losesFish = true; // 마을에서 통을 부수며 놀다가 전투에 가져갈 물고기를 잃지 않게
        [SerializeField] private Color breakColor = new Color(1f, 0.4f, 0.3f); // 부서질 때 터지는 색

        private const float TugReturn = 5f; // 끌려온 물고기가 제자리로 돌아가는 빠르기(1/초)
        private const float BreakSize = 0.65f; // 부서질 때 퍼지는 원의 반지름이 물고기 길이의 몇 배인지. 0.5면 몸길이에 딱 맞고, 조금 커야 터져 나가 보인다
        private const float BreakStrength = 1f; // 부서질 때 멈칫하고 흔들리는 세기. 가장 세게 때렸을 때와 같다

        private FishingLine line; // 찌 물리. 힘겨루기 동안 Pin으로 붙잡는다
        private WeightHitter hitter; // 때리기. 빈 찌일 때 끈다
        private MaceSkillSlots slots; // 스킬. 힘겨루기 동안에만 끈다
        private FishTraits traits; // 계열 특성(충격파 등)과 물고기별 능력. 물고기를 들고 놓을 때 알려 준다
        private LineRenderer lineRenderer; // 부서지는 연출이 빌려 쓸 재질을 가진 줄
        private SpriteRenderer bobberSprite; // 찌 네모 그림
        private CircleCollider2D bobberCircle; // 찌 크기. 낚는 판정 반지름
        private PlayerArmAim arm; // 이 찌를 휘두르는 팔. 플레이어의 컴포넌트와 위치를 여기서 찾는다
        private PlayerInputReader input; // A/D 연타와 이동 잠금
        private PlayerCharacter character; // F를 상점이 쓰는지 물어볼 캐릭터. 붙이지 않은 예전 씬이면 null
        private PlayerController2D player; // 리스폰 알림과 끌려오는 방향
        private CameraFollow2D cameraFollow; // 줌
        private ContactFilter2D filter; // 트리거까지 찾는 조건. 적의 맞는 판정(EnemyBase의 hurtbox)이 트리거다
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 낚는 판정 결과 재사용 배열

        private State state; // 지금 상태
        private IFishable fish; // 힘겨루기 중이거나 들고 있는 물고기
        private Component fishBody; // 그 물고기 컴포넌트. 사라졌는지 확인하고 위치를 읽는다
        private FishWeaponData bareWeapon; // Inspector의 Weapon 칸에 원래 있던 값. 물고기를 놓으면 되돌린다
        private float durability; // 든 물고기에 남은 내구도. 에셋은 같은 종류끼리 같이 쓰므로 여기서 따로 센다
        private bool wearsOut; // 든 물고기가 닳는지. 데이터가 없는 물고기는 내구도를 몰라서 닳지 않는다
        private IFishable storedFish; // 쟁여둔 물고기. 없으면 null
        private Component storedBody; // 그 물고기 컴포넌트. 오브젝트를 끄고 켤 때 쓴다
        private float storedDurability; // 쟁여둘 때 남아 있던 내구도. 꺼낼 때 돌려준다
        private Vector2 pinOffset; // 물고기 위치에서 찌가 닿은 곳까지
        private FishingQte[] qtes; // QTE 3종. 순서는 QtePick에서 Random을 뺀 것과 같다
        private FishingQte qte; // 이번에 나온 QTE
        private float tug; // 끌려온 정도(0~1). 누르면 1이 되고 줄어든다
        private Object escaped; // 방금 놓친 물고기
        private float rehookLeft; // 그 물고기를 다시 낚을 수 있을 때까지 남은 시간(초)
        private float leapsHeldUntil; // 힘겨루기가 끝난 뒤 이 시각(게임 시간, 초)까지 다른 물고기를 멈춰 둔다
        private Vector2 lastPosition; // 지난 프레임 찌 위치. 빠른 찌가 물고기를 건너뛰지 않게 길을 훑는다

        public static FishingCatch Current { get; private set; } // 지금 씬의 낚시. 적과 씬을 바꾸는 쪽이 플레이어를 몰라도 읽을 수 있게 static으로 둔다(StageMap.Current와 같은 방식)
        public bool HoldsLeaps => IsFighting || Time.time < leapsHeldUntil; // 다른 물고기가 새로 튀어오르면 안 되는지. LeapingFishEnemy가 읽는다

        public bool HasFish => state == State.Holding; // 물고기를 들고 있는지
        public bool IsFighting => state == State.Fighting; // 힘겨루기 중인지
        public bool IsBusy => IsFighting || (slots != null && slots.IsActive); // 힘겨루기나 스킬 도중인지. 이때는 물고기를 바꿀 수 없다
        public FishWeaponData HeldData => HasFish && wearsOut ? fish.WeaponData : null; // 든 물고기의 표. 들지 않았으면 null. 상점이 수리와 판매 가격을 정할 때 읽는다
        public string HeldName => HasFish ? fish.DisplayName : ""; // 든 물고기의 한글 이름
        public string HeldTitle => HeldName + (traits != null ? traits.Status : ""); // 이름과 능력 상태(복어의 부푼 단계). GameHud가 무기 이름으로 쓴다
        public Component HeldFish => HasFish ? fishBody : null; // 든 물고기 자체. FishSeller가 누르는 도중에 다른 물고기로 바뀌었는지 볼 때 읽는다
        public Vector2 HeldPosition => line.HeldCenter; // 든 물고기의 몸 가운데. FishSeller가 여기서 동전을 튀긴다
        public float Durability => durability; // 든 물고기에 남은 내구도

        public bool HasStored => storedFish != null; // 쟁여둔 물고기가 있는지. GameHud가 읽는다
        public FishWeaponData StoredData => HasStored ? storedFish.WeaponData : null; // 쟁여둔 물고기의 표. GameHud가 그림을 보여 줄 때 읽는다

        public int SwapCount { get; private set; } // 지금까지 칸을 맞바꾼 횟수. GameHud가 늘어난 것을 보고 바뀌는 연출을 낸다

        public event System.Action<IFishable> Caught; // 물고기를 낚아 무기로 들었다고 알림. FirstCatchReveal이 첫 획득 화면을 띄운다

        #region Awake - 컴포넌트 찾기
        /// <summary>
        /// 같은 찌에 붙은 컴포넌트를 찾는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            line = GetComponent<FishingLine>();
            hitter = GetComponent<WeightHitter>();
            slots = GetComponent<MaceSkillSlots>();
            traits = GetComponent<FishTraits>();
            if (traits == null && hitter != null) traits = gameObject.AddComponent<FishTraits>(); // 씬에 안 붙였어도 능력이 나오게. 값을 저장하려면 직접 붙인다
            lineRenderer = GetComponent<LineRenderer>();
            bobberSprite = GetComponent<SpriteRenderer>();
            bobberCircle = GetComponent<CircleCollider2D>();
            if (!TryGetComponent(out FirstCatchReveal _)) gameObject.AddComponent<FirstCatchReveal>(); // 씬에 아직 안 붙였어도 첫 획득 화면이 나오게. 값을 저장하려면 메뉴로 붙인다
            filter = new ContactFilter2D { useTriggers = true }; // 낚을 수 없는 트리거는 TryHook이 IFishable로 거른다
            qtes = new FishingQte[] { alternateKeys, spaceMash, noteTiming };
        }
        #endregion

        #region OnEnable / OnDisable - 지금 씬의 낚시로 알리기
        /// <summary>
        /// 켜지면 Current에 자신을 넣고, 꺼지면 비운다. Unity가 호출한다.
        /// 비울 때 자신인지 확인하는 이유: 씬이 바뀔 때 새 씬의 것이 먼저 켜질 수 있는데, 그때 옛것이 새것을 지우면 안 된다.
        /// </summary>
        private void OnEnable() => Current = this;
        private void OnDisable()
        {
            if (Current == this) Current = null;
        }
        #endregion

        #region Start - 플레이어와 카메라 연결
        /// <summary>
        /// FishingLine이 찾은 팔에서 입력과 플레이어를 가져오고, 빈 찌 상태로 시작한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 팔은 FishingLine의 Awake가 끝나야 알 수 있다. 앞 씬에서 가져온 물고기가 있으면 마지막에 돌려받는다.
        /// </summary>
        private void Start()
        {
            arm = line.Arm;
            if (arm == null)
            {
                enabled = false; // 원인은 FishingLine이 이미 에러로 알렸다
                return;
            }
            input = arm.GetComponent<PlayerInputReader>();
            player = arm.GetComponent<PlayerController2D>();
            character = arm.GetComponent<PlayerCharacter>();
            cameraFollow = FindAnyObjectByType<CameraFollow2D>();
            if (player != null) player.FellOut += OnFellOut;
            if (traits != null) traits.Exploded += OnExploded;
            input.InteractPressed += OnInteract;
            input.StashPressed += SwapStored;
            if (hitter != null)
            {
                bareWeapon = hitter.Weapon;
                hitter.Struck += OnStruck;
            }
            lastPosition = transform.position;
            SetArmed(false);
            TakeCarried();
        }
        #endregion

        #region OnDestroy - 구독 해제
        /// <summary>
        /// 사라질 때 구독을 풀고, 힘겨루기 중이었다면 이동 잠금과 줌을 푼다.
        /// </summary>
        private void OnDestroy()
        {
            if (player != null) player.FellOut -= OnFellOut;
            if (traits != null) traits.Exploded -= OnExploded;
            if (hitter != null) hitter.Struck -= OnStruck;
            if (input != null)
            {
                input.InteractPressed -= OnInteract;
                input.StashPressed -= SwapStored;
                input.MoveLocked = false;
            }
            if (state != State.Fighting) return;
            if (cameraFollow != null) cameraFollow.EndZoom();
        }
        #endregion

        #region Update - 상태마다 진행
        /// <summary>
        /// 빈 찌면 휘둘러 맞힌 물고기를 찾고, 힘겨루기 중이면 QTE를 진행하고, 물고기를 들었으면 부서질 때가 됐는지 본다. Unity가 매 프레임 호출한다.
        /// 이유: FishingLine(LateUpdate)이 찌를 옮기기 전에 Pin을 불러야 이번 프레임에 찌가 붙잡힌다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // 멈칫하는 동안(HitFeedback)
            switch (state)
            {
                case State.Empty: TryHook(dt); break;
                case State.Fighting: Fight(dt); break;
                case State.Holding: BreakIfWornOut(); break;
            }
            lastPosition = transform.position;
        }
        #endregion

        #region TryHook - 휘둘러 맞힌 물고기 낚기
        /// <summary>
        /// 지난 프레임부터 지금까지 찌가 지나간 길에 낚을 수 있는 물고기가 있으면 힘겨루기를 시작한다. Update가 빈 찌일 때 호출한다.
        /// 이유: 빠르게 휘두른 찌는 한 프레임에 1유닛 넘게 움직여, 지금 위치만 보면 물고기를 건너뛴다.
        /// 찌를 휘두르거나 스킬을 써서 잔상이 나올 때만(FishingLine.IsSwungFast) 낚는다. 이유: 닿기만 해도 낚이면 걷거나 가만히 있을 때도 낚시가 시작돼 버린다.
        /// 빈 찌의 잔상과 기준이 똑같아서, 지금 낚을 수 있는지 플레이어가 눈으로 알 수 있다.
        /// </summary>
        private void TryHook(float dt)
        {
            rehookLeft -= dt;
            if (!line.IsSwungFast) return; // 휘두르지 않은 찌는 부딪혀도 낚지 않는다
            Vector2 from = lastPosition;
            Vector2 path = (Vector2)transform.position - from;
            float radius = (bobberCircle != null ? bobberCircle.radius * Mathf.Abs(transform.lossyScale.x) : 0.2f) + hookExtraRadius;
            float distance = path.magnitude;
            int count = distance > 0.0001f
                ? Physics2D.CircleCast(from, radius, path / distance, filter, hits, distance)
                : Physics2D.CircleCast(from, radius, Vector2.right, filter, hits, 0f);
            for (int i = 0; i < count; i++)
            {
                var target = hits[i].collider.GetComponentInParent<IFishable>();
                if (target == null || !target.CanBeHooked) continue;
                var body = target as Component;
                if (body == escaped && rehookLeft > 0f) continue;
                BeginFight(target, body);
                return;
            }
        }
        #endregion

        #region BeginFight - 힘겨루기 시작
        /// <summary>
        /// 물고기를 멈추고 이동을 막고, 나올 QTE를 골라 남은 체력에 맞는 난이도로 시작한다. TryHook이 물고기를 찾으면 호출한다.
        /// 쓰던 스킬을 끊고 스킬 칸을 끈다. 이유: 물고기를 붙잡고 있는데 스킬이 이어지면 팔이 혼자 돌고 SP도 빠진다. EndFight가 다시 켠다.
        /// </summary>
        private void BeginFight(IFishable target, Component body)
        {
            fish = target;
            fishBody = body;
            fish.Hook();
            pinOffset = (Vector2)transform.position - (Vector2)body.transform.position;
            int pick = qtePick == QtePick.Random ? Random.Range(0, qtes.Length) : (int)qtePick - 1; // 정수 Range는 끝값이 빠져서 0, 1, 2만 나온다
            qte = qtes[pick];
            qte.Begin(fish.FightStrength, StepOf(fish), qteTime);
            tug = 0f;
            state = State.Fighting;
            input.MoveLocked = true;
            if (slots == null) return;
            slots.Cancel();
            slots.enabled = false;
        }
        #endregion

        #region StepOf - 남은 체력으로 난이도 정하기
        /// <summary>
        /// 물고기의 남은 체력이 최대 체력의 몇 %인지 보고 네 단계(100, 75, 50, 25%) 중 하나로 나눈다. BeginFight가 낚는 순간 한 번 호출해 FishingQte.Begin에 넘긴다.
        /// 75%까지 깎아야 75% 단계가 된다(76%는 아직 100% 단계). 이유: 살짝 때린 것만으로는 쉬워지지 않고, 일정량을 깎아야 한 단계 쉬워진다.
        /// 단계마다 얼마나 어려운지는 여기서 정하지 않고 각 QTE의 ValueByHp가 갖는다.
        /// </summary>
        private static HpStep StepOf(IFishable target)
        {
            float left = target.CurrentHP / Mathf.Max(1f, target.MaxHP); // 남은 비율(0~1)
            if (left > 0.75f) return HpStep.Hp100;
            if (left > 0.5f) return HpStep.Hp75;
            return left > 0.25f ? HpStep.Hp50 : HpStep.Hp25;
        }
        #endregion

        #region Fight - 힘겨루기
        /// <summary>
        /// 이번에 나온 QTE를 한 프레임 진행하고, 찌를 물고기에 붙잡고 카메라를 줌한다. Update가 매 프레임 호출한다.
        /// QTE는 qteTime이 다 지나야 결과를 돌려준다. 실패면 Escape, 성공이면 Catch로 끝낸다. 어떤 QTE인지는 확인하지 않는다.
        /// </summary>
        private void Fight(float dt)
        {
            if (fishBody == null) // 다른 이유로 사라졌다
            {
                EndFight();
                state = State.Empty;
                return;
            }
            QteResult result = qte.Tick(dt, input);
            tug = qte.Pulled ? 1f : Mathf.MoveTowards(tug, 0f, TugReturn * dt); // 제대로 누른 순간 물고기가 끌려온다

            Vector2 toPlayer = (Vector2)arm.transform.position - (Vector2)fishBody.transform.position;
            Vector2 pull = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized * (tug * tugDistance) : Vector2.zero;
            fish.Struggle(pull);
            Vector2 hook = (Vector2)fishBody.transform.position + pinOffset;
            line.Pin(hook, lineShake * (0.3f + 0.7f * Mathf.Clamp01(qte.Danger)));
            if (cameraFollow != null) cameraFollow.ZoomTo(hook, zoomSize);

            if (result == QteResult.Fail) Escape();
            else if (result == QteResult.Success)
            {
                RunRecord.AddCatch(fish.WeaponData != null ? fish.WeaponData.Id : 0); // 게임오버 화면의 "낚은 물고기"와 낚기 미션. Catch에 두면 상점에서 산 물고기(Take)까지 세어 버린다
                Catch();
            }
        }
        #endregion

        #region Escape - 놓치기
        /// <summary>
        /// 물고기를 풀어 주어 원래 하던 움직임을 이어 가게 하고, 잠깐 같은 물고기를 다시 낚지 못하게 한다. Fight가 QTE에 실패하면 호출한다.
        /// </summary>
        private void Escape()
        {
            fish.Escape();
            escaped = fishBody;
            rehookLeft = rehookDelay;
            fish = null;
            fishBody = null;
            EndFight();
            state = State.Empty;
        }
        #endregion

        #region Catch - 낚기
        /// <summary>
        /// 물고기를 찌에 붙이고 표의 값을 무기에 넣은 뒤(Equip) 때리기를 켠다. Fight가 QTE에 성공하면 호출한다.
        /// </summary>
        private void Catch()
        {
            fish.BecomeWeapon(transform, line.FaceAngleOffset);
            EndFight();
            Hold();
            Caught?.Invoke(fish); // 무기 준비가 모두 끝난 뒤에 알린다
        }
        #endregion

        #region Hold - 무기로 들기
        /// <summary>
        /// 찌에 붙은 물고기(fish)의 값을 무기에 넣고 무기를 켠다. 낚았을 때 Catch가, 쟁여둔 것을 꺼낼 때 SwapStored가 호출한다.
        /// 둘이 같이 쓰는 이유: 낚은 물고기와 꺼낸 물고기가 똑같이 움직여야 한다. 첫 획득 알림(Caught)은 낚았을 때만 필요해서 여기에 넣지 않는다.
        /// </summary>
        private void Hold()
        {
            Equip(fish);
            state = State.Holding;
            if (bobberSprite != null && hideBobberWhenHolding) bobberSprite.enabled = false;
            SetArmed(true);
        }
        #endregion

        #region SwapStored - 쟁여두기와 꺼내기 (Tab)
        /// <summary>
        /// 든 물고기와 쟁여둔 물고기를 맞바꾼다. 한쪽이 비어 있어도 같은 순서라서, 들고만 있으면 쟁여두기가 되고 쟁여둔 것만 있으면 꺼내기가 된다. 둘 다 비어 있으면 바뀔 물고기는 없지만 교체로 세어(SwapCount) 화면의 두 칸은 자리를 바꾼다. PlayerInputReader.StashPressed(Tab)에서 호출된다.
        /// 낚시나 스킬 도중(IsBusy)에는 바꾸지 않는다. 다 닳아서 곧 부서질 물고기도 쟁여두지 못한다. 이유: 부서지는 것을 Tab으로 피할 수 있으면 안 된다.
        /// 물고기를 없애지 않고 꺼 두는(SetActive) 이유: 그림과 붙은 자리가 그대로 남아 있어서 다시 켜기만 하면 된다.
        /// 내구도만 따로 적어 두는 이유: Equip은 낚은 순간의 체력으로 내구도를 채우므로, 그대로 두면 쟁여뒀다 꺼낼 때마다 고쳐진다.
        /// 복어는 쟁여두면 부푼 것이 가라앉는다. 단계는 FishTraits가 지우고, 커진 그림은 여기서 되돌린다.
        /// </summary>
        private void SwapStored()
        {
            if (IsBusy || (HasFish && wearsOut && durability <= 0f)) return;
            SwapCount++;
            IFishable nextFish = storedFish; // 이번에 꺼낼 물고기. 없으면 null
            Component nextBody = storedBody;
            float nextDurability = storedDurability;

            storedFish = fish; // 들고 있지 않았으면 null이 들어가 칸이 비워진다
            storedBody = fishBody;
            storedDurability = durability;
            if (HasFish)
            {
                fish.SetSwell(0f);
                fishBody.gameObject.SetActive(false);
                PutDown();
            }

            if (nextFish == null) return;
            fish = nextFish;
            fishBody = nextBody;
            fishBody.gameObject.SetActive(true);
            Hold();
            durability = nextDurability;
        }
        #endregion

        #region CarryAcross / TakeCarried - 씬을 옮길 때 물고기 가져가기
        /// <summary>
        /// 든 물고기와 쟁여둔 물고기를 CarriedFish에 맡기고 빈 찌가 된다. 씬을 바꾸기 직전에 DemoKeys.GoToTown(전투에서 마을로)과 SeaDive(마을에서 전투로)가 호출한다.
        /// 맡기는 이유: 물고기는 씬 안의 오브젝트라서 그대로 두면 씬이 닫힐 때 같이 사라진다. 죽었을 때는 아무도 부르지 않으므로 전처럼 잃는다.
        /// 힘겨루기 중인 물고기는 아직 잡은 것이 아니라서 맡기지 않는다. 쓰던 스킬은 끊는다.
        /// 복어는 가라앉은 크기로 되돌려 맡긴다. 이유: 부푼 단계는 이 씬의 FishTraits가 세고 있어서 넘어가지 않는다(쟁여둘 때와 같다).
        /// </summary>
        public void CarryAcross()
        {
            if (slots != null) slots.Cancel();
            if (HasFish)
            {
                fish.SetSwell(0f);
                CarriedFish.PutHeld(fish, fishBody, durability);
                PutDown();
            }
            if (!HasStored) return;
            CarriedFish.PutStored(storedFish, storedBody, storedDurability);
            storedFish = null;
            storedBody = null;
        }

        /// <summary>
        /// 앞 씬에서 맡긴 물고기를 이 찌에 붙인다. 없으면 아무 일도 하지 않는다. Start가 호출한다.
        /// BecomeWeapon을 다시 부르는 이유: 찌는 씬마다 새로 만들어지므로 새 찌에 맞춰 크기와 자리를 다시 잡아야 한다.
        /// 내구도를 Hold 뒤에 넣는 이유: Hold(Equip)는 낚은 순간의 체력으로 채우므로, 먼저 넣으면 씬을 옮길 때마다 고쳐진다.
        /// 낚은 것이 아니라서 Caught(첫 획득 화면)는 알리지 않는다.
        /// </summary>
        private void TakeCarried()
        {
            if (CarriedFish.TakeStored(out storedFish, out storedBody, out storedDurability))
                storedFish.BecomeWeapon(transform, line.FaceAngleOffset); // 꺼진 채로 붙여 둔다. Tab으로 꺼낼 때 켜진다
            if (!CarriedFish.TakeHeld(out IFishable heldFish, out Component heldBody, out float left)) return; // left = 맡길 때 남아 있던 내구도
            fish = heldFish;
            fishBody = heldBody;
            fishBody.gameObject.SetActive(true);
            fish.BecomeWeapon(transform, line.FaceAngleOffset);
            Hold();
            durability = left;
        }
        #endregion

        #region Take - 산 물고기 들기
        /// <summary>
        /// 힘겨루기 없이 newFish를 바로 찌에 붙인다. 들고 있던 물고기는 사라진다. 상점(Shop)이 물고기를 팔 때 호출한다. body는 그 물고기의 컴포넌트다.
        /// 이유: 낚았을 때와 같은 Hook, Catch를 그대로 거쳐야 산 물고기와 낚은 물고기가 똑같이 움직인다. 바쁠 때(IsBusy)는 붙이지 않고 false.
        /// </summary>
        public bool Take(IFishable newFish, Component body)
        {
            if (IsBusy) return false;
            Release();
            fish = newFish;
            fishBody = body;
            fish.Hook();
            Catch();
            return true;
        }
        #endregion

        #region Repair - 수리
        /// <summary>
        /// 든 물고기의 내구도를 가득 채운다. 상점(Shop)이 호출한다.
        /// </summary>
        public void Repair()
        {
            if (HeldData != null) durability = HeldData.MaxHp;
        }
        #endregion

        #region Equip - 물고기의 값을 무기에 넣기
        /// <summary>
        /// 든 물고기의 표(FishWeaponData)를 나눠 준다. 데미지와 치명타는 WeightHitter(계산은 DamageCalculator), 무게는 FishingLine(팔 속도는 PlayerArmAim), 내구도는 이 스크립트가 쓴다. Hold가 호출한다.
        /// 어떤 물고기인지 확인하지 않고 표만 읽으므로, 새 물고기가 생겨도 이 코드는 그대로다.
        /// 무게를 weightFeel만큼 거듭제곱하는 이유: 표의 무게는 0.5부터 10까지 20배 차이가 나서 그대로 쓰면 무거운 물고기를 휘두를 수 없다. 거듭제곱(0.5면 제곱근)은 무거운 순서를 지키면서 차이만 줄이고, 무게 1은 그대로 1이다.
        /// 내구도를 표의 hp가 아니라 물고기의 남은 체력(IFishable.CurrentHP)에서 시작하는 이유: 표의 hp는 최대치라서, 그 값을 넣으면 때려서 약하게 만든 물고기도 낚는 순간 다 나아 버린다. 상점에서 산 물고기는 맞은 적이 없어 저절로 가득 찬 채 시작한다.
        /// 적에 데이터가 없으면 원래 Weapon 칸의 값을 쓰고, 무게는 빈 찌와 같고, 닳지 않는다.
        /// </summary>
        private void Equip(IFishable held)
        {
            FishWeaponData data = held.WeaponData; // 이 물고기의 표
            if (hitter != null)
            {
                hitter.Weapon = data != null ? data : bareWeapon;
                hitter.SetHeldBody(held.HeadReach, held.BodyRadius); // 표가 없어도 몸은 있으므로 늘 넘긴다
            }
            line.SetHeldFish(held.PointsOutward, held.HeadReach, held.BodyRadius, data != null ? Mathf.Pow(Mathf.Max(0f, data.Weight), weightFeel) : 1f);
            if (traits != null) traits.Equip(held);
            wearsOut = data != null;
            durability = data != null ? Mathf.Min(held.CurrentHP, data.MaxHp) : 0f; // 낚기 전에 때려서 깎은 체력이 그대로 이어진다. 최대치를 넘지는 않게 막는다
        }
        #endregion

        #region OnStruck - 부딪쳐서 닳기
        /// <summary>
        /// 내구도를 전체의 wearRatio(2%) + wearFlat(5)만큼 깎는다. 무기가 대상을 때릴 때마다 WeightHitter.Struck에서 호출된다. 바닥이나 벽에 닿은 것은 때린 것이 아니라서 닳지 않는다.
        /// 여기서 바로 부수지 않는 이유: WeightHitter가 아직 다른 대상을 때리는 중일 수 있다. 부수는 것은 다음 Update의 BreakIfWornOut이 한다.
        /// 마을(losesFish가 꺼짐)에서는 닳지 않는다.
        /// </summary>
        private void OnStruck(Strike strike)
        {
            if (losesFish && state == State.Holding && wearsOut) durability = Mathf.Max(0f, durability - (fish.WeaponData.MaxHp * wearRatio + wearFlat)); // 남은 양이 아니라 전체의 비율이라 매번 똑같이 닳는다
        }
        #endregion

        #region BreakIfWornOut - 다 닳으면 부서지기
        /// <summary>
        /// 내구도가 0이면 물고기 몸 가운데에서 그 물고기 크기만큼 터지는 연출을 내고, 뼈 조각을 튀기고(IFishable.DropBones), 물고기를 없앤다. Update가 물고기를 든 동안 매 프레임 호출한다.
        /// 이유: 스킬을 쓰는 중이면 끝날 때까지 기다린다. 도중에 무기가 사라지면 내려찍다 만 것처럼 끊기고, Release도 그동안은 막혀 있다.
        /// 부푼 복어도 기다린다(FishTraits.IsSwollen). 체력이 많이 깎인 채 낚인 복어는 다 부풀기 전에 내구도가 바닥나서, 바로 부수면 폭발을 볼 수 없다. 때리지 않아 다 쪼그라들면 그때 부서진다.
        /// </summary>
        private void BreakIfWornOut()
        {
            if (!wearsOut || durability > 0f || (slots != null && slots.IsActive) || (traits != null && traits.IsSwollen)) return;
            if (HitFeedback.Instance != null)
                HitFeedback.Instance.Play(line.HeldCenter, BreakStrength, fish.HeadReach * BreakSize, breakColor, lineRenderer.sharedMaterial);
            fish.DropBones(); // Release에 넣지 않는다. F로 놓거나 상점에서 바꿀 때도 불려서 그때까지 뼈가 튄다
            Release();
        }
        #endregion

        #region OnExploded - 터져서 사라지기
        /// <summary>
        /// 복어가 터지면 내구도가 남았어도 뼈 조각을 튀기고 바로 없앤 뒤 빈 찌로 돌아간다. FishTraits.Exploded에서 호출된다.
        /// 다 닳았을 때(BreakIfWornOut)와 달리 스킬이 끝나기를 기다리지 않는다. 이유: 터진 복어가 손에 남아 있으면 이상하므로 스킬부터 끊고 놓는다.
        /// 마을(losesFish가 꺼짐)에서는 폭발만 보여 주고 처음 크기로 되돌린다. Equip을 다시 부르면 부푼 단계와 데미지가 함께 처음으로 돌아가고, 내구도만 따로 지킨다.
        /// </summary>
        private void OnExploded()
        {
            if (!losesFish)
            {
                float left = durability; // Equip이 다시 채우기 전의 내구도
                fish.SetSwell(0f);
                Equip(fish);
                durability = left;
                return;
            }
            if (slots != null) slots.Cancel();
            fish.DropBones();
            Release();
        }
        #endregion

        #region EndFight - 힘겨루기 정리
        /// <summary>
        /// 이동 잠금과 줌을 풀고 스킬 칸을 다시 켠다. 힘겨루기가 어떻게 끝나든 호출한다. 다른 물고기는 leapDelay초 더 멈춰 둔다(HoldsLeaps).
        /// 누르고 있던 키는 뗄 때까지 무시하게 한다(IgnoreHeldClick). 이유: 스킬로 물고기를 맞히고 키를 떼지 않았으면, 끝나자마자 스킬이 또 나가 버린다.
        /// </summary>
        private void EndFight()
        {
            input.MoveLocked = false;
            leapsHeldUntil = Time.time + leapDelay;
            SetArmed(false); // 빈 찌 상태로. 낚았으면 Catch가 이어서 때리기를 켠다
            if (slots != null) slots.IgnoreHeldClick();
            if (cameraFollow != null) cameraFollow.EndZoom();
        }
        #endregion

        #region Release - 물고기 놓기
        /// <summary>
        /// 들고 있는 물고기를 없애고 빈 찌로 돌아간다(PutDown). 쟁여둔 물고기는 그대로 남는다. F(시험용)나 Inspector 메뉴로, 또는 다 닳았을 때 BreakIfWornOut이, 복어가 터졌을 때 OnExploded가 부른다. 스킬을 쓰는 중에는 놓지 않는다.
        /// 이유: 스킬 도중에 스킬을 끄면 다음에 켤 때 끊긴 스킬이 이어진다.
        /// </summary>
        [ContextMenu("물고기 놓기")]
        public void Release()
        {
            if (state != State.Holding || (slots != null && slots.IsActive)) return;
            if (fishBody != null) Destroy(fishBody.gameObject); // Destroy는 이번 프레임이 끝날 때 없애므로 아래에서 능력을 되돌려도 안전하다
            PutDown();
        }

        /// <summary>
        /// 능력과 무기 값을 되돌리고 빈 찌 상태로 만든다. 물고기 오브젝트는 건드리지 않는다. Release(없애기)와 SwapStored(쟁여두기)가 호출한다.
        /// 나눈 이유: 두 경우 모두 무기 쪽 정리는 같고, 물고기를 없애는지 꺼 두는지만 다르다.
        /// </summary>
        private void PutDown()
        {
            if (traits != null) traits.Unequip();
            fish = null;
            fishBody = null;
            line.SetHeldFish(false, 0f, 0f, 1f); // 빈 찌는 다시 움직이는 방향을 보고 원래 무게로 돌아간다
            if (hitter != null)
            {
                hitter.Weapon = bareWeapon;
                hitter.SetHeldBody(0f, 0f); // 다시 찌만 때린다
            }
            wearsOut = false;
            state = State.Empty;
            if (bobberSprite != null) bobberSprite.enabled = true;
            SetArmed(false);
        }

        /// <summary>
        /// F를 누르면 물고기를 놓는다. PlayerInputReader.InteractPressed에서 호출된다.
        /// 가까이에 상점처럼 F를 쓰는 대상이 있으면 놓지 않는다. 이유: 상점을 열 때마다 든 물고기가 사라진다.
        /// </summary>
        private void OnInteract()
        {
            if (releaseWithInteract && (character == null || character.FindInteractTarget() == null)) Release();
        }
        #endregion

        #region OnFellOut - 물에 빠지면 놓치기
        /// <summary>
        /// 힘겨루기 중에 플레이어가 물에 빠지면 놓친 것으로 한다. PlayerController2D.FellOut에서 호출된다.
        /// 이유: 힘겨루기 동안에는 이동이 잠겨서, 풀어 주지 않으면 튀어올라도 배로 돌아갈 수 없다.
        /// </summary>
        private void OnFellOut()
        {
            if (state == State.Fighting && fishBody != null) Escape();
        }
        #endregion

        #region SetArmed - 무기 켜고 끄기
        /// <summary>
        /// 때리기는 물고기를 들었을 때만(또는 emptyCanAttack) 켜고, 스킬은 언제나 켠다. Start, Hold, EndFight, PutDown이 호출한다.
        /// 이유: 물고기가 있을 때와 없을 때 같은 버튼이 다른 일을 하면 헷갈린다. 그래서 스킬은 그대로 두고 데미지를 주는 쪽만 끈다.
        /// </summary>
        private void SetArmed(bool armed)
        {
            if (slots != null) slots.enabled = true;
            if (hitter != null) hitter.enabled = armed || emptyCanAttack;
        }
        #endregion

        #region OnGUI - QTE
        /// <summary>
        /// 힘겨루기 중이면 이번 QTE를 그린다. Unity가 호출한다. 든 물고기와 내구도는 GameHud가 보여 준다.
        /// 이유: OnGUI는 Canvas로 만든 UI보다 앞에 그려져서, 화면 끝에서 낚아도 QTE가 다른 UI에 가리지 않는다.
        /// </summary>
        private void OnGUI()
        {
            if (state == State.Fighting && !GamePause.IsPaused) DrawQte(Screen.height / 1080f); // 해상도에 맞춘 배율. 메뉴를 열면 메뉴 위에 겹치지 않게 숨긴다
        }

        /// <summary>
        /// 플레이어 머리 위와 물고기의 화면 위치를 구해 이번 QTE에게 그리게 한다. OnGUI가 호출한다.
        /// Repaint일 때만 그리는 이유: Unity는 한 프레임에 OnGUI를 여러 번(배치, 입력, 그리기) 부르는데, 그림은 그리기 때만 필요하다.
        /// </summary>
        private void DrawQte(float unit)
        {
            Camera view = Camera.main; // 월드 좌표를 화면 좌표로 바꿀 카메라
            if (Event.current.type != EventType.Repaint || view == null || fishBody == null) return;
            qte.Draw(ToGui(view, arm.transform.position + Vector3.up * qteHeight), ToGui(view, fishBody.transform.position), unit);
        }

        /// <summary>
        /// 월드 좌표를 OnGUI 좌표로 바꾼다. 카메라는 화면 아래가 0이고 OnGUI는 위가 0이라 세로를 뒤집는다.
        /// </summary>
        private static Vector2 ToGui(Camera view, Vector3 world)
        {
            Vector3 screen = view.WorldToScreenPoint(world);
            return new Vector2(screen.x, Screen.height - screen.y);
        }
        #endregion
    }
}
