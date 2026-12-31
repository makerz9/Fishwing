using System.Text;
using Fishwing.Character;
using Fishwing.Core;
using Fishwing.Enemy;
using Fishwing.GameFlow;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 전투의 미션 진행. 이 해역의 미션 세 개(SeaChart)를 얼마나 했는지 보고, 퀘스트 칸에 적고, 메인 미션을 끝내면 해역을 클리어한다.
    /// - 세는 일은 하지 않는다. 처치, 낚기, 돈, 콤보, 빠진 횟수는 RunRecord가 이미 세고 있고, 여기서는 읽기만 한다. 그래서 적과 낚시 코드는 미션을 몰라도 된다.
    /// - 클리어: 메인을 이룬 순간의 서브까지 별로 적고(StageStars.Record), 잠깐 뒤 클리어 화면(StageClearScreen)을 연다. 못 받은 서브 별은 다시 와서 채울 수 있다.
    /// - 메인을 끝내기 전에 쓰러지면 별을 받지 못한다.
    /// StageLoader가 전투 씬에서 맵을 불러온 뒤 Attach로 붙인다. 미션이 없는 시험용 땅이나 마을에는 붙지 않는다.
    /// </summary>
    [DisallowMultipleComponent] // 둘이면 별을 두 번 적고 화면도 두 번 뜬다
    public class MissionTracker : MonoBehaviour
    {
        private const float ClearDelay = 1f; // 메인을 이룬 뒤 클리어 화면이 뜰 때까지의 시간(초). 마지막 물고기가 쓰러지거나 동전이 튀는 것을 보고 넘어가게
        private static readonly string[] Labels = { "메인", "서브", "서브" }; // 퀘스트 칸의 줄 앞에 붙일 말

        private SeaChart chart; // 별 그림과 잠긴 해역을 읽는 지도 에셋
        private SeaChart.Stage stage; // 지금 해역
        private PlayerCharacter player; // 남은 체력과 무적을 맡길 캐릭터
        private PlayerInputReader input; // 다른 화면이 떠 있는지 확인할 입력. 화면이 뜨면 꺼진다
        private GameHud hud; // 진행도를 적을 퀘스트 칸
        private readonly int[] shown = { -1, -1, -1 }; // 퀘스트 칸에 적힌 진행도. 바뀔 때만 글자를 새로 만들려고 기억한다
        private readonly StringBuilder body = new StringBuilder(); // 퀘스트 글을 이어 붙이는 곳
        private bool cleared; // 메인을 끝냈는지
        private float clearLeft; // 클리어 화면이 뜰 때까지 남은 시간(초)
        private bool[] hadStars; // 이번에 별을 적기 전에 이미 갖고 있던 별. 클리어 화면이 새로 받은 별을 구분한다
        private bool opensNew; // 이번 별로 새 해역이 열렸는지

        public static MissionTracker Current { get; private set; } // 지금 전투의 미션. DemoKeys가 퀘스트 칸을 덮어쓰지 않으려고 확인한다. 미션이 없으면 null

        #region Attach - 전투 씬에 붙이기
        /// <summary>
        /// target 오브젝트에 미션 진행을 붙인다. StageLoader.Start가 맵을 불러온 뒤 한 번 호출한다. 미션이 세 개가 아니면 경고만 남기고 붙이지 않는다.
        /// 씬에 미리 넣지 않는 이유: 해역은 실행할 때 정해지고, 미션이 없는 시험용 땅에서는 필요 없다.
        /// 특정 물고기를 잡는 메인이면 스폰매니저에 그 물고기를 챙겨 달라고 부탁한다(Favor). 이유: 확률에만 맡기면 오래 안 나와서 깰 수 없는 판이 생긴다.
        /// </summary>
        public static void Attach(GameObject target, SeaChart chart, SeaChart.Stage stage, PlayerCharacter player)
        {
            if (stage.missions == null || stage.missions.Length != StageStars.PerStage)
            {
                Debug.LogWarning($"해역 '{stage.title}'의 미션이 {StageStars.PerStage}개가 아니라 미션을 시작하지 않습니다.", chart);
                return;
            }
            MissionTracker tracker = target.AddComponent<MissionTracker>();
            tracker.chart = chart;
            tracker.stage = stage;
            tracker.player = player;
            tracker.input = player.GetComponent<PlayerInputReader>();
            tracker.hud = FindAnyObjectByType<GameHud>();
            SpawnManager spawner = FindAnyObjectByType<SpawnManager>(); // 물고기를 내보내는 곳
            StageMission main = stage.missions[0]; // 메인 미션
            if (spawner != null && (main.Type == MissionType.Kill || main.Type == MissionType.Hook || main.Type == MissionType.Take)) spawner.Favor(main.Fish);
        }
        #endregion

        #region OnEnable / OnDisable - 지금 미션 알리기
        /// <summary>
        /// 켜지면 자신을 Current에 넣고, 씬이 바뀌면 뺀다. Unity가 호출한다(StageMap.Current와 같은 방식).
        /// </summary>
        private void OnEnable() => Current = this;
        private void OnDisable() { if (Current == this) Current = null; }
        #endregion

        #region Update - 진행 확인
        /// <summary>
        /// 진행도를 퀘스트 칸에 적고, 메인을 이뤘으면 클리어한다. Unity가 매 프레임 호출한다.
        /// 알림을 받지 않고 매번 읽는 이유: 처치, 돈, 콤보, 체력이 저마다 다른 곳에서 바뀌는데, 읽는 쪽이 한곳이면 미션 종류를 늘려도 다른 스크립트를 고치지 않는다.
        /// 쓰러진 뒤(IsRunning이 false)에는 보지 않는다. 이유: 죽는 순간 날아가던 무기가 마지막 물고기를 잡아도 클리어가 되면 안 된다.
        /// </summary>
        private void Update()
        {
            if (player == null || !RunRecord.IsRunning) return;
            if (cleared)
            {
                WaitForScreen();
                return;
            }
            ShowProgress();
            if (IsDone(0)) Clear();
        }
        #endregion

        #region Progress / IsDone - 얼마나 했는지
        /// <summary>
        /// 미션의 지금 진행도. 종류에 맞는 RunRecord의 숫자를 돌려준다. 끝까지 지키는 미션은 지키고 있으면 1, 아니면 0이다. ShowProgress와 IsDone이 호출한다.
        /// </summary>
        private int Progress(StageMission mission)
        {
            switch (mission.Type)
            {
                case MissionType.Kill: return RunRecord.Killed.Count(mission.Fish);
                case MissionType.Hook: return RunRecord.Hooked.Count(mission.Fish);
                case MissionType.Take: return RunRecord.Killed.Count(mission.Fish) + RunRecord.Hooked.Count(mission.Fish);
                case MissionType.EarnGold: return RunRecord.GoldEarned;
                case MissionType.Sell: return RunRecord.Sold.Count(mission.Fish);
                case MissionType.Combo: return RunRecord.BestCombo;
                case MissionType.NoFall: return RunRecord.Falls == 0 ? 1 : 0;
                case MissionType.HealthLeft: return player.CurrentHP >= player.MaxHP * mission.Amount / 100f ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>index번째 미션(0 = 메인)을 지금 이루고 있는지. Update와 Clear가 호출한다</summary>
        private bool IsDone(int index) => Progress(stage.missions[index]) >= stage.missions[index].Goal;
        #endregion

        #region ShowProgress - 퀘스트 칸에 적기
        /// <summary>
        /// 진행도가 하나라도 바뀌었으면 퀘스트 칸의 글을 새로 쓴다. Update가 호출한다.
        /// 바뀔 때만 쓰는 이유: 매 프레임 글자를 만들면 쓰레기 메모리가 쌓여 게임이 가끔 멈칫한다.
        /// </summary>
        private void ShowProgress()
        {
            bool changed = false; // 지난번에 적은 것과 다른지
            for (int i = 0; i < shown.Length; i++)
            {
                int now = Mathf.Min(Progress(stage.missions[i]), stage.missions[i].Goal); // 목표를 넘은 만큼은 적지 않는다
                if (now == shown[i]) continue;
                shown[i] = now;
                changed = true;
            }
            if (!changed || hud == null) return;
            body.Clear();
            for (int i = 0; i < shown.Length; i++)
            {
                StageMission mission = stage.missions[i];
                body.Append(i == 0 ? "<color=#FFD91A>" : "<color=#9FD3FF>").Append(Labels[i]).Append("</color> ").Append(mission.Text).Append('\n');
                body.Append(StateText(mission, shown[i])).Append('\n');
            }
            hud.SetQuest(body.ToString().TrimEnd());
        }

        /// <summary>
        /// 미션 아래에 적을 진행 상태. 숫자를 채우는 미션은 "3 / 10"과 "완료", 지키는 미션은 "지키는 중"과 "실패"다. ShowProgress가 호출한다.
        /// 체력 미션은 "실패" 대신 "체력 부족"이라고 쓴다. 이유: 체력은 다시 찰 수 있어서 아직 끝난 것이 아니다.
        /// </summary>
        private static string StateText(StageMission mission, int now)
        {
            bool done = now >= mission.Goal; // 지금 이루고 있는지
            if (!mission.IsCondition) return done ? "<color=#59D973>완료</color>" : $"{now} / {mission.Goal}";
            if (done) return "<color=#59D973>지키는 중</color>";
            return mission.Type == MissionType.HealthLeft ? "<color=#FF6666>체력 부족</color>" : "<color=#FF6666>실패</color>";
        }
        #endregion

        #region Clear - 해역 클리어
        /// <summary>
        /// 지금까지 이룬 별을 적고, 클리어 화면을 기다리기 시작한다. 메인을 이룬 순간 Update가 한 번 호출한다.
        /// 별을 화면이 뜰 때가 아니라 바로 적는 이유: 기다리는 1초 사이에 체력이 줄거나 물에 빠져 서브 별이 사라지면 억울하다.
        /// 그동안 플레이어를 무적으로 한다(IsSafe). 이유: 다 깨 놓고 쓰러지면 게임오버가 되어 모은 것을 모두 잃는다.
        /// </summary>
        private void Clear()
        {
            cleared = true;
            clearLeft = ClearDelay;
            player.IsSafe = true;
            hadStars = new bool[StageStars.PerStage];
            for (int i = 0; i < hadStars.Length; i++) hadStars[i] = StageStars.Has(stage.id, i);
            int before = OpenCount(); // 별을 적기 전에 열려 있던 해역 수
            StageStars.Record(stage.id, true, IsDone(1), IsDone(2));
            opensNew = OpenCount() > before;
            if (hud != null) hud.SetQuest("<color=#FFD91A>해역 클리어!</color>");
        }

        /// <summary>지금 갈 수 있는 해역의 수. Clear가 별을 적기 전과 뒤에 호출해 새로 열렸는지 비교한다</summary>
        private int OpenCount()
        {
            int count = 0; // 열린 해역
            foreach (SeaChart.Stage each in chart.Stages)
                if (chart.IsOpen(each)) count++;
            return count;
        }
        #endregion

        #region WaitForScreen - 클리어 화면 띄우기
        /// <summary>
        /// ClearDelay초가 지나고 다른 화면이 없을 때 클리어 화면을 연다. 클리어한 뒤 Update가 매 프레임 호출한다.
        /// 입력이 꺼져 있거나 시간이 멈춰 있으면 기다리는 이유: 처음 낚은 물고기로 깨면 첫 획득 화면이 먼저 뜬다. 겹쳐 열면 그 화면이 닫히면서 입력을 켜 버린다.
        /// 낚시나 스킬 중(IsBusy)에도 기다린다. 이유: 도중에 마을로 떠나면 잡던 물고기와 스킬이 어중간하게 끊긴다.
        /// </summary>
        private void WaitForScreen()
        {
            clearLeft -= Time.deltaTime;
            if (clearLeft > 0f || GamePause.IsPaused || !input.enabled) return;
            if (FishingCatch.Current != null && FishingCatch.Current.IsBusy) return;
            StageClearScreen.Open(chart, stage, hadStars, opensNew, input);
            enabled = false; // 할 일이 끝났다
        }
        #endregion
    }
}
