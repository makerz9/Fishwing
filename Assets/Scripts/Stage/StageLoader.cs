using Fishwing.CameraSystem;
using Fishwing.Character;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Fishwing.Stages
{
    /// <summary>
    /// 전투 씬에 맵을 불러온다. 부두의 스테이지 선택(StageSelect)이 고른 맵(Selected)을 만들고 플레이어와 카메라를 그 맵에 맞춘다.
    /// 전투 씬(PlayerMovementTest)의 StageLoader 오브젝트에 붙어 있다.
    /// 맵을 불러오면 그 해역의 미션(MissionTracker)도 시작하고, 전투를 마치고 마을로 돌아가는 길(GoToTown)도 여기에 있다.
    /// 맵마다 씬을 따로 두지 않는 이유: 플레이어, 찌, 스폰매니저의 맞춰 둔 값이 씬마다 복사되면 하나를 고칠 때 모든 씬을 고쳐야 한다.
    /// 고른 맵이 없으면(전투 씬을 바로 플레이하면) Try Map을 쓰고, 그것도 비어 있으면 원래 있던 시험용 땅과 허수아비가 그대로 나온다.
    /// </summary>
    [DefaultExecutionOrder(-500)] // 플레이어와 찌가 Awake에서 자기 위치를 기억하기 전에 옮겨야 한다
    public class StageLoader : MonoBehaviour
    {
        [Tooltip("이 씬을 바로 플레이할 때 써 볼 맵. 비우면 시험용 땅이 나온다. 마을에서 스테이지를 골라 들어오면 무시한다")]
        [SerializeField] private StageMap tryMap; // 맵을 고칠 때마다 마을을 거치지 않으려고
        [Tooltip("맵을 불러오면 끄는 시험용 오브젝트들(Level, Dummies)")]
        [SerializeField] private GameObject[] testObjects; // 새 맵의 땅과 겹치지 않게

        public static StageMap Selected { get; set; } // 고른 맵의 프리팹. static이라 마을에서 고른 것이 전투 씬으로 넘어간다
        public static int StageId { get; set; } // 고른 해역의 번호. 전투에서 별을 적을 때(StageStars.Record) 쓴다. 지도를 거치지 않았으면 0

        private StageMap map; // 이 씬에 만든 맵. 불러오지 않았으면 null
        private PlayerController2D player; // 시작 자리로 옮길 플레이어

        #region ResetSelected - 지난 플레이의 선택 지우기
        /// <summary>
        /// 고른 맵과 해역 번호를 지운다. 플레이를 시작할 때 Unity가, 다시 시작할 때 NewRun이 호출한다.
        /// 이유: 이 프로젝트는 플레이할 때 static 값을 지우지 않게 설정되어 있어서(Enter Play Mode Options), 지난번에 고른 맵이 남는다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetSelected()
        {
            Selected = null;
            StageId = 0;
        }
        #endregion

        #region Awake - 맵 만들기
        /// <summary>
        /// 시험용 땅을 끄고 맵을 만든 뒤, 플레이어를 시작 자리로 옮기고 카메라 범위를 맞춘다. Unity가 씬을 열 때 한 번 호출한다.
        /// 이유: 물고기(LeapingFishEnemy)는 태어날 때 씬의 땅을 찾아 기억하므로, 첫 물고기가 나오기 전에 땅이 다 있어야 한다.
        /// </summary>
        private void Awake()
        {
            StageMap prefab = Selected != null ? Selected : tryMap; // 불러올 맵
            if (prefab == null) return;
            foreach (GameObject test in testObjects)
                if (test != null) test.SetActive(false);
            map = Instantiate(prefab);
            player = FindAnyObjectByType<PlayerController2D>();
            if (player != null) player.transform.position = map.PlayerStart;
            var follow = FindAnyObjectByType<CameraFollow2D>(); // 플레이어를 따라가는 카메라
            if (follow != null) follow.WorldBounds = map.CameraBounds;
        }
        #endregion

        #region Start - 시작 자리에 세우기
        /// <summary>
        /// 리스폰 자리를 이 맵의 시작 자리로 바꾸고 한 번 돌려보낸다. Unity가 모든 Awake 뒤에 호출한다.
        /// Awake에서 하지 않는 이유: PlayerController2D의 Awake가 나중에 불려서 Rigidbody2D가 아직 준비되지 않았다.
        /// Respawn을 부르는 이유: 물리 위치와 화면 위치를 같이 맞추고, 카메라도 바로 따라오게 한다(Respawned 알림).
        /// </summary>
        private void Start()
        {
            if (map == null || player == null) return;
            player.SetSpawnPosition(map.PlayerStart);
            player.Respawn();
            StartMissions();
        }
        #endregion

        #region StartMissions / FindStage - 이 해역의 미션 시작
        /// <summary>
        /// 불러온 맵이 지도(SeaChart)의 어느 해역인지 찾아 미션을 시작한다. Start가 플레이어를 세운 뒤 호출한다. 지도에 없는 맵이면 미션 없이 싸운다.
        /// </summary>
        private void StartMissions()
        {
            var chart = Resources.Load<SeaChart>(SeaChart.First); // 첫물해. 미션이 적혀 있다
            var character = player.GetComponent<PlayerCharacter>(); // 체력을 읽을 캐릭터. 캐릭터를 붙이지 않은 예전 씬이면 null
            SeaChart.Stage stage = chart != null ? FindStage(chart) : null; // 지금 해역
            if (stage != null && character != null) MissionTracker.Attach(gameObject, chart, stage, character);
        }

        /// <summary>
        /// 고른 해역 번호로 찾고, 번호가 없으면(전투 씬을 바로 플레이) Try Map과 같은 맵을 쓰는 해역을 찾는다. StartMissions가 호출한다.
        /// Try Map으로도 찾는 이유: 미션 숫자를 맞출 때마다 마을을 거치지 않아도 된다.
        /// </summary>
        private SeaChart.Stage FindStage(SeaChart chart)
        {
            foreach (SeaChart.Stage stage in chart.Stages)
                if (StageId != 0 ? stage.id == StageId : stage.map == tryMap) return stage;
            return null;
        }
        #endregion

        #region GoToTown - 모은 것을 가지고 마을로
        /// <summary>
        /// 돈, 별, 물고기를 그대로 가지고 마을 씬을 연다. 열 수 없으면 false. 클리어 화면(StageClearScreen)과 시연용 3키(DemoKeys)가 호출한다.
        /// NewRun.Start를 부르지 않는 이유: 그쪽은 씬을 열기 전에 돈, 별, 아이템, 스킬을 모두 비운다. 이 값들은 static이라 씬만 바꾸면 그대로 남는다.
        /// 든 물고기와 쟁여둔 물고기는 씬 안의 오브젝트라서 따로 맡겨 가져간다(FishingCatch.CarryAcross). 체력은 처음 상태로 돌아간다. 멈춘 시간은 멈춘 화면들이 닫히며(OnDisable) 푼다.
        /// </summary>
        public static bool GoToTown()
        {
            if (!Application.CanStreamedLevelBeLoaded(PauseMenu.TownScene))
            {
                Debug.LogWarning($"'{PauseMenu.TownScene}' 씬이 빌드 목록에 없어 마을로 돌아갈 수 없습니다. File > Build Profiles의 Scene List에 넣어 주세요.");
                return false;
            }
            if (FishingCatch.Current != null) FishingCatch.Current.CarryAcross();
            SceneManager.LoadScene(PauseMenu.TownScene);
            return true;
        }
        #endregion
    }
}
