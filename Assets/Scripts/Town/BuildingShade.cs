using System.Collections.Generic;
using UnityEngine;

namespace Fishwing.Town
{
    /// <summary>
    /// 마을 건물 3D 모델에 입체 음영을 넣는다. 건물의 맨 위 오브젝트(BookStore, Shop, Inn)에 붙인다.
    /// 플레이를 시작하면 자식 모델의 재질을 BuildingShade 셰이더로 바꾼다. 모델 파일과 원래 재질은 고치지 않는다.
    /// 필요한 이유: 2D 렌더러는 3D 빛 계산을 하지 않아 건물이 한 가지 색으로 납작하게 보이고, 빛을 구워 둔 배경 모델과 어울리지 않는다.
    /// 플레이 중에만 바뀌므로 편집 중인 씬 화면에서는 원래처럼 납작하게 보인다.
    /// </summary>
    public class BuildingShade : MonoBehaviour
    {
        [Tooltip("음영을 정하는 재질(Art/Town/Models/BuildingShade). 해의 방향, 색의 진하기는 이 재질에서 바꾼다")]
        [SerializeField] private Material shadeMaterial; // 건물 3채가 같은 재질을 써서 한 곳만 고치면 모두 바뀐다
        [Tooltip("켜면 모델에 붙은 그림(간판 글씨)의 위아래를 뒤집는다. 상점만 켠다")]
        [SerializeField] private bool flipPictures = false; // 상점 모델의 간판 그림이 거꾸로 붙어서 나왔다. 모델 파일은 따로 관리해서 여기서 바로잡는다

        // 원래 재질에서 색과 그림을 찾을 때 쓰는 이름들. glb 모델(glTFast)과 유니티 기본 재질은 이름이 다르다
        private static readonly string[] ColorNames = { "baseColorFactor", "_BaseColor", "_Color" };
        private static readonly string[] TextureNames = { "baseColorTexture", "_BaseMap", "_MainTex" };
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"); // 새 재질의 색 칸
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"); // 새 재질의 그림 칸

        private readonly Dictionary<Material, Material> shaded = new(); // 원래 재질 -> 음영 재질. 같은 재질을 쓰는 부품끼리 나눠 쓴다

        #region Awake - 재질 바꾸기
        /// <summary>
        /// 자식 모델의 재질을 모두 음영 재질로 바꾼다. Unity가 씬을 시작할 때 한 번 호출한다.
        /// MeshRenderer만 찾는 이유: 바닥 그림자(Shadow)는 SpriteRenderer라서 건드리면 안 된다.
        /// 편집 중에 바꾸지 않는 이유: 임시로 만든 재질이 씬 파일에 저장되면 다음에 열 때 재질이 비어 버린다.
        /// </summary>
        private void Awake()
        {
            if (shadeMaterial == null) return; // 연결이 빠졌으면 원래 모습 그대로 둔다
            foreach (MeshRenderer part in GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] materials = part.sharedMaterials; // 배열의 복사본이라, 고친 뒤 다시 넣어야 적용된다
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != null) materials[i] = Shade(materials[i]);
                }
                part.sharedMaterials = materials;
            }
        }
        #endregion

        #region Shade - 음영 재질 만들기
        /// <summary>
        /// 원래 재질의 색과 그림을 옮겨 담은 음영 재질을 돌려준다. Awake가 부품마다 호출한다.
        /// 한 번 만든 것은 shaded에 적어 두고 다시 쓴다. 건물 하나가 부품 100개 안팎이라 매번 만들면 재질이 쓸데없이 늘어난다.
        /// 뒤집기는 그림의 세로 크기에 -1을 곱하고 그만큼 다시 밀어 올리는 것이다. 그림이 붙은 부품은 간판뿐이라 다른 부품은 달라지지 않는다.
        /// </summary>
        private Material Shade(Material original)
        {
            if (shaded.TryGetValue(original, out Material result)) return result;
            result = new Material(shadeMaterial);
            foreach (string property in ColorNames)
            {
                if (!original.HasProperty(property)) continue;
                result.SetColor(BaseColor, original.GetColor(property));
                break;
            }
            foreach (string property in TextureNames)
            {
                if (!original.HasProperty(property)) continue;
                result.SetTexture(BaseMap, original.GetTexture(property)); // 그림이 없으면 null이 들어가고 흰색으로 그려진다
                Vector2 scale = original.GetTextureScale(property); // 그림을 몇 번 반복할지
                Vector2 offset = original.GetTextureOffset(property); // 그림을 얼마나 밀지
                if (flipPictures)
                {
                    offset.y += scale.y;
                    scale.y = -scale.y;
                }
                result.SetTextureScale(BaseMap, scale);
                result.SetTextureOffset(BaseMap, offset);
                break;
            }
            shaded.Add(original, result);
            return result;
        }
        #endregion

        #region OnDestroy - 재질 치우기
        /// <summary>
        /// 만든 재질을 지운다. 씬을 떠날 때 Unity가 호출한다.
        /// 이유: 코드로 만든 재질은 씬이 바뀌어도 저절로 지워지지 않아, 마을과 전투를 오갈 때마다 메모리에 쌓인다.
        /// </summary>
        private void OnDestroy()
        {
            foreach (Material material in shaded.Values) Destroy(material);
        }
        #endregion
    }
}
