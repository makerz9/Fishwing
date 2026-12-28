using System.Collections.Generic;
using Fishwing.Data;
using UnityEngine;

namespace Fishwing.Combat
{
    /// <summary>
    /// 찌로 낚을 수 있는 대상. 적(EnemyBase)이 붙인다.
    /// FishingCatch는 이것만 보고 낚으므로 낚을 수 있는 몬스터가 늘어도 낚는 쪽 코드는 그대로다.
    /// 순서: Hook(멈춤) > 힘겨루기 동안 매 프레임 Struggle > 실패면 Escape(하던 대로), 성공이면 BecomeWeapon(찌에 붙음).
    /// </summary>
    public interface IFishable
    {
        /// <summary>지금 낚일 수 있는지. 죽는 중이거나 이미 낚였으면 false</summary>
        bool CanBeHooked { get; }

        /// <summary>A/D 연타와 스페이스바 연타 QTE에서 게이지가 줄어드는 빠르기 배율(1 = 기본). 센 물고기일수록 크다</summary>
        float FightStrength { get; }

        /// <summary>화면에 보여 줄 이름</summary>
        string DisplayName { get; }

        /// <summary>무기로 들고 휘두르거나 스킬을 쓸 때 플레이어 바깥쪽을 보는지. 칼 계열(Blade)은 true, 아니면 늘 찌가 보는 방향을 따른다</summary>
        bool PointsOutward { get; }

        /// <summary>찌에 붙는 점에서 머리 끝까지 거리(유닛). 머리가 바닥을 파고들지 않게 기울기를 제한할 때 쓴다</summary>
        float HeadReach { get; }

        /// <summary>몸통 굵기의 절반(유닛). 무기로 들었을 때 몸 전체로 때리는 판정(WeightHitter)의 두께가 된다</summary>
        float BodyRadius { get; }

        /// <summary>이 물고기의 표 데이터. 무기로 들었을 때 데미지, 치명타, 무게, 최대 내구도를 여기서 읽는다. 적에 데이터를 넣지 않았으면 null</summary>
        FishWeaponData WeaponData { get; }

        /// <summary>무기로 쓰다 부서질 때 남길 뼈 조각 그림. 머리 쪽부터 꼬리 순서다. FishingCatch가 읽어 BoneScatter에 넘긴다. 비어 있으면 아무것도 남기지 않는다</summary>
        IReadOnlyList<Sprite> BonePieces { get; }

        /// <summary>지금 남은 체력. 찌에 걸린 순간 FishingCatch가 읽어 QTE 난이도를 정하고, 낚으면 무기 내구도의 시작값으로 쓴다. 적은 CharacterBase의 CurrentHP가 그대로 이 값이다</summary>
        float CurrentHP { get; }

        /// <summary>최대 체력. 남은 체력이 몇 %인지 계산해 QTE 난이도를 정할 때 쓴다. 적은 CharacterBase의 MaxHP가 그대로 이 값이다</summary>
        float MaxHP { get; }

        /// <summary>찌에 걸린 순간 하던 움직임을 기억하고 그 자리에 멈춘다</summary>
        void Hook();

        /// <summary>힘겨루기 동안 걸린 자리에서 offset만큼 옮겨진 곳에 있는다. 플레이어가 당기면 끌려오는 연출에 쓴다</summary>
        void Struggle(Vector2 offset);

        /// <summary>낚시에 실패해 풀려난다. 걸린 자리로 돌아가 Hook 직전의 움직임을 그대로 이어 간다</summary>
        void Escape();

        /// <summary>낚였다. 몬스터로서의 동작을 모두 멈추고 holder(찌)의 자식이 되어 무기가 된다. forwardAngle은 찌 그림의 앞 방향 보정(도)</summary>
        void BecomeWeapon(Transform holder, float forwardAngle);

        /// <summary>무기로 든 동안 부푼 정도(0 = 평소, 1 = 최대)를 정한다. 그림과 HeadReach, BodyRadius가 같이 커진다. 복어의 능력(FishTraits)이 부른다</summary>
        void SetSwell(float amount);
    }
}
