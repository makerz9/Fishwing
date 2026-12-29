using System.Text;
using Fishwing.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Fishwing.GameFlow
{
    /// <summary>
    /// 게임오버 화면. RunRecord에 적힌 이번 판의 기록(죽은 이유, 잡은 적, 플레이 시간 등)을 보여 주고, 버튼이나 R/Enter로 다시 시작하거나 마을로 돌아간다.
    /// GameOver 씬의 Canvas에 붙어 있다. 플레이어가 죽으면 PlayerCharacter가 이 씬을 연다.
    /// 글자와 그림의 자리, 크기, 색은 씬에서 바꾼다. 여기서는 내용만 채운다. 이유: 디자인을 바꿀 때 코드를 건드리지 않아도 된다.
    /// TextMeshPro 대신 기본 Text를 쓴 이유: TextMeshPro는 한글 폰트 에셋을 따로 만들어야 글자가 나오는데 아직 폰트를 정하지 않았다.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class GameOverScreen : MonoBehaviour
    {
        [Header("죽은 이유")]
        [SerializeField] private Image killerImage; // 나를 죽인 적의 그림
        [SerializeField] private Text killerName; // 나를 죽인 적의 이름
        [SerializeField] private Text causeText; // 어떤 공격에 당했는지와 마지막 데미지

        [Header("기록")]
        [SerializeField] private Text statLabels; // 왼쪽 줄 이름들("플레이 시간"). 한 줄에 하나씩
        [SerializeField] private Text statValues; // 오른쪽 값들. 줄 수가 statLabels와 같아야 나란히 선다

        [Header("잡은 적")]
        [SerializeField] private Text killTitle; // "잡은 적 12마리"
        [Tooltip("적 한 종류를 보여 줄 칸의 견본. 꺼 두면 종류마다 복사해서 쓴다")]
        [SerializeField] private GameObject killSlot; // 자식에 Image와 Text가 하나씩 있어야 한다

        [Header("다시 시작")]
        [SerializeField] private Button restartButton; // 다시 시작 버튼
        [Tooltip("이 씬만 따로 열어서 돌아갈 씬을 모를 때 여는 씬")]
        [SerializeField] private string fallbackScene = "PlayerMovementTest"; // GameOver 씬만 바로 플레이해도 버튼이 동작하게
        [Tooltip("화면이 나타나는 시간(초). 이 동안은 다시 시작할 수 없다")]
        [SerializeField, Min(0f)] private float fadeTime = 0.6f; // 죽기 직전에 연타하던 클릭으로 화면을 보지도 못하고 넘어가지 않게

        private readonly StringBuilder labels = new StringBuilder(); // 줄 이름을 이어 붙이는 곳. 다 모이면 statLabels에 넣는다
        private readonly StringBuilder values = new StringBuilder(); // 값을 이어 붙이는 곳. 다 모이면 statValues에 넣는다
        private CanvasGroup group; // 화면 전체의 투명도와 버튼 잠금을 한 번에 바꾸는 곳

        #region Start - 화면 채우기
        /// <summary>
        /// 기록을 화면에 옮기고 투명한 상태에서 시작한다. Unity가 씬이 열린 뒤 첫 프레임 전에 호출한다.
        /// 이유: 기록은 이미 끝나서 바뀌지 않으므로 처음 한 번만 채우면 된다.
        /// </summary>
        private void Start()
        {
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            restartButton.onClick.AddListener(Restart);
            AddTownButton();
            ShowCause();
            ShowStats();
            ShowKills();
        }
        #endregion

        #region Update - 나타나기와 키 입력
        /// <summary>
        /// 화면을 서서히 보이게 하고, 다 보이면 R이나 Enter로 다시 시작한다. Unity가 매 프레임 호출한다.
        /// 이유: 멈칫하는 연출(HitFeedback) 중에 넘어와도 멈추지 않게 unscaled 시간을 쓴다.
        /// Space와 클릭을 단축키로 쓰지 않는 이유: 점프와 공격에 쓰던 키라서 습관적으로 누르게 된다.
        /// </summary>
        private void Update()
        {
            group.alpha = fadeTime > 0f ? Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / fadeTime) : 1f;
            if (group.alpha < 1f) return;
            group.interactable = true;
            Keyboard keyboard = Keyboard.current; // 키보드가 없으면 null
            if (keyboard != null && (keyboard.rKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) Restart();
        }
        #endregion

        #region ShowCause - 죽은 이유
        /// <summary>
        /// 나를 죽인 적의 그림과 이름, 어떤 공격이었는지를 보여 준다. Start가 호출한다.
        /// 누가 때렸는지 모르는 데미지(Inspector의 시험 메뉴 등)면 그림을 숨기고 "알 수 없음"이라고 쓴다.
        /// </summary>
        private void ShowCause()
        {
            var killer = RunRecord.Killer; // 마지막으로 나를 때린 공격
            bool known = !string.IsNullOrEmpty(killer.Name); // 누구인지 아는지
            killerName.text = known ? killer.Name : "알 수 없음";
            killerImage.sprite = killer.Image;
            killerImage.enabled = killer.Image != null; // 그림이 없는 Image는 흰 네모로 보인다
            string damage = $"마지막 데미지 {RunRecord.FinalDamage:0}{(killer.IsCritical ? " (치명타)" : "")}"; // 둘째 줄
            causeText.text = string.IsNullOrEmpty(killer.Attack) ? damage : $"{killer.Attack}\n{damage}";
        }
        #endregion

        #region ShowStats - 기록 줄
        /// <summary>
        /// 기록을 한 줄씩 쌓아 두 칸(이름, 값)에 나눠 넣는다. Start가 호출한다. RunRecord.AddExtra로 넣은 기록은 맨 아래에 붙는다.
        /// 이유: 줄마다 오브젝트를 만들지 않고 줄바꿈으로 이어 붙이면, 기록이 늘어도 씬을 고치지 않아도 된다.
        /// </summary>
        private void ShowStats()
        {
            AddLine("플레이 시간", FormatTime(RunRecord.PlayTime));
            AddLine("캐릭터", string.IsNullOrEmpty(RunRecord.CharacterName) ? "-" : RunRecord.CharacterName);
            AddLine("준 데미지", $"{RunRecord.DamageDealt:N0}");
            AddLine("가장 센 한 방", $"{RunRecord.BestHit:N0}");
            AddLine("받은 데미지", $"{RunRecord.DamageTaken:N0}");
            AddLine("낚은 물고기", $"{RunRecord.FishCaught}마리");
            foreach (var extra in RunRecord.Extras) AddLine(extra.Label, $"{extra.Amount:N0}");
            statLabels.text = labels.ToString();
            statValues.text = values.ToString();
        }
        #endregion

        #region AddLine - 기록 한 줄 넣기
        /// <summary>
        /// 이름과 값을 각각의 칸에 한 줄씩 넣는다. ShowStats가 호출한다.
        /// 이유: 두 칸에 늘 같이 넣어야 이름과 값의 줄이 어긋나지 않는다.
        /// </summary>
        private void AddLine(string label, string value)
        {
            labels.AppendLine(label);
            values.AppendLine(value);
        }
        #endregion

        #region FormatTime - 시간을 글자로
        /// <summary>
        /// 초를 "분:초"로 바꾼다(75초 = 01:15). ShowStats가 호출한다.
        /// 이유: 소수점을 버린 뒤 나눠야 59.9초가 00:60으로 나오지 않는다.
        /// </summary>
        private static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds); // 소수점을 버린 초
            return $"{total / 60:00}:{total % 60:00}";
        }
        #endregion

        #region ShowKills - 잡은 적
        /// <summary>
        /// 잡은 적을 종류마다 한 칸씩, 그림과 "이름 x수"로 보여 준다. Start가 호출한다.
        /// 견본 칸(killSlot)을 복사하는 이유: 칸의 모양을 씬에서 한 번만 꾸미면 모든 칸에 적용된다. 줄 세우기는 부모의 GridLayoutGroup이 한다.
        /// </summary>
        private void ShowKills()
        {
            int total = 0; // 잡은 적의 합
            killSlot.SetActive(false); // 견본은 보이지 않게
            foreach (var kill in RunRecord.Kills)
            {
                total += kill.Count;
                GameObject slot = Instantiate(killSlot, killSlot.transform.parent); // 이 종류의 칸
                slot.SetActive(true);
                var image = slot.GetComponentInChildren<Image>(); // 칸의 그림
                image.sprite = kill.Image;
                image.enabled = kill.Image != null;
                slot.GetComponentInChildren<Text>().text = $"{kill.Name} x{kill.Count}";
            }
            killTitle.text = total > 0 ? $"잡은 적 {total}마리" : "잡은 적 없음";
        }
        #endregion

        #region AddTownButton - 마을로 버튼 만들기
        /// <summary>
        /// 다시 시작 버튼을 복사해 옆에 "마을로" 버튼을 놓는다. Start가 호출한다. 마을 씬이 빌드 목록에 없으면 만들지 않는다.
        /// 복사하는 이유: 씬에서 다시 시작 버튼을 꾸미면 마을 버튼도 같은 모양이 된다. 두 버튼은 원래 자리에서 양쪽으로 비켜 선다.
        /// </summary>
        private void AddTownButton()
        {
            if (!Application.CanStreamedLevelBeLoaded(PauseMenu.TownScene)) return;
            Button town = Instantiate(restartButton, restartButton.transform.parent); // 코드로 연결한 클릭은 복사되지 않아서 다시 시작이 함께 눌리지 않는다
            town.name = "TownButton";
            town.GetComponentInChildren<Text>().text = "마을로";
            town.onClick.AddListener(() => SceneManager.LoadScene(PauseMenu.TownScene));
            var restartPlace = (RectTransform)restartButton.transform; // 다시 시작 버튼의 자리
            Vector2 aside = Vector2.right * (restartPlace.sizeDelta.x * 0.5f + 15f); // 가운데에서 비켜 설 거리
            restartPlace.anchoredPosition -= aside;
            ((RectTransform)town.transform).anchoredPosition += aside;
        }
        #endregion

        #region Restart - 다시 시작
        /// <summary>
        /// 플레이하던 씬을 처음부터 다시 연다. 버튼을 누르거나 R/Enter를 누르면 호출된다.
        /// 이유: 씬을 새로 열면 체력, 적, 무기가 모두 처음 상태로 돌아가서 하나씩 되돌리는 코드가 필요 없다. 기록은 새 플레이어가 RunRecord.Begin으로 지운다.
        /// </summary>
        private void Restart() => SceneManager.LoadScene(string.IsNullOrEmpty(RunRecord.SceneName) ? fallbackScene : RunRecord.SceneName);
        #endregion
    }
}
