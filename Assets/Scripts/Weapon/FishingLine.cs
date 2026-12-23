using UnityEngine;

namespace Fishwing.Weapon
{
    /// <summary>
    /// 낚싯대 끝(rodTip)에 줄로 매달린 오브젝트. 모든 물고기 무기가 같이 쓰는 "줄 + 끝 오브젝트" 물리.
    /// - 이 오브젝트(지금은 추, 나중에 물고기)는 Rigidbody2D로 중력을 받고 DistanceJoint2D로 낚싯대 끝에 묶인다.
    /// - 줄은 늘어지지 않고 최대 길이만 막아서(maxDistanceOnly), 휘두르면 철퇴처럼 호를 그리며 따라온다.
    /// - LineRenderer로 낚싯대 끝과 이 오브젝트를 잇는 줄을 그린다.
    /// 플레이어의 자식이 아니라 씬 최상위에 둔다. 움직이는 Rigidbody2D 아래에 Rigidbody2D를 두면 물리가 꼬이기 때문이다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(DistanceJoint2D), typeof(LineRenderer))]
    [DefaultExecutionOrder(1200)] // PlayerArmAim(1100)이 팔을 돌린 뒤에 줄을 그리려고
    public class FishingLine : MonoBehaviour
    {
        [SerializeField] private Transform rodTip; // 줄이 시작하는 낚싯대 끝. 플레이어 팔 아래의 RodTip
        [SerializeField] private float lineLength = 1.8f; // 줄 최대 길이(유닛). 물고기 데이터가 생기면 물고기마다 바꾼다
        [SerializeField] private Collider2D[] ignoreColliders; // 부딪히지 않을 충돌체. 플레이어 몸에 걸려 줄이 멈추지 않게 한다

        private Rigidbody2D rb; // 끝 오브젝트의 물리 본체. 속도는 나중에 공격력 계산에 쓴다
        private DistanceJoint2D joint; // 낚싯대 끝과 이 오브젝트를 묶는 줄
        private LineRenderer line; // 눈에 보이는 줄

        public Rigidbody2D Body => rb; // 끝 오브젝트의 물리. 공격 판정(속도, 무게)에서 읽을 예정
        public float Speed => rb != null ? rb.linearVelocity.magnitude : 0f; // 끝 오브젝트 속도(유닛/초). 휘두르는 속도 배율용

        #region Awake - 줄 설정
        /// <summary>
        /// 줄(DistanceJoint2D)과 그리기(LineRenderer)를 설정하고, 플레이어 충돌체와 부딪히지 않게 한다. 시작할 때 한 번 호출한다.
        /// 이유: connectedBody를 비우면 connectedAnchor가 월드 좌표가 되어, 낚싯대 끝에 Rigidbody2D를 따로 달지 않아도 된다.
        /// </summary>
        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            joint = GetComponent<DistanceJoint2D>();
            line = GetComponent<LineRenderer>();

            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            joint.connectedBody = null;
            joint.autoConfigureConnectedAnchor = false;
            joint.autoConfigureDistance = false;
            joint.distance = lineLength;
            joint.maxDistanceOnly = true; // 줄은 당길 때만 팽팽하고, 가까워지면 늘어진다
            joint.enableCollision = true;

            line.positionCount = 2;
            line.useWorldSpace = true;

            var myCols = GetComponents<Collider2D>();
            if (ignoreColliders != null)
                foreach (var other in ignoreColliders)
                    if (other != null)
                        foreach (var mine in myCols) Physics2D.IgnoreCollision(mine, other);

            if (rodTip == null)
            {
                Debug.LogError($"{name}: FishingLine에 rodTip(낚싯대 끝)이 연결되지 않았습니다.", this);
                enabled = false;
                return;
            }
            rb.position = (Vector2)rodTip.position + Vector2.down * lineLength;
            transform.position = rb.position;
        }
        #endregion

        #region FixedUpdate - 줄 시작점 옮기기
        /// <summary>
        /// 물리 틱마다 줄의 시작점을 낚싯대 끝 위치로 옮긴다. 팔은 PlayerArmAim이 돌린다.
        /// 이유: 줄 길이 제한은 물리 엔진이 풀어야 다른 물체와 부딪힐 때도 자연스럽게 튕긴다.
        /// </summary>
        private void FixedUpdate()
        {
            joint.connectedAnchor = rodTip.position;
            joint.distance = lineLength;
        }
        #endregion

        #region LateUpdate - 줄 그리기
        /// <summary>
        /// 낚싯대 끝과 끝 오브젝트를 잇는 선을 그린다. 매 프레임 팔 회전(PlayerArmAim) 뒤에 호출된다.
        /// 이유: 화면에 보이는 위치(보간된 transform)로 그려야 줄 끝이 오브젝트와 어긋나 보이지 않는다.
        /// </summary>
        private void LateUpdate()
        {
            line.SetPosition(0, rodTip.position);
            line.SetPosition(1, transform.position);
        }
        #endregion

        #region SetLineLength - 줄 길이 바꾸기
        /// <summary>
        /// 줄 길이를 바꾼다. 물고기를 낚아 무기가 바뀔 때 물고기 데이터에서 호출할 예정이다. (아직 호출하는 곳 없음)
        /// 이유: 값을 직접 열지 않고 함수로만 바꾸게 해 어디서 바꾸는지 찾기 쉽게 한다.
        /// </summary>
        public void SetLineLength(float length) => lineLength = Mathf.Max(0.1f, length);
        #endregion
    }
}
