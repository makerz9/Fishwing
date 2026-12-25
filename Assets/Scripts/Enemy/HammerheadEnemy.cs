namespace Fishwing.Enemy
{
    /// <summary>
    /// 괴물고기 귀상어(표 3005번). 움직임은 부모 LeapingFishEnemy(물속 배회, 튀어 올라 덮치기)를 그대로 쓴다.
    /// 여기에는 귀상어만의 번호와 이름만 둔다. 체력과 공격력은 표의 데이터에서, 크기와 속도는 프리팹(Assets/Prefabs/Enemies/Hammerhead)에서 정한다.
    /// 새 귀상어는 SpawnManager가 만든다.
    /// </summary>
    public class HammerheadEnemy : LeapingFishEnemy
    {
        #region 번호와 이름
        /// <summary>
        /// EnemyBase가 알맞은 데이터를 넣었는지 확인할 때 DataId를, 낚시 화면이 이름을 보여 줄 때 DisplayName을 읽는다.
        /// 이유: 프리팹 칸이 아니라 코드에 적어야 다른 물고기의 데이터를 잘못 넣었을 때 알아챌 수 있다.
        /// </summary>
        protected override int DataId => 3005; // 표에서 귀상어의 번호
        public override string DisplayName => "귀상어"; // 표의 name은 영어라 한글 이름을 따로 둔다
        #endregion
    }
}
