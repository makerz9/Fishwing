using Fishwing.CameraSystem;
using Fishwing.Combat;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 낚시. 물고기를 들고 있지 않은 찌가 적(IFishable)에 닿으면 힘겨루기를 시작하고, 이기면 그 물고기가 찌에 붙어 무기가 된다.
    /// - 빈 찌: 스킬(MaceSkillSlots)과 때리기(WeightHitter)를 끈다. 찌는 휘두를 수 있지만 낚는 도구일 뿐이다.
    /// - 힘겨루기: 화면이 물고기 쪽으로 줌하고, 이동과 점프가 막힌다. 빨간 바가 오른쪽에서 왼쪽으로 차오르고, A/D를 번갈아 연타하면 밀어낸다.
    ///   빨간 바가 다 차면 실패(물고기는 하던 대로 다시 움직인다), 다 밀어내면 성공.
    /// - 물고기를 든 찌: 물고기가 찌에 붙고 스킬과 때리기가 다시 켜진다. 시험용으로 F를 누르면 물고기를 놓는다.
    /// 찌(FishingLine)와 같은 오브젝트에 붙인다. 없으면 FishingLine이 시작할 때 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingLine))]
    public class FishingCatch : MonoBehaviour
    {
        private enum State { Empty, Fighting, Holding }

        [Header("낚시 시작")]
        [Tooltip("켜면 물고기가 없어도 스킬과 때리기를 쓸 수 있다(예전처럼). 끄면 빈 찌는 낚는 데만 쓴다")]
        [SerializeField] private bool emptyCanAttack = false; // 빈 찌로도 때리면 적에 닿을 때마다 낚시와 공격이 겹친다
        [Tooltip("놓친 물고기를 다시 낚을 수 있을 때까지 시간(초)")]
        [SerializeField] private float rehookDelay = 1.5f; // 풀려난 자리에 찌가 그대로 있어서 바로 다시 걸리는 것을 막는다
        [Tooltip("찌 그림보다 낚는 판정을 넓히는 거리(유닛)")]
        [SerializeField] private float hookExtraRadius = 0.1f;

        [Header("힘겨루기")]
        [Tooltip("시작할 때 빨간 바가 찬 정도(0~1)")]
        [SerializeField, Range(0.05f, 0.95f)] private float startRed = 0.5f; // 가운데에서 시작해 어느 쪽으로든 끝날 수 있게
        [Tooltip("가만히 있을 때 빨간 바가 1초에 차오르는 양(0~1). 물고기의 FightStrength가 곱해진다")]
        [SerializeField] private float fishPull = 0.25f; // 아무것도 안 하면 2초 만에 놓친다
        [Tooltip("A/D를 한 번 누를 때 빨간 바를 밀어내는 양(0~1)")]
        [SerializeField] private float pushPerPress = 0.07f; // 1초에 6번 누르면 3초쯤에 낚는다
        [Tooltip("켜면 A와 D를 번갈아 눌러야만 밀어낸다. 끄면 같은 키를 연타해도 된다")]
        [SerializeField] private bool mustAlternate = true; // "AD 빨리 누르기". 한 키만 두드리는 것보다 손이 바쁘게
        [Tooltip("힘겨루기 동안 카메라 화면 크기(세로 절반, 유닛). 평소는 5.4")]
        [SerializeField] private float zoomSize = 3.4f;
        [Tooltip("한 번 누를 때 물고기가 플레이어 쪽으로 끌려오는 거리(유닛)")]
        [SerializeField] private float tugDistance = 0.35f; // 누를 때마다 당겨지는 게 보이게
        [Tooltip("팽팽한 줄이 떨리는 폭(유닛). 빨간 바가 찰수록 세게 떤다")]
        [SerializeField] private float lineShake = 0.12f;

        [Header("잡은 뒤")]
        [Tooltip("켜면 물고기를 든 동안 찌(네모) 그림을 숨긴다")]
        [SerializeField] private bool hideBobberWhenHolding = true;
        [Tooltip("켜면 F로 든 물고기를 놓는다(시험용). 놓은 물고기는 사라진다")]
        [SerializeField] private bool releaseWithInteract = true; // 다시 낚아 보려고

        [Tooltip("든 물고기의 배가 위로 가면 등이 위로 오게 뒤집는 데 걸리는 시간(초)")]
        [SerializeField] private float rollTime = 0.15f; // 한 프레임에 뒤집으면 끊겨 보인다
        [Tooltip("찌가 이 속도(유닛/초)보다 느릴 때만 뒤집는다")]
        [SerializeField] private float rollMaxSpeed = 12f; // 크게 돌리는 동안 뒤집히면 깜빡이는 것처럼 보인다

        [Header("화면 표시")]
        [SerializeField] private bool showLabel = true; // 왼쪽 위에 지금 상태를 보여줄지
        [SerializeField] private Color redColor = new Color(0.9f, 0.15f, 0.15f); // 물고기 힘
        [SerializeField] private Color playerColor = new Color(0.25f, 0.6f, 1f); // 플레이어 힘
        [SerializeField] private Color keyColor = new Color(0.97f, 0.97f, 0.97f); // 키 그림
        [SerializeField] private Color nextKeyColor = new Color(1f, 0.85f, 0.2f); // 다음에 누를 키 테두리

        private const float TugReturn = 5f; // 끌려온 물고기가 제자리로 돌아가는 빠르기(1/초)
        private const float RollDeadZone = 0.2f; // 머리가 거의 수직이면(가로 성분이 이보다 작으면) 뒤집지 않는다. 매달려 흔들릴 때 왔다 갔다 하지 않게
        private const float KeyClickTime = 0.12f; // 키가 눌려 들어갔다 돌아오는 시간(초)
        private const float BarShake = 6f; // 빨간 바가 다 찼을 때 바가 흔들리는 폭(픽셀, 화면 높이 1080 기준)

        private FishingLine line; // 찌 물리. 힘겨루기 동안 Pin으로 붙잡는다
        private WeightHitter hitter; // 때리기. 빈 찌일 때 끈다
        private MaceSkillSlots slots; // 스킬. 빈 찌일 때 끈다
        private SpriteRenderer bobberSprite; // 찌 네모 그림
        private CircleCollider2D bobberCircle; // 찌 크기. 낚는 판정 반지름
        private PlayerArmAim arm; // 클릭을 스킬에 넘겼는지 되돌리려고
        private PlayerInputReader input; // A/D 연타와 이동 잠금
        private PlayerController2D player; // 리스폰 알림과 끌려오는 방향
        private CameraFollow2D cameraFollow; // 줌
        private ContactFilter2D filter; // 트리거를 거르는 조건
        private readonly RaycastHit2D[] hits = new RaycastHit2D[8]; // 낚는 판정 결과 재사용 배열

        private State state; // 지금 상태
        private IFishable fish; // 힘겨루기 중이거나 들고 있는 물고기
        private Component fishBody; // 그 물고기 컴포넌트. 사라졌는지 확인하고 위치를 읽는다
        private Vector2 pinOffset; // 물고기 위치에서 찌가 닿은 곳까지
        private float red; // 빨간 바가 찬 정도(0~1)
        private int lastSide; // 마지막으로 누른 키(-1 = A, 1 = D, 0 = 아직 없음)
        private float tug; // 끌려온 정도(0~1). 누르면 1이 되고 줄어든다
        private float leftClick, rightClick; // A, D 키가 눌려 들어간 정도(0~1)
        private Vector3 heldScale; // 찌에 붙은 직후 물고기 크기. 뒤집을 때 기준
        private float roll = 1f; // 물고기가 뒤집힌 정도(1 = 그대로, -1 = 위아래 반전)
        private float rollTarget = 1f; // 뒤집어야 할 쪽(1 또는 -1)
        private Object escaped; // 방금 놓친 물고기
        private float rehookLeft; // 그 물고기를 다시 낚을 수 있을 때까지 남은 시간(초)
        private Vector2 lastPosition; // 지난 프레임 찌 위치. 빠른 찌가 물고기를 건너뛰지 않게 길을 훑는다
        private Texture2D white; // 바와 키를 그릴 흰 그림

        public bool HasFish => state == State.Holding; // 물고기를 들고 있는지
        public bool IsFighting => state == State.Fighting; // 힘겨루기 중인지

        #region Awake - 컴포넌트 찾기
        /// <summary>
        /// 같은 찌에 붙은 컴포넌트를 찾는다. Unity가 시작할 때 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            line = GetComponent<FishingLine>();
            hitter = GetComponent<WeightHitter>();
            slots = GetComponent<MaceSkillSlots>();
            bobberSprite = GetComponent<SpriteRenderer>();
            bobberCircle = GetComponent<CircleCollider2D>();
            filter = new ContactFilter2D { useTriggers = false };
            white = Texture2D.whiteTexture;
        }
        #endregion

        #region Start - 플레이어와 카메라 연결
        /// <summary>
        /// FishingLine이 찾은 팔에서 입력과 플레이어를 가져오고, 빈 찌 상태로 시작한다. Unity가 첫 프레임 전에 호출한다.
        /// 이유: 팔은 FishingLine의 Awake가 끝나야 알 수 있다.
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
            cameraFollow = FindAnyObjectByType<CameraFollow2D>();
            if (player != null) player.Respawned += OnRespawned;
            input.InteractPressed += OnInteract;
            lastPosition = transform.position;
            SetArmed(false);
        }
        #endregion

        #region OnDestroy - 구독 해제
        /// <summary>
        /// 사라질 때 구독을 풀고, 힘겨루기 중이었다면 이동 잠금과 줌을 푼다.
        /// </summary>
        private void OnDestroy()
        {
            if (player != null) player.Respawned -= OnRespawned;
            if (input != null)
            {
                input.InteractPressed -= OnInteract;
                input.MoveLocked = false;
            }
            if (cameraFollow != null && state == State.Fighting) cameraFollow.EndZoom();
        }
        #endregion

        #region Update - 상태마다 진행
        /// <summary>
        /// 빈 찌면 닿은 물고기를 찾고, 힘겨루기 중이면 연타를 읽어 바를 움직인다. Unity가 매 프레임 호출한다.
        /// 이유: FishingLine(LateUpdate)이 찌를 옮기기 전에 Pin을 불러야 이번 프레임에 찌가 붙잡힌다.
        /// </summary>
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // 멈칫하는 동안(HitFeedback)
            leftClick = Mathf.MoveTowards(leftClick, 0f, dt / KeyClickTime);
            rightClick = Mathf.MoveTowards(rightClick, 0f, dt / KeyClickTime);
            switch (state)
            {
                case State.Empty: TryHook(dt); break;
                case State.Fighting: Fight(dt); break;
                case State.Holding: KeepUpright(dt); break;
            }
            lastPosition = transform.position;
        }
        #endregion

        #region TryHook - 닿은 물고기 낚기
        /// <summary>
        /// 지난 프레임부터 지금까지 찌가 지나간 길에 낚을 수 있는 물고기가 있으면 힘겨루기를 시작한다. Update가 빈 찌일 때 호출한다.
        /// 이유: 빠르게 휘두른 찌는 한 프레임에 1유닛 넘게 움직여, 지금 위치만 보면 물고기를 건너뛴다. 스킬을 쓰는 중에는 낚지 않는다.
        /// </summary>
        private void TryHook(float dt)
        {
            rehookLeft -= dt;
            if (slots != null && slots.enabled && slots.IsActive) return;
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
        /// 물고기를 멈추고 이동을 막고 줌을 켠다. TryHook이 물고기를 찾으면 호출한다.
        /// </summary>
        private void BeginFight(IFishable target, Component body)
        {
            fish = target;
            fishBody = body;
            fish.Hook();
            pinOffset = (Vector2)transform.position - (Vector2)body.transform.position;
            red = startRed;
            lastSide = 0;
            tug = 0f;
            state = State.Fighting;
            input.MoveLocked = true;
        }
        #endregion

        #region Fight - 힘겨루기
        /// <summary>
        /// 빨간 바를 물고기 힘만큼 채우고, A/D 연타만큼 밀어낸다. 찌를 물고기에 붙잡고 카메라를 줌한다. Update가 매 프레임 호출한다.
        /// 빨간 바가 다 차면 Escape, 다 밀어내면 Catch로 끝낸다.
        /// </summary>
        private void Fight(float dt)
        {
            if (fishBody == null) // 다른 이유로 사라졌다
            {
                EndFight();
                state = State.Empty;
                return;
            }
            red += fishPull * Mathf.Max(0f, fish.FightStrength) * dt;
            if (input.ReelLeftPressed) Press(-1);
            if (input.ReelRightPressed) Press(1);
            tug = Mathf.MoveTowards(tug, 0f, TugReturn * dt);

            Vector2 toPlayer = (Vector2)arm.transform.position - (Vector2)fishBody.transform.position;
            Vector2 pull = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized * (tug * tugDistance) : Vector2.zero;
            fish.Struggle(pull);
            Vector2 hook = (Vector2)fishBody.transform.position + pinOffset;
            line.Pin(hook, lineShake * (0.3f + 0.7f * Mathf.Clamp01(red)));
            if (cameraFollow != null) cameraFollow.ZoomTo(hook, zoomSize);

            if (red >= 1f) Escape();
            else if (red <= 0f) Catch();
        }
        #endregion

        #region Press - 한 번 누르기
        /// <summary>
        /// 키 그림을 눌러 들어가게 하고, 번갈아 눌렀으면 빨간 바를 밀어내고 물고기를 당긴다. Fight가 A나 D가 눌린 프레임에 호출한다.
        /// </summary>
        private void Press(int side)
        {
            if (side < 0) leftClick = 1f;
            else rightClick = 1f;
            if (mustAlternate && side == lastSide) return; // 같은 키를 또 누르면 딸깍이기만 한다
            lastSide = side;
            red -= pushPerPress;
            tug = 1f;
        }
        #endregion

        #region Escape - 놓치기
        /// <summary>
        /// 물고기를 풀어 주어 원래 하던 움직임을 이어 가게 하고, 잠깐 같은 물고기를 다시 낚지 못하게 한다. Fight가 빨간 바가 다 차면 호출한다.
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
        /// 물고기를 찌에 붙이고 무기(스킬, 때리기)를 켠다. Fight가 빨간 바를 다 밀어내면 호출한다.
        /// </summary>
        private void Catch()
        {
            fish.BecomeWeapon(transform, line.FaceAngleOffset);
            line.PointOutward = fish.PointsOutward;
            heldScale = fishBody.transform.localScale;
            roll = rollTarget = 1f;
            EndFight();
            state = State.Holding;
            if (bobberSprite != null && hideBobberWhenHolding) bobberSprite.enabled = false;
            SetArmed(true);
        }
        #endregion

        #region KeepUpright - 든 물고기 등을 위로
        /// <summary>
        /// 든 물고기가 왼쪽을 봐서 배가 위로 가면 위아래를 뒤집어 등이 위로 오게 한다. Update가 물고기를 든 동안 매 프레임 호출한다.
        /// 이유: 찌는 회전만 하므로 왼쪽을 보면 그림이 거꾸로 선다. 크기를 1에서 -1로 서서히 바꿔 몸을 굴리는 것처럼 보이게 한다.
        /// 빠르게 휘두르는 동안에는 그대로 두고, 느려지면 바로 세운다. 방향 자체는 FishingLine.FaceDirection이 정한다.
        /// </summary>
        private void KeepUpright(float dt)
        {
            if (fishBody == null) return;
            float side = Mathf.Cos((transform.eulerAngles.z - line.FaceAngleOffset) * Mathf.Deg2Rad); // 머리가 오른쪽이면 +, 왼쪽이면 -
            if (line.Speed < rollMaxSpeed && Mathf.Abs(side) > RollDeadZone) rollTarget = Mathf.Sign(side);
            roll = Mathf.MoveTowards(roll, rollTarget, 2f * dt / Mathf.Max(0.01f, rollTime));
            fishBody.transform.localScale = new Vector3(heldScale.x, heldScale.y * roll, heldScale.z);
        }
        #endregion

        #region EndFight - 힘겨루기 정리
        /// <summary>
        /// 이동 잠금과 줌을 푼다. 힘겨루기가 어떻게 끝나든 호출한다.
        /// </summary>
        private void EndFight()
        {
            input.MoveLocked = false;
            if (cameraFollow != null) cameraFollow.EndZoom();
        }
        #endregion

        #region Release - 물고기 놓기
        /// <summary>
        /// 들고 있는 물고기를 없애고 빈 찌로 돌아간다. F(시험용)나 Inspector 메뉴로 부른다. 스킬을 쓰는 중에는 놓지 않는다.
        /// 이유: 스킬 도중에 스킬을 끄면 다음에 켤 때 끊긴 스킬이 이어진다.
        /// </summary>
        [ContextMenu("물고기 놓기")]
        public void Release()
        {
            if (state != State.Holding || (slots != null && slots.IsActive)) return;
            if (fishBody != null) Destroy(fishBody.gameObject);
            fish = null;
            fishBody = null;
            line.PointOutward = false; // 빈 찌는 다시 움직이는 방향을 본다
            state = State.Empty;
            if (bobberSprite != null) bobberSprite.enabled = true;
            SetArmed(false);
        }

        /// <summary>
        /// F를 누르면 물고기를 놓는다. PlayerInputReader.InteractPressed에서 호출된다.
        /// </summary>
        private void OnInteract()
        {
            if (releaseWithInteract) Release();
        }
        #endregion

        #region OnRespawned - 물에 빠지면 놓치기
        /// <summary>
        /// 힘겨루기 중에 플레이어가 리스폰하면 놓친 것으로 한다. PlayerController2D.Respawned에서 호출된다.
        /// </summary>
        private void OnRespawned()
        {
            if (state == State.Fighting && fishBody != null) Escape();
        }
        #endregion

        #region SetArmed - 무기 켜고 끄기
        /// <summary>
        /// 물고기를 들었을 때만(또는 emptyCanAttack) 스킬과 때리기를 켠다. Start, Catch, Release가 호출한다.
        /// 이유: 스킬 칸이 꺼져 있으면 좌클릭과 우클릭을 다시 순간 가속과 빠른 스윙에 돌려준다.
        /// </summary>
        private void SetArmed(bool armed)
        {
            bool on = armed || emptyCanAttack;
            if (slots != null) slots.enabled = on;
            if (hitter != null) hitter.enabled = on;
            if (!on && arm != null) arm.LeftClickTaken = arm.RightClickTaken = false;
        }
        #endregion

        #region OnGUI - 힘겨루기 바와 상태 안내
        /// <summary>
        /// 힘겨루기 중이면 화면 아래쪽에 빨간 바와 A/D 키를 그린다. 아니면 왼쪽 위(스킬 안내 아래)에 지금 상태를 적는다. Unity가 호출한다.
        /// 빨간 바는 오른쪽에서 왼쪽으로 차오르고, 두 키는 두 힘이 맞닿은 곳에 붙어 함께 밀려다닌다. 누르면 딸깍 눌려 들어간다.
        /// 이유: UI를 만들기 전에 시험하는 용도라, 씬에 아무것도 추가하지 않아도 되는 OnGUI로 그린다.
        /// </summary>
        private void OnGUI()
        {
            float unit = Screen.height / 1080f; // 해상도에 맞춘 배율
            if (state == State.Fighting)
            {
                DrawFight(unit);
                return;
            }
            if (!showLabel) return;
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Screen.height / 45) };
            style.normal.textColor = Color.black;
            string text = state == State.Holding
                ? $"물고기 무기: {fish?.DisplayName}" + (releaseWithInteract ? "  (F로 놓기)" : "")
                : "빈 찌: 적에게 찌를 닿게 하면 낚시" + (emptyCanAttack ? "" : "  (스킬 없음)");
            float top = slots != null && slots.enabled ? style.fontSize * 4.2f : 0f; // 스킬 안내가 보이면 그 아래에
            GUI.Label(new Rect(16f, 12f + top, Screen.width, style.fontSize * 1.6f), text, style);
        }

        /// <summary>
        /// 힘겨루기 바와 키를 그린다. OnGUI가 호출한다.
        /// </summary>
        private void DrawFight(float unit)
        {
            float width = Screen.width * 0.42f;
            float height = 34f * unit;
            float shake = Mathf.Sin(Time.time * 60f) * BarShake * unit * Mathf.Clamp01((red - 0.5f) * 2f); // 놓치기 직전에 바가 떤다
            var bar = new Rect((Screen.width - width) * 0.5f + shake, Screen.height * 0.78f, width, height);

            float r = Mathf.Clamp01(red);
            float front = bar.x + bar.width * (1f - r); // 두 힘이 맞닿은 곳
            Fill(new Rect(bar.x - 4f * unit, bar.y - 4f * unit, bar.width + 8f * unit, bar.height + 8f * unit), new Color(0f, 0f, 0f, 0.75f));
            Fill(new Rect(bar.x, bar.y, front - bar.x, bar.height), playerColor);
            Fill(new Rect(front, bar.y, bar.xMax - front, bar.height), redColor);
            Fill(new Rect(front - 2f * unit, bar.y - 6f * unit, 4f * unit, bar.height + 12f * unit), Color.white);

            float key = 52f * unit; // 키 한 변
            float gap = 8f * unit;
            float keyY = bar.y - key - 14f * unit;
            int next = mustAlternate ? -lastSide : 0; // 다음에 눌러야 하는 키(0이면 아무거나)
            DrawKey(new Rect(front - gap * 0.5f - key, keyY, key, key), "A", leftClick, next <= 0, unit);
            DrawKey(new Rect(front + gap * 0.5f, keyY, key, key), "D", rightClick, next >= 0, unit);

            var title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(30f * unit), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            title.normal.textColor = Color.white;
            string fishName = fish != null ? fish.DisplayName : "";
            Outlined(new Rect(bar.x, bar.yMax + 8f * unit, bar.width, 40f * unit), $"{fishName} 힘겨루기!  A D 번갈아 연타", title);
        }

        /// <summary>
        /// 키 하나를 그린다. click(0~1)만큼 아래로 눌려 들어가고 어두워진다. ready면 다음에 누를 키로 테두리를 밝힌다.
        /// </summary>
        private void DrawKey(Rect rect, string label, float click, bool ready, float unit)
        {
            float press = click * click; // 눌린 순간 깊게, 빨리 돌아온다
            float depth = 7f * unit; // 키의 옆면 높이
            var face = new Rect(rect.x, rect.y + depth * press, rect.width, rect.height - depth);
            Fill(new Rect(rect.x, rect.y + depth, rect.width, rect.height - depth), new Color(0.35f, 0.35f, 0.4f)); // 옆면
            if (ready) Fill(new Rect(face.x - 3f * unit, face.y - 3f * unit, face.width + 6f * unit, face.height + 6f * unit), nextKeyColor);
            Fill(face, Color.Lerp(keyColor, new Color(0.7f, 0.7f, 0.75f), press));
            var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28f * unit), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.normal.textColor = new Color(0.15f, 0.15f, 0.2f);
            GUI.Label(face, label, style);
        }

        /// <summary>
        /// 사각형을 color로 칠한다.
        /// </summary>
        private void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, white);
            GUI.color = old;
        }

        /// <summary>
        /// 밝은 배경에서도 읽히게 검은 테두리를 두른 글자를 쓴다.
        /// </summary>
        private static void Outlined(Rect rect, string text, GUIStyle style)
        {
            Color main = style.normal.textColor;
            style.normal.textColor = Color.black;
            for (int x = -2; x <= 2; x += 2)
                for (int y = -2; y <= 2; y += 2)
                    if (x != 0 || y != 0) GUI.Label(new Rect(rect.x + x, rect.y + y, rect.width, rect.height), text, style);
            style.normal.textColor = main;
            GUI.Label(rect, text, style);
        }
        #endregion
    }
}
