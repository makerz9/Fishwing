using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보가 끊겼을 때 요소가 어떻게 튈지 정하는 값 묶음. ComboHud의 Inspector에서 고치고, ComboBoard.Throw를 거쳐 ComboPiece가 읽는다.
    /// 거리는 모두 1920x1080 화면 기준이다. 물고기 뼈의 BoneScatter와 같은 역할이다.
    /// </summary>
    [Serializable]
    public class PieceThrow
    {
        [Tooltip("위로 튀는 속도. 요소마다 x와 y 사이에서 랜덤")]
        public Vector2 jumpSpeed = new Vector2(550f, 900f); // 모두 같으면 한 덩어리로 튀어서 범위로 둔다
        [Tooltip("옆으로 튀는 속도. 요소마다 x(왼쪽)와 y(오른쪽) 사이에서 랜덤")]
        public Vector2 sideSpeed = new Vector2(30f, 600f); // 콤보 UI가 화면 왼쪽 끝에 있어서, 왼쪽으로 튀면 화면 밖으로 나가 안 보인다
        [Tooltip("도는 속도의 최대(도/초). 요소마다 방향과 빠르기가 랜덤")]
        [Min(0f)] public float spinSpeed = 300f; // 무슨 글자인지 보이면서 도는 정도
        [Tooltip("떨어지는 가속도")]
        [Min(1f)] public float gravity = 2300f; // 뼈처럼 툭 떨어지게
        [Tooltip("바닥에 한 번 튕길 때 남는 속도 비율. 0 = 튕기지 않음")]
        [Range(0f, 1f)] public float bounce = 0.5f; // 뼈(0.55)와 비슷하게
        [Tooltip("튕기는 바닥의 높이. 화면 맨 아래에서 잰 거리")]
        [Min(0f)] public float floor = 390f; // 플레이 화면에서 갈색 땅의 윗면이 보이는 높이
    }

    /// <summary>
    /// 콤보가 끊겼을 때 통째로 튀는 요소 하나(숫자, COMBO, 게이지, 콤보 명, 버프). 물고기 뼈(BonePiece)처럼 튀어 올라 돌다가 바닥에 한 번 튕기고 화면 아래로 떨어진다.
    /// ComboBoard.Throw가 요소마다 하나씩 만든다. 없애는 것은 ComboHud가 판을 통째로 없앨 때 같이 된다.
    /// BonePiece를 그대로 쓰지 않는 이유: 그쪽은 게임 월드에서 땅을 찾아 튕기는데, UI는 월드에 있지 않아 땅에 닿을 수 없다.
    /// DOTween 대신 직접 움직이는 이유: 속도에 중력을 더해 가는 움직임은 끝나는 자리를 미리 정하는 트윈보다 이쪽이 간단하고, DOTween이 없는 PC에서도 튄다.
    /// </summary>
    public class ComboPiece : MonoBehaviour
    {
        private const float MaxStep = 0.05f; // 한 프레임에 계산할 가장 긴 시간(초). 화면이 잠깐 멈췄을 때 요소가 순간이동하지 않게

        private Vector2 velocity; // 지금 속도(초당 거리)
        private float spin; // 도는 속도(도/초)
        private float gravity; // 떨어지는 가속도
        private float bounce; // 튕길 때 남는 속도 비율
        private float floorY; // 튕기는 높이(판 기준)
        private bool bounced; // 바닥에 한 번 튕겼는지. 튕긴 뒤로는 바닥을 뚫고 떨어진다

        #region Launch - 요소 하나 튀기기
        /// <summary>
        /// 요소(element)의 한가운데에 빈 오브젝트를 만들어 요소를 그 안에 넣고, 랜덤한 속도로 튀기기 시작한다. ComboBoard.Throw가 요소마다 한 번 호출한다.
        /// center는 요소 기준으로 눈에 보이는 가운데, board는 옮겨 갈 판이다.
        /// 빈 오브젝트로 감싸는 이유: 글자의 기준점은 왼쪽 끝이라, 그대로 돌리면 가운데가 아니라 왼쪽 끝을 축으로 크게 휘돈다.
        /// 판 바로 아래로 옮기는 이유: 떠다니기와 커지기를 하는 오브젝트 안에 있으면 그 움직임까지 더해진다.
        /// </summary>
        public static void Launch(RectTransform element, Vector2 center, Transform board, PieceThrow settings, float floorY)
        {
            Transform holder = new GameObject("ComboPiece", typeof(RectTransform)).transform; // 요소를 감싸고 움직일 오브젝트
            holder.SetParent(board, false);
            holder.position = element.TransformPoint(center);
            element.SetParent(holder, true); // true = 화면에 보이던 자리와 크기를 그대로 둔다
            ComboPiece piece = holder.gameObject.AddComponent<ComboPiece>();
            piece.velocity = new Vector2(Random.Range(settings.sideSpeed.x, settings.sideSpeed.y), Random.Range(settings.jumpSpeed.x, settings.jumpSpeed.y));
            piece.spin = Random.Range(-settings.spinSpeed, settings.spinSpeed);
            piece.gravity = settings.gravity;
            piece.bounce = settings.bounce;
            piece.floorY = floorY;
        }
        #endregion

        #region Update - 날아가기
        /// <summary>
        /// 속도에 중력을 더해 움직이고 돌린다. 처음 바닥에 닿으면 한 번 튕긴다. Unity가 매 프레임 호출한다.
        /// unscaledDeltaTime을 쓰는 이유: 콤보 UI의 다른 움직임처럼 게임이 멈칫하는 동안에도 끊기지 않게.
        /// </summary>
        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxStep);
            velocity.y -= gravity * dt;
            Vector3 place = transform.localPosition + (Vector3)(velocity * dt); // 이번 프레임에 갈 자리
            if (!bounced && velocity.y < 0f && place.y <= floorY)
            {
                bounced = true;
                place.y = floorY;
                velocity.y *= -bounce;
            }
            transform.localPosition = place;
            transform.Rotate(0f, 0f, spin * dt);
        }
        #endregion
    }
}
