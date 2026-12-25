namespace Fishwing.Character
{
    /// <summary>
    /// 원양. 전투 어부.
    /// 이동, 휘두르기, 체력은 PlayerCharacter가 하고, 스탯은 표의 1001번(PlayerStats 칸)에서 읽는다.
    /// 원양만의 능력이 정해지면 여기에 만든다.
    /// </summary>
    public class Wonyang : PlayerCharacter
    {
        protected override int DataId => 1001; // 표에서 원양의 번호
        public override string DisplayName => "원양"; // 표의 name은 영어라 한글 이름을 따로 둔다
    }
}
