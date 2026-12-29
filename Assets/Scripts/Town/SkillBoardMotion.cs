using System;
using Fishwing.UI;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 스킬 할당 화면(SkillBoard)의 움직임 모음: 나타나기, 날아가기, 줄어들기, 튕기기, 빛나기, 물 차오르기.
    /// DOTween은 저장소에 없고 PC마다 설치하므로 #if DOTWEEN으로 감쌌다. 없으면 움직임 없이 바로 끝난 모습이 된다(ComboHudMotion과 같은 방식).
    /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰(timeScale 0) 있어서, 없으면 아무것도 움직이지 않는다.
    /// DOKill(true)를 쓰는 이유: 앞의 움직임을 끝난 모습으로 만들고 새로 시작해야, 빠르게 눌러도 크기나 자리가 어중간하게 남지 않는다.
    /// </summary>
    public static class SkillBoardMotion
    {
        #region Appear - 하나씩 나타나기
        /// <summary>
        /// node를 delay초 뒤에 0에서 원래 크기로 튀어나오게 한다. 화면이 열릴 때 SkillBoard.Show가 네모마다 호출한다.
        /// </summary>
        public static void Appear(Transform node, float delay)
        {
#if DOTWEEN
            node.DOKill(true);
            node.localScale = Vector3.zero;
            node.DOScale(1f, 0.32f).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(node.gameObject);
#endif
        }
        #endregion

        #region Fly / Shrink / Finish - 끌려가는 스킬
        /// <summary>
        /// node를 target 자리까지 time초 동안 날리고 도착하면 done을 부른다. 스킬을 칸에 놓았을 때 SkillBoard.Drop이 호출한다.
        /// </summary>
        public static void Fly(Transform node, Vector3 target, float time, Action done)
        {
#if DOTWEEN
            node.DOKill(true);
            node.DOMove(target, time).SetEase(Ease.InOutQuad).SetUpdate(true).SetLink(node.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }

        /// <summary>
        /// node를 작게 줄여 없애고 done을 부른다. 스킬을 칸 밖에 놓았을 때 SkillBoard가 호출한다.
        /// </summary>
        public static void Shrink(Transform node, Action done)
        {
#if DOTWEEN
            node.DOKill(true);
            node.DOScale(0f, 0.16f).SetEase(Ease.InBack).SetUpdate(true).SetLink(node.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }

        /// <summary>
        /// 움직이던 것을 바로 끝낸다. 끝날 때 할 일(done)도 이때 불린다. 날아가는 중에 다른 스킬을 집으면 SkillBoard가 호출한다.
        /// </summary>
        public static void Finish(Transform node)
        {
#if DOTWEEN
            node.DOKill(true);
#endif
        }
        #endregion

        #region Punch / Flash - 칸에 꽂히는 느낌
        /// <summary>
        /// node를 delay초 뒤에 살짝 커졌다 돌아오게 한다. 스킬이 칸에 꽂힐 때와 출항할 때 SkillBoard가 호출한다.
        /// </summary>
        public static void Punch(Transform node, float delay = 0f)
        {
#if DOTWEEN
            node.DOKill(true);
            node.localScale = Vector3.one;
            node.DOPunchScale(Vector3.one * 0.16f, 0.3f, 6, 0.6f).SetDelay(delay).SetUpdate(true).SetLink(node.gameObject);
#endif
        }

        /// <summary>
        /// 테두리(ring)가 delay초 뒤에 칸에서 바깥으로 퍼지며 흐려진다. Punch와 함께 호출된다.
        /// 켜는 것을 안쪽에서 하는 이유: 기다리는 동안 미리 켜져 있으면 테두리가 가만히 보인다.
        /// </summary>
        public static void Flash(HudPanel ring, float delay = 0f)
        {
#if DOTWEEN
            Transform node = ring.transform; // 크기를 바꿀 대상
            node.DOKill(true);
            DOVirtual.Float(0f, 1f, 0.4f, t =>
            {
                ring.gameObject.SetActive(true);
                node.localScale = Vector3.one * (1f + 0.4f * t);
                ring.canvasRenderer.SetAlpha(1f - t);
            }).SetDelay(delay).SetEase(Ease.OutQuad).SetTarget(node).SetUpdate(true).SetLink(ring.gameObject).OnComplete(() => ring.gameObject.SetActive(false));
#endif
        }
        #endregion

        #region Flood - 바닷물 차오르기
        /// <summary>
        /// 화면 아래에 숨은 물(water)을 delay초 뒤에 화면 전체로 끌어올리고, 다 덮으면 done을 부른다. 출항할 때 SkillBoard.Depart가 호출한다.
        /// 다 덮은 뒤에 씬을 바꾸는 이유: 씬을 읽는 동안 화면이 잠깐 멈추는데, 덮여 있으면 끊긴 것이 보이지 않는다.
        /// </summary>
        public static void Flood(RectTransform water, float delay, Action done)
        {
#if DOTWEEN
            water.DOKill();
            water.DOAnchorPosY(0f, 0.5f).SetDelay(delay).SetEase(Ease.InOutQuad).SetUpdate(true).SetLink(water.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }
        #endregion
    }
}
