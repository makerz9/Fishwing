using Fishwing.Character;
using Fishwing.Stages;
using Fishwing.Town;
using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Fishwing.UI
{
    /// <summary>
    /// 시연용 장치. 전투를 하지 않고도 상점과 맵 해금을 바로 보여 주려고 키로 돈과 별을 받고 마을로 돌아간다. 키 안내는 퀘스트 칸에 임시로 적는다.
    /// - 1키: 돈 추가(Wallet.Earn). 상점이나 서점이 열려 있으면 그 창의 골드도 바로 바뀐다(TownWindow.ShowNewGold).
    /// - 2키: 첫물해의 별 1개 추가(StageStars.Record). 지도(SeaMap)가 열려 있으면 해역이 그 자리에서 열린다.
    /// - 3키: 모은 것을 그대로 두고 마을로 돌아가기. 메뉴의 다시 시작(NewRun)은 모두 비우므로 시연 중에는 이 키를 쓴다.
    /// GameHud.Open이 GameHud 오브젝트에 붙인다. 마을과 전투 씬 모두에서, 메뉴나 지도가 열려 있어도 눌린다.
    /// 시연이 끝나면 아래의 On을 false로 바꾼다. 퀘스트 칸도 원래 글자로 돌아간다. 퀘스트 기능이 생겨도 꺼야 글자가 겹쳐 쓰이지 않는다.
    /// </summary>
    [DisallowMultipleComponent] // 둘이면 한 번 눌러도 두 번 받는다
    public class DemoKeys : MonoBehaviour
    {
        private static readonly bool On = true; // 시연용 키를 쓸지. const로 두면 false일 때 아래 코드가 실행되지 않는다는 컴파일 경고가 뜬다

        [Tooltip("1키를 한 번 누를 때 받는 돈")]
        [SerializeField, Min(1)] private int goldPerPress = 100; // 플레이 중에 Inspector에서 바꾸면 다음에 누를 때부터 그만큼 받는다

        private PlayerCharacter player; // 돈을 넣을 지갑(Wallet)의 주인
        private GameHud hud; // 안내를 적을 퀘스트 칸이 있는 곳
        private SeaChart chart; // 별을 줄 해역들(첫물해). 에셋을 못 찾으면 null이고 2키는 아무 일도 하지 않는다

        #region Attach - 화면 UI에 붙이기
        /// <summary>
        /// hud 오브젝트에 시연용 키를 붙인다. GameHud.Open이 씬마다 한 번 호출한다. On이 false면 붙이지 않는다.
        /// 씬에 미리 넣지 않는 이유: 마을과 전투 씬을 고치지 않아도 되고, On 하나로 모든 씬에서 한꺼번에 끌 수 있다.
        /// </summary>
        public static void Attach(GameHud hud, PlayerCharacter owner)
        {
            if (!On) return;
            DemoKeys keys = hud.GetComponent<DemoKeys>(); // 씬에 직접 붙여 둔 것이 있으면 그 Inspector 값을 쓴다
            if (keys == null) keys = hud.gameObject.AddComponent<DemoKeys>();
            keys.hud = hud;
            keys.player = owner;
        }
        #endregion

        #region Start - 안내 적기
        /// <summary>
        /// 별을 줄 해역 목록을 읽고 퀘스트 칸에 안내를 적는다. Unity가 첫 프레임 전에 호출한다.
        /// Attach에서 바로 적지 않는 이유: GameHud가 씬에 놓여 있으면 그때는 아직 퀘스트 칸을 만들기 전일 수 있다.
        /// </summary>
        private void Start()
        {
            chart = Resources.Load<SeaChart>(SeaChart.First);
            ShowGuide();
        }
        #endregion

        #region Update - 키 입력
        /// <summary>
        /// 1, 2, 3을 누른 순간을 확인한다. Unity가 매 프레임 호출한다(시간이 멈춰도 불린다).
        /// PlayerInputReader를 거치지 않고 키보드를 직접 읽는 이유: 그쪽은 상점과 지도가 열리면 꺼지는데, 시연에서는 바로 그때 눌러야 한다.
        /// </summary>
        private void Update()
        {
            Keyboard keyboard = Keyboard.current; // 연결된 키보드가 없으면 null
            if (keyboard == null || player == null) return;
            if (keyboard.digit1Key.wasPressedThisFrame) AddGold();
            if (keyboard.digit2Key.wasPressedThisFrame) AddStar();
            if (keyboard.digit3Key.wasPressedThisFrame) GoToTown();
        }
        #endregion

        #region AddGold - 돈 받기 (1키)
        /// <summary>
        /// 지갑에 돈을 넣고, 열려 있는 상점이나 서점이 있으면 골드 숫자를 새로 적게 한다. Update가 호출한다.
        /// 왼쪽 위의 코인 숫자는 GameHud가 매 프레임 지갑을 읽으므로 따로 알리지 않아도 된다.
        /// </summary>
        private void AddGold()
        {
            int before = player.Wallet.Gold; // 받기 전 골드. 상점의 숫자가 여기서부터 올라간다
            player.Wallet.Earn(goldPerPress);
            foreach (TownWindow window in FindObjectsByType<TownWindow>()) window.ShowNewGold(before); // 마을이 아니면 하나도 없다
        }
        #endregion

        #region AddStar - 별 받기 (2키)
        /// <summary>
        /// 아직 못 받은 별 가운데 첫 번째 하나를 받는다. 해역 순서대로, 한 해역 안에서는 메인, 서브 1, 서브 2 순서다. 모두 받았으면 아무 일도 하지 않는다. Update가 호출한다.
        /// 별 수에 1을 더하지 않고 빈 별을 찾는 이유: StageStars는 개수가 아니라 어느 미션의 별을 받았는지를 저장한다.
        /// 잠긴 해역의 별도 받을 수 있다. 이유: 열린 해변의 별은 3개뿐이라, 그것만으로는 별 4개가 필요한 해역이 열리는 것을 보여 줄 수 없다.
        /// </summary>
        private void AddStar()
        {
            if (chart == null) return;
            foreach (SeaChart.Stage stage in chart.Stages)
                for (int i = 0; i < StageStars.PerStage; i++)
                {
                    if (StageStars.Has(stage.id, i)) continue;
                    StageStars.Record(stage.id, i == 0, i == 1, i == 2);
                    ShowGuide();
                    return;
                }
        }
        #endregion

        #region GoToTown - 마을로 돌아가기 (3키)
        /// <summary>
        /// 모은 것을 비우지 않고 마을 씬을 연다. Update가 호출한다. 이미 마을이거나 마을 씬이 빌드 목록에 없으면 아무 일도 하지 않는다.
        /// NewRun.Start를 부르지 않는 이유: 그쪽은 씬을 열기 전에 돈, 별, 아이템, 스킬을 모두 비운다. 이 값들은 static이라 씬만 바꾸면 그대로 남는다.
        /// 든 물고기와 쟁여둔 물고기는 씬 안의 오브젝트라서 따로 맡겨 가져간다(FishingCatch.CarryAcross). 체력은 처음 상태로 돌아간다. 메뉴를 연 채 눌러도 멈춘 시간은 PauseMenu.OnDisable이 푼다.
        /// </summary>
        private static void GoToTown()
        {
            if (SceneManager.GetActiveScene().name == PauseMenu.TownScene || !Application.CanStreamedLevelBeLoaded(PauseMenu.TownScene)) return;
            if (FishingCatch.Current != null) FishingCatch.Current.CarryAcross();
            SceneManager.LoadScene(PauseMenu.TownScene);
        }
        #endregion

        #region ShowGuide - 퀘스트 칸에 적기
        /// <summary>
        /// 키 안내와 지금 모은 별 수를 퀘스트 칸에 적는다. Start와 AddStar가 호출한다.
        /// 별 수를 같이 적는 이유: 지도를 열지 않았을 때는 2키를 눌러도 화면에 달라지는 것이 없어서 눌렸는지 알 수 없다.
        /// </summary>
        private void ShowGuide()
        {
            string stars = chart != null ? $"\n\n모은 별 {chart.TotalStars()} / {chart.Stages.Length * StageStars.PerStage}" : ""; // 지도 에셋이 없으면 뺀다
            hud.SetQuest($"[시연용]\n1키 - 돈 {goldPerPress}원 추가\n2키 - 별 1개 추가\n3키 - 마을로 돌아가기{stars}");
        }
        #endregion
    }
}
