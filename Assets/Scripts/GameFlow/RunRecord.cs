using System.Collections.Generic;
using Fishwing.Combat;
using UnityEngine;

namespace Fishwing.GameFlow
{
    /// <summary>
    /// 이번 판의 기록(플레이 시간, 잡은 적, 준 데미지, 죽은 이유 등). 게임 씬에서 적고, 게임오버 씬(GameOverScreen)이 읽어서 보여 준다.
    /// - 적는 곳: PlayerCharacter(시작, 받은 데미지, 죽음), EnemyBase(준 데미지, 잡은 적), FishingCatch(낚은 물고기)
    /// - 재화처럼 새로 생기는 기록은 AddExtra("번 재화", 10)만 부르면 화면에 한 줄이 늘어난다. 화면 코드는 고치지 않아도 된다.
    /// static인 이유: 씬이 바뀌면 씬 안의 오브젝트는 모두 사라지지만 static 값은 남는다. 그래서 다음 씬으로 기록을 넘길 수 있다.
    /// </summary>
    public static class RunRecord
    {
        /// <summary>한 종류의 적을 몇 마리 잡았는지. 화면의 그림 한 칸이 된다</summary>
        public class Kill
        {
            public string Name; // 적 이름. 같은 종류인지 이것으로 구분한다
            public Sprite Image; // 칸에 보여 줄 그림
            public int Count; // 잡은 수
        }

        /// <summary>나중에 추가하는 기록 한 줄</summary>
        public class Extra
        {
            public string Label; // 줄 이름("번 재화")
            public float Amount; // 지금까지 더한 값
        }

        private static readonly List<Kill> kills = new List<Kill>(); // 종류별로 잡은 적. 처음 잡은 순서대로
        private static readonly List<Extra> extras = new List<Extra>(); // 추가 기록. 처음 적은 순서대로
        private static float startTime; // 판을 시작한 때(게임 시간, 초)
        private static float endTime; // 죽은 때(게임 시간, 초)

        public static bool IsRunning { get; private set; } // 판이 진행 중인지. 죽은 뒤에 생긴 일을 적지 않으려고
        public static string SceneName { get; private set; } // 플레이하던 씬. 다시 시작할 때 이 씬을 연다. 아직 시작한 적이 없으면 null
        public static string CharacterName { get; private set; } // 플레이한 캐릭터 이름
        public static float DamageDealt { get; private set; } // 적에게 준 데미지의 합
        public static float BestHit { get; private set; } // 가장 센 한 방
        public static float DamageTaken { get; private set; } // 받은 데미지의 합
        public static int FishCaught { get; private set; } // 낚은 물고기 수
        public static DamageSource Killer { get; private set; } // 나를 죽인 공격
        public static float FinalDamage { get; private set; } // 그 공격의 데미지

        public static IReadOnlyList<Kill> Kills => kills; // 읽기만 할 수 있게 연다. 고치는 것은 CountKill로만
        public static IReadOnlyList<Extra> Extras => extras;
        public static float PlayTime => (IsRunning ? Time.time : endTime) - startTime; // 플레이 시간(초). Time.time은 일시정지(timeScale 0) 동안 멈춰서 쉬는 시간이 들어가지 않는다

        #region Begin - 새 판 시작
        /// <summary>
        /// 지난 기록을 모두 지우고 시간을 재기 시작한다. 게임 씬이 열릴 때 PlayerCharacter의 Awake가 호출한다.
        /// 이유: static 값은 씬을 다시 열어도 지워지지 않는다. 여기서 지우지 않으면 지난 판에 잡은 적이 다음 판에 더해진다.
        /// </summary>
        public static void Begin(string sceneName, string characterName)
        {
            SceneName = sceneName;
            CharacterName = characterName;
            kills.Clear();
            extras.Clear();
            DamageDealt = BestHit = DamageTaken = FinalDamage = 0f;
            FishCaught = 0;
            Killer = default;
            startTime = Time.time;
            IsRunning = true;
        }
        #endregion

        #region End - 판 끝내기
        /// <summary>
        /// 죽은 이유를 적고 시간을 멈춘다. 플레이어가 쓰러진 순간 PlayerCharacter가 호출한다.
        /// 이유: 게임오버 화면으로 넘어가는 동안과 화면을 보고 있는 동안의 시간이 플레이 시간에 들어가면 안 된다.
        /// </summary>
        public static void End(DamageSource killer, float finalDamage)
        {
            if (!IsRunning) return;
            endTime = Time.time;
            IsRunning = false;
            Killer = killer;
            FinalDamage = finalDamage;
        }
        #endregion

        #region 기록 더하기
        /// <summary>
        /// 일이 생길 때마다 하나씩 더한다. 판이 끝난 뒤에는 모두 무시한다.
        /// 이유: 부르는 쪽(적, 낚시)은 판이 끝났는지 신경 쓰지 않고 부르기만 하면 되게, 확인을 여기에 모았다.
        /// </summary>
        public static void AddDamageDealt(float amount) // 적이 찌나 무기에 맞았을 때. EnemyBase.TryHit이 호출한다
        {
            if (!IsRunning) return;
            DamageDealt += amount;
            BestHit = Mathf.Max(BestHit, amount);
        }

        public static void AddDamageTaken(float amount) // 플레이어가 맞았을 때. PlayerCharacter가 CharacterBase.Damaged에 연결한다
        {
            if (IsRunning) DamageTaken += amount;
        }

        public static void AddCatch() // 물고기를 낚았을 때. FishingCatch.Fight가 힘겨루기에 이겼을 때 호출한다
        {
            if (IsRunning) FishCaught++;
        }

        public static void AddKill(string name, Sprite image) // 적이 쓰러졌을 때. EnemyBase.OnDied가 호출한다
        {
            if (!IsRunning) return;
            Kill kill = kills.Find(k => k.Name == name); // 같은 종류를 이미 잡았으면 그 칸
            if (kill == null) kills.Add(kill = new Kill { Name = name, Image = image });
            kill.Count++;
        }

        public static void AddExtra(string label, float amount) // 위에 없는 기록. 같은 이름으로 여러 번 부르면 한 줄에 더해진다
        {
            if (!IsRunning) return;
            Extra extra = extras.Find(e => e.Label == label); // 이미 있는 줄
            if (extra == null) extras.Add(extra = new Extra { Label = label });
            extra.Amount += amount;
        }
        #endregion
    }
}
