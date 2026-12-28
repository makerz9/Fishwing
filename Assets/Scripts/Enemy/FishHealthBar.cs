using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 물고기 아래에 붙는 직사각형 체력바. 남은 체력만큼 길이가 줄고, 색이 초록색 > 노란색 > 빨간색으로 변한다. 맞기 전(체력이 가득일 때)에는 숨어 있다가 처음 맞으면 나타난다.
    /// EnemyBase가 하나씩 갖고 있어서 물고기 7종이 모두 같이 쓴다. 값은 물고기 프리팹의 Inspector에서 "체력바"를 펼치면 나온다.
    /// 순서: Awake에서 Create(네모 세 장 만들기) > 매 프레임 LateUpdate에서 Follow(위치, 길이, 색) > 쓰러지거나 낚여 무기가 되면 Hide.
    /// 그림 파일 없이 흰 네모에 색을 입혀 만든다. OnGUI나 Canvas가 아니라 SpriteRenderer인 이유: 물고기와 같은 월드에 있어서 카메라 줌을 저절로 따라가고, 물속에서는 물 뒤로 들어간다.
    /// </summary>
    [Serializable]
    public class FishHealthBar
    {
        [Tooltip("끄면 체력바를 만들지 않는다. 플레이를 시작하기 전에 정한다")]
        [SerializeField] private bool show = true; // 물고기마다 따로 끌 수 있게
        [Tooltip("바의 가로, 세로 크기(유닛)")]
        [SerializeField] private Vector2 size = new Vector2(1.4f, 0.16f); // 물고기 크기와 상관없이 같아야 남은 비율을 서로 비교하기 쉽다
        [Tooltip("물고기 그림 아래쪽 끝에서 바까지 거리(유닛)")]
        [SerializeField] private float gap = 0.2f; // 그림에 붙어 보이지 않게
        [Tooltip("테두리 두께(유닛)")]
        [SerializeField, Min(0f)] private float border = 0.04f; // 하늘과 땅 어디서도 바가 또렷하게
        [SerializeField] private Color fullColor = new Color(0.3f, 0.85f, 0.35f); // 체력이 가득일 때. 초록색
        [SerializeField] private Color halfColor = new Color(0.98f, 0.82f, 0.25f); // 절반일 때. 초록과 빨강을 바로 섞으면 탁한 갈색이 되어 노란색을 거친다
        [SerializeField] private Color emptyColor = new Color(0.9f, 0.18f, 0.18f); // 거의 없을 때. 빨간색
        [SerializeField] private Color borderColor = new Color(0.08f, 0.08f, 0.1f); // 테두리
        [SerializeField] private Color backColor = new Color(0.28f, 0.28f, 0.32f); // 깎인 자리

        private const float DropSpeed = 10f; // 물고기 기울기가 변할 때 바의 높이가 따라가는 빠르기(1/초). 버둥거릴 때마다 바가 떨리지 않게
        private const float TowardCamera = -0.01f; // 같은 그리는 순서인 물고기보다 앞에 보이게 카메라 쪽으로 당기는 거리(유닛)

        private static Sprite square; // 가로세로 1유닛인 흰 네모. 모든 체력바가 같이 쓴다

        private Transform root; // 바 전체를 묶은 오브젝트. 안 만들었으면 null
        private SortingGroup group; // 바 세 장을 한 장처럼 묶어 그리는 순서를 정한다
        private SpriteRenderer fill; // 남은 체력. 길이와 색이 변한다
        private float drop; // 물고기 기준점에서 바 가운데까지 내려간 거리(유닛)

        #region Create - 바 만들기
        /// <summary>
        /// 테두리, 바탕, 남은 체력 네모를 만들어 fish의 자식으로 붙인다. EnemyBase.Awake가 크기를 맞춘 뒤 한 번 호출한다. body는 물고기 그림이다.
        /// 재질을 body에서 가져오는 이유: 코드로 만든 SpriteRenderer는 기본 재질이라, 씬의 조명을 받는 물고기와 밝기가 달라질 수 있다.
        /// </summary>
        public void Create(Transform fish, SpriteRenderer body)
        {
            if (!show || body == null) return;
            root = new GameObject("HealthBar").transform;
            root.SetParent(fish, false); // 물고기가 사라질 때 같이 사라진다
            group = root.gameObject.AddComponent<SortingGroup>();
            Vector2 outer = size + Vector2.one * (border * 2f); // 바 둘레로 테두리만큼 크게
            AddSquare("Border", body.sharedMaterial, 0, borderColor, outer);
            AddSquare("Back", body.sharedMaterial, 1, backColor, size);
            fill = AddSquare("Fill", body.sharedMaterial, 2, fullColor, size);
            drop = DropBelow(fish, body);
            root.gameObject.SetActive(false); // 맞기 전에는 숨긴다. 체력이 깎이면 Follow가 켠다
        }
        #endregion

        #region AddSquare - 네모 한 장 만들기
        /// <summary>
        /// 색과 크기가 정해진 네모를 바에 붙인다. Create가 세 번 호출한다. order는 바 안에서의 순서로, 클수록 앞이다.
        /// 흰 네모의 픽셀 수를 1유닛으로 삼는 이유: 그러면 localScale이 곧 유닛 크기라서 계산이 쉽다.
        /// </summary>
        private SpriteRenderer AddSquare(string name, Material material, int order, Color color, Vector2 scale)
        {
            if (square == null)
            {
                Texture2D white = Texture2D.whiteTexture; // Unity에 들어 있는 작은 흰 그림
                square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height), new Vector2(0.5f, 0.5f), white.width);
            }
            var part = new GameObject(name).AddComponent<SpriteRenderer>();
            part.transform.SetParent(root, false);
            part.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            part.sprite = square;
            part.sharedMaterial = material;
            part.color = color;
            part.sortingOrder = order;
            return part;
        }
        #endregion

        #region Follow - 따라다니며 체력 보여 주기
        /// <summary>
        /// 바를 물고기 아래로 옮기고, left(남은 체력 비율 0~1)만큼 길이와 색을 바꾼다. EnemyBase.LateUpdate가 매 프레임 호출한다.
        /// 체력이 가득이면 숨기는 이유: 아직 맞지 않은 물고기의 바까지 나오면 화면이 복잡하고, 때린 물고기를 알아보기 어렵다. 숨은 동안에도 위치는 계속 맞춰 두어 나타날 때 튀지 않는다.
        /// 회전을 매번 0으로 되돌리는 이유: 자식은 부모를 따라 돌아서, 그대로 두면 물고기가 튀어 오를 때 바도 기울고 아래가 아니라 옆으로 간다.
        /// 그리는 순서를 물고기와 똑같이 하는 이유: 물고기가 물속에 있으면 바도 물 뒤로 들어가야 한다.
        /// </summary>
        public void Follow(Transform fish, SpriteRenderer body, float left)
        {
            if (root == null) return;
            drop = Mathf.Lerp(drop, DropBelow(fish, body), 1f - Mathf.Exp(-DropSpeed * Time.deltaTime)); // 프레임 속도가 달라도 같은 빠르기로 따라간다
            root.SetPositionAndRotation(fish.position + new Vector3(0f, -drop, TowardCamera), Quaternion.identity);
            group.sortingLayerID = body.sortingLayerID;
            group.sortingOrder = body.sortingOrder;

            left = Mathf.Clamp01(left);
            bool hurt = left < 1f; // 한 번이라도 맞아 체력이 깎였는지
            if (root.gameObject.activeSelf != hurt) root.gameObject.SetActive(hurt);
            fill.transform.localScale = new Vector3(size.x * left, size.y, 1f);
            fill.transform.localPosition = new Vector3(size.x * (left - 1f) * 0.5f, 0f, 0f); // 네모는 가운데를 기준으로 줄어서, 준 만큼 왼쪽으로 밀어야 왼쪽 끝이 고정된다
            fill.color = ColorAt(left);
        }
        #endregion

        #region DropBelow - 물고기 아래까지 거리
        /// <summary>
        /// 물고기 기준점에서 바 가운데까지 내려가야 하는 거리. Create와 Follow가 호출한다.
        /// bounds를 쓰는 이유: 기울어진 그림까지 감싸는 네모라서, 머리나 꼬리가 아래로 처져도 바와 겹치지 않는다.
        /// </summary>
        private float DropBelow(Transform fish, SpriteRenderer body) => fish.position.y - body.bounds.min.y + gap + size.y * 0.5f;
        #endregion

        #region ColorAt - 남은 체력의 색
        /// <summary>
        /// 남은 비율에 맞는 색. 1이면 초록색, 0.5면 노란색, 0이면 빨간색이고 그 사이는 섞는다. Follow가 호출한다.
        /// </summary>
        private Color ColorAt(float left) => left > 0.5f
            ? Color.Lerp(halfColor, fullColor, (left - 0.5f) * 2f)
            : Color.Lerp(emptyColor, halfColor, left * 2f);
        #endregion

        #region Hide - 숨기기
        /// <summary>
        /// 바를 숨긴다. EnemyBase가 쓰러질 때(OnDied)와 낚여서 무기가 될 때(BecomeWeapon) 호출한다.
        /// 이유: 무기가 된 뒤의 내구도는 FishingCatch가 따로 세므로, 체력바를 두면 줄지 않는 잘못된 값을 보여 준다.
        /// </summary>
        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }
        #endregion
    }
}
