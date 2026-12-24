namespace Fishwing.Character
{
    /// <summary>
    /// F 키로 상호작용할 수 있는 대상. 플레이어가 아니라 상대(마을 사람, 상점, 상자)에 붙인다.
    /// PlayerCharacter가 가까운 것을 찾아 Interact를 부른다. 이유: 대상의 종류가 늘어도 플레이어 코드는 그대로다.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>지금 상호작용할 수 있는지. 이미 연 상자처럼 끝난 것은 false</summary>
        bool CanInteract { get; }

        /// <summary>상호작용한다. player는 말을 건 캐릭터라서, 피아에게만 다른 대사를 하는 것도 할 수 있다</summary>
        void Interact(PlayerCharacter player);
    }
}
