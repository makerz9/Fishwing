namespace Fishwing.Character
{
    /// <summary>
    /// 부부. 피지컬 좋은 스트리머.
    /// 이동, 휘두르기, 체력은 PlayerCharacter가 하고, 스탯은 표의 1002번(PlayerStats 칸)에서 읽는다.
    /// 부부만의 능력이 정해지면 여기에 만든다.
    /// </summary>
    public class Bubu : PlayerCharacter
    {
        protected override int DataId => 1002; // 표에서 부부의 번호
        public override string DisplayName => "부부"; // 표의 name은 영어라 한글 이름을 따로 둔다
    }
}
