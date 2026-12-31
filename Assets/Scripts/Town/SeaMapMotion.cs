using System;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 해 지도(SeaMap)의 움직임 모음: 구름을 뚫는 줌아웃과 줌인, 배가 해역까지 가기.
    /// DOTween이 없는 PC에서는 움직임 없이 바로 끝난 모습이 된다(SkillBoardMotion과 같은 방식).
    /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰 있어서, 없으면 아무것도 움직이지 않는다.
    /// </summary>
    public static class SeaMapMotion
    {
        private const float ZoomTime = 1.8f; // 줌아웃과 줌인에 걸리는 시간(초). 이 중 약 0.6초는 구름만 보인다
        private const float SailTime = 1.4f; // 배가 마을에서 해역까지 가는 시간(초)
        private const float Near = 3f; // 구름을 막 벗어났을 때 지도의 배율. 카메라가 마을 가까이에 있어서 마을이 크게 보인다
        private const float Far = 0.5f; // 구름에 가려질 때까지 출항 준비 화면이 작아지는 배율
        private const float Swap = 0.45f; // 두 화면이 바뀌는 때(0~1). SeaClouds가 화면을 다 덮는 동안(0.2~0.7)이어야 한다
        private const float LeaveEnd = 0.25f; // 출항 준비 화면이 다 멀어지는 때. 구름이 다 덮을 즈음이다
        private const float ArriveStart = 0.6f; // 지도가 줄어들기 시작하는 때. 구름이 걷히기 조금 전이라야 드러날 때 이미 움직이고 있다

        #region Zoom - 구름을 뚫는 줌아웃과 줌인
        /// <summary>
        /// outward면 출항 준비(ready)에서 구름(clouds)을 뚫고 올라가 지도(map)를 보여 주고, 아니면 그대로 거꾸로 내려온다. StageSelect가 "지도 보기"와 "마을로 돌아가기"에서 호출한다.
        /// 세 가지를 한 숫자(t)로 같이 움직이는 이유: 따로 움직이면 구름이 가리기 전에 화면이 바뀌는 순간이 생긴다. 거꾸로 돌리기도 쉽다.
        /// </summary>
        public static void Zoom(CanvasGroup ready, SeaMap map, SeaClouds clouds, bool outward, Action done)
        {
#if DOTWEEN
            float start = outward ? 0f : 1f; // 0 = 출항 준비, 1 = 지도 전체
            Apply(ready, map, clouds, start);
            DOTween.Kill(map.gameObject);
            DOVirtual.Float(start, 1f - start, ZoomTime, t => Apply(ready, map, clouds, t)).SetEase(Ease.InOutSine).SetTarget(map.gameObject).SetUpdate(true).SetLink(map.gameObject).OnComplete(() => done());
#else
            Apply(ready, map, clouds, outward ? 1f : 0f);
            done();
#endif
        }

        /// <summary>
        /// 줌의 중간 모습 하나를 만든다. t가 0이면 출항 준비만, 1이면 지도만 보인다. Zoom이 매 프레임, StageSelect가 창을 열 때 호출한다.
        /// 두 화면을 겹쳐 흐리게 바꾸지 않고 Swap에서 한 번에 바꾸는 이유: 그때는 구름이 화면을 다 덮어서 바뀌는 것이 보이지 않는다. 겹치면 유리창 두 장처럼 어색하다.
        /// 지도 배율을 Pow로 바꾸는 이유: 매 순간 같은 비율로 줄여야 카메라가 멀어지는 느낌이 난다. 똑같은 크기씩 줄이면 끝에서 갑자기 빨라 보인다.
        /// </summary>
        public static void Apply(CanvasGroup ready, SeaMap map, SeaClouds clouds, float t)
        {
            float leave = Mathf.Clamp01(t / LeaveEnd); // 출항 준비에서 멀어진 정도
            float arrive = Mathf.Clamp01((t - ArriveStart) / (1f - ArriveStart)); // 지도에 다가온 정도
            ready.alpha = t < Swap ? 1f - Mathf.Clamp01(leave * 1.6f - 0.3f) : 0f;
            ready.transform.localScale = Vector3.one * Mathf.Pow(Far, leave);
            map.Group.alpha = t < Swap ? 0f : 1f;
            map.SetZoom(Mathf.Pow(Near, 1f - arrive));
            clouds.Apply(t);
        }
        #endregion

        #region Sail - 배 보내기
        /// <summary>
        /// 0에서 1까지 천천히 빨라졌다 느려지는 숫자를 move에 넘기고, 다 가면 done을 부른다. 출항을 누르면 SeaMap이 호출한다.
        /// 배를 직접 옮기지 않고 숫자만 넘기는 이유: 배는 섬을 돌아가는 곡선으로 가야 해서, 자리는 SeaWorld.MoveBoat가 계산한다.
        /// </summary>
        public static void Sail(GameObject owner, Action<float> move, Action done)
        {
            move(0f);
#if DOTWEEN
            DOVirtual.Float(0f, 1f, SailTime, t => move(t)).SetEase(Ease.InOutQuad).SetUpdate(true).SetLink(owner).OnComplete(() => done());
#else
            move(1f);
            done();
#endif
        }
        #endregion
    }
}
