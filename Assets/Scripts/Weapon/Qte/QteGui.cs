using UnityEngine;

namespace Fishwing.Weapon.Qte
{
    /// <summary>
    /// QTE 화면을 그리는 공용 도구. 바, 키, 원을 그림 파일 없이 OnGUI로 그린다. 세 QTE의 Draw가 쓴다.
    /// 이유: 색과 키 모양을 한곳에 두어야 세 QTE가 같은 화면처럼 보이고, 바꿀 때도 여기만 고치면 된다.
    /// </summary>
    public static class QteGui
    {
        public static readonly Color Red = new Color(0.88f, 0.12f, 0.12f); // 게이지와 노트
        public static readonly Color Spark = new Color(1f, 0.85f, 0.35f); // 차오르는 끝과 남은 시간
        public static readonly Color Goal = new Color(0.3f, 0.65f, 1f); // 넘겨야 하는 선
        public static readonly Color Border = new Color(0.93f, 0.8f, 0.45f); // 바 테두리
        public static readonly Color Back = new Color(0.05f, 0.08f, 0.1f, 0.9f); // 바 바탕
        public static readonly Color Good = new Color(0.35f, 0.9f, 0.45f); // 맞힘, 지금 끝나면 성공
        public static readonly Color Bad = new Color(0.45f, 0.45f, 0.5f); // 놓침

        private static GUIStyle keyStyle; // 키 글자 모양. 매번 만들면 그릴 때마다 메모리가 쌓여서 한 번만 만든다

        #region KeepOnScreen - 화면 안에 두기
        /// <summary>
        /// 그릴 자리가 화면 밖으로 나가지 않게 옮긴다. extent는 자리에서 왼쪽, 오른쪽, 위로 필요한 크기, below는 아래로 필요한 크기(픽셀)다.
        /// 이유: 낚는 동안 카메라가 물고기 쪽으로 줌해서, 줄이 길면 플레이어 머리가 화면 끝에 걸린다.
        /// </summary>
        public static Vector2 KeepOnScreen(Vector2 at, Vector2 extent, float below)
        {
            return new Vector2(Mathf.Clamp(at.x, extent.x, Screen.width - extent.x), Mathf.Clamp(at.y, extent.y, Screen.height - below));
        }
        #endregion

        #region Fill - 네모 칠하기
        /// <summary>
        /// 네모를 color로 칠한다.
        /// </summary>
        public static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color; // 다른 화면의 색까지 바뀌지 않게 되돌릴 값
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
        #endregion

        #region Frame - 바의 테두리와 바탕
        /// <summary>
        /// 바 둘레에 테두리를 두르고 안을 어둡게 칠한다. 그 위에 게이지를 Fill로 얹는다.
        /// </summary>
        public static void Frame(Rect rect, float unit)
        {
            float edge = 4f * unit; // 테두리 두께
            Fill(new Rect(rect.x - edge, rect.y - edge, rect.width + edge * 2f, rect.height + edge * 2f), Border);
            Fill(rect, new Color(Back.r, Back.g, Back.b)); // 테두리 색이 비치지 않게 불투명하게
        }
        #endregion

        #region Timer - 남은 시간 줄
        /// <summary>
        /// 남은 시간을 줄어드는 노란 줄로 그린다. left는 남은 비율(1 = 가득). 세 QTE가 똑같이 쓴다.
        /// </summary>
        public static void Timer(Rect rect, float left, float unit)
        {
            Frame(rect, unit);
            Fill(new Rect(rect.x, rect.y, rect.width * left, rect.height), Spark);
        }
        #endregion

        #region Disc, Ring - 원 그리기
        /// <summary>
        /// 가운데가 center이고 반지름이 radius인 속이 찬 원을 그린다.
        /// </summary>
        public static void Disc(Vector2 center, float radius, Color color) => Ring(center, radius, 0f, color);

        /// <summary>
        /// 두께가 thickness인 고리를 그린다. 0이면 속이 찬 원이 된다.
        /// 이유: GUI.DrawTexture는 네모의 모서리를 둥글게 깎을 수 있어서, 반지름만큼 깎으면 원이 된다. 고리 그림을 늘리는 것과 달리 크기가 변해도 선 두께가 같다.
        /// </summary>
        public static void Ring(Vector2 center, float radius, float thickness, Color color)
        {
            if (radius <= 0f) return;
            var rect = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, thickness, radius);
        }
        #endregion

        #region Key - 키 그리기
        /// <summary>
        /// 키 하나를 그린다. click(0~1)만큼 아래로 눌려 들어간다. ready면 지금 누를 키라는 뜻으로 흰 테두리를 두른다.
        /// </summary>
        public static void Key(Rect rect, string label, float click, bool ready, float unit)
        {
            float depth = 7f * unit; // 키의 옆면 높이
            float press = click * click; // 눌린 순간 깊게, 빨리 돌아온다
            var face = new Rect(rect.x, rect.y + depth * press, rect.width, rect.height - depth); // 윗면
            float edge = (ready ? 5f : 3f) * unit; // 테두리 두께
            Fill(new Rect(face.x - edge, face.y - edge, face.width + edge * 2f, rect.yMax - face.y + edge * 2f), ready ? Color.white : new Color(0.12f, 0.12f, 0.14f));
            Fill(new Rect(rect.x, rect.y + depth, rect.width, rect.height - depth), new Color(0.15f, 0.15f, 0.17f)); // 옆면
            Fill(face, Color.Lerp(new Color(0.36f, 0.36f, 0.38f), new Color(0.6f, 0.6f, 0.62f), press));

            if (keyStyle == null) keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            keyStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(30f * unit)); // 창 크기를 바꾸면 따라 바뀌게
            keyStyle.normal.textColor = Color.white;
            GUI.Label(face, label, keyStyle);
        }
        #endregion
    }
}
