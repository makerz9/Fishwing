using Fishwing.Combat;
using Fishwing.Data;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 든 물고기의 계열 특성과 능력. 찌에 붙이고, FishingCatch가 물고기를 들 때 Equip, 놓을 때 Unequip을 부른다.
    /// 계열(표의 type):
    /// - Blade(고등어, 청새치, 날치): 치명타가 잘 난다. 표의 치명타 값을 DamageCalculator가 이미 계산하므로 여기서 할 일이 없다.
    /// - Mace(대구, 복어, 귀상어): 빠르게 때리면 맞은 자리에서 충격파가 난다.
    /// - Whip(장어): 가벼운 만큼 찌가 더 세게, 더 빠르게 돈다.
    /// 능력(데이터의 abilityKind):
    /// - Swell(복어): 부딪칠 때마다 부풀며 세지고, 다 부푼 뒤에 또 부딪치면 폭발하고 사라진다. 한동안 안 부딪치면 다시 줄어든다.
    /// - AlwaysShock(귀상어): 적이든 바닥이나 벽이든 부딪칠 때마다 눈 근처에서 충격파가 난다. 속도와 상관없이 데미지가 일정하다.
    /// - SwingLeap(날치): 빠르게 휘두르면 그 방향으로 플레이어가 짧게 날아간다.
    /// 어떤 물고기인지 번호로 확인하지 않고 데이터만 읽는다. 새 물고기도 데이터에서 계열과 능력을 고르면 바로 작동한다.
    /// 찌에 없으면 FishingCatch가 붙인다. Inspector 값을 저장하려면 찌에 직접 붙인다.
    /// </summary>
    [RequireComponent(typeof(FishingLine), typeof(WeightHitter))]
    [DefaultExecutionOrder(1350)] // WeightHitter(1300)가 이번 프레임에 때린 것을 모두 알린 뒤에 처리하려고
    public class FishTraits : MonoBehaviour
    {
        [Header("둔기 (Mace) - 충격파")]
        [Tooltip("찌가 이 속도(유닛/초)보다 빠르게 때리면 충격파가 난다. 대구와 복어가 쓴다")]
        [SerializeField] private float shockSpeed = 27f; // 크게 휘둘러 맞힐 때 찌는 28~36쯤이다. 보통 세기(25 아래)로 친 것과 차이가 있어야 한다
        [Tooltip("충격파 데미지. 때린 데미지의 몇 배인지. 2 = 200%. 귀상어는 아래에 따로 있다")]
        [SerializeField, Min(0f)] private float shockDamage = 2f; // 기획의 "200% 광역 데미지"
        [Tooltip("충격파 반경(유닛). 귀상어도 같이 쓴다")]
        [SerializeField, Min(0.1f)] private float shockRadius = 2.2f; // 내려찍기의 충격파와 같은 크기
        [SerializeField] private Color shockColor = new Color(1f, 0.75f, 0.3f); // 충격파 고리 색

        [Header("귀상어 - 부딪칠 때마다 충격파")]
        [Tooltip("귀상어의 충격파 데미지. 원래 공격력(캐릭터 공격력 + 무기 데미지)의 몇 배인지. 0.5 = 50%. 속도 배율은 곱하지 않는다")]
        [SerializeField, Min(0f)] private float hammerShockDamage = 0.5f; // 부딪칠 때마다 나는 대신 약하다
        [Tooltip("충격파가 나는 자리. 0 = 꼬리를 쥔 곳, 1 = 주둥이 끝")]
        [SerializeField, Range(0f, 1f)] private float hammerShockPoint = 0.85f; // 그림에서 두 눈 사이의 가운데
        [Tooltip("바닥이나 벽에 부딪쳐 낸 충격파 사이의 최소 간격(초)")]
        [SerializeField, Min(0f)] private float terrainShockGap = 0.25f; // 찌와 머리가 차례로 지형에 닿거나 바닥에 문지를 때 연달아 터지지 않게

        [Header("채찍 (Whip) - 빠른 찌")]
        [Tooltip("휘두르는 힘과 찌의 최고 속도에 곱하는 값. 1 = 다른 계열과 같음")]
        [SerializeField, Min(1f)] private float whipBoost = 1.6f; // 가벼우면 팔만 빨라지고 찌의 속도는 그대로라서 따로 올려 준다

        [Header("복어 - 부풀기와 폭발")]
        [Tooltip("끝까지 부푸는 데 필요한 충돌 수")]
        [SerializeField, Min(1)] private int swellStages = 10; // 기획의 10단계
        [Tooltip("한 단계마다 더해지는 무기 데미지")]
        [SerializeField] private float swellDamage = 2f; // 5에서 시작해 다 부풀면 25
        [Tooltip("마지막으로 부딪친 뒤 줄어들기 시작할 때까지 시간(초)")]
        [SerializeField] private float swellKeepTime = 3f; // 계속 때려야 유지되게
        [Tooltip("줄어들 때 한 단계가 빠지는 간격(초)")]
        [SerializeField, Min(0.05f)] private float swellShrinkTime = 1f; // 초당 한 단계
        [Tooltip("폭발 데미지. 그때 때린 데미지의 몇 배인지. 5 = 500%")]
        [SerializeField, Min(1f)] private float explodeDamage = 5f; // 직접 맞은 대상과 주변이 모두 이만큼 맞는다
        [Tooltip("폭발 반경(유닛)")]
        [SerializeField, Min(0.1f)] private float explodeRadius = 3.5f; // 열한 번 만에 한 번 나오므로 둔기 충격파보다 크게
        [SerializeField] private Color explodeColor = new Color(1f, 0.35f, 0.15f); // 폭발 고리 색

        [Header("날치 - 짧은 비행")]
        [Tooltip("찌가 이 속도(유닛/초)를 넘는 순간 날아간다")]
        [SerializeField] private float leapSwingSpeed = 30f; // 조준하려고 살짝 움직일 때는 날아가지 않게
        [Tooltip("날아가는 속도(유닛/초)")]
        [SerializeField] private float leapSpeed = 18f; // 걷는 속도(9.6)의 두 배쯤. 처음 값(13, 0.18초)의 두 배 거리를 날게 시간과 같이 올렸다
        [Tooltip("날아가는 시간(초). 이 동안 이동 키는 듣지 않는다")]
        [SerializeField] private float leapTime = 0.27f; // 시간만 두 배로 늘리면 조작이 안 되는 동안이 길어져 답답하다. 끝난 뒤 미끄러지는 것까지 옆으로 약 9유닛을 간다
        [Tooltip("다시 날아갈 수 있을 때까지 시간(초)")]
        [SerializeField] private float leapCooldown = 0.6f; // 좌우로 흔들 때마다 끌려다니지 않게
        [Tooltip("땅을 밟기 전까지 공중에서 날 수 있는 횟수")]
        [SerializeField, Min(0)] private int airLeaps = 1; // 제한이 없으면 위로 계속 휘둘러 끝없이 올라간다

        private const float MinBump = 4f; // 면으로 이보다 느리게 파고들면(유닛/초) 부딪친 것이 아니라 스치거나 끌린 것이다. 찌가 바닥에 박히는 기준(FishingLine.PlantSpeed)과 같다
        private const float GroundLift = 0.35f; // 땅에서 날아갈 때 위로 향하는 최소 비율. 아래로 휘둘러도 땅에 막히지 않고 살짝 떠서 나간다

        private FishingLine line; // 찌 속도를 읽고, 휘두르는 힘과 머리 길이를 바꾸는 곳
        private WeightHitter hitter; // 부딪친 것을 알려 주고, 능력으로 달라진 데미지와 충격파를 부탁하는 곳
        private MaceSkillSlots slots; // 스킬로 휘두르는 중인지 읽는 곳. 없으면 null
        private PlayerController2D player; // 날치가 날려 보낼 플레이어

        private IFishable held; // 들고 있는 물고기. 없으면 null
        private FishWeaponData data; // 그 물고기의 표. 계열과 능력을 읽는다. 없으면 아무 특성도 없다
        private int strikes; // 이번 프레임에 부딪친 횟수. LateUpdate가 처리하고 0으로 되돌린다
        private Strike strongest; // 그중 가장 센 것. 한 프레임에 여럿을 때려도 충격파는 여기서 한 번만 난다
        private int stage; // 복어가 부푼 단계(0부터 swellStages)
        private float shrinkLeft; // 다음 단계가 줄어들 때까지 남은 시간(초)
        private float terrainShockLeft; // 지형에 부딪친 충격파를 다시 낼 수 있을 때까지 남은 시간(초)
        private bool bumped; // 이번 프레임에 찌가 지형에 세게 부딪쳤는지. LateUpdate가 처리하고 끈다
        private bool touchingTerrain; // 지난 프레임에도 몸이 지형에 닿아 있었는지. 막 닿은 순간에만 충격파를 내려고
        private bool swinging; // 지난 프레임에도 날아갈 만큼 빠르게 휘두르는 중이었는지. 한 번 휘두를 때 한 번만 날게
        private float leapCooldownLeft; // 다시 날아갈 때까지 남은 시간(초)
        private int airLeapsLeft; // 공중에서 더 날 수 있는 횟수

        public event System.Action Exploded; // 복어가 터졌다고 알림. FishingCatch가 물고기를 없앤다

        public bool IsSwollen => stage > 0; // 복어가 부풀어 있는지. FishingCatch가 다 닳은 복어를 폭발할 때까지 부수지 않으려고 읽는다
        public string Status => Has(FishAbility.Swell) ? $" {stage}/{swellStages}" : ""; // 무기 이름 뒤에 붙일 부푼 단계. FishingCatch.HeldTitle이 읽는다

        #region Has - 능력 확인
        /// <summary>
        /// 든 물고기가 이 능력을 가졌는지. 물고기가 없거나 데이터가 없으면 false다. 아래 함수들이 호출한다.
        /// 이유: 데이터가 비어 있는 경우를 매번 따로 확인하지 않으려고 한 곳에 모았다.
        /// </summary>
        private bool Has(FishAbility ability) => data != null && data.AbilityKind == ability;
        #endregion

        #region Awake - 컴포넌트 찾기
        /// <summary>
        /// 같은 찌의 컴포넌트를 찾고 부딪친 알림을 구독한다. Unity가 시작할 때(또는 FishingCatch가 붙인 순간) 한 번 호출한다.
        /// </summary>
        private void Awake()
        {
            line = GetComponent<FishingLine>();
            hitter = GetComponent<WeightHitter>();
            slots = GetComponent<MaceSkillSlots>();
            hitter.Struck += OnStruck;
            line.Bumped += OnBumped;
            airLeapsLeft = airLeaps;
        }
        #endregion

        #region OnDestroy - 구독 해제
        /// <summary>
        /// 사라질 때 Awake에서 한 구독을 푼다. Unity가 호출한다.
        /// </summary>
        private void OnDestroy()
        {
            if (hitter != null) hitter.Struck -= OnStruck;
            if (line != null) line.Bumped -= OnBumped;
        }
        #endregion

        #region Equip - 물고기 들기
        /// <summary>
        /// 든 물고기의 표를 기억하고 처음 상태로 맞춘다. FishingCatch.Equip이 호출한다.
        /// 이유: 앞에 들었던 복어의 단계나 채찍의 속도가 다음 물고기에 남지 않게 Unequip으로 먼저 지운다.
        /// </summary>
        public void Equip(IFishable fish)
        {
            Unequip();
            held = fish;
            data = fish.WeaponData;
            if (player == null && line.Arm != null) player = line.Arm.GetComponent<PlayerController2D>(); // 팔은 FishingLine의 Awake 뒤에야 알 수 있다
            if (data != null && data.Type == WeaponType.Whip) line.SetSwingBoost(whipBoost);
        }
        #endregion

        #region Unequip - 물고기 놓기
        /// <summary>
        /// 능력이 바꿔 둔 값을 모두 되돌린다. FishingCatch.PutDown과 Equip이 호출한다.
        /// 날치의 남은 비행 횟수와 대기 시간은 되돌리지 않는다. 이유: 되돌리면 공중에서 날치를 쟁여뒀다 꺼낼 때마다 다시 날 수 있어 끝없이 날아간다.
        /// </summary>
        public void Unequip()
        {
            held = null;
            data = null;
            strikes = 0;
            stage = 0;
            bumped = touchingTerrain = false;
            terrainShockLeft = 0f;
            swinging = false;
            hitter.BonusDamage = 0f;
            hitter.DamageRatio = 1f;
            line.SetSwingBoost(1f);
        }
        #endregion

        #region OnStruck - 부딪친 것 모으기
        /// <summary>
        /// 이번 프레임에 부딪친 횟수와 가장 센 것을 기억한다. 무기가 대상을 때릴 때마다 WeightHitter.Struck에서 호출된다.
        /// 여기서 바로 처리하지 않는 이유: WeightHitter가 아직 다른 대상을 검사하는 중이다. 지금 충격파를 내면 곧 직접 맞을 대상이 충격파에 먼저 맞고, 검사 도중에 복어의 크기가 바뀐다.
        /// </summary>
        private void OnStruck(Strike strike)
        {
            if (data == null) return;
            if (strikes == 0 || strike.Multiplier > strongest.Multiplier) strongest = strike;
            strikes++;
        }
        #endregion

        #region LateUpdate - 특성과 능력 내기
        /// <summary>
        /// 모아 둔 충돌로 충격파와 복어의 단계를 처리하고, 날치의 비행을 본다. Unity가 매 프레임 WeightHitter 다음에 호출한다.
        /// </summary>
        private void LateUpdate()
        {
            leapCooldownLeft -= Time.deltaTime; // 날치를 들지 않은 동안에도 흘러야 다시 꺼냈을 때 멈춰 있지 않다
            if (player != null && player.IsGrounded) airLeapsLeft = airLeaps;
            if (data == null) return;
            bool exploded = Has(FishAbility.Swell) && UpdateSwell(Time.deltaTime); // 이번 프레임에 복어가 터졌는지
            if (Has(FishAbility.AlwaysShock)) UpdateHammer(Time.deltaTime);
            else if (strikes > 0 && !exploded) TryShock();
            strikes = 0;
            if (Has(FishAbility.SwingLeap)) UpdateLeap();
        }
        #endregion

        #region TryShock - 둔기 충격파
        /// <summary>
        /// 둔기로 충분히 빠르게 때렸으면 맞은 자리에서 충격파를 낸다. LateUpdate가 이번 프레임에 부딪쳤을 때 호출한다. 귀상어는 규칙이 달라서 UpdateHammer가 맡는다.
        /// 내려찍기의 바닥 충격파로 맞힌 것(Direct가 false)은 제외한다. 이유: 이미 충격파인데 그 위에 또 충격파가 난다.
        /// 복어가 폭발한 프레임에도 내지 않는다. 폭발이 더 크고 세다.
        /// </summary>
        private void TryShock()
        {
            if (!strongest.Direct || data.Type != WeaponType.Mace || strongest.Speed < shockSpeed) return;
            hitter.Burst(strongest.Position, shockRadius, strongest.Multiplier * shockDamage, 1f, shockColor);
        }
        #endregion

        #region OnBumped - 찌가 지형에 부딪친 것 기억하기
        /// <summary>
        /// 찌가 바닥이나 벽에 공격할 만한 속도로 세게 부딪쳤으면 기억해 둔다. FishingLine.Bumped에서 호출된다.
        /// 적을 때릴 때와 같은 속도 기준(MinHitSpeed)을 쓰는 이유: 걷거나 뛰다가 매달린 물고기가 바닥에 닿은 것은 공격이 아니다.
        /// 여기서 바로 충격파를 내지 않는 이유: 내려찍기는 바로 다음에 더 센 자기 충격파를 낸다. 먼저 내면 주변의 적이 약한 쪽에 맞고 hitGap 때문에 센 쪽을 피한다.
        /// </summary>
        private void OnBumped(Vector2 position, float speed, float into)
        {
            if (Has(FishAbility.AlwaysShock) && hitter.Power > 0f && into >= MinBump && speed >= hitter.MinHitSpeed) bumped = true;
        }
        #endregion

        #region UpdateHammer - 귀상어의 충격파
        /// <summary>
        /// 이번 프레임에 적을 때렸거나 지형에 부딪쳤으면 두 눈 사이(hammerShockPoint)에서 충격파를 낸다. LateUpdate가 귀상어를 들었을 때 매 프레임 호출한다.
        /// 지형은 찌가 부딪친 것(bumped)과 몸이 막 닿은 것을 모두 본다. 이유: 지형에 막히는 것은 찌뿐이라, 머리가 벽에 닿는 것은 직접 살펴야 한다.
        /// 배율로 hammerShockDamage만 넘기는 이유: 속도 배율을 곱하지 않아야 어떤 속도로 부딪쳐도 원래 공격력의 50%가 된다.
        /// 적을 때렸으면 그때 이미 닳았으므로 Burst를 바로 부르고, 지형에만 부딪쳤으면 ShockAt으로 적이 맞았을 때 한 번 닳게 한다.
        /// </summary>
        private void UpdateHammer(float dt)
        {
            terrainShockLeft -= dt;
            bool touching = line.BodyTouchesTerrain(held.BodyRadius); // 지금 몸이 지형에 닿았는지
            bool touched = touching && !touchingTerrain && hitter.Power > 0f && line.Speed >= hitter.MinHitSpeed; // 휘두르다 막 닿았는지
            touchingTerrain = touching;
            bool terrain = (bumped || touched) && terrainShockLeft <= 0f; // 지형 때문에 충격파를 낼지
            bumped = false;
            bool direct = strikes > 0 && strongest.Direct; // 적을 몸으로 직접 때렸는지
            if (!direct && !terrain) return;

            terrainShockLeft = terrainShockGap;
            Vector2 eyes = (Vector2)transform.position + line.Facing * (held.HeadReach * hammerShockPoint); // 두 눈 사이
            if (strikes > 0) hitter.Burst(eyes, shockRadius, hammerShockDamage, 1f, shockColor);
            else hitter.ShockAt(eyes, shockRadius, hammerShockDamage, 1f, shockColor);
        }
        #endregion

        #region UpdateSwell - 복어 부풀기와 폭발
        /// <summary>
        /// 부딪친 만큼 단계를 올리고, 한동안 부딪치지 않으면 내린다. 다 부푼 채로 부딪쳤으면 터지고, 물고기를 없애라고 알린(Exploded) 뒤 true를 돌려준다. LateUpdate가 복어를 들었을 때 매 프레임 호출한다.
        /// 다 부풀면 DamageRatio를 미리 올려 둔다. 이유: 직접 맞은 대상은 hitGap 때문에 폭발에 다시 맞지 않는다. 그래서 그 한 방 자체를 500%로 만들고, 폭발은 주변만 맡는다.
        /// strongest.Multiplier에는 이미 DamageRatio가 곱해져 있어서 폭발에 또 곱하지 않는다.
        /// </summary>
        private bool UpdateSwell(float dt)
        {
            if (strikes > 0)
            {
                shrinkLeft = swellKeepTime;
                if (stage >= swellStages)
                {
                    hitter.Burst(strongest.Position, explodeRadius, strongest.Multiplier, 1f, explodeColor);
                    Exploded?.Invoke(); // 여기서 물고기가 사라지고 Unequip이 불린다. 이 뒤로는 held와 data를 쓰지 않는다
                    return true;
                }
                SetStage(Mathf.Min(swellStages, stage + strikes));
                return false;
            }
            if (stage <= 0) return false;
            shrinkLeft -= dt;
            if (shrinkLeft > 0f) return false;
            shrinkLeft += swellShrinkTime;
            SetStage(stage - 1);
            return false;
        }
        #endregion

        #region SetStage - 복어 단계 바꾸기
        /// <summary>
        /// 단계를 바꾸고 데미지, 그림 크기, 몸 판정을 거기에 맞춘다. UpdateSwell이 호출한다.
        /// 이유: 단계만 바꾸고 한 가지를 빠뜨리면 보이는 크기와 맞는 크기가 달라지므로 모두 여기서 한꺼번에 바꾼다.
        /// </summary>
        private void SetStage(int value)
        {
            stage = value;
            hitter.BonusDamage = stage * swellDamage;
            hitter.DamageRatio = stage >= swellStages ? explodeDamage : 1f; // 다 부풀었으면 다음 한 방이 폭발이다
            held.SetSwell((float)stage / swellStages);
            hitter.SetHeldBody(held.HeadReach, held.BodyRadius);
            line.SetHeldSize(held.HeadReach, held.BodyRadius); // 잔상도 부푼 만큼 커진다
        }
        #endregion

        #region UpdateLeap - 날치의 짧은 비행
        /// <summary>
        /// 찌가 leapSwingSpeed를 넘는 순간, 찌가 날아가는 방향으로 플레이어를 날린다. LateUpdate가 날치를 들었을 때 매 프레임 호출한다.
        /// 넘는 순간에만 보는 이유: 빠른 동안 계속 날리면 원을 그리는 찌를 따라 플레이어도 빙빙 돈다.
        /// 속도만 보지 않고 휘두르는 중(IsSwungFast)이거나 스킬 중인지도 본다. 떨어지거나 맞아서 찌가 끌려온 것은 휘두른 것이 아니다.
        /// </summary>
        private void UpdateLeap()
        {
            if (player == null) return;
            bool swing = line.IsSwungFast || (slots != null && slots.IsActive); // 플레이어가 일부러 휘두른 것인지
            bool fast = swing && line.Speed >= leapSwingSpeed; // 지금 날아갈 만큼 빠른지
            bool started = fast && !swinging; // 이번 프레임에 막 빨라졌는지
            swinging = fast;
            if (!started || leapCooldownLeft > 0f) return;
            if (!player.IsGrounded)
            {
                if (airLeapsLeft <= 0) return;
                airLeapsLeft--;
            }
            Vector2 dir = line.WeightVelocity.normalized; // 휘두른 방향
            if (player.IsGrounded && dir.y < GroundLift) dir = new Vector2(dir.x, GroundLift).normalized;
            player.Leap(dir * leapSpeed, leapTime);
            leapCooldownLeft = leapCooldown;
        }
        #endregion
    }
}
