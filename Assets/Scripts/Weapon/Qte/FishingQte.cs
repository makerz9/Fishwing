using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>QTE의 지금 결과. 아직 하는 중이면 Playing</summary>
    public enum QteResult { Playing, Success, Fail }

    /// <summary>
    /// 낚시 QTE 하나의 공통 틀. 찌에 물고기가 걸리면 FishingCatch가 셋 중 하나를 골라 Begin > 매 프레임 Tick > 매 프레임 Draw 순서로 부른다.
    /// 종류: AlternateKeysQte(A/D 연타), SpaceMashQte(스페이스바 연타), NoteTimingQte(노트 타이밍 클릭).
    /// 셋 다 정해진 시간(3초)을 끝까지 진행하고, 끝난 순간에 한 번만 판정한다. 도중에 기준을 넘겨도 끝나지 않고, 다시 내려가면 실패다. 시간을 세고 판정하는 일은 여기서 하고, 규칙은 자식이 OnBegin, OnTick, IsPassing에 채운다.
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

        #region Begin - 시작
        /// <summary>
        /// 시간을 0으로 돌리고 처음부터 시작한다. fishStrength는 물고기의 힘(1 = 기본), duration은 진행할 시간(초)이다. FishingCatch.BeginFight가 호출한다.
        /// </summary>
        public void Begin(float fishStrength, float duration)
        {
            Elapsed = 0f;
            Duration = Mathf.Max(0.1f, duration);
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
