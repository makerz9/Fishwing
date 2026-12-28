using System;
using Fishwing.Player;
using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// 노트 타이밍 QTE. 빨간 원이 2초 동안 3번 생겨 가운데로 줄어든다. 빨간 원이 빗금 친 띠 안에 있을 때 스페이스바를 누르면 맞힌 것이다.
    /// 띠의 바깥 원은 늘 같고, 물고기의 남은 체력이 적을수록 안쪽 원이 작아져 띠가 넓어진다. 원의 빠르기와 박자는 어떤 물고기든 같다.
    /// 시간이 끝났을 때 2개 이상 맞혔으면 성공이다. 일찍 2개를 맞혀도 끝까지 진행한다.
    /// 물고기가 걸린 자리에 그리고, 눌러야 하는 SPACE 키를 원 아래에 보여 준다. FishingCatch가 고르고 진행한다.
    /// </summary>
    [Serializable]
    public class NoteTimingQte : FishingQte
    {
        private enum Note { Waiting, Hit, Miss }

        [Tooltip("노트(빨간 원) 개수")]
        [SerializeField, Range(1, 10)] private int noteCount = 3; // 마지막 노트까지 QTE 시간 안에 끝나게 간격이 저절로 맞춰진다
        [Tooltip("성공에 필요한 개수")]
        [SerializeField, Min(1)] private int needed = 2;
        [Tooltip("노트가 생겨서 점이 될 때까지 줄어드는 시간(초). 짧을수록 빨리 줄어들고, 띠를 지나가는 시간도 짧아진다")]
        [SerializeField, Min(0.2f)] private float shrinkTime = 0.95f; // 띠에 닿기 전에 0.4초는 볼 수 있는 빠르기
        [Tooltip("남은 체력 단계마다 안쪽 원의 크기(바깥 원의 몇 배, 0~1). 작을수록 빗금 띠가 넓어져 쉽다")]
        [SerializeField] private ValueByHp innerByHp = new ValueByHp(0.7f, 0.53f, 0.33f, 0.12f); // 띠를 지나는 시간이 약 0.17, 0.26, 0.37, 0.48초가 된다

        private const float EarlyLimit = 0.2f; // 띠에 닿기까지 이보다 많이 남았을 때 누른 것은 무시한다(초). 아직 볼 노트가 없을 때 누른 것까지 벌하지 않게
        private const float ForgiveTime = 0.15f; // 노트가 판정된 뒤 이 시간 안에 띠 밖에서 누른 것은 무시한다(초). 조금 늦었거나 실수로 두 번 눌렀다고 다음 노트까지 잃지 않게
        private const float FlashTime = 0.25f; // 맞힘/놓침 색이 남는 시간(초)
        private const float OuterSize = 110f; // 띠 바깥 원의 반지름(픽셀, 1080 기준)
        private const float StartSize = 190f; // 노트가 생길 때의 반지름(픽셀, 1080 기준)
        private const float KeyClickTime = 0.1f; // 키가 눌려 들어갔다 돌아오는 시간(초)
        private const float HatchGap = 13f; // 빗금 사이 간격(픽셀, 1080 기준)

        private float innerSize; // 이번 띠 안쪽 원의 반지름(픽셀, 1080 기준). 체력 단계로 시작할 때 정한다
        private float click; // 스페이스바가 눌려 들어간 정도(0~1)
        private float lastJudge; // 마지막으로 맞히거나 놓친 시각(시작한 뒤 몇 초)
        private Note[] notes; // 노트마다 맞혔는지
        private int current; // 지금 판정할 노트의 번호. 먼저 생긴 것부터 차례로 본다
        private int hits; // 맞힌 개수
        private float flash; // 판정 색이 남은 정도(0~1)
        private bool flashHit; // 그 색이 맞힘인지 놓침인지

        protected override bool IsPassing => hits >= Mathf.Min(needed, notes.Length); // 필요한 개수를 노트보다 많게 넣으면 전부 맞히는 것으로
        public override float Danger => notes == null || current == 0 ? 0f : 1f - (float)hits / current; // 지금까지 놓친 비율

        #region OnBegin - 시작
        /// <summary>
        /// 띠의 너비를 체력 단계에 맞추고 노트를 모두 기다림으로 되돌린다. FishingQte.Begin이 호출한다. 물고기의 힘(fishStrength)은 쓰지 않는다. 이유: 박자가 물고기마다 달라지면 익힐 수가 없다.
        /// </summary>
        protected override void OnBegin(float fishStrength)
        {
            innerSize = InnerOf(innerByHp.Pick(Step));
            lastJudge = -ForgiveTime; // 아직 판정한 노트가 없다
            notes = new Note[noteCount]; // Inspector에서 개수를 바꿔도 다음 낚시부터 맞게
            current = hits = 0;
            flash = click = 0f;
        }
        #endregion

        #region OnTick - 한 프레임 진행
        /// <summary>
        /// 지나간 노트를 놓침으로 하고, 스페이스바를 눌렀으면 판정한다. FishingQte.Tick이 매 프레임 호출한다.
        /// </summary>
        protected override void OnTick(float dt, PlayerInputReader input)
        {
            flash = Mathf.MoveTowards(flash, 0f, dt / FlashTime);
            while (current < notes.Length && RingSize(current) < innerSize) Judge(false); // 누르지 않았는데 띠를 다 지나갔다
            click = Mathf.MoveTowards(click, 0f, dt / KeyClickTime);
            if (!input.ReelMashPressed) return;
            click = 1f; // 판정할 노트가 없어도 키는 눌려 보이게
            if (current < notes.Length) Press();
        }
        #endregion

        #region InnerOf, TimeTo - 크기와 시간 계산
        /// <summary>
        /// 안쪽 원의 비율(0~1)을 반지름으로 바꾼다. OnBegin과 EnterTime이 쓴다. 0.95에서 막는 이유: 1이면 띠가 없어져서 절대 맞힐 수 없다.
        /// </summary>
        private static float InnerOf(float ratio) => OuterSize * Mathf.Clamp(ratio, 0f, 0.95f);

        /// <summary>
        /// 노트가 생긴 뒤 반지름이 size까지 줄어드는 데 걸리는 시간(초). 늘 같은 빠르기로 줄어든다. EnterTime과 RingSize가 쓴다.
        /// </summary>
        private float TimeTo(float size) => shrinkTime * (1f - size / StartSize);
        #endregion

        #region EnterTime - 띠에 닿는 시각
        /// <summary>
        /// index번 노트가 띠의 바깥 원에 닿는 시각(시작한 뒤 몇 초). 이때부터 누를 수 있다. Press와 RingSize가 쓴다.
        /// 첫 노트는 시작하자마자 생기고, 마지막 노트는 띠를 다 지나가도 시간이 남게 한다. 나머지는 그 사이를 똑같이 나눈다.
        /// 이번 띠가 아니라 가장 넓은 띠(25%)로 끝을 맞추는 이유: 이번 띠로 맞추면 체력마다 박자가 달라진다. 이러면 박자는 늘 같고 띠 너비만 달라져서, 약하게 만든 만큼 쉬워진 것이 바로 느껴진다.
        /// </summary>
        private float EnterTime(int index)
        {
            float widest = InnerOf(Mathf.Min(innerByHp.hp100, innerByHp.hp75, innerByHp.hp50, innerByHp.hp25)); // 네 단계 중 가장 작은 안쪽 원
            float first = TimeTo(OuterSize); // 첫 노트가 닿는 시각
            float last = Mathf.Max(first, Duration - (TimeTo(widest) - first)); // 마지막 노트가 닿는 시각
            return notes.Length > 1 ? Mathf.Lerp(first, last, index / (notes.Length - 1f)) : first;
        }
        #endregion

        #region RingSize - 지금 원의 크기
        /// <summary>
        /// index번 노트의 지금 반지름(픽셀, 1080 기준). 아직 안 생겼으면 StartSize보다 크다. OnTick, Press, Draw가 함께 쓴다.
        /// 이유: 판정과 그림이 같은 크기를 써야 보이는 대로 눌렀을 때 맞는다.
        /// </summary>
        private float RingSize(int index) => OuterSize - (Elapsed - EnterTime(index)) * StartSize / shrinkTime;
        #endregion

        #region Press - 누른 순간 판정
        /// <summary>
        /// 지금 노트가 띠 안에 있으면 맞힌 것으로, 아직 바깥이면 놓친 것으로 한다. OnTick이 스페이스바를 누른 프레임에 호출한다.
        /// 너무 일찍 누르면 그 노트를 놓친다. 이유: 벌이 없으면 박자를 보지 않고 연타만 해도 모두 맞는다.
        /// </summary>
        private void Press()
        {
            bool inside = RingSize(current) <= OuterSize; // 띠 안에 있는지. 안쪽 원보다 작아진 것은 OnTick이 이미 걸렀다
            if (!inside && (Elapsed - lastJudge < ForgiveTime || EnterTime(current) - Elapsed > EarlyLimit)) return; // 봐준다
            Judge(inside);
        }
        #endregion

        #region Judge - 결과 적기
        /// <summary>
        /// 지금 노트의 결과를 적고 다음 노트로 넘어간다. OnTick과 Press가 호출한다.
        /// </summary>
        private void Judge(bool hit)
        {
            notes[current] = hit ? Note.Hit : Note.Miss;
            current++;
            lastJudge = Elapsed;
            flash = 1f;
            flashHit = hit;
            if (!hit) return;
            hits++;
            Pulled = true;
        }
        #endregion

        #region DrawBand - 빗금 띠
        /// <summary>
        /// 눌러야 하는 범위를 빗금 친 띠로 그린다. ready면 지금 누르면 맞는다는 뜻으로 밝아진다. Draw가 호출한다.
        /// 빗금은 세로줄을 그은 뒤 안쪽 원에 가리는 부분을 빼서 만든다. 이유: OnGUI에는 원 모양으로 잘라 내는 기능이 없어서, 원의 식(높이² = 반지름² - x²)으로 줄이 어디서 시작하고 끝나는지 계산한다.
        /// </summary>
        private void DrawBand(Vector2 center, bool ready, float unit)
        {
            Color color = QteGui.Spark; // 띠 색
            color.a = ready ? 0.6f : 0.25f;
            QteGui.Ring(center, OuterSize * unit, (OuterSize - innerSize) * unit, color);
            color.a = ready ? 1f : 0.65f;
            for (float x = -OuterSize + HatchGap * 0.5f; x < OuterSize; x += HatchGap)
            {
                float top = Mathf.Sqrt(OuterSize * OuterSize - x * x); // 이 줄이 바깥 원과 만나는 높이
                float hole = Mathf.Sqrt(Mathf.Max(0f, innerSize * innerSize - x * x)); // 안쪽 원과 만나는 높이. 안쪽 원을 지나지 않는 줄은 0
                float left = center.x + (x - 1.5f) * unit; // 줄의 왼쪽 끝
                QteGui.Fill(new Rect(left, center.y - top * unit, 3f * unit, (top - hole) * unit), color);
                QteGui.Fill(new Rect(left, center.y + hole * unit, 3f * unit, (top - hole) * unit), color);
            }
            QteGui.Ring(center, (OuterSize + 2f) * unit, 5f * unit, Color.black);
            QteGui.Ring(center, (innerSize + 2f) * unit, 4f * unit, Color.black);
        }
        #endregion

        #region Draw - 줄어드는 원
        /// <summary>
        /// 물고기 자리에 빗금 띠와 줄어드는 빨간 원들을 그리고, 아래에 노트마다 맞혔는지(점), 남은 시간, 눌러야 하는 SPACE 키를 보여 준다. 키는 다른 QTE와 같은 QteGui.Key로 그리고, 빨간 원이 띠 안에 있는 동안만 흰 테두리를 둘러 지금 누르라고 알린다. FishingCatch.OnGUI가 호출한다.
        /// 가장 먼저 눌러야 할 원만 진하게 그린다. 이유: 원이 두 개 겹쳐 보일 때 어느 것을 볼지 헷갈리지 않게.
        /// </summary>
        public override void Draw(Vector2 head, Vector2 fish, float unit)
        {
            const float keyWidth = 230f, keyHeight = 62f; // 키 크기(픽셀, 1080 기준). 스페이스바 연타 QTE와 같다
            bool ready = current < notes.Length && RingSize(current) <= OuterSize; // 지금 누르면 맞는지. 띠를 다 지난 노트는 OnTick이 이미 넘겼다
            fish = QteGui.KeepOnScreen(fish, new Vector2(StartSize, StartSize) * unit, (StartSize + 55f + keyHeight) * unit); // 아래의 키까지 화면 안에 들어오게
            Color result = flashHit ? QteGui.Good : QteGui.Bad; // 방금 판정한 색
            QteGui.Disc(fish, OuterSize * unit, Color.Lerp(new Color(0f, 0f, 0f, 0.35f), result, flash * 0.6f));
            DrawBand(fish, ready, unit);

            for (int i = notes.Length - 1; i >= current; i--) // 먼저 눌러야 할 것이 맨 위에 오게 뒤에서부터
            {
                float size = RingSize(i); // 이 노트의 지금 반지름
                if (size > StartSize) continue; // 아직 안 생겼다
                Color color = QteGui.Red;
                color.a = i == current ? 1f : 0.4f;
                QteGui.Ring(fish, size * unit, 7f * unit, color);
            }

            const float dot = 9f, gap = 28f; // 점 반지름과 간격(픽셀, 1080 기준)
            for (int i = 0; i < notes.Length; i++)
            {
                var at = new Vector2(fish.x + (i - (notes.Length - 1) * 0.5f) * gap * unit, fish.y + (StartSize - 10f) * unit); // 이 점의 가운데
                QteGui.Disc(at, (dot + 3f) * unit, QteGui.Back);
                QteGui.Disc(at, dot * unit, notes[i] == Note.Hit ? QteGui.Good : notes[i] == Note.Miss ? QteGui.Bad : Color.white);
            }
            QteGui.Timer(new Rect(fish.x - 75f * unit, fish.y + (StartSize + 16f) * unit, 150f * unit, 10f * unit), TimeLeft, unit);
            QteGui.Key(new Rect(fish.x - keyWidth * 0.5f * unit, fish.y + (StartSize + 40f) * unit, keyWidth * unit, keyHeight * unit), "SPACE", click, ready, unit);
        }
        #endregion
    }
}
