using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 맞은 자리에서 튀는 불꽃과 번쩍이는 빛줄기. 세게 때릴수록, 콤보가 높을수록 많이 튀고 붉어진다. 치명타는 노란 빛이 십자로 번쩍인다.
    /// WeightHitter가 대상을 맞힌 순간 Show로 부른다. 처음 부를 때 스스로 만들어지므로 씬에 붙이지 않아도 된다(DamageNumbers와 같은 방식).
    /// 불꽃은 ParticleSystem, 빛줄기는 LineRenderer로 그린다. 그림 파일 없이 줄과 같은 재질을 쓴다.
    /// </summary>
    public class HitSparks : MonoBehaviour
    {
        private const int MinSparks = 8; // 가장 약하게 맞았을 때 튀는 불꽃 수
        private const int StrengthSparks = 14; // 세게 때렸을 때 더 튀는 수
        private const int ComboSparks = 14; // 콤보가 높을 때 더 튀는 수
        private const float SpreadAngle = 55f; // 맞은 방향에서 좌우로 퍼지는 각도(도). 때린 쪽으로 터져 나가 보이게
        private const float FlashTime = 0.12f; // 빛줄기가 번쩍이는 시간(초). 짧아야 다음 타격을 가리지 않는다
        private const int Sorting = 21; // 그리는 순서. 충격 고리(20) 앞
        private static readonly Color CoolColor = new Color(1f, 0.95f, 0.7f); // 콤보가 낮을 때 색
        private static readonly Color HotColor = new Color(1f, 0.4f, 0.1f); // 콤보가 높을 때 색
        private static readonly Color CriticalColor = new Color(1f, 0.9f, 0.1f); // 치명타 색. 데미지 숫자(DamageNumbers)와 같다

        private static HitSparks instance; // 씬에 하나만 두는 불꽃 담당
        private ParticleSystem sparks; // 불꽃. 하나를 계속 쓰고 맞을 때마다 뿌리기만 한다
        private ParticleSystemRenderer sparksRenderer; // 불꽃의 재질을 넣는 곳
        private readonly LineRenderer[] flashes = new LineRenderer[2]; // 빛줄기. 0번은 때린 방향, 1번은 치명타일 때만 십자로 겹친다
        private float flashLeft; // 빛줄기가 사라질 때까지 남은 시간(초)
        private float flashWidth; // 이번 빛줄기의 굵기(유닛)

        #region Show - 불꽃 튀기기
        /// <summary>
        /// position에서 direction 쪽으로 불꽃과 빛줄기를 낸다. WeightHitter의 Hit이 정말 맞았을 때만 호출한다.
        /// strength(0~1)는 맞은 세기, heat(0~1)는 콤보가 높은 정도(ComboCounter.Heat)다.
        /// 이유: 때린 방향으로 터져 나가야 힘이 전해진 것처럼 보인다. 사방으로 고르게 퍼지면 그냥 폭발처럼 보인다.
        /// </summary>
        public static void Show(Vector2 position, Vector2 direction, float strength, float heat, bool critical, Material material)
        {
            if (instance == null) instance = new GameObject("HitSparks").AddComponent<HitSparks>();
            strength = Mathf.Clamp01(strength);
            Color color = critical ? CriticalColor : Color.Lerp(CoolColor, HotColor, heat); // 이번 불꽃 색
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg; // 때린 방향(도)
            instance.Emit(position, angle, strength, heat, critical, color, material);
            instance.Flash(position, angle, 1.5f + 1.5f * strength + heat, critical, color, material);
        }
        #endregion

        #region Awake - 파티클 준비
        /// <summary>
        /// 불꽃을 뿌릴 ParticleSystem을 만들고 움직임을 정한다. Show가 이 컴포넌트를 처음 붙일 때 Unity가 한 번 호출한다.
        /// 저절로 나오는 것(emission)을 끄는 이유: 맞은 순간에만 Emit으로 직접 뿌린다.
        /// 멈칫하는 동안(HitFeedback)에도 날아가야 끊긴 것이 아니라 세게 맞은 것으로 보여서 unscaled 시간을 쓴다.
        /// </summary>
        private void Awake()
        {
            sparks = gameObject.AddComponent<ParticleSystem>();
            var emission = sparks.emission; // 모듈은 구조체지만 값을 바꾸면 파티클에 바로 반영된다. 그래서 변수에 담아야 고칠 수 있다
            emission.enabled = false;
            var main = sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.gravityModifier = 2f; // 튀었다가 떨어지는 불똥처럼
            main.maxParticles = 300; // 여럿을 한꺼번에 때려도 느려지지 않게
            var size = sparks.sizeOverLifetime; // 점점 작아지며 사라진다
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            sparksRenderer = GetComponent<ParticleSystemRenderer>();
            sparksRenderer.renderMode = ParticleSystemRenderMode.Stretch; // 네모가 아니라 날아가는 방향으로 길쭉한 줄로 보인다
            sparksRenderer.velocityScale = 0.05f; // 빠를수록 길어지는 정도
            sparksRenderer.lengthScale = 1.5f;
            sparksRenderer.sortingOrder = Sorting;
        }
        #endregion

        #region Emit - 불꽃 뿌리기
        /// <summary>
        /// 불꽃을 하나씩 속도, 크기, 수명을 조금 다르게 해서 뿌린다. Show가 호출한다.
        /// 이유: 모두 같으면 부채꼴 모양 그대로 날아가서 불꽃이 아니라 무늬처럼 보인다.
        /// </summary>
        private void Emit(Vector2 position, float angle, float strength, float heat, bool critical, Color color, Material material)
        {
            sparksRenderer.sharedMaterial = material;
            int count = MinSparks + Mathf.RoundToInt(StrengthSparks * strength + ComboSparks * heat); // 뿌릴 수
            if (critical) count += count / 2;
            float power = 8f + 10f * strength + 4f * heat; // 가장 빠른 불꽃의 속도(유닛/초)
            for (int i = 0; i < count; i++)
            {
                float rad = (angle + Random.Range(-SpreadAngle, SpreadAngle)) * Mathf.Deg2Rad; // 이 불꽃의 방향(라디안)
                var spark = new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * (power * Random.Range(0.3f, 1f)),
                    startSize = Random.Range(0.08f, 0.18f),
                    startLifetime = Random.Range(0.2f, 0.45f),
                    startColor = Color.Lerp(color, Color.white, Random.value * 0.5f),
                };
                sparks.Emit(spark, 1);
            }
        }
        #endregion

        #region Flash - 빛줄기 번쩍이기
        /// <summary>
        /// 맞은 자리를 지나는 length 길이의 빛줄기를 켠다. 치명타면 하나를 직각으로 겹쳐 십자로 만든다. Show가 호출하고 Update가 서서히 끈다.
        /// 이유: 불꽃은 퍼지는 데 시간이 걸리지만, 빛줄기는 맞은 바로 그 순간을 눈에 박히게 한다.
        /// </summary>
        private void Flash(Vector2 position, float angle, float length, bool cross, Color color, Material material)
        {
            flashLeft = FlashTime;
            flashWidth = length * 0.09f;
            for (int i = 0; i < flashes.Length; i++)
            {
                if (flashes[i] == null) flashes[i] = CreateFlash();
                LineRenderer flash = flashes[i];
                flash.enabled = i == 0 || cross;
                float rad = (angle + 90f * i) * Mathf.Deg2Rad; // 이 빛줄기의 방향(라디안)
                Vector2 half = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (length * 0.5f); // 가운데에서 끝까지
                flash.sharedMaterial = material;
                flash.startColor = flash.endColor = Color.Lerp(color, Color.white, 0.5f);
                flash.widthMultiplier = flashWidth;
                flash.SetPosition(0, position - half);
                flash.SetPosition(1, position);
                flash.SetPosition(2, position + half);
            }
        }
        #endregion

        #region CreateFlash - 빛줄기 만들기
        /// <summary>
        /// 가운데가 굵고 양 끝이 뾰족한 LineRenderer를 만든다. Flash가 처음 쓸 때 한 번 호출하고 그 뒤로는 돌려 쓴다.
        /// 점이 셋인 이유: 굵기는 점과 점 사이에서만 변하므로, 가운데 점이 있어야 가운데만 굵어진다.
        /// </summary>
        private LineRenderer CreateFlash()
        {
            var child = new GameObject("HitFlash"); // LineRenderer는 오브젝트 하나에 하나만 붙어서 자식으로 나눈다
            child.transform.SetParent(transform, false);
            LineRenderer flash = child.AddComponent<LineRenderer>();
            flash.useWorldSpace = true;
            flash.positionCount = 3;
            flash.widthCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
            flash.sortingOrder = Sorting;
            return flash;
        }
        #endregion

        #region Update - 빛줄기 끄기
        /// <summary>
        /// 빛줄기를 가늘게 줄이다가 숨긴다. Unity가 매 프레임 호출한다. 불꽃은 ParticleSystem이 알아서 움직이고 지운다.
        /// </summary>
        private void Update()
        {
            if (flashLeft <= 0f) return;
            flashLeft -= Time.unscaledDeltaTime;
            foreach (LineRenderer flash in flashes)
            {
                if (flashLeft <= 0f) flash.enabled = false;
                else flash.widthMultiplier = flashWidth * (flashLeft / FlashTime);
            }
        }
        #endregion
    }
}
