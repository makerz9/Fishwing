using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 전투 맵 하나. 맵 프리팹(Assets/Prefabs/Maps의 Beach, ThreeBoats, BigBoat)의 맨 위 오브젝트에 붙는다.
    /// 프리팹에는 3D 배경, 밟는 땅, 소품과 이들을 찍는 원근 카메라(MapCamera)가 들어 있고, 이 스크립트는 "플레이어가 어디서 시작하고 카메라와 물고기가 어디까지 가는지"만 알려 준다.
    /// 맵을 꾸밀 때는 프리팹을 더블클릭해 열고 배나 소품을 끌어 옮기면 된다. 충돌체가 모델과 같은 오브젝트에 있어서 같이 움직인다. 배 맵의 배는 플레이 중에 물결을 따라 움직이므로(BoatFloat), 배 위의 소품은 그 배의 자식으로 넣는다. 플레이어는 늘 z = 0 에 있으니 소품은 z를 1~3으로 두면 플레이어 뒤에 놓인다.
    /// 불러오는 일은 StageLoader가 한다.
    /// </summary>
    public class StageMap : MonoBehaviour
    {
        [Tooltip("플레이어가 시작하고, 물에 빠지면 돌아오는 자리")]
        [SerializeField] private Transform playerStart; // 숫자 대신 오브젝트로 두면 Scene 뷰에서 끌어 옮길 수 있다
        [Tooltip("카메라가 보여 줄 수 있는 범위. 물고기도 이 안에서만 헤엄친다")]
        [SerializeField] private Rect cameraBounds = new Rect(-19.2f, -6f, 38.4f, 21.6f); // 맵 밖의 빈 곳을 보여 주지 않으려고

        public Vector2 PlayerStart => playerStart != null ? playerStart.position : transform.position; // StageLoader가 플레이어를 옮길 때 읽는다
        public Rect CameraBounds => cameraBounds; // StageLoader가 CameraFollow2D에 넣는다
        public Vector2 SwimRangeX => new Vector2(cameraBounds.xMin + SwimMargin, cameraBounds.xMax - SwimMargin); // 물고기가 헤엄칠 수 있는 x 범위. LeapingFishEnemy가 읽는다

        private const float SwimMargin = 1.2f; // 화면 끝에서 물고기 몸이 잘려 보이지 않게 띄우는 거리(유닛)

        public static StageMap Current { get; private set; } // 지금 씬에 나와 있는 맵. 시험용 땅에서는 null

        #region OnEnable / OnDisable - 지금 맵 알리기
        /// <summary>
        /// 켜지면 자신을 Current에 넣고, 꺼지거나 씬이 바뀌면 뺀다. Unity가 호출한다.
        /// 이유: 물고기는 프리팹에서 태어나 맵을 Inspector로 연결할 수 없다. 여기서 찾으면 물고기마다 씬을 뒤지지 않아도 된다.
        /// </summary>
        private void OnEnable() => Current = this;
        private void OnDisable() { if (Current == this) Current = null; }
        #endregion

        #region OnDrawGizmos - 시작 자리와 카메라 범위 보여 주기
        /// <summary>
        /// Scene 뷰에 시작 자리를 플레이어 크기의 주황 네모로, 카메라 범위를 노란 네모로 그린다. Unity 에디터가 호출하며 게임 화면에는 안 나온다.
        /// 이유: 시작 자리(PlayerStart)는 그림이 없어서, 땅에 묻히지 않았는지 눈으로 볼 수 없다.
        /// </summary>
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f);
            Gizmos.DrawWireCube(PlayerStart, new Vector3(0.9f, 1.4f, 0f));
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(cameraBounds.center, cameraBounds.size);
        }
        #endregion
    }
}
