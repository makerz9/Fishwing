using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>QTE의 지금 결과. 아직 하는 중이면 Playing</summary>
    public enum QteResult { Playing, Success, Fail }

    /// <summary>낚는 순간 물고기에 남은 체력의 단계(최대 체력의 몇 %인지). 높을수록 QTE가 어렵다. FishingCatch.StepOf가 정한다</summary>
    public enum HpStep { Hp25, Hp50, Hp75, Hp100 }

    /// <summary>
    /// 남은 체력 단계마다 하나씩, 값 4개를 묶은 것. QTE마다 어려워지는 값(줄어드는 빠르기, 노트 범위)을 이것으로 갖는다.
    /// 배열 대신 이름 있는 칸 4개로 만든 이유: Inspector에서 어느 칸이 몇 %인지 바로 보이고, 칸을 빼먹을 수 없다.
    /// </summary>
    [Serializable]
    public struct ValueByHp
    {
        public float hp100; // 75% 넘게 남았을 때. 다치지 않은 물고기도 여기다
        public float hp75; // 50% 넘고 75% 이하
        public float hp50; // 25% 넘고 50% 이하
        public float hp25; // 25% 이하

        #region ValueByHp, Pick - 만들기와 고르기
        /// <summary>
        /// 네 단계의 값을 한 줄로 넣는다. QTE들이 기본값을 적을 때 쓴다.
        /// </summary>
        public ValueByHp(float hp100, float hp75, float hp50, float hp25)
        {
            this.hp100 = hp100;
            this.hp75 = hp75;
            this.hp50 = hp50;
            this.hp25 = hp25;
        }

        /// <summary>
        /// 지금 단계의 값을 돌려준다. 각 QTE의 OnBegin이 시작할 때 한 번 호출한다.
        /// </summary>
        public float Pick(HpStep step)
        {
            switch (step)
            {
                case HpStep.Hp100: return hp100;
                case HpStep.Hp75: return hp75;
                case HpStep.Hp50: return hp50;
                default: return hp25;
            }
        }
        #endregion
    }

    /// <summary>
    /// 낚시 QTE 하나의 공통 틀. 찌에 물고기가 걸리면 FishingCatch가 셋 중 하나를 골라 Begin > 매 프레임 Tick > 매 프레임 Draw 순서로 부른다.
    /// 종류: AlternateKeysQte(A/D 연타), SpaceMashQte(스페이스바 연타), NoteTimingQte(노트 타이밍에 스페이스바).
    /// 셋 다 정해진 시간(2초)을 끝까지 진행하고, 끝난 순간에 한 번만 판정한다. 도중에 기준을 넘겨도 끝나지 않고, 다시 내려가면 실패다. 시간을 세고 판정하는 일은 여기서 하고, 규칙은 자식이 OnBegin, OnTick, IsPassing에 채운다.
    /// 난이도는 물고기의 남은 체력 단계(HpStep)를 따른다. 무엇이 어려워지는지는 자식마다 ValueByHp로 정한다.
    /// 이유: FishingCatch는 이 틀만 보고 진행하므로, QTE를 더 만들어도 물고기를 붙이고 놓아 주는 코드는 그대로다.
    /// MonoBehaviour가 아니라서 오브젝트에 따로 붙이지 않는다. 값은 FishingCatch의 Inspector 안에 접혀서 보인다.
    /// </summary>
    public abstract class FishingQte
    {
        /// <summary>질 것 같은 정도(0~1). 클수록 FishingCatch가 낚싯줄을 세게 떤다</summary>
        public abstract float Danger { get; }

        /// <summary>이번 프레임에 제대로 눌렀는지. FishingCatch가 물고기를 플레이어 쪽으로 당긴다</summary>
        public bool Pulled { get; protected set; }

        /// <summary>지금 끝나면 성공인지. 시간이 다 된 순간의 값이 결과가 된다</summary>
        protected abstract bool IsPassing { get; }

        /// <summary>남은 시간의 비율(1 = 방금 시작, 0 = 끝). 남은 시간 줄을 그릴 때 쓴다</summary>
        protected float TimeLeft => 1f - Mathf.Clamp01(Elapsed / Duration);

        protected float Elapsed { get; private set; } // 시작한 뒤 지난 시간(초)
        protected float Duration { get; private set; } // 진행하는 시간(초). FishingCatch의 qteTime
        protected HpStep Step { get; private set; } // 이번 물고기의 남은 체력 단계. 진행하는 동안 바뀌지 않는다

        #region Begin - 시작
        /// <summary>
        /// 시간을 0으로 돌리고 처음부터 시작한다. fishStrength는 물고기의 힘(1 = 기본), step은 남은 체력 단계, duration은 진행할 시간(초)이다. FishingCatch.BeginFight가 호출한다.
        /// </summary>
        public void Begin(float fishStrength, HpStep step, float duration)
        {
            Elapsed = 0f;
            Duration = Mathf.Max(0.1f, duration);
            Step = step; // OnBegin에서 자식이 바로 쓰므로 그보다 먼저
            Pulled = false;
            OnBegin(Mathf.Max(0f, fishStrength));
        }

        /// <summary>
        /// 자식이 지난번 진행을 지운다. Begin이 호출한다.
        /// </summary>
        protected abstract void OnBegin(float fishStrength);
        #endregion

        #region Tick - 한 프레임 진행
        /// <summary>
        /// dt초만큼 진행하고, 시간이 다 됐을 때만 성공인지 실패인지 돌려준다. FishingCatch.Fight가 매 프레임 호출한다.
        /// 판정을 자식이 아니라 여기서 하는 이유: QTE를 더 만들어도 "시간이 끝나야 판정한다"는 규칙이 저절로 지켜진다.
        /// </summary>
        public QteResult Tick(float dt, PlayerInputReader input)
        {
            Elapsed += dt;
            Pulled = false;
            OnTick(dt, input); // 마지막 프레임에 누른 것도 들어가게 판정보다 먼저
            if (Elapsed < Duration) return QteResult.Playing;
            return IsPassing ? QteResult.Success : QteResult.Fail;
        }

        /// <summary>
        /// 자식이 입력을 읽어 게이지나 노트를 진행한다. Tick이 호출한다.
        /// </summary>
        protected abstract void OnTick(float dt, PlayerInputReader input);
        #endregion

        #region Draw - 화면에 그리기
        /// <summary>
        /// QTE 화면을 그린다. head는 플레이어 머리 위, fish는 물고기의 화면 위치(픽셀), unit은 화면 높이 1080 기준 배율이다. FishingCatch.OnGUI가 호출한다.
        /// </summary>
        public abstract void Draw(Vector2 head, Vector2 fish, float unit);
        #endregion
    }
}
