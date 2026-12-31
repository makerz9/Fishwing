using Fishwing.Stages;
using UnityEditor;
using UnityEngine;

namespace Fishwing.EditorTools
{
    /// <summary>
    /// 메뉴 Fishwing > 해역 별 모두 받기 / 해역 별 모두 지우기.
    /// 미션을 깨지 않고도 잠긴 해역과 별 표시를 시험할 때 쓴다. 기록은 StageStars가 관리한다. 지도를 열어 둔 채 눌러도 바로 보인다.
    /// 플레이 중에만 누를 수 있다. 이유: 별은 저장되지 않고 플레이를 시작할 때 비워져서, 미리 눌러도 사라진다.
    /// </summary>
    public static class SeaStarsMenu
    {
        #region FillStars / ClearStars / IsPlaying - 메뉴에서 실행
        /// <summary>첫물해의 별을 모두 받은 것으로 적는다. 모든 해역이 열린다</summary>
        [MenuItem("Fishwing/해역 별 모두 받기")]
        private static void FillStars()
        {
            foreach (SeaChart.Stage stage in Resources.Load<SeaChart>(SeaChart.First).Stages) StageStars.Record(stage.id, true, true, true);
            Debug.Log("첫물해의 별을 모두 받았습니다. 모든 해역이 열려 있습니다.");
        }

        /// <summary>첫물해의 별을 모두 지운다. 처음처럼 해변만 열린다</summary>
        [MenuItem("Fishwing/해역 별 모두 지우기")]
        private static void ClearStars()
        {
            foreach (SeaChart.Stage stage in Resources.Load<SeaChart>(SeaChart.First).Stages) StageStars.Clear(stage.id);
            Debug.Log("첫물해의 별을 모두 지웠습니다.");
        }

        /// <summary>
        /// 플레이 중일 때만 두 메뉴를 누를 수 있게 한다. 메뉴를 펼칠 때 Unity가 호출하고, false면 회색으로 잠긴다.
        /// </summary>
        [MenuItem("Fishwing/해역 별 모두 받기", true)]
        [MenuItem("Fishwing/해역 별 모두 지우기", true)]
        private static bool IsPlaying() => Application.isPlaying;
        #endregion
    }
}
