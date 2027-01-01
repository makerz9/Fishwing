using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Fishwing.Stages
{
    /// <summary>
    /// 전투 맵의 3D 모델만 원근으로 찍는 카메라. 맵 프리팹의 MapCamera 오브젝트에 붙어 있다.
    /// 메인 카메라(플레이어, 물고기, 찌)는 원근이 없는 2D 그대로 두고, 이 카메라가 찍은 맵 위에 메인 카메라의 화면을 겹쳐 그린다(카메라 스택).
    /// 이렇게 나눈 이유: 메인 카메라를 원근으로 바꾸면 마우스 조준, 낚시 줌, 데미지 숫자 위치처럼 화면 크기로 계산하는 코드를 모두 고쳐야 한다.
    /// 플레이어보다 앞에 있는 모델(뱃머리 난간)은 Front 카메라가 마지막에 한 번 더 그려서 플레이어를 가린다. 그리는 순서: 맵 > 메인 > 앞쪽 난간.
    /// 두 화면이 어긋나지 않는 이유: 플레이어가 있는 z = 0 에서는 두 카메라가 똑같은 범위를 보도록 매 프레임 맞춘다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(1500)] // 따라가기(CameraFollow2D 1000)와 화면 흔들기(HitFeedback 1400)가 끝난 위치를 써야 맵도 같이 흔들린다
    public class MapCamera : MonoBehaviour
    {
        [Tooltip("플레이어(z = 0)에서 카메라까지 거리(유닛). 작을수록 원근이 강해져 앞뒤 크기 차이가 커진다")]
        [SerializeField, Min(5f)] private float distance = 20f; // 갑판의 앞뒤 깊이가 보일 만큼 가깝게
        [Tooltip("카메라를 화면 중심보다 얼마나 높이 둘지(유닛). 클수록 갑판과 모래 윗면이 많이 보이고 수평선이 위로 올라간다")]
        [SerializeField] private float height = 2.8f; // 0이면 바닥이 선으로만 보여 입체감이 줄어든다

        [Tooltip("플레이어보다 앞에 있는 모델만 찍는 카메라. 이 카메라의 Culling Mask 레이어(TransparentFX)에 넣은 모델은 플레이어를 가린다. 비우면 아무것도 가리지 않는다")]
        [SerializeField] private Camera front; // 메인 카메라가 맵 위에 통째로 겹쳐져서, 앞쪽 난간은 메인 다음에 따로 그려야 한다

        private Camera cam; // 맵을 찍는 이 카메라
        private Camera main; // 플레이어를 찍는 메인 카메라. 위치와 화면 크기를 여기서 읽는다

        #region OnEnable - 카메라 차례로 겹치기
        /// <summary>
        /// 이 카메라 위에 메인 카메라, 그 위에 앞쪽 카메라(front)를 겹쳐 그리게 하고, 두 카메라가 찍는 맵 레이어는 메인 카메라에서 뺀다. 맵이 만들어질 때 Unity가 호출한다(맵은 StageLoader가 만든다).
        /// 이유: 맵 레이어를 빼지 않으면 메인 카메라가 같은 모델을 원근 없이 한 번 더 그린다.
        /// 씬이 아니라 여기서 연결하는 이유: 맵 없이 전투 씬만 열면(시험용 땅) 메인 카메라가 예전처럼 혼자 그려야 한다.
        /// </summary>
        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            main = Camera.main;
            if (main == null) return;
            main.cullingMask &= ~cam.cullingMask;
            main.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay; // 배경을 지우지 않고 위에 덧그리는 카메라
            var stack = cam.GetUniversalAdditionalCameraData().cameraStack; // 이 카메라 다음에 차례로 그릴 카메라들
            if (!stack.Contains(main)) stack.Add(main);
            if (front != null)
            {
                main.cullingMask &= ~front.cullingMask;
                if (!stack.Contains(front)) stack.Add(front); // 목록의 뒤에 있을수록 나중에, 위에 그려진다
            }
            Follow();
        }
        #endregion

        #region LateUpdate - 매 프레임 맞추기
        /// <summary>
        /// 메인 카메라가 움직인 뒤 같은 곳을 보게 한다. Unity가 매 프레임 호출한다.
        /// </summary>
        private void LateUpdate()
        {
            if (main != null) Follow();
        }
        #endregion

        #region Follow - 메인 카메라와 같은 범위 보기
        /// <summary>
        /// 메인 카메라보다 height만큼 위, distance만큼 앞에 서서, z = 0 의 보이는 범위가 메인 카메라와 똑같아지는 원근을 만든다.
        /// OnEnable과 LateUpdate가 호출한다. 낚시 줌으로 메인 카메라의 화면 크기가 바뀌어도 따라간다.
        /// 카메라를 아래로 기울이지 않는 이유: 기울이면 z = 0 의 네모가 사다리꼴로 찌그러져 플레이어의 발과 갑판이 어긋난다.
        /// 대신 위에 서서 앞을 보되 화면 창만 아래로 내린다(비대칭 원근). 건물 사진에서 쓰는 방법으로, 세로선이 똑바로 선다.
        /// </summary>
        private void Follow()
        {
            Vector3 center = main.transform.position; // 메인 화면의 중심
            transform.SetPositionAndRotation(new Vector3(center.x, center.y + height, -distance), Quaternion.identity);
            float half = main.orthographicSize; // 메인 화면 절반 높이
            float near = cam.nearClipPlane;
            float scale = near / distance; // z = 0 에서의 크기를 카메라 바로 앞 면에서의 크기로 줄이는 비율(닮은 삼각형)
            float side = half * main.aspect * scale;
            cam.projectionMatrix = Matrix4x4.Frustum(-side, side, (-half - height) * scale, (half - height) * scale, near, cam.farClipPlane);
            if (front != null) // 같은 자리에서 같은 원근으로 찍어야 난간이 맵의 배와 딱 겹친다
            {
                front.transform.SetPositionAndRotation(transform.position, Quaternion.identity);
                front.projectionMatrix = cam.projectionMatrix;
            }
        }
        #endregion

        #region ViewAt - 이 깊이에서 보이는 범위
        /// <summary>
        /// 깊이 z에서 화면에 보이는 범위(월드 좌표)를 돌려준다. 속도 연출(SpeedLines, ScreenDrops)이 화면 끝이 어디인지 알아낼 때 부른다.
        /// 이유: 원근 카메라는 멀수록 넓게, 가까울수록 좁게 보인다. 넓어지는 비율은 카메라까지 거리의 비율과 같다(닮은 삼각형). z = 0 이면 메인 카메라가 보는 범위와 똑같다.
        /// Follow와 같은 값(distance, height)으로 계산해야 해서 여기에 둔다.
        /// </summary>
        public Rect ViewAt(float z)
        {
            if (main == null) return default;
            float grow = (distance + z) / distance; // z = 0 보다 몇 배 넓게 보이는지
            float tall = main.orthographicSize * 2f * grow; // 보이는 높이
            float wide = tall * main.aspect; // 보이는 폭
            Vector3 center = main.transform.position; // 메인 화면의 중심
            float middle = center.y + height - height * grow; // 카메라가 height만큼 위에 있어서, 멀수록 보이는 곳이 아래로 내려간다
            return new Rect(center.x - wide * 0.5f, middle - tall * 0.5f, wide, tall);
        }
        #endregion
    }
}
