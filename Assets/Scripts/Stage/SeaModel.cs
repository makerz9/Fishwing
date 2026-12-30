using UnityEngine;

namespace Fishwing.Stages
{
    /// <summary>
    /// 해 지도에 놓이는 3D 모형 하나(마을, 해역)의 크기 정보. Assets/Prefabs/SeaMap의 프리팹 맨 위에 붙어 있다.
    /// SeaWorld가 읽어서 고른 테두리, 물가의 거품, 이름표와 별의 자리를 정한다.
    /// 모델에서 자동으로 재지 않는 이유: 긴 돛대나 나뭇잎 하나 때문에 이름표가 엉뚱하게 높아진다. 눈으로 보고 정하는 편이 낫다.
    /// </summary>
    public class SeaModel : MonoBehaviour
    {
        [Tooltip("모형 가운데에서 양옆 끝까지의 길이(유닛). 고른 테두리와 누를 수 있는 자리의 가로 크기가 된다")]
        [SerializeField, Min(0.1f)] private float radius = 8f; // 배가 멈추는 거리도 이 값으로 정한다
        [Tooltip("모형 가운데에서 앞뒤 끝까지의 길이(유닛). 배처럼 옆으로 긴 모형은 radius보다 작게 한다")]
        [SerializeField, Min(0.1f)] private float depth = 8f; // 별은 이 길이만큼 앞에 놓인다
        [Tooltip("이름표를 띄우는 높이(유닛)")]
        [SerializeField, Min(0f)] private float labelHeight = 6f; // 산이나 돛대를 가리지 않을 만큼
        [Tooltip("물가까지의 반지름(유닛). 배만 있는 해역처럼 땅이 없으면 0")]
        [SerializeField, Min(0f)] private float shoreRadius; // 0이면 얕은 물과 거품을 그리지 않는다
        [Tooltip("물가 모양 번호. 섬 모델을 만들 때 쓴 값과 같아야 거품이 물가에 붙는다")]
        [SerializeField] private float shoreShape; // 바다 셰이더(SeaMapWater)가 이 숫자로 울퉁불퉁한 물가를 계산한다

        public float Radius => radius;
        public float Depth => depth;
        public float LabelHeight => labelHeight;
        public float ShoreRadius => shoreRadius;
        public float ShoreShape => shoreShape;
    }
}
