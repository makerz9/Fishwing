using System;
using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 해(지역) 하나의 지도 정보. 이름은 월드 = 대양, 지역 = 해, 스테이지 = 해역이다.
    /// 첫물해는 Assets/02.Data/ScriptableData/Stage/Resources/FirstSea 에셋이고, 출항 창(StageSelect)이 읽어 지도(SeaMap)를 그리고, SeaWorld가 3D 모형을 놓는다.
    /// 해역을 늘리려면 에셋의 Stages에 한 줄을 더한다. 코드는 고치지 않아도 된다(한 해에 최대 8개).
    /// 씬이 아니라 에셋에 둔 이유: 마을 씬을 여러 명이 고쳐도 겹치지 않고, 다음 해는 에셋을 하나 더 만들면 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "Fishwing/스테이지/해 지도", fileName = "Sea")]
    public class SeaChart : ScriptableObject
    {
        public const string First = "FirstSea"; // 첫물해 에셋의 이름. StageSelect와 SeaStarsMenu가 이 이름으로 찾는다

        /// <summary>지도 위의 해역(스테이지) 하나</summary>
        [Serializable]
        public class Stage
        {
            [Tooltip("별을 저장할 때 쓰는 번호. 한 번 정하면 바꾸지 않는다. 바꾸면 모은 별을 못 찾는다")]
            public int id = 7000;
            [Tooltip("지도에 보일 이름")]
            public string title;
            [Tooltip("출항하면 여는 씬. 맵이 달라도 전투 씬은 하나를 같이 쓴다")]
            public string scene = "PlayerMovementTest";
            [Tooltip("그 씬에 불러올 맵 프리팹(Assets/Prefabs/Maps)")]
            public StageMap map;
            [Tooltip("지도에 놓을 3D 모형(Assets/Prefabs/SeaMap)")]
            public SeaModel model;
            [Tooltip("마을에서 떨어진 거리(유닛). 같은 값이면 같은 고리에 놓인다")]
            public float distance = 16f;
            [Tooltip("고리 위의 방향(도). 0 = 오른쪽, 90 = 위(먼 쪽), 180 = 왼쪽, 270 = 아래(가까운 쪽)")]
            [Range(0f, 360f)] public float angle;
            [Tooltip("이 해역이 열리는 데 필요한 별. 모은 별의 합과 비교하고, 별은 줄어들지 않는다")]
            [Min(0)] public int needStars;
            [Tooltip("별을 받는 조건. 차례대로 메인, 서브 1, 서브 2. 종류와 숫자를 바꾸면 전투의 판정도 같이 바뀐다")]
            public StageMission[] missions = new StageMission[StageStars.PerStage]; // 지도(SeaMap)가 글을, 전투(MissionTracker)가 종류와 숫자를 읽는다
        }

        [SerializeField] private string title; // 해의 이름
        [SerializeField] private Sprite preview; // 출항 준비 화면에 보이는 작은 지도 그림
        [SerializeField] private GameObject sea; // 바다와 그 위의 바위, 부표, 구름
        [SerializeField] private SeaModel town; // 가운데 마을 모형
        [SerializeField] private Sprite star; // 별 그림. 못 받은 별은 같은 그림을 어둡게 쓴다
        [SerializeField] private GameObject boat; // 출항할 때 마을에서 해역까지 가는 배
        [SerializeField] private Sprite[] clouds = new Sprite[0]; // 지도를 펼치고 접을 때 뚫고 지나가는 구름들
        [SerializeField] private Stage[] stages = new Stage[0]; // 이 해의 해역들

        public string Title => title;
        public Sprite Preview => preview;
        public GameObject Sea => sea;
        public SeaModel Town => town;
        public Sprite Star => star;
        public GameObject Boat => boat;
        public Sprite[] Clouds => clouds;
        public Stage[] Stages => stages;

        #region TotalStars / IsOpen - 모은 별과 잠금
        /// <summary>
        /// 이 해에서 모은 별의 합. SeaMap이 위쪽 숫자와 잠금을 그릴 때 읽는다.
        /// </summary>
        public int TotalStars()
        {
            int total = 0; // 해역마다 받은 별을 더한다
            foreach (Stage stage in stages) total += StageStars.Count(stage.id);
            return total;
        }

        /// <summary>
        /// 모은 별이 충분해 갈 수 있는 해역인지. SeaMap이 해역을 그리고 고를 때 확인한다.
        /// 열렸다고 따로 저장하지 않는 이유: 별은 한 게임 안에서 줄지 않아서 언제 계산해도 같고, 필요한 별 수를 에셋에서 바꾸면 바로 반영된다.
        /// </summary>
        public bool IsOpen(Stage stage) => TotalStars() >= stage.needStars;
        #endregion
    }
}
