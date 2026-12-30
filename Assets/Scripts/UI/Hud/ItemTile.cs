using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fishwing.UI
{
    /// <summary>
    /// 아이템 화면(ItemBoard)의 네모 하나. 마우스를 올리고, 떼고, 누른 것을 알아채 ItemBoard에 알려 준다. 무엇을 보여 줄지는 ItemBoard가 정한다.
    /// Button을 쓰지 않는 이유: Button은 누른 것만 알려 주고 마우스를 올리면 어두워져서, 커지기만 하는 스킬 네모(SkillTile)와 조작감이 달라진다.
    /// </summary>
    public class ItemTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private Action entered, exited, clicked; // 마우스를 올렸을 때, 뗐을 때, 눌렀을 때 부를 함수. ItemBoard가 넘긴다

        #region SetUp - 알림을 받을 함수 정하기
        /// <summary>
        /// 마우스 알림마다 부를 함수를 받는다. ItemBoard.NewTile이 만들 때 한 번 호출한다.
        /// </summary>
        public void SetUp(Action onEnter, Action onExit, Action onClick)
        {
            entered = onEnter;
            exited = onExit;
            clicked = onClick;
        }
        #endregion

        #region OnPointerEnter / OnPointerExit / OnPointerClick - 마우스 알림
        /// <summary>마우스가 올라왔다고 알린다. EventSystem이 호출한다</summary>
        public void OnPointerEnter(PointerEventData e) => entered();

        /// <summary>마우스가 떠났다고 알린다. EventSystem이 호출한다</summary>
        public void OnPointerExit(PointerEventData e) => exited();

        /// <summary>왼쪽 버튼으로 눌렀다고 알린다. EventSystem이 호출한다</summary>
        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) clicked();
        }
        #endregion
    }
}
