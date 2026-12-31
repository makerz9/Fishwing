using Fishwing.Character;
using Fishwing.Combat;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 마을 물건(TownToy)의 맞는 자리. 통과할 수 있는 2D 네모를 물건이 화면에 보이는 곳에 겹쳐 둔다.
    /// 물건의 x, y를 그대로 쓰지 않는 이유: 마을 카메라는 원근이라, 뒤에 있는 물건은 실제 자리보다 화면 가운데 쪽으로 작게 보인다. 그대로 두면 보이는 곳을 때려도 빗나간다.
    /// 카메라가 움직이면 보이는 자리도 달라져서 매 프레임 다시 맞춘다. TownToy.Awake가 만든다.
    /// </summary>
    [DefaultExecutionOrder(1010)] // 카메라(1000)가 움직인 뒤, 찌(1200)와 때리기(1300)가 찾기 전에 자리를 맞추려고
    public class TownHitArea : MonoBehaviour, IHittable, IInteractable, ITownLabel
    {
        private TownToy toy; // 맞거나 눌렸을 때 알려 줄 물건
        private Vector3 center; // 물건의 실제 가운데(월드)
        private Vector2 size; // 물건의 실제 크기(유닛)
        private Transform view; // 보고 있는 카메라
        private BoxCollider2D box; // 때리기와 F가 찾는 네모

        public int LaunchHits => 0; // 물건은 날아가지 않아서 공중콤보를 세지 않는다(IHittable)
        public bool CanInteract => toy.CanUse && isActiveAndEnabled; // F 대상이 되는지
        public string Label => toy.Label; // 안내에 띄울 글

        #region Create - 만들기
        /// <summary>
        /// toy의 맞는 자리를 만든다. center와 size는 모델의 실제 자리와 크기다. TownToy.Awake가 호출한다.
        /// Kinematic Rigidbody2D를 붙이는 이유: 매 프레임 움직이는 충돌체라서 필요하고, FishingLine과 BonePiece가 Rigidbody2D가 없는 것을 땅으로 보기 때문이다(BoatFloat.IsGround).
        /// 물건의 자식으로 두지 않는 이유: 물건이 흔들리거나 사라질 때 맞는 자리까지 기울거나 작아지면 안 된다.
        /// </summary>
        public static TownHitArea Create(TownToy toy, Vector3 center, Vector2 size)
        {
            var area = new GameObject($"{toy.name}_HitArea").AddComponent<TownHitArea>();
            area.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            area.box = area.gameObject.AddComponent<BoxCollider2D>();
            area.box.isTrigger = true;
            area.toy = toy;
            area.center = center;
            area.size = size;
            return area;
        }
        #endregion

        #region LateUpdate - 보이는 자리에 맞추기
        /// <summary>
        /// 카메라에서 물건을 향해 선을 그어, 플레이어가 있는 깊이(z = 0)와 만나는 곳으로 옮긴다. Unity가 매 프레임 카메라 다음에 호출한다.
        /// ratio는 (플레이어까지 거리 / 물건까지 거리)다. 멀리 있을수록 1보다 작아져서 가운데로 모이고 작아진다.
        /// </summary>
        private void LateUpdate()
        {
            if (view == null)
            {
                if (Camera.main == null) return;
                view = Camera.main.transform;
            }
            Vector3 eye = view.position; // 카메라 자리
            float ratio = -eye.z / Mathf.Max(0.01f, center.z - eye.z); // 보이는 크기의 비율
            transform.position = new Vector3(eye.x + (center.x - eye.x) * ratio, eye.y + (center.y - eye.y) * ratio, 0f);
            box.size = size * ratio;
        }
        #endregion

        #region TryHit / Interact - 물건에 알리기
        /// <summary>맞은 것을 물건에 넘긴다. WeightHitter가 호출한다. 체력이 없어서 damage는 쓰지 않는다</summary>
        public bool TryHit(Vector2 launch, float damage) => toy.TryHit(launch);

        /// <summary>F를 누른 것을 물건에 넘긴다. PlayerCharacter.OnInteract가 호출한다</summary>
        public void Interact(PlayerCharacter player) => toy.Use(player);
        #endregion
    }
}
