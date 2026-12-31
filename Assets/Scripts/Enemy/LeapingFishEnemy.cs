using System.Collections.Generic;
using Fishwing.Stages;
using Fishwing.Weapon;
using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 물에서 튀어 올라 덮치는 물고기들의 공용 움직임. 물속을 배회하다가 때가 되면 조준하고, 높이 튀어 올라 위에서 플레이어를 덮친 뒤 그대로 물로 들어간다.
    /// 튀어 오른 동안 찌에 맞으면 떨어져서 땅 위에서 퍼덕이며 플레이어 쪽으로 튀어 다닌다. 물에 빠지면 다시 물속으로 돌아간다. 물속에서는 맞지 않는다.
    /// 플레이어가 낚시(QTE) 중이면 이미 날아가는 물고기 말고는 모두 그 자리에 멈춘다(Holds). 이동이 막힌 동안 새로 덮치면 피할 수 없기 때문이다.
    /// 상속 순서: EnemyBase(체력, 맞기, 데미지, 낚이기) > LeapingFishEnemy(움직임) > MarlinEnemy, MackerelEnemy 등(번호와 이름).
    /// 이유: 지금은 표의 7종이 모두 같은 움직임을 쓴다. 한곳에 두어야 고칠 때 한 번만 고친다. 속도와 크기는 프리팹마다 다르게 정한다.
    /// 나중에 한 물고기만 다르게 움직이게 하려면 그 물고기가 EnemyBase를 바로 상속받아 Act를 새로 만들면 된다.
    /// </summary>
    public abstract class LeapingFishEnemy : EnemyBase
    {
        private enum State { Swim, Aim, Leap, Ground } // 헤엄, 조준, 도약, 땅에서 퍼덕임

        [Header("물")]
        [Tooltip("물 표면 높이(y). 이보다 아래면 물속")]
        [SerializeField] private float surfaceY = -4.5f;
        [Tooltip("헤엄칠 때 물 표면 아래 깊이(유닛)")]
        [SerializeField] private float swimDepth = 0.8f; // 물 그림이 반투명이라 어렴풋이 보이는 깊이
        [Tooltip("헤엄칠 수 있는 x 범위 (최소, 최대). 스테이지에서 고른 맵에서는 맵의 범위(StageMap)를 대신 쓴다")]
        [SerializeField] private Vector2 swimRangeX = new Vector2(-18f, 18f);
        [Tooltip("물속을 배회하는 속도(유닛/초)")]
        [SerializeField] private float wanderSpeed = 3.5f; // 느긋하게. 어디로 갈지 보이게
        [Tooltip("배회하다 방향을 바꾸는 간격(초) (최소, 최대)")]
        [SerializeField] private Vector2 wanderTurnTime = new Vector2(1.5f, 3f);

        [Header("조준과 도약")]
        [Tooltip("물 표면에 올라와 떨면서 조준하는 시간(초). 플레이어가 피할 신호")]
        [SerializeField] private float aimTime = 0.55f;
        [Tooltip("공격 주기(초) (최소, 최대). 물에 들어간 뒤 이 시간이 지나면 어디에 있든 바로 조준한다")]
        [SerializeField] private Vector2 attackInterval = new Vector2(3f, 5f); // 자리를 맞추게 하면 플레이어를 따라다니기만 하고 공격하지 않는다
        [Tooltip("도약 중 중력(유닛/초²). 클수록 빠르고 날카롭게 솟았다 떨어진다")]
        [SerializeField] private float leapGravity = 30f;
        [Tooltip("꼭대기가 플레이어보다 높은 거리(유닛). 높을수록 가파르게 내리꽂는다")]
        [SerializeField] private float pounceHeight = 4f; // 플레이어 키(1.4)의 3배쯤. 위에서 덮치는 각도(약 60도)가 나온다

        [Header("땅에서")]
        [Tooltip("땅에서 퍼덕이는 중력(유닛/초²)")]
        [SerializeField] private float groundGravity = 30f;
        [Tooltip("퍼덕이며 튀는 간격(초) (최소, 최대)")]
        [SerializeField] private Vector2 flopInterval = new Vector2(0.45f, 0.85f);
        [Tooltip("퍼덕일 때 튀는 속도 (가로, 세로)(유닛/초)")]
        [SerializeField] private Vector2 flopSpeed = new Vector2(4.5f, 8f);
        [Tooltip("퍼덕일 때 플레이어 반대쪽으로 튈 확률(0~1)")]
        [SerializeField, Range(0f, 1f)] private float flopWrongWay = 0.2f; // 가끔 엉뚱하게 튀어야 살아 있는 물고기 같다

        [Header("들이받기")]
        [Tooltip("도약에 꿰뚫린 플레이어가 밀려나는 속도(유닛/초)")]
        [SerializeField] private float leapKnock = 12f;
        [Tooltip("땅에서 부딪힌 플레이어가 밀려나는 속도 (가로, 세로)(유닛/초)")]
        [SerializeField] private Vector2 groundKnock = new Vector2(8f, 6f);

        private const float GroundCheck = 0.08f; // 발밑으로 이만큼까지 땅을 찾는다(유닛)
        private const float MinWander = 4f; // 배회할 때 한 번에 가는 최소 거리(유닛)
        private const float LostDistance = 20f; // 플레이어와 이보다 멀어지면 가까이 옮긴다(유닛). 화면 가로(19.2)보다 멀어서 사라지는 것이 보이지 않는다
        private static readonly Vector2 ReturnDistance = new Vector2(11f, 16f); // 옮길 때 플레이어와의 거리(유닛) (최소, 최대). 화면 절반(9.6)보다 멀어야 갑자기 나타나지 않는다
        private const float BottomY = -6f; // 이보다 아래로 떨어지면 물속으로 돌려보낸다(맵 바닥)

        private readonly List<Collider2D> terrain = new List<Collider2D>(); // 도약 중에 뚫고 지나갈 지형
        private readonly Collider2D[] overlap = new Collider2D[8]; // 지형과 겹쳤는지 검사 결과 재사용 배열
        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8]; // 땅 검사 결과 재사용 배열
        private ContactFilter2D solidFilter; // 트리거를 거르는 조건

        private State state; // 지금 하는 일
        private float stateTime; // 지금 상태가 된 뒤 지난 시간(초)
        private float cooldown; // 다음 도약까지 남은 시간(초)
        private float nextFlop; // 다음 퍼덕임까지 남은 시간(초)
        private bool airborne; // 땅 상태에서 공중에 떠 있는지. 낚시 중에 멈출지 정할 때 쓴다
        private bool ignoringTerrain; // 지형을 뚫고 지나가는 중인지
        private Vector2 aimStart; // 조준을 시작한 자리
        private float swimTargetX; // 배회하며 지금 가는 x
        private float retargetLeft; // 방향을 바꾸기까지 남은 시간(초)

        private float SwimY => surfaceY - swimDepth;
        private Vector2 SwimRange => StageMap.Current != null ? StageMap.Current.SwimRangeX : swimRangeX; // 맵마다 폭이 달라서 맵이 있으면 맵에 물어본다
        protected override string AttackDescription => state == State.Leap ? "물에서 튀어 올라 덮쳤습니다" : "땅에서 퍼덕이다 들이받았습니다"; // 게임오버 화면의 죽은 이유. 이 물고기는 이 두 상태에서만 플레이어를 때린다
        protected override bool CanBeHit => state == State.Leap || state == State.Ground; // 물속에서도 맞으면 위에서 휘두르기만 하면 되어 재미가 없다

        #region Start - 지형 모으고 물속에서 시작하기
        /// <summary>
        /// 뚫고 지나갈 지형을 모은 뒤, 태어난 x 위치의 물속에서 헤엄치기 시작한다. Unity가 첫 프레임 전에 호출한다.
        /// 지형 = 단단한 땅과 움직이는 배(BoatFloat.IsGround). 레이어를 새로 만들지 않아도 된다.
        /// 이유: SpawnManager는 대강의 자리만 정한다. 헤엄칠 깊이와 범위는 물고기가 알고 있으므로 여기서 맞춘다.
        /// </summary>
        protected override void Start()
        {
            base.Start();
            solidFilter = new ContactFilter2D { useTriggers = false };
            foreach (var c in FindObjectsByType<Collider2D>())
                if (!c.isTrigger && BoatFloat.IsGround(c)) terrain.Add(c);
            Vector2 pos = new Vector2(Mathf.Clamp(Body.position.x, SwimRange.x, SwimRange.y), SwimY); // 헤엄치기 시작할 자리
            Body.position = pos;
            transform.position = pos;
            BackToWater();
        }
        #endregion

        #region Act - 상태마다 움직이기
        /// <summary>
        /// 지금 상태의 움직임을 계산하고, 물 밖이면 몸이 플레이어에 닿았는지 본다. EnemyBase가 자유로울 때 물리 틱마다 호출한다.
        /// 이유: 쓰러졌거나 낚인 동안에는 불리지 않아서, 여기서는 이 움직임만 생각하면 된다.
        /// 낚시 때문에 멈춘 물속 물고기(Holds)는 아무것도 하지 않는다. 시간(stateTime, cooldown)도 흐르지 않으므로, 조준하던 물고기는 풀린 뒤 남은 만큼 더 떨다가 튀어오른다.
        /// </summary>
        protected override void Act(float dt)
        {
            bool held = Holds; // 이번 틱에 낚시 때문에 멈춰 있는지
            if (held && state != State.Ground) return;
            stateTime += dt;
            switch (state)
            {
                case State.Swim: SwimStep(dt); break;
                case State.Aim: AimStep(); break;
                case State.Leap: LeapStep(); break;
                case State.Ground: GroundStep(dt); break;
            }
            if (state == State.Leap || (state == State.Ground && !held)) TouchPlayer(TouchKnock());
        }
        #endregion

        #region Holds - 낚시 중에 멈추기
        /// <summary>
        /// 플레이어가 낚시 중이거나 막 끝나서(FishingCatch.HoldsLeaps) 이 물고기가 멈춰 있어야 하는지. Act와 GroundStep이 물리 틱마다 읽는다.
        /// 이미 튀어오른 물고기와, 맞거나 퍼덕여서 공중에 뜬 물고기는 멈추지 않는다. 이유: 공중에 얼어붙으면 어색하고, 이미 시작된 공격은 그대로 맞는 것이 규칙이다.
        /// </summary>
        private bool Holds => state != State.Leap && !(state == State.Ground && airborne) && FishingCatch.Current != null && FishingCatch.Current.HoldsLeaps;
        #endregion

        #region TouchKnock - 들이받을 때 밀어내는 방향
        /// <summary>
        /// 닿은 플레이어가 밀려날 속도를 구한다. 도약 중이면 날아가는 방향, 땅에서는 바깥 위쪽이다. Act가 TouchPlayer에 넘긴다.
        /// 이유: 꿰뚫린 방향으로 날아가야 창에 찔린 것 같고, 땅에서는 서로 떨어져야 다시 때릴 거리가 생긴다.
        /// </summary>
        private Vector2 TouchKnock()
        {
            if (state == State.Leap)
            {
                Vector2 dir = Body.linearVelocity.normalized; // 날아가는 방향
                return new Vector2(dir.x, Mathf.Max(dir.y, 0.4f)).normalized * leapKnock;
            }
            float away = Player != null && Player.position.x < Body.position.x ? -1f : 1f; // 물고기에서 플레이어 쪽
            return new Vector2(away * groundKnock.x, groundKnock.y);
        }
        #endregion

        #region OnKnocked - 맞아서 떨어지기
        /// <summary>
        /// 도약 중에 맞으면 땅에서 퍼덕이는 상태가 된 뒤 밀려난다. 맞았을 때 EnemyBase.TryReact가 호출한다.
        /// 이유: 맞받아치면 떨어뜨려 땅에서 때릴 기회가 생긴다.
        /// </summary>
        protected override void OnKnocked(Vector2 velocity)
        {
            if (state == State.Leap)
            {
                Enter(State.Ground);
                nextFlop = flopInterval.y; // 떨어진 뒤 잠깐 정신을 못 차린다
            }
            base.OnKnocked(velocity);
        }
        #endregion

        #region SwimStep - 물속 배회
        /// <summary>
        /// 물속을 이리저리 배회하다가 공격 주기(attackInterval)가 되면 그 자리에서 조준을 시작한다. Act가 호출한다.
        /// 이유: 공격 자리를 찾아 쫓아다니게 하면 헤엄이 플레이어보다 느려 공격을 못 하거나 목표가 흔들려 우왕좌왕한다.
        /// 어디서 솟든 Launch가 플레이어를 향해 날아가므로 자리는 상관없다.
        /// </summary>
        private void SwimStep(float dt)
        {
            if (StageMap.Current != null && Player != null && Mathf.Abs(Player.position.x - Body.position.x) > LostDistance)
            {
                ComeBack();
                return;
            }
            cooldown -= dt;
            retargetLeft -= dt;
            Vector2 range = SwimRange; // 이번 틱에 쓸 범위
            if (retargetLeft <= 0f || Mathf.Abs(swimTargetX - Body.position.x) < 0.3f) // 다 왔거나 때가 되면 새 방향
            {
                retargetLeft = Random.Range(wanderTurnTime.x, wanderTurnTime.y);
                float x = Body.position.x;
                float dir = Random.value < 0.5f ? -1f : 1f;
                if (x + dir * MinWander > range.y || x + dir * MinWander < range.x) dir = -dir; // 벽 쪽이면 반대로
                swimTargetX = Mathf.Clamp(x + dir * Random.Range(MinWander, MinWander * 2.5f), range.x, range.y); // 가까우면 제자리에서 떠는 것처럼 보인다
            }
            Vector2 next = Vector2.MoveTowards(Body.position, new Vector2(swimTargetX, SwimY), wanderSpeed * dt);
            if (Mathf.Abs(swimTargetX - Body.position.x) > 0.3f) Facing = swimTargetX > Body.position.x ? 1 : -1;
            Body.MovePosition(next);
            SetPose(0f);
            if (cooldown <= 0f && Player != null) Enter(State.Aim);
        }
        #endregion

        #region ComeBack - 플레이어 근처로 옮기기
        /// <summary>
        /// 멀리 남겨진 물고기를 플레이어 근처의 물속으로 옮긴다. SwimStep이 플레이어와 LostDistance보다 멀어졌을 때 호출한다.
        /// 이유: 스테이지 맵은 화면 4개만큼 넓은데 물고기는 플레이어보다 느리다. 그대로 두면 화면 밖에 마릿수만 채우고 있거나, 맵 반대편에서 엄청난 속도로 날아온다.
        /// 맵 밖으로 나가는 쪽이면 반대쪽으로 옮긴다. 시험용 땅은 좁아서 쓰지 않는다(StageMap.Current가 null).
        /// </summary>
        private void ComeBack()
        {
            Vector2 range = SwimRange; // 맵의 물 범위
            float offset = Random.Range(ReturnDistance.x, ReturnDistance.y) * (Random.value < 0.5f ? -1f : 1f); // 플레이어에서 떨어질 거리와 방향
            float x = Player.position.x + offset;
            if (x < range.x || x > range.y) x = Player.position.x - offset;
            Vector2 pos = new Vector2(Mathf.Clamp(x, range.x, range.y), SwimY); // 새 자리
            Body.position = pos;
            transform.position = pos;
            retargetLeft = 0f; // 새 자리에서 갈 곳을 다시 고른다
        }
        #endregion

        #region AimStep - 물 표면에서 떨며 조준
        /// <summary>
        /// 물 표면 바로 아래로 떠오르며 플레이어 쪽으로 머리를 들고 떤다. 시간이 다 되면 도약한다. Act가 호출한다.
        /// 이유: 아무 신호 없이 튀어나오면 피할 수 없다. 떨림이 보이면 점프로 피하거나 휘둘러 맞받아칠 준비를 할 수 있다.
        /// </summary>
        private void AimStep()
        {
            float t = Mathf.Clamp01(stateTime / aimTime);
            float shake = Mathf.Sin(stateTime * 70f) * 0.06f * t; // 점점 세게 떤다
            Vector2 pos = Vector2.Lerp(aimStart, new Vector2(aimStart.x, surfaceY - 0.35f), t * (2f - t));
            Body.MovePosition(pos + new Vector2(shake, 0f));
            if (Player != null) Facing = Player.position.x >= pos.x ? 1 : -1;
            SetPose(Mathf.Lerp(0f, 40f, t));
            if (stateTime >= aimTime) Launch();
        }
        #endregion

        #region Launch - 도약
        /// <summary>
        /// 높이 솟아올라, 꼭대기를 지나 내려오는 길에 플레이어를 덮치도록 속도를 정한다. 가까우면 거의 수직으로, 멀면 큰 포물선으로 날아온다. AimStep이 호출한다.
        /// 이유: 위에서 내리꽂아야 극적이고, 오래 날아서 맞받아치기 쉽다. 덮친 뒤에는 그대로 발판을 뚫고 물로 들어간다.
        /// 계산: 꼭대기 높이 = 플레이어 + pounceHeight. 올라가는 속도 = √(2g x 올라갈 높이), 올라가는 시간 = 속도 / g,
        /// 내려오는 시간 = √(2 x 내려올 높이 / g). 가로 속도 = 가로 거리 / (두 시간의 합).
        /// </summary>
        private void Launch()
        {
            Vector2 from = Body.position;
            Vector2 target = Player != null ? (Vector2)Player.position : from + new Vector2(Facing * 6f, 2f);
            float apexY = Mathf.Max(target.y, from.y + 1f) + pounceHeight;
            float vy = Mathf.Sqrt(2f * leapGravity * (apexY - from.y));
            float riseTime = vy / leapGravity;
            float fallTime = Mathf.Sqrt(2f * (apexY - target.y) / leapGravity);
            float vx = (target.x - from.x) / (riseTime + fallTime);
            Enter(State.Leap);
            Body.linearVelocity = new Vector2(vx, vy);
        }
        #endregion

        #region LeapStep - 날아가기
        /// <summary>
        /// 날아가는 방향으로 머리를 돌리고, 물로 떨어지면 다시 헤엄친다. Act가 호출한다.
        /// 이유: 속도 방향으로 기울여야 솟구쳤다 꽂히는 모양이 난다.
        /// </summary>
        private void LeapStep()
        {
            Vector2 v = Body.linearVelocity;
            if (Mathf.Abs(v.x) > 0.1f) Facing = v.x > 0f ? 1 : -1;
            SetPose(Mathf.Atan2(v.y, Mathf.Abs(v.x)) * Mathf.Rad2Deg);
            if (v.y < 0f && Body.position.y < surfaceY) BackToWater();
        }
        #endregion

        #region GroundStep - 땅에서 퍼덕이기
        /// <summary>
        /// 땅에 닿아 있으면 때때로 플레이어 쪽으로 튀고, 공중에서는 몸을 비튼다. 물에 빠지면 다시 헤엄친다. Act가 호출한다.
        /// 맞아서 지형 속에 겹친 채 떨어졌다면 빠져나온 뒤에야 지형과 부딪히게 한다.
        /// 이유: 겹친 채로 충돌을 켜면 물리가 몸을 튕겨 내 엉뚱한 곳으로 날아간다.
        /// </summary>
        private void GroundStep(float dt)
        {
            if (ignoringTerrain && !OverlapsTerrain()) SetTerrainIgnored(false);
            if (Body.position.y < surfaceY - 0.3f || Body.position.y < BottomY)
            {
                BackToWater();
                return;
            }

            Vector2 floor = Vector2.zero; // 딛고 있는 땅(배)이 움직이는 속도
            bool grounded = !ignoringTerrain && OnGround(out floor) && Body.linearVelocity.y - floor.y <= 0.3f; // 배가 떠오르는 속도는 빼고 본다
            airborne = !grounded;
            if (grounded)
            {
                Land(); // 땅에 닿았으니 공중콤보가 끝난다
                Body.linearVelocity = new Vector2(Mathf.MoveTowards(Body.linearVelocity.x, floor.x, 30f * dt), Body.linearVelocity.y); // 배 위에서 미끄러지지 않게
                SetPose(0f);
                if (Holds) return; // 낚시 중에는 땅에 가만히 있는다. 배를 따라 움직이는 것은 위에서 이미 했다
                nextFlop -= dt;
                if (nextFlop <= 0f) Flop();
            }
            else
            {
                SetPose(Mathf.Sin(stateTime * 22f) * 25f); // 공중에서 몸을 비튼다
            }
        }
        #endregion

        #region Flop - 한 번 튀기
        /// <summary>
        /// 플레이어 쪽으로(가끔 반대로) 튀어 오른다. GroundStep이 땅에 닿아 있을 때 호출한다.
        /// 이유: 걸어서 쫓으면 물고기 같지 않다. 튀는 간격과 방향을 조금씩 흔들어 박자를 읽기 어렵게 한다.
        /// </summary>
        private void Flop()
        {
            nextFlop = Random.Range(flopInterval.x, flopInterval.y);
            int dir = Player != null && Player.position.x < Body.position.x ? -1 : 1;
            if (Random.value < flopWrongWay) dir = -dir;
            Facing = dir;
            Body.linearVelocity = new Vector2(dir * flopSpeed.x * Random.Range(0.7f, 1.2f), flopSpeed.y * Random.Range(0.8f, 1.1f));
        }
        #endregion

        #region Enter - 상태 바꾸기
        /// <summary>
        /// 새 상태에 맞게 물리 방식, 지형 충돌, 그리는 순서를 바꾼다. 상태를 바꾸는 모든 곳이 호출한다.
        /// 이유: 물속은 코드로 옮기고(Kinematic), 도약과 땅은 중력으로 움직인다(Dynamic). 물속에서는 물 그림 뒤에 그려 잠겨 보이게 한다.
        /// </summary>
        private void Enter(State next)
        {
            state = next;
            stateTime = 0f;
            airborne = true; // 땅 상태는 늘 공중에서 맞아 떨어지며 시작한다. 땅에 닿으면 GroundStep이 끈다
            bool underwater = next == State.Swim || next == State.Aim;
            Body.bodyType = underwater ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
            if (underwater) Body.linearVelocity = Vector2.zero;
            Body.gravityScale = (next == State.Ground ? groundGravity : leapGravity) / Mathf.Abs(Physics2D.gravity.y);
            SetTerrainIgnored(next != State.Ground || OverlapsTerrain());
            if (Sprite != null) Sprite.sortingOrder = underwater ? -2 : FrontSorting; // 물속이면 물(-1) 뒤
            if (next == State.Aim) aimStart = Body.position;
        }
        #endregion

        #region BackToWater - 물로 돌아가기
        /// <summary>
        /// 물속 헤엄으로 돌아가고 다음 도약까지 쉰다. 도약이 끝나거나 땅에서 물로 떨어지면 호출한다.
        /// 이유: 덮친 뒤 바로 다시 덮치면 피할 틈이 없다.
        /// </summary>
        private void BackToWater()
        {
            cooldown = Random.Range(attackInterval.x, attackInterval.y);
            Land(); // 물에 빠져도 공중콤보가 끝난다
            retargetLeft = 0f; // 물에 들어가자마자 새 방향을 고른다
            Enter(State.Swim);
        }
        #endregion

        #region 지형 검사
        /// <summary>
        /// 지형과 부딪히지 않게 하거나 다시 부딪히게 한다. Enter와 GroundStep이 호출한다.
        /// 이유: 도약할 때 발판 아래 물에서 발판을 뚫고 올라와야 하고, 떨어진 뒤에는 발판 위에 서야 한다.
        /// </summary>
        private void SetTerrainIgnored(bool ignore)
        {
            if (ignoringTerrain == ignore) return;
            ignoringTerrain = ignore;
            foreach (var c in terrain)
                if (c != null) Physics2D.IgnoreCollision(Shape, c, ignore);
        }

        /// <summary>
        /// 몸이 지형과 겹쳐 있는지. 겹친 채로 충돌을 켜지 않으려고 Enter와 GroundStep이 호출한다.
        /// </summary>
        private bool OverlapsTerrain()
        {
            int count = Shape.Overlap(solidFilter, overlap);
            for (int i = 0; i < count; i++)
                if (terrain.Contains(overlap[i])) return true;
            return false;
        }

        /// <summary>
        /// 발밑 GroundCheck 안에 위를 보는 지형이 있는지. 있으면 그 지형이 움직이는 속도(floor)도 알려 준다. GroundStep이 퍼덕일 때를 정하려고 호출한다.
        /// </summary>
        private bool OnGround(out Vector2 floor)
        {
            floor = Vector2.zero;
            int count = Shape.Cast(Vector2.down, solidFilter, groundHits, GroundCheck);
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].normal.y <= 0.6f || !terrain.Contains(groundHits[i].collider)) continue;
                floor = BoatFloat.VelocityOf(groundHits[i].collider);
                return true;
            }
            return false;
        }
        #endregion
    }
}
