using Fishwing.Weapon;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Fishwing.Town
{
    /// <summary>
    /// 스킬 할당 화면(SkillBoard)의 네모 하나. 스킬 목록의 네모와 전투 키 칸에 모두 붙는다. 마우스를 올리고, 누르고, 끌고, 놓는 것을 알아채 SkillBoard에 알려 준다.
    /// 무엇을 어디에 넣을지는 SkillBoard가 정하고, 여기서는 판단하지 않는다.
    /// 이유: 끌기 알림은 마우스 아래의 오브젝트에게만 오기 때문에, 네모마다 받는 쪽이 하나씩 있어야 한다.
    /// </summary>
    public class SkillTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        private SkillBoard board; // 알림을 받는 화면
        private MaceSkill listed; // 목록의 네모일 때의 스킬. 전투 칸이면 null

        public int Slot { get; private set; } // 전투 칸 번호. 목록의 네모는 -1
        public MaceSkill Skill => Slot < 0 ? listed : SkillLoadout.SkillAt(Slot); // 지금 담긴 스킬. 칸의 내용은 계속 바뀌어서 그때그때 읽는다

        #region SetUp - 무엇인지 정하기
        /// <summary>
        /// 목록의 네모면 스킬을, 전투 칸이면 번호를 받는다. SkillBoard가 만들 때 한 번 호출한다.
        /// </summary>
        public void SetUp(SkillBoard owner, MaceSkill skill, int slot)
        {
            board = owner;
            listed = skill;
            Slot = slot;
        }
        #endregion

        #region OnPointerEnter / OnPointerExit - 마우스를 올리고 뗄 때
        /// <summary>
        /// 이 네모를 키우고 설명을 띄우게 한다. EventSystem이 호출한다. 끄는 중에도 불려서, 놓을 칸이 커진다.
        /// </summary>
        public void OnPointerEnter(PointerEventData e) => board.Hover(this);

        /// <summary>마우스가 떠났다고 알린다. 네모가 원래 크기로 돌아간다. EventSystem이 호출한다</summary>
        public void OnPointerExit(PointerEventData e) => board.Unhover(this);
        #endregion

        #region OnPointerClick - 눌렀을 때
        /// <summary>
        /// 이 네모의 스킬을 골랐다고 알린다. EventSystem이 호출한다. 끌기로 이어지면 불리지 않고, 그때는 SkillBoard.StartDrag가 고른다.
        /// </summary>
        public void OnPointerClick(PointerEventData e)
        {
            if (IsLeft(e)) board.Select(this);
        }
        #endregion

        #region OnBeginDrag / OnDrag / OnEndDrag - 끌기
        /// <summary>
        /// 끌기 시작했다고 알린다. EventSystem이 호출한다. 세 함수 모두 왼쪽 버튼만 본다.
        /// 이유: 마우스 버튼마다 끌기 알림이 따로 와서, 왼쪽으로 끄는 중에 오른쪽을 눌렀다 떼면 들고 있던 스킬을 놓쳐 버린다.
        /// </summary>
        public void OnBeginDrag(PointerEventData e)
        {
            if (IsLeft(e)) board.StartDrag(this, e.position);
        }

        /// <summary>끄는 동안 마우스 위치를 알린다. EventSystem이 움직일 때마다 호출한다</summary>
        public void OnDrag(PointerEventData e)
        {
            if (IsLeft(e)) board.Drag(e.position);
        }

        /// <summary>
        /// 손을 뗐다고 알린다. 전투 칸 위에서 뗐으면 그 칸의 OnDrop이 먼저 불린 뒤에 온다. EventSystem이 호출한다.
        /// </summary>
        public void OnEndDrag(PointerEventData e)
        {
            if (IsLeft(e)) board.EndDrag();
        }

        /// <summary>왼쪽 버튼의 알림인지. 누르기, 끌기, 놓기 함수가 모두 확인한다</summary>
        private static bool IsLeft(PointerEventData e) => e.button == PointerEventData.InputButton.Left;
        #endregion

        #region OnDrop - 이 위에 놓았을 때
        /// <summary>
        /// 끌고 온 스킬이 이 칸 위에 놓였다고 알린다. 목록의 네모 위에 놓은 것은 무시한다. EventSystem이 놓인 자리의 오브젝트에 호출한다.
        /// </summary>
        public void OnDrop(PointerEventData e)
        {
            if (IsLeft(e) && Slot >= 0) board.Drop(Slot);
        }
        #endregion
    }
}
