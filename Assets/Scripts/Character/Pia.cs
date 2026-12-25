namespace Fishwing.Character
{
    /// <summary>
    /// 피아. 전직 펜싱선수.
    /// 이동, 휘두르기, 체력은 PlayerCharacter가 하고, 스탯은 표의 1000번(PlayerStats 칸)에서 읽는다.
    /// 피아만의 능력이 정해지면 여기에 만든다.
    /// </summary>
    public class Pia : PlayerCharacter
    {
        protected override int DataId => 1000; // 표에서 피아의 번호
        public override string DisplayName => "피아"; // 표의 name은 영어라 한글 이름을 따로 둔다
    }
}
