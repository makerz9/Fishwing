using Fishwing.Economy;
using Fishwing.Item;
using Fishwing.Stages;
using Fishwing.Weapon;
using UnityEngine.SceneManagement;

namespace Fishwing.GameFlow
{
    /// <summary>
    /// 새 게임 시작. 지금까지 모은 것을 모두 비우고 처음 씬을 연다. 로그라이크라서 다시 시작하면 이어지는 것이 없다. 죽었을 때 고른 스킬 하나만 예외다(keep).
    /// - 부르는 곳: 일시정지 메뉴(PauseMenu)의 다시 시작과 타이틀로, 게임오버 화면(GameOverScreen)의 다시 시작.
    /// - 비우는 것: 골드(Wallet), 아이템(ItemBag), 스킬(SkillLoadout), 별(StageStars), 고른 해역(StageLoader), 옮기던 물고기(CarriedFish).
    /// - 비우지 않는 것: 첫 획득 화면을 본 기록(FishDiscovery). 강해지는 값이 아니라 도감 같은 기록이다.
    /// 씬이 바뀌어도 남는 값(static)을 새로 만들면 Clear에도 한 줄 넣어야 한다.
    /// </summary>
    public static class NewRun
    {
        #region Start - 비우고 씬 열기
        /// <summary>
        /// 모은 것을 비우고 이름이 scene인 씬을 연다. 다시 시작 버튼들이 마을 이름을 넣어 호출한다.
        /// 비우기와 씬 열기를 한 함수로 묶은 이유: 따로 두면 버튼을 새로 만들 때 비우기를 빠뜨릴 수 있다.
        /// 체력, 적, 무기는 비우지 않아도 된다. 씬을 새로 열면 처음 상태로 만들어진다.
        /// keep은 새 게임에 가져갈 스킬이다. 게임오버 화면만 넣고, 없으면 null이다. 비운 뒤에 배운 것으로 적어야 남는다. 칸에는 넣지 않으므로 출항 창의 스킬 목록에서 넣는다.
        /// </summary>
        public static void Start(string scene, MaceSkill keep = null)
        {
            Clear();
            if (keep != null) SkillLoadout.Learn(keep);
            SceneManager.LoadScene(scene);
        }

        /// <summary>모은 것을 비우고 빌드 목록의 scene번째 씬을 연다. 타이틀로 버튼이 0을 넣어 호출한다</summary>
        public static void Start(int scene)
        {
            Clear();
            SceneManager.LoadScene(scene);
        }
        #endregion

        #region Clear - 모은 것 비우기
        /// <summary>
        /// 씬이 바뀌어도 남는 값들을 처음 상태로 되돌린다. Start가 호출한다.
        /// 각 스크립트의 비우는 함수를 부르는 이유: 게임을 켰을 때 Unity가 부르는 바로 그 함수라서, 다시 시작한 상태와 게임을 새로 켠 상태가 늘 같다.
        /// </summary>
        private static void Clear()
        {
            Wallet.ResetCarried();
            ItemBag.Reset();
            SkillLoadout.Reset(); // 기본 스킬은 새 씬의 PlayerCharacter.Awake가 다시 넣는다
            StageStars.Reset();
            StageLoader.ResetSelected();
            CarriedFish.Clear();
        }
        #endregion
    }
}
