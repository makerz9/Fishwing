using System;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace Fishwing.Town
{
    /// <summary>
    /// 서점(BookShop)에서 책을 살 때의 움직임 모음: 책 꺼내기, 골드 줄어들기, 골드가 모자랄 때 흔들기. 골드 줄어들기와 흔들기는 상점(PassiveShop)도 쓴다.
    /// DOTween은 저장소에 없고 PC마다 설치하므로 #if DOTWEEN으로 감쌌다. 없으면 움직임 없이 바로 끝난 모습이 된다(SkillBoardMotion과 같은 방식).
    /// SetUpdate(true)를 쓰는 이유: 창이 열린 동안 게임 시간이 멈춰(timeScale 0) 있어서, 없으면 아무것도 움직이지 않는다.
    /// </summary>
    public static class BookShopMotion
    {
        private const float ClearHeight = 42f; // 책 아래쪽이 턱 위로 다 나오는 높이(책장 그림의 픽셀). 더 높이면 아래 칸 책이 위 칸의 턱에 가려진다
        private const float ClearTime = 0.15f; // 턱 위로 올라오는 시간(초)
        private const float BigScale = 1.5f; // 가운데에서 보여 줄 때의 배율
        private const float LeaveTime = 0.3f; // 작아지며 사라지는 시간(초)
        private const float LeaveDrop = 160f; // 사라지면서 내려가는 거리. 플레이어 품으로 들어가는 느낌
        private const float CountTime = 0.5f; // 골드가 줄어드는 시간(초)
        private const float ShakeTime = 0.35f; // 흔들리는 시간(초)

        #region TakeOut - 산 책 꺼내기
        /// <summary>
        /// 책(cover)을 턱 위로 뽑고, 책장 가운데로 크게 가져와 보여 준 뒤, 작아지며 사라지게 한다. 끝나면 done을 부른다. BookShop.Buy가 호출한다.
        /// home은 꽂혀 있던 자리, pullTime은 가운데로 오는 시간, showTime은 가운데에 머무는 시간이다.
        /// 턱 위로 뽑은 다음에 맨 앞에 그리는(SetAsLastSibling) 이유: 꽂힌 채로 앞에 그리면 턱에 가려져 있던 책 아래쪽이 갑자기 튀어나와 보인다.
        /// SetTarget을 쓰는 이유: 여러 움직임을 묶은 Sequence는 주인이 없어서, 정해 주지 않으면 Finish(DOKill)로 멈출 수 없다.
        /// </summary>
        public static void TakeOut(RectTransform cover, Vector2 home, float pullTime, float showTime, Action done)
        {
#if DOTWEEN
            cover.DOKill(true);
            Vector2 center = new Vector2(0f, 40f); // 보여 줄 자리(책장 가운데 기준)
            DOTween.Sequence()
                .Append(cover.DOAnchorPosY(home.y + ClearHeight, ClearTime))
                .AppendCallback(cover.SetAsLastSibling)
                .Append(cover.DOAnchorPos(center, pullTime).SetEase(Ease.InOutQuad))
                .Join(cover.DOScale(BigScale, pullTime).SetEase(Ease.OutBack))
                .AppendInterval(showTime)
                .Append(cover.DOAnchorPosY(center.y - LeaveDrop, LeaveTime).SetEase(Ease.InCubic))
                .Join(cover.DOScale(0f, LeaveTime).SetEase(Ease.InCubic))
                .SetTarget(cover).SetUpdate(true).SetLink(cover.gameObject).OnComplete(() => done());
#else
            done();
#endif
        }
        #endregion

        #region Finish - 바로 끝내기
        /// <summary>
        /// 책이나 가격표(node)의 움직임을 바로 끝낸다. 끝날 때 할 일(done)도 이때 불린다. 연출 중에 창을 닫았다가 다시 열 때(OnOpened)와 연달아 흔들 때(Buy) BookShop이 호출한다.
        /// </summary>
        public static void Finish(RectTransform node)
        {
#if DOTWEEN
            node.DOKill(true);
#endif
        }
        #endregion

        #region CountGold - 골드 줄어들기
        /// <summary>
        /// 골드 글자를 from에서 to까지 세며 바꾼다. BookShop.Buy가 호출한다.
        /// 보여 주는 숫자만 천천히 바뀐다. 실제 골드는 Wallet.TrySpend에서 이미 줄었으므로, 도중에 창을 닫아도 값이 틀어지지 않는다.
        /// </summary>
        public static void CountGold(Text label, int from, int to)
        {
#if DOTWEEN
            label.rectTransform.DOKill();
            label.text = BookShop.GoldText(from);
            DOVirtual.Float(from, to, CountTime, value => label.text = BookShop.GoldText(Mathf.RoundToInt(value)))
                .SetEase(Ease.OutQuad).SetTarget(label.rectTransform).SetUpdate(true).SetLink(label.gameObject);
#endif
        }
        #endregion

        #region Shake - 좌우로 흔들기
        /// <summary>
        /// node를 좌우로 흔들고 제자리에 멈추면 done을 부른다. 골드가 모자랄 때 BookShop.Buy가 책과 가격표에 호출한다.
        /// DOKill(true)로 앞의 흔들림을 끝내고 시작하는 이유: 버튼을 빠르게 여러 번 누르면 비뚤어진 자리를 제자리로 알고 흔들어서 책이 조금씩 밀린다.
        /// </summary>
        public static void Shake(RectTransform node, Action done = null)
        {
#if DOTWEEN
            node.DOKill(true);
            node.DOPunchAnchorPos(new Vector2(14f, 0f), ShakeTime, 14, 0.5f).SetUpdate(true).SetLink(node.gameObject).OnComplete(() => done?.Invoke());
#else
            done?.Invoke();
#endif
        }
        #endregion
    }
}
