using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Player
{
    /// <summary>
    /// 지금 플레이하는 캐릭터의 데이터(PlayerData: 피아, 원양, 부부)를 넣는 칸. 플레이어 루트에 붙인다.
    /// 칸이 비어 있거나 이 컴포넌트가 없으면 각 스크립트의 Inspector 값을 그대로 써서, 맞춰 둔 조작감이 바뀌지 않는다.
    /// PlayerController2D가 이동 속도와 점프를, PlayerArmAim이 휘두르는 힘을 읽는다.
    /// 칸을 여기 한 군데만 둔 이유: 스크립트마다 칸이 있으면 몸은 피아, 팔은 원양처럼 섞일 수 있다.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        [Tooltip("캐릭터 데이터(Assets/02.Data/ScriptableData/Fisher). 비우면 지금 조작감 그대로. 플레이 중에 바꿔도 바로 적용된다")]
        [SerializeField] private PlayerData data; // 스크립트마다 따로 넣지 않고 여기서만 고른다

        public PlayerData Data => data; // 다른 플레이어 스크립트가 읽는다. 비어 있으면 null

        #region Read - 플레이어의 데이터 찾기
        /// <summary>
        /// 이 컴포넌트에서 데이터를 꺼낸다. stats가 없어도 오류 없이 null을 준다. PlayerController2D와 PlayerArmAim이 스탯을 읽을 때 호출한다.
        /// 이유: PlayerStats를 붙이지 않은 예전 씬도 그대로 돌아가야 한다. Unity 오브젝트에는 ?. 대신 == null 비교를 써야 지워진 오브젝트도 걸러진다.
        /// </summary>
        public static PlayerData Read(PlayerStats stats) => stats == null || stats.data == null ? null : stats.data;
        #endregion
    }
}
