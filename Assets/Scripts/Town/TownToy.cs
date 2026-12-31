using Fishwing.Character;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 마을에서 때리거나 F로 건드릴 수 있는 물건의 공통 부분. 통과 상자(TownBreakable), 가로등과 파라솔(TownWobble), 나무(TownTree)가 상속한다.
    /// 물건은 플레이어보다 뒤쪽(z)에 있는 3D 모델이라 2D 충돌체를 바로 붙일 수 없다. 그래서 맞는 자리(TownHitArea)를 따로 만들어 화면에 보이는 곳에 겹쳐 둔다.
    /// 때리기는 전투와 똑같이 물고기를 들었을 때만 된다. 빈 찌는 그냥 지나간다. 이유: 빈 찌로도 맞으면 걷다가 줄만 흔들려도 주변 물건이 계속 흔들려 정신없다. F는 빈 찌여도 된다.
    /// 순서: 찌가 맞는 자리를 때림(WeightHitter) > TownHitArea.TryHit > TryHit > 자식의 OnHit. F는 PlayerCharacter > TownHitArea.Interact > Use.
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public abstract class TownToy : MonoBehaviour
    {
        [Header("공통")]
        [Tooltip("F 옆에 보여 줄 글. 비우면 때릴 수만 있고 F 안내가 나오지 않는다")]
        [SerializeField] private string action = ""; // "나무 흔들기"처럼 적는다
        [Tooltip("보이는 크기에 곱하는 맞는 자리의 크기 (가로, 세로)")]
        [SerializeField] private Vector2 hitSize = new Vector2(0.9f, 1f); // 나무처럼 옆으로 퍼진 것은 가로를 줄여야 허공을 때려도 맞지 않는다
        [Tooltip("한 번 맞은 뒤 다시 맞을 때까지 시간(초)")]
        [SerializeField, Min(0f)] private float hitGap = 0.2f; // 한 번 휘둘렀는데 여러 번 맞지 않게. 허수아비(HitDummy)와 같다

        private float nextHit; // 이 시각(게임 시간, 초)부터 다시 맞는다

        protected TownHitArea Area { get; private set; } // 화면에 보이는 곳에 겹쳐 둔 맞는 자리
        public bool CanUse => action.Length > 0; // F로 건드릴 수 있는지. TownHitArea가 읽는다
        public string Label => $"[F] {action}"; // 머리 위에 띄울 글. TownHitArea가 TownPrompt에 넘긴다

        #region Awake - 맞는 자리 만들기
        /// <summary>
        /// 모델의 크기를 재서 맞는 자리를 만든다. Unity가 시작할 때 한 번 호출한다.
        /// 크기를 모델에서 재는 이유: 씬에서 물건을 옮기거나 키워도 따로 맞출 것이 없다.
        /// </summary>
        protected virtual void Awake()
        {
            Bounds shape = GetComponent<MeshRenderer>().bounds; // 모델을 감싸는 상자(월드)
            Area = TownHitArea.Create(this, shape.center, Vector2.Scale(shape.size, hitSize));
        }
        #endregion

        #region TryHit - 맞기
        /// <summary>
        /// 방금 맞은 것이 아니면 자식에게 맞았다고 알리고 true를 돌려준다. TownHitArea가 호출한다. launch는 때린 방향과 세기다.
        /// </summary>
        public bool TryHit(Vector2 launch)
        {
            if (Time.time < nextHit) return false;
            nextHit = Time.time + hitGap;
            OnHit(launch);
            return true;
        }
        #endregion

        #region OnHit / Use - 물건마다 다른 반응
        /// <summary>맞았을 때의 반응. 물건마다 새로 만든다. TryHit이 호출한다</summary>
        protected abstract void OnHit(Vector2 launch);

        /// <summary>F로 건드렸을 때의 반응. action을 적은 물건만 불린다. TownHitArea가 호출한다</summary>
        public virtual void Use(PlayerCharacter player) { }
        #endregion
    }
}
