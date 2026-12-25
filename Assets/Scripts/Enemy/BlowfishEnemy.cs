using UnityEngine;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 괴물고기 복어(표 3004번). 움직임은 부모 LeapingFishEnemy(물속 배회, 튀어 올라 덮치기)를 그대로 쓴다.
    /// 여기에는 복어만의 번호와 이름, 무기로 들었을 때 부푸는 그림을 둔다. 체력과 공격력은 표의 데이터에서, 크기와 속도는 프리팹(Assets/Prefabs/Enemies/Blowfish)에서 정한다.
    /// 새 복어는 SpawnManager가 만든다.
    /// </summary>
    public class BlowfishEnemy : LeapingFishEnemy
    {
        #region 번호와 이름
        /// <summary>
        /// EnemyBase가 알맞은 데이터를 넣었는지 확인할 때 DataId를, 낚시 화면이 이름을 보여 줄 때 DisplayName을 읽는다.
        /// 이유: 프리팹 칸이 아니라 코드에 적어야 다른 물고기의 데이터를 잘못 넣었을 때 알아챌 수 있다.
        /// </summary>
        protected override int DataId => 3004; // 표에서 복어의 번호
        public override string DisplayName => "복어"; // 표의 name은 영어라 한글 이름을 따로 둔다
        #endregion

        [Header("부푸는 그림")]
        [Tooltip("홀쭉한 것부터 가장 부푼 것까지 순서대로 넣는다. 비우면 그림은 그대로이고 크기만 커진다")]
        [SerializeField] private Sprite[] swellFrames = new Sprite[0]; // blowfish 그림에 단계별로 10장이 잘라져 있다

        #region SwellFrame - 부푼 단계의 그림
        /// <summary>
        /// 부푼 정도(0~1)를 그림 번호로 바꿔 돌려준다. EnemyBase.SetSwell이 단계가 바뀔 때 호출한다.
        /// 이유: 단계(11가지)와 그림(10장)의 수가 달라도 비율로 고르면 처음과 끝이 맞는다.
        /// </summary>
        protected override Sprite SwellFrame(float amount)
            => swellFrames.Length > 0 ? swellFrames[Mathf.RoundToInt(amount * (swellFrames.Length - 1))] : null;
        #endregion
    }
}
