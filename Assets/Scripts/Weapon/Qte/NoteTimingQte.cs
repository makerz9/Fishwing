using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// 노트 타이밍 QTE. 빨간 원이 3초 동안 5번 생겨 가운데 원으로 줄어든다. 겹치는 순간 좌클릭하면 맞힌 것이다.
    /// 시간이 끝났을 때 3개 이상 맞혔으면 성공이다. 일찍 3개를 맞혀도 끝까지 진행한다.
    /// 물고기가 걸린 자리에 그린다. FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class NoteTimingQte : FishingQte
    {
        private enum Note { Waiting, Hit, Miss }

        [Tooltip("노트(빨간 원) 개수")]
        [SerializeField, Range(1, 10)] private int noteCount = 5; // 마지막 노트까지 QTE 시간 안에 끝나게 간격이 저절로 맞춰진다
        [Tooltip("성공에 필요한 개수")]
        [SerializeField, Min(1)] private int needed = 3;
        [Tooltip("노트가 생겨서 가운데 원에 겹칠 때까지 시간(초). 짧을수록 빨리 줄어든다")]
        [SerializeField, Min(0.2f)] private float shrinkTime = 0.9f; // 처음 보는 사람도 한 번은 볼 수 있는 빠르기
        [Tooltip("딱 겹치는 순간에서 이만큼 빠르거나 늦어도 맞힌 것으로 친다(초)")]
        [SerializeField, Range(0.03f, 0.3f)] private float hitWindow = 0.13f; // 리듬 게임의 보통 판정과 비슷하게

        private const float EarlyLimit = 0.3f; // 겹치기까지 이보다 많이 남았을 때의 클릭은 무시한다(초). 실수로 두 번 눌렀다고 다음 노트까지 잃지 않게
        private const float FlashTime = 0.25f; // 맞힘/놓침 색이 남는 시간(초)
        private const float TargetSize = 48f; // 가운데 원의 반지름(픽셀, 1080 기준)
        private const float StartSize = 160f; // 노트가 생길 때의 반지름(픽셀, 1080 기준)

        private Note[] notes; // 노트마다 맞혔는지
        private int current; // 지금 판정할 노트의 번호. 먼저 생긴 것부터 차례로 본다
        private int hits; // 맞힌 개수
        private float flash; // 판정 색이 남은 정도(0~1)
        private bool flashHit; // 그 색이 맞힘인지 놓침인지

        protected override bool IsPassing => hits >= Mathf.Min(needed, notes.Length); // 필요한 개수를 노트보다 많게 넣으면 전부 맞히는 것으로
        public override float Danger => notes == null || current == 0 ? 0f : 1f - (float)hits / current; // 지금까지 놓친 비율

        #region OnBegin - 시작
        /// <summary>
        /// 노트를 모두 기다림으로 되돌린다. FishingQte.Begin이 호출한다. 물고기의 힘은 쓰지 않는다. 이유: 박자가 물고기마다 달라지면 익힐 수가 없다.
        /// </summary>
        protected override void OnBegin(float fishStrength)
        {
            notes = new Note[noteCount]; // Inspector에서 개수를 바꿔도 다음 낚시부터 맞게
            current = hits = 0;
            flash = 0f;
        }
        #endregion

        #region OnTick - 한 프레임 진행
        /// <summary>
        /// 지나간 노트를 놓침으로 하고, 클릭했으면 판정한다. FishingQte.Tick이 매 프레임 호출한다.
        /// </summary>
        protected override void OnTick(float dt, PlayerInputReader input)
        {
            flash = Mathf.MoveTowards(flash, 0f, dt / FlashTime);
            while (current < notes.Length && Elapsed - HitTime(current) > hitWindow) Judge(false); // 누르지 않고 지나갔다
            if (input.SwingBurstPressed && current < notes.Length) Click();
        }
        #endregion

        #region HitTime - 겹치는 시각
        /// <summary>
        /// index번 노트가 가운데 원과 딱 겹치는 시각(시작한 뒤 몇 초). OnTick, Click, Draw가 함께 쓴다.
        /// 첫 노트는 시작하자마자 생기고, 마지막 노트는 늦은 클릭까지 받아도 시간이 끝나기 전에 겹친다. 나머지는 그 사이를 똑같이 나눈다.
        /// 이유: 판정과 그림이 같은 계산을 써야 보이는 대로 눌렀을 때 맞는다.
        /// </summary>
        private float HitTime(int index)
        {
            float last = Mathf.Max(shrinkTime, Duration - hitWindow); // 마지막 노트가 겹치는 시각
            return notes.Length > 1 ? Mathf.Lerp(shrinkTime, last, index / (notes.Length - 1f)) : shrinkTime;
        }
        #endregion

        #region Click - 클릭 판정
        /// <summary>
        /// 지금 노트가 겹치는 순간과 클릭한 순간의 차이로 맞혔는지 정한다. OnTick이 좌클릭한 프레임에 호출한다.
        /// 너무 일찍 누르면 그 노트를 놓친다. 이유: 벌이 없으면 박자를 보지 않고 연타만 해도 모두 맞는다.
        /// </summary>
        private void Click()
        {
            float left = HitTime(current) - Elapsed; // 겹치기까지 남은 시간. 늦었으면 음수
            if (left > EarlyLimit) return;
            Judge(left <= hitWindow); // 늦은 쪽은 OnTick이 이미 걸렀다
        }
        #endregion

        #region Judge - 결과 적기
        /// <summary>
        /// 지금 노트의 결과를 적고 다음 노트로 넘어간다. OnTick과 Click이 호출한다.
        /// </summary>
        private void Judge(bool hit)
        {
            notes[current] = hit ? Note.Hit : Note.Miss;
            current++;
            flash = 1f;
            flashHit = hit;
            if (!hit) return;
            hits++;
            Pulled = true;
        }
        #endregion

        #region Draw - 줄어드는 원
        /// <summary>
        /// 물고기 자리에 가운데 원과 줄어드는 빨간 원들을 그리고, 아래에 노트마다 맞혔는지(점)와 남은 시간을 보여 준다. FishingCatch.OnGUI가 호출한다.
        /// 가장 먼저 눌러야 할 원만 진하게 그린다. 이유: 원이 두 개 겹쳐 보일 때 어느 것을 볼지 헷갈리지 않게.
        /// </summary>
        public override void Draw(Vector2 head, Vector2 fish, float unit)
        {
            fish = QteGui.KeepOnScreen(fish, new Vector2(StartSize, StartSize) * unit, (StartSize + 45f) * unit);
            Color result = flashHit ? QteGui.Good : QteGui.Bad; // 방금 판정한 색
            QteGui.Disc(fish, TargetSize * unit, Color.Lerp(new Color(0f, 0f, 0f, 0.35f), result, flash * 0.6f));
            QteGui.Ring(fish, (TargetSize + 3f) * unit, 12f * unit, Color.white); // 어두운 배경에서도 보이게 검은 원 바깥에 흰 테두리
            QteGui.Ring(fish, TargetSize * unit, 6f * unit, Color.black);

            for (int i = notes.Length - 1; i >= current; i--) // 먼저 눌러야 할 것이 맨 위에 오게 뒤에서부터
            {
                float progress = 1f - (HitTime(i) - Elapsed) / shrinkTime; // 0 = 방금 생김, 1 = 딱 겹침
                if (progress < 0f) continue; // 아직 안 생겼다
                Color color = QteGui.Red;
                color.a = i == current ? 1f : 0.4f;
                QteGui.Ring(fish, Mathf.LerpUnclamped(StartSize, TargetSize, progress) * unit, 7f * unit, color); // 겹친 뒤에도 판정이 끝날 때까지 계속 줄어든다
            }

            const float dot = 9f, gap = 28f; // 점 반지름과 간격(픽셀, 1080 기준)
            for (int i = 0; i < notes.Length; i++)
            {
                var at = new Vector2(fish.x + (i - (notes.Length - 1) * 0.5f) * gap * unit, fish.y + (StartSize - 10f) * unit); // 이 점의 가운데
                QteGui.Disc(at, (dot + 3f) * unit, QteGui.Back);
                QteGui.Disc(at, dot * unit, notes[i] == Note.Hit ? QteGui.Good : notes[i] == Note.Miss ? QteGui.Bad : Color.white);
            }
            QteGui.Timer(new Rect(fish.x - 75f * unit, fish.y + (StartSize + 16f) * unit, 150f * unit, 10f * unit), TimeLeft, unit);
        }
        #endregion
    }
}
