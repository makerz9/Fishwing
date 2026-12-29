using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.UI
{
    /// <summary>
    /// 콤보 UI의 움직임 모음: 둥둥 떠다니기(Float), 커졌다 작아지기(Pop), 바 떨림(StartShake), 물 사라지기(Vanish). ComboHud가 부른다.
    /// 콤보 UI에서 DOTween을 쓰는 코드는 모두 이 파일에 있다. DOTween은 저장소에 없고 PC마다 설치하므로, 설치되지 않은 PC에서도 게임이 켜지게 #if DOTWEEN으로 감쌌다.
    /// DOTWEEN은 DOTween을 설치하고 Setup을 누르면 저절로 생기는 표시다. 없으면 콤보 UI는 떠다니거나 커지거나 떨리지 않는다.
    /// SetUpdate(true)를 쓰는 이유: 맞는 순간의 멈칫함(HitFeedback)이 게임 시간을 멈춰도 UI는 움직여야 끊겨 보이지 않는다.
    /// SetLink를 쓰는 이유: 씬이 바뀌어 오브젝트가 사라지면 트윈도 같이 끝나야, 없는 오브젝트를 움직이려다 오류가 나지 않는다.
    /// </summary>
    public static class ComboHudMotion
    {
#if DOTWEEN
        private const float FloatTime = 1.1f; // 한쪽 끝까지 떠가는 시간(초)
        private const int ShakeCount = 30; // 1초에 떨리는 횟수

        #region Float - 둥둥 떠다니기
        /// <summary>
        /// node를 위아래, 좌우로 움직이고 기울이기를 끝없이 되풀이한다. ComboHud가 판을 만들 때 한 번 호출한다.
        /// 세 움직임의 시간을 다르게 하는 이유: 같으면 정해진 길을 왕복하는 기계처럼 보이고, 어긋나야 물에 뜬 것처럼 보인다.
        /// </summary>
        public static void Float(Transform node, float distance, float angle)
        {
            node.localRotation = Quaternion.Euler(0f, 0f, -angle); // 한쪽으로 기운 데서 시작해야 양쪽으로 똑같이 흔들린다
            Loop(node.DOLocalMoveY(distance, FloatTime), node);
            Loop(node.DOLocalMoveX(distance * 0.6f, FloatTime * 1.6f), node);
            Loop(node.DOLocalRotate(new Vector3(0f, 0f, angle), FloatTime * 1.3f), node);
        }

        /// <summary>
        /// 트윈이 갔다가 돌아오기(Yoyo)를 끝없이 되풀이하게 한다. Float의 세 움직임이 같이 쓴다.
        /// </summary>
        private static void Loop(Tween tween, Transform node) =>
            tween.SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(node.gameObject);
        #endregion

        #region Pop - 커졌다 작아지기
        /// <summary>
        /// node를 scale배로 확 키웠다가 원래 크기로 되돌린다. 콤보가 올라 버프가 갱신될 때마다 ComboHud가 호출한다.
        /// 앞의 것을 지우고(DOKill) 크기를 1로 되돌린 뒤 시작하는 이유: 빠르게 이어 치면 덜 줄어든 크기에서 또 커져 점점 부풀어 오른다.
        /// </summary>
        public static void Pop(Transform node, float scale, float time)
        {
            node.DOKill();
            node.localScale = Vector3.one;
            DOTween.Sequence()
                .Append(node.DOScale(scale, time * 0.3f).SetEase(Ease.OutQuad)) // 커질 때는 빠르게
                .Append(node.DOScale(1f, time * 0.7f).SetEase(Ease.OutBack)) // 돌아올 때는 살짝 지나쳤다가 멈춰 통통 튄다
                .SetTarget(node).SetUpdate(true).SetLink(node.gameObject); // SetTarget이 있어야 다음 DOKill이 이 묶음을 찾는다
        }
        #endregion

        #region StartShake / StopShake - 바 떨림
        /// <summary>
        /// node를 제자리에서 계속 떨게 한다. 남은 시간이 절반 아래로 내려간 순간 ComboHud가 호출한다.
        /// fadeOut을 끄는 이유: 켜져 있으면 1초마다 떨림이 잦아들었다가 다시 세진다.
        /// </summary>
        public static void StartShake(Transform node, float distance) =>
            node.DOShakePosition(1f, distance, ShakeCount, 90f, false, false).SetLoops(-1).SetUpdate(true).SetLink(node.gameObject);

        /// <summary>
        /// 떨림을 멈추고 제자리로 되돌린다. 다시 맞혀 시간이 찼거나 콤보가 끊겼을 때 ComboHud가 호출한다.
        /// </summary>
        public static void StopShake(Transform node)
        {
            node.DOKill();
            node.localPosition = Vector3.zero;
        }
        #endregion

        #region Vanish - 물이 빨려 들어가듯 사라지기
        /// <summary>
        /// node를 time초 동안 0까지 줄인다. 콤보가 끊길 때 ComboHud.Break가 도는 물에 쓴다.
        /// InBack을 쓰는 이유: 살짝 커졌다가 확 줄어들어서, 물이 소용돌이로 빨려 들어가는 것처럼 보인다.
        /// </summary>
        public static void Vanish(Transform node, float time) =>
            node.DOScale(0f, time).SetEase(Ease.InBack).SetUpdate(true).SetLink(node.gameObject);
        #endregion
#else
        #region DOTween이 없을 때 - 움직임 없이 보여 주기
        /// <summary>
        /// DOTween이 설치되지 않은 PC에서 대신 쓰인다. 떠다니기, 커지기, 떨림이 없다. 튀기, 불꽃, 도는 물은 DOTween을 쓰지 않아 그대로 움직인다.
        /// 이유: 안내를 남겨야 UI가 왜 가만히 있는지 알 수 있다.
        /// </summary>
        public static void Float(Transform node, float distance, float angle) =>
            Debug.LogWarning("DOTween이 없어서 콤보 UI가 떠다니거나 커지지 않습니다. DOTween을 설치하고 Tools > Demigiant > DOTween Utility Panel에서 Setup을 눌러 주세요.");

        public static void Pop(Transform node, float scale, float time) { } // 커지지 않는다
        public static void StartShake(Transform node, float distance) { } // 떨리지 않는다
        public static void StopShake(Transform node) { } // 떨린 적이 없어 되돌릴 것도 없다
        public static void Vanish(Transform node, float time) => node.localScale = Vector3.zero; // 바로 사라진다
        #endregion
#endif
    }
}
