using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Core
{
    /// <summary>
    /// 게임 시간을 멈추고 다시 흐르게 하는 곳. Time.timeScale은 여기서만 바꾼다.
    /// 멈추고 싶은 쪽이 Request로 부탁하고, 끝나면 Release로 푼다. 부탁한 쪽이 하나라도 남아 있으면 계속 멈춰 있다.
    /// 맞는 순간의 멈칫함(HitFeedback)과 첫 획득 화면(FirstCatchReveal)이 쓴다. 게임오버나 상점처럼 게임을 멈추는 화면도 여기에 부탁하면 된다.
    /// </summary>
    public static class GamePause
    {
        private static readonly HashSet<object> requesters = new HashSet<object>(); // 지금 멈춰 달라고 한 쪽들. 같은 쪽이 두 번 부탁해도 하나로 센다

        public static bool IsPaused => requesters.Count > 0; // 누군가 멈춰 두었는지

        #region Request / Release - 멈춤 부탁과 풀기
        /// <summary>
        /// owner의 이름으로 게임을 멈춘다. 부탁한 쪽은 끝날 때와 꺼질 때(OnDisable) 꼭 Release를 불러야 한다.
        /// 숫자를 세지 않고 누가 부탁했는지 기억하는 이유: 멈칫함이 끝나면서 시간을 풀어도, 열려 있는 화면의 부탁이 남아 있어 게임이 혼자 다시 흐르지 않는다.
        /// </summary>
        public static void Request(object owner)
        {
            requesters.Add(owner);
            Time.timeScale = 0f;
        }

        /// <summary>
        /// owner의 부탁을 푼다. 남은 부탁이 없으면 시간이 다시 흐른다. 부탁한 적이 없으면 아무 일도 하지 않는다.
        /// </summary>
        public static void Release(object owner)
        {
            if (requesters.Remove(owner) && requesters.Count == 0) Time.timeScale = 1f;
        }
        #endregion

        #region Reset - 플레이 시작할 때 비우기
        /// <summary>
        /// 플레이를 시작할 때 남은 부탁을 비운다. Unity가 첫 씬을 읽기 전에 호출한다.
        /// 이유: static 값은 에디터 설정에 따라 플레이를 멈췄다 다시 시작해도 남아 있을 수 있다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            requesters.Clear();
            Time.timeScale = 1f;
        }
        #endregion
    }
}
