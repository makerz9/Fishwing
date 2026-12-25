using Fishwing.Data;
using UnityEditor;
using UnityEngine;

namespace Fishwing.EditorTools
{
    /// <summary>
    /// 메뉴 Fishwing > 생선 첫 획득 기록 지우기.
    /// 첫 획득 화면은 생선마다 한 번만 나와서, 다시 보며 시험할 때 쓴다. 기록은 FishDiscovery가 관리한다.
    /// </summary>
    public static class FishDiscoveryMenu
    {
        #region ClearDiscovery - 메뉴에서 실행
        /// <summary>
        /// 얻어 본 생선 기록을 모두 지운다. 플레이 중에 눌러도 바로 적용된다.
        /// </summary>
        [MenuItem("Fishwing/생선 첫 획득 기록 지우기")]
        private static void ClearDiscovery()
        {
            FishDiscovery.Clear();
            Debug.Log("생선 첫 획득 기록을 지웠습니다. 이제 생선을 얻으면 첫 획득 화면이 다시 나옵니다.");
        }
        #endregion
    }
}
