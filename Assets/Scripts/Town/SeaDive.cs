using Fishwing.CameraSystem;
using Fishwing.Core;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 해역에 들어갈 때의 구름 줌인. 해 지도에서 고른 해역으로 카메라가 다가가다 구름 속으로 들어가고, 구름이 갈라지면 전투 맵이 다가온다.
    /// 배가 해역에 도착하면 StageSelect.Depart가 Play를 부른다. 구름은 지도를 펼칠 때와 같은 SeaClouds를 쓴다.
    /// 씬이 바뀌어도 지워지지 않는 오브젝트로 만든 이유: 앞 절반은 마을 씬, 뒤 절반은 전투 씬에서 나와야 한다. 다 나오면 스스로 사라진다.
    /// DOTween을 쓰지 않고 Update로 움직이는 이유: 씬을 다 읽을 때까지 구름 속에서 기다려야 해서, 진행을 직접 멈췄다 이어 가야 한다.
    /// </summary>
    public class SeaDive : MonoBehaviour
    {
        private const float DiveTime = 1.8f; // 전체 시간(초). 지도를 펼칠 때(SeaMapMotion)와 같다. 씬을 읽느라 기다린 시간은 더해진다
        private const float Swap = 0.45f; // 씬을 바꾸는 때(1에서 0으로 간다). 구름이 화면을 다 덮는 동안이어야 한다
        private const float Near = 3.5f; // 구름에 가려질 때까지 지도 카메라가 해역에 다가가는 배율
        private const float NearEnd = 0.6f; // 지도 카메라가 다 다가가는 때. 구름이 다 덮은 뒤여야 멈춘 것이 보이지 않는다
        private const float Wide = 1.3f; // 전투 화면이 처음에 넓게 보이는 배율. 여기서 1로 줄어들어 맵으로 내려가는 느낌이 난다
        private const int Sorting = 100; // 그리는 순서. 두 씬의 모든 UI보다 앞

        private SeaClouds clouds; // 뚫고 지나가는 구름
        private SeaMap map; // 다가갈 해 지도. 마을 씬이 닫히면 사라진다
        private AsyncOperation loading; // 뒤에서 읽고 있는 전투 씬
        private CameraFollow2D follow; // 전투 씬의 카메라. 아직 도착하지 않았거나 없으면 null
        private float elapsed; // 연출이 흐른 시간(초). 씬을 기다리는 동안은 멈춘다
        private bool waiting; // 구름 속에서 전투 씬이 열리기를 기다리는지
        private bool arrived; // 전투 씬이 열렸는지

        #region Play - 연출 시작
        /// <summary>
        /// map에서 고른 해역으로 내려가며 scene을 연다. StageSelect.Depart가 호출한다. sprites는 구름 그림들이다.
        /// 다가가는 동안 씬을 미리 읽는(LoadSceneAsync) 이유: 구름 속에서 읽기 시작하면 그만큼 구름이 멈춰 보인다. allowSceneActivation을 꺼 두면 다 읽어도 바로 바뀌지 않는다.
        /// </summary>
        public static void Play(Sprite[] sprites, SeaMap map, string scene)
        {
            var root = new GameObject("SeaDive", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(root);
            HudParts.SetUpCanvas(root, Sorting);
            SeaDive dive = root.AddComponent<SeaDive>();
            dive.clouds = SeaClouds.Create(root.transform, sprites);
            dive.map = map;
            dive.loading = SceneManager.LoadSceneAsync(scene);
            dive.loading.allowSceneActivation = false;
            SceneManager.sceneLoaded += dive.Arrive;
        }
        #endregion

        #region Update - 매 프레임 내려가기
        /// <summary>
        /// 숫자 t를 1(지도)에서 0(전투)까지 줄이며 구름과 두 씬의 카메라를 움직인다. Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// 씬을 바꾸기 직전에 마을에서 들고 있던 물고기를 맡긴다(CarryAcross). 구름이 화면을 다 덮은 때라 손에서 사라지는 것이 보이지 않는다.
        /// 한 프레임의 시간을 0.05초까지만 세는 이유: 씬이 바뀌는 순간 멈칫한 시간까지 세면 구름이 한 번에 건너뛴다.
        /// </summary>
        private void Update()
        {
            if (waiting) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float t = 1f - Mathf.SmoothStep(0f, 1f, elapsed / DiveTime); // 천천히 시작해서 천천히 끝난다
            if (!arrived && t <= Swap)
            {
                t = Swap;
                waiting = true;
                GamePause.Request(this); // 마을 창이 사라지며 시간을 풀어도, 구름에 가려진 채 전투가 시작되지 않게
                if (FishingCatch.Current != null) FishingCatch.Current.CarryAcross();
                loading.allowSceneActivation = true;
            }
            clouds.Apply(t);
            if (!arrived)
            {
                map.SetDive(Mathf.Pow(Near, Mathf.Clamp01((1f - t) / (1f - NearEnd))));
                return;
            }
            if (t <= SeaClouds.CoverStart) GamePause.Release(this); // 구름이 갈라지기 시작하면 전투도 움직인다. 멈춘 화면이 보이면 어색하다
            if (follow != null) follow.SetWide(Mathf.Lerp(1f, Wide, t / SeaClouds.CoverStart));
            if (t <= 0f) Destroy(gameObject);
        }
        #endregion

        #region Arrive - 전투 씬 도착
        /// <summary>
        /// 전투 카메라를 찾아 넓게 벌려 두고 연출을 이어 간다. 씬이 열리면 Unity(SceneManager.sceneLoaded)가 호출한다.
        /// 이 알림은 Awake 뒤, Start 앞에 온다. StageLoader.Start가 카메라를 플레이어에게 맞추기 전에 넓혀야 맵 경계 계산이 맞는다.
        /// </summary>
        private void Arrive(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= Arrive;
            waiting = false;
            arrived = true;
            follow = FindAnyObjectByType<CameraFollow2D>();
            if (follow != null) follow.SetWide(Wide);
        }
        #endregion

        #region OnDestroy - 정리
        /// <summary>
        /// 알림을 끊고 멈춘 시간을 푼다. 연출이 끝나거나 플레이를 멈출 때 Unity가 호출한다. 이유: sceneLoaded는 static이라 끊지 않으면 다음 플레이에서 사라진 오브젝트를 부른다.
        /// </summary>
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= Arrive;
            GamePause.Release(this);
        }
        #endregion
    }
}
