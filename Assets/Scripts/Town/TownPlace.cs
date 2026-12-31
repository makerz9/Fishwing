using Fishwing.Character;
using UnityEngine;
using UnityEngine.Serialization;

namespace Fishwing.Town
{
    /// <summary>
    /// F 안내에 보여 줄 글을 가진 것. 장소(TownPlace)와 건드릴 수 있는 물건(TownHitArea)이 붙인다.
    /// 나눈 이유: TownPrompt는 글만 있으면 되고, 그것이 장소인지 물건인지 몰라도 된다.
    /// </summary>
    public interface ITownLabel
    {
        string Label { get; } // 머리 위에 띄울 글. TownPrompt가 매 프레임 읽는다
    }

    /// <summary>
    /// 마을에서 F로 들어가거나 쓰는 장소(서점, 상점, 숙소, 부두). 문 앞에 놓은 트리거 충돌체와 같이 붙인다.
    /// - 찾기: PlayerCharacter.FindInteractTarget이 가까운 장소를 찾고, F를 누르면 Interact를 부른다.
    /// - 안내: TownPrompt가 Label을 읽어 플레이어 머리 위에 띄운다.
    /// - 여는 창이 있는 곳은 window 칸을 채운다(부두 = StageSelect, 서점 = BookShop, 상점 = ItemShop). 비워 두면 아직 준비 중인 곳이 된다.
    /// 장소마다 스크립트를 따로 만들지 않은 이유: 장소끼리는 이름과 여는 창만 다르다. 기능은 창(TownWindow의 자식)이 갖는다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class TownPlace : MonoBehaviour, IInteractable, ITownLabel
    {
        [Tooltip("F 옆에 보여 줄 글")]
        [SerializeField] private string action = "들어가기"; // 장소마다 다르게 적는다("서점 들어가기", "출항하기")
        [Tooltip("F를 누르면 여는 창. 비우면 준비 중 안내만 나온다")]
        [SerializeField, FormerlySerializedAs("stageSelect")] private TownWindow window; // 옛 이름(stageSelect)으로 저장된 씬의 연결도 그대로 읽는다
        [Tooltip("아직 기능이 없을 때 보여 줄 글")]
        [SerializeField] private string closedMessage = "아직 준비 중이에요"; // 눌렀는데 반응이 없으면 고장처럼 보인다
        [Tooltip("준비 중 글이 떠 있는 시간(초)")]
        [SerializeField, Min(0f)] private float closedTime = 1.5f; // 읽을 만큼만 보이고 F 안내로 돌아간다

        private float closedUntil = -1f; // 준비 중 글을 이때까지 보여 준다(게임 시간, 초)

        public bool CanInteract => isActiveAndEnabled; // 꺼 둔 장소는 F 대상에서 빠진다
        public string Label => Time.time < closedUntil ? closedMessage : $"[F] {action}"; // TownPrompt가 매 프레임 읽는다

        #region Interact - F를 눌렀을 때
        /// <summary>
        /// 창이 연결되어 있으면 열고, 없으면 준비 중 글을 잠깐 띄운다. PlayerCharacter.OnInteract가 호출한다.
        /// 타이머를 줄이지 않고 끝나는 시각을 적어 두는 이유: Update 없이 Label에서 비교만 하면 된다.
        /// </summary>
        public void Interact(PlayerCharacter player)
        {
            if (window != null) window.Open(player);
            else closedUntil = Time.time + closedTime;
        }
        #endregion
    }
}
