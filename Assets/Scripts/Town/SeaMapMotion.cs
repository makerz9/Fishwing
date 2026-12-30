using System;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 해 지도(SeaMap)의 움직임 모음: 줌아웃과 줌인, 배가 해역까지 가기.
    /// DOTween이 없는 PC에서는 움직임 없이 바로 끝난 모습이 된다(SkillBoardMotion과 같은 방식).
    /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰 있어서, 없으면 아무것도 움직이지 않는다.
    /// </summary>
    public static class SeaMapMotion
    {
        private const float ZoomTime = 0.75f; // 줌아웃과 줌인에 걸리는 시간(초)
        private const float SailTime = 0.9f; // 배가 마을에서 해역까지 가는 시간(초)
        private const float Near = 5f; // 줌인된 지도의 배율. 가운데 마을 그림이 화면을 거의 채우는 크기
        private const float Far = 0.55f; // 줌아웃할 때 출항 준비 화면이 작아지는 끝 배율

        #region Zoom - 줌아웃과 줌인
        /// <summary>
        /// outward면 준비 화면(ready)이 멀어지며 사라지고 지도(map)가 마을만 보이는 크기에서 전체로 펼쳐진다. 아니면 거꾸로 한다. StageSelect가 "지도 보기"와 "마을로 돌아가기"에서 호출한다.
        /// 두 화면을 한 숫자(t)로 같이 움직이는 이유: 따로 움직이면 둘 다 안 보이거나 겹쳐 보이는 순간이 생긴다.
        /// 배율을 Pow로 바꾸는 이유: 5배에서 1배로 똑같이 줄이면 끝에서 갑자기 빨라 보인다. 매 순간 같은 비율로 줄여야 카메라가 멀어지는 느낌이 난다.
        /// </summary>
        public static void Zoom(CanvasGroup ready, CanvasGroup map, bool outward, Action done)
        {
#if DOTWEEN
            float start = outward ? 0f : 1f; // 0 = 준비 화면, 1 = 지도 전체
            Apply(ready, map, start);
            DOTween.Kill(map.gameObject);
            DOVirtual.Float(start, 1f - start, ZoomTime, t => Apply(ready, map, t)).SetEase(Ease.InOutQuad).SetTarget(map.gameObject).SetUpdate(true).SetLink(map.gameObject).OnComplete(() => done());
#else
            Apply(ready, map, outward ? 1f : 0f);
            done();
#endif
        }

        /// <summary>
        /// 줌의 중간 모습 하나를 만든다. t가 0이면 준비 화면만, 1이면 지도만 보인다. Zoom이 매 프레임, StageSelect가 창을 열 때 호출한다.
        /// 지도를 앞 절반에서 다 나타나게 하는 이유: 늦게 나타나면 줄어드는 모습이 흐릿해서 줌아웃으로 보이지 않는다.
        /// </summary>
        public static void Apply(CanvasGroup ready, CanvasGroup map, float t)
        {
            ready.alpha = 1f - Mathf.Clamp01(t * 2.5f);
            ready.transform.localScale = Vector3.one * Mathf.Lerp(1f, Far, t);
            map.alpha = Mathf.Clamp01(t * 2.5f);
            map.transform.localScale = Vector3.one * Mathf.Pow(Near, 1f - t);
        }
        #endregion

        #region Sail - 배 보내기
        /// <summary>
        /// 배(boat)를 from에서 to까지 보내고 도착하면 done을 부른다. 출항을 누르면 SeaMap이 호출한다.
        /// </summary>
        public static void Sail(RectTransform boat, Vector2 from, Vector2 to, Action done)
        {
            boat.anchoredPosition = from;
#if DOTWEEN
            boat.DOKill();
            boat.DOAnchorPos(to, SailTime).SetEase(Ease.InOutQuad).SetUpdate(true).SetLink(boat.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }
        #endregion
    }
}
