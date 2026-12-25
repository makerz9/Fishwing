using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Data
{
    /// <summary>
    /// 지금까지 얻어 본 생선의 기록. 첫 획득 화면(FirstCatchReveal)이 처음 얻는 생선인지 물어보고, 보여 준 뒤 적어 둔다.
    /// 게임을 껐다 켜도 남도록 PlayerPrefs(이 컴퓨터에 저장되는 작은 값)에 표 번호를 쉼표로 이어 적는다. 예: "3000,3003"
    /// 기록을 지우는 것은 메뉴 Fishwing > 생선 첫 획득 기록 지우기(FishDiscoveryMenu)가 한다.
    /// </summary>
    public static class FishDiscovery
    {
        private const string SaveKey = "Fishwing.DiscoveredFish"; // 저장할 때 쓰는 이름. 바꾸면 예전 기록을 못 찾는다

        #region IsNew - 처음 얻는 생선인지
        /// <summary>
        /// 이 번호의 생선을 아직 얻은 적이 없으면 true. FirstCatchReveal이 화면을 열기 전에 확인한다.
        /// </summary>
        public static bool IsNew(int fishId) => !Load().Contains(fishId.ToString());
        #endregion

        #region MarkFound - 얻었다고 적기
        /// <summary>
        /// 이 번호의 생선을 얻었다고 저장한다. FirstCatchReveal이 화면을 열 때 호출한다.
        /// 바로 Save까지 하는 이유: 게임이 갑자기 꺼져도 이미 본 화면이 다시 나오지 않는다.
        /// </summary>
        public static void MarkFound(int fishId)
        {
            HashSet<string> found = Load();
            if (!found.Add(fishId.ToString())) return; // 이미 적혀 있다
            PlayerPrefs.SetString(SaveKey, string.Join(",", found));
            PlayerPrefs.Save();
        }
        #endregion

        #region Clear - 기록 지우기
        /// <summary>
        /// 모든 생선을 처음 보는 상태로 되돌린다. 시험할 때 FishDiscoveryMenu가 호출한다.
        /// </summary>
        public static void Clear()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }
        #endregion

        #region Load - 기록 읽기
        /// <summary>
        /// 저장된 글자를 번호 묶음으로 바꾼다. IsNew와 MarkFound가 호출한다.
        /// 글자 그대로 Contains로 찾지 않는 이유: "3000"이 "13000" 안에도 들어 있어서 다른 생선과 헷갈릴 수 있다.
        /// </summary>
        private static HashSet<string> Load()
        {
            string saved = PlayerPrefs.GetString(SaveKey, "");
            return saved.Length == 0 ? new HashSet<string>() : new HashSet<string>(saved.Split(','));
        }
        #endregion
    }
}
