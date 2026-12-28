using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Fishwing.Enemy
{
    /// <summary>
    /// 물고기가 적으로서 쓰러지거나 무기로 쓰다 부서질 때 뼈 조각을 흩뿌린다. 조각들은 물고기가 있던 자리에 머리부터 꼬리 순서로 놓였다가, 저마다 랜덤 방향으로 튀며 위로 솟구친다.
    /// - 어떤 조각을 남길지: 물고기 프리팹(EnemyBase)의 Bone Pieces 칸. 물고기마다 다르다. 조각마다 다른 크기는 그 아래 Bone Piece Sizes.
    /// - 어떻게 튈지: 여기 값. 물고기 프리팹의 Bone Scatter를 펼치면 나온다. 프리팹 7개를 함께 선택하고 바꾸면 한꺼번에 바뀐다.
    /// - 튄 뒤의 움직임(떨어지기, 땅에 한 번 튕기기, 아래로 빠지기): BonePiece.
    /// 순서: EnemyBase.DropBones > Scatter > 조각마다 BonePiece.Launch.
    /// </summary>
    [Serializable]
    public class BoneScatter
    {
        [Tooltip("모든 조각에 똑같이 곱하는 크기 배율. 조각 하나만 바꾸려면 위의 Bone Piece Sizes를 쓴다. 1이면 조각을 이어 놓은 길이가 물고기 몸길이와 같다")]
        [SerializeField, Min(0.1f)] private float sizeScale = 1f; // 그림의 픽셀 크기가 아니라 물고기 크기에 맞춘다
        [Tooltip("좌우로 튀는 가장 빠른 속도(유닛/초). 조각마다 왼쪽 끝 값과 오른쪽 끝 값 사이에서 랜덤")]
        [SerializeField, Min(0f)] private float sideSpeed = 3f; // 흩어지되 쓰러진 자리 근처에서 튀게
        [Tooltip("위로 점프하는 속도(유닛/초). 조각마다 x와 y 사이에서 랜덤. 중력 25에서 9는 1.6유닛, 12는 2.9유닛 높이")]
        [SerializeField] private Vector2 jumpSpeed = new Vector2(9f, 12f); // 플레이어 키(1.4)보다 높이 솟게. 모두 같으면 한 덩어리처럼 보여 범위로 둔다
        [Tooltip("도는 속도의 최대(도/초). 조각마다 도는 방향과 빠르기가 랜덤")]
        [SerializeField, Min(0f)] private float spinSpeed = 360f; // 땅에 닿을 때까지 한 바퀴쯤 돈다
        [Tooltip("떨어지는 가속도(유닛/초²)")]
        [SerializeField, Min(0.1f)] private float gravity = 25f; // 점프가 둥둥 뜨지 않게
        [Tooltip("땅에 한 번 튕길 때 남는 속도 비율. 0 = 튕기지 않고 바로 빠짐, 1 = 떨어진 속도 그대로 튕김")]
        [SerializeField, Range(0f, 1f)] private float bounce = 0.55f; // 튕긴 것이 눈에 보이되 처음 점프보다는 낮게

        #region Scatter - 조각 흩뿌리기
        /// <summary>
        /// pieces의 그림마다 조각을 하나씩 만들어 물고기가 있던 자리에 늘어놓고 튀어 오르게 한다. EnemyBase.DropBones가 물고기가 쓰러지거나 부서지는 순간 한 번 호출한다.
        /// 조각을 하나라도 만들었으면 true를 돌려준다. EnemyBase가 이것을 보고 물고기 그림을 숨길지 정한다.
        /// sizes는 조각마다 곱할 크기 배율로, pieces와 순서가 같다. 칸이 모자라면 1로 본다. center는 몸 가운데, headDirection은 머리 쪽 방향, length는 몸길이, material은 물고기 그림의 재질이다(씬 조명을 똑같이 받게).
        /// 크기를 몸길이에 맞추는 이유: 뼈 그림은 물고기 그림과 픽셀 크기가 달라서, 그대로 쓰면 고등어보다 큰 머리뼈가 나온다. 먼저 모든 조각을 같은 배율로 줄인 뒤 sizes를 곱하므로, 한 조각을 키워도 다른 조각의 크기는 변하지 않는다.
        /// </summary>
        public bool Scatter(IReadOnlyList<Sprite> pieces, IReadOnlyList<float> sizes, Vector2 center, Vector2 headDirection, float length, Material material)
        {
            float total = 0f; // 조각을 한 줄로 이었을 때의 길이(그림 크기 그대로)
            float sizedTotal = 0f; // 조각마다 크기 배율까지 곱해서 이은 길이
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i] == null) continue; // 비워 둔 칸
                total += pieces[i].bounds.size.x;
                sizedTotal += pieces[i].bounds.size.x * SizeOf(sizes, i);
            }
            if (total <= 0f) return false; // 조각을 지정하지 않은 물고기는 아무것도 남기지 않는다

            float scale = length * sizeScale / total; // 모든 조각에 곱할 배율
            float along = sizedTotal * scale * 0.5f; // 다음 조각이 시작할 자리. 몸 가운데에서 머리 쪽으로 잰 거리
            float angle = Mathf.Atan2(-headDirection.y, -headDirection.x) * Mathf.Rad2Deg; // 뼈 그림은 왼쪽이 머리라서 반대 방향을 구한다
            for (int i = 0; i < pieces.Count; i++)
            {
                Sprite piece = pieces[i]; // 이번 조각의 그림
                if (piece == null) continue; // 비워 둔 칸
                float pieceScale = scale * SizeOf(sizes, i); // 이 조각만의 배율
                float half = piece.bounds.size.x * pieceScale * 0.5f; // 이 조각 길이의 절반
                Vector2 position = center + headDirection * (along - half);
                along -= half * 2f;

                var velocity = new Vector2(Random.Range(-sideSpeed, sideSpeed), Random.Range(jumpSpeed.x, jumpSpeed.y)); // 옆은 랜덤, 위는 늘 +
                var bone = new GameObject("BonePiece").AddComponent<BonePiece>();
                bone.Launch(piece, material, position, angle, pieceScale, headDirection.x > 0f, velocity, Random.Range(-spinSpeed, spinSpeed), gravity, bounce);
            }
            return true;
        }
        #endregion

        #region SizeOf - 조각의 크기 배율
        /// <summary>
        /// index번 조각의 크기 배율을 돌려준다. Scatter가 조각마다 호출한다.
        /// 칸이 없으면 1을 돌려주는 이유: 크기 칸이 생기기 전에 저장한 프리팹에는 값이 없는데, 그때도 원래 크기로 나와야 한다.
        /// </summary>
        private static float SizeOf(IReadOnlyList<float> sizes, int index) => index < sizes.Count ? sizes[index] : 1f;
        #endregion
    }
}
