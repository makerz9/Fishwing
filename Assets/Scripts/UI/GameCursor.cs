using UnityEngine;

namespace Fishwing.UI
{
    /// <summary>
    /// 게임 전용 마우스 커서. 게임이 켜지면 기본 화살표 대신 찌 모양의 조준 고리를 보여 준다. 씬에 아무것도 넣지 않아도 모든 씬에 적용된다.
    /// 그림은 Assets/Art/Cursor/Resources/GameCursor.png다. 바꾸려면 같은 이름으로 덮어쓰고, 가리키는 점이 한가운데가 아니면 아래 계산도 바꾼다.
    /// UI 그림으로 만들지 않고 Cursor.SetCursor를 쓰는 이유: 윈도우가 직접 그려서 게임이 느려져도 커서는 밀리지 않고, 메뉴와 씬 전환에서도 따로 챙길 것이 없다.
    /// </summary>
    public static class GameCursor
    {
        private const string FileName = "GameCursor"; // Resources 폴더에서 찾을 그림 이름

        #region Show - 커서 바꾸기
        /// <summary>
        /// 그림을 읽어 커서로 바꾼다. 첫 씬이 열린 뒤 Unity가 한 번 호출한다.
        /// 가리키는 점(hotspot)을 가운데로 두는 이유: 고리의 한가운데가 겨누는 곳이어야 한다. 기본값은 왼쪽 위라서 그대로 두면 조준이 어긋나 보인다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Show()
        {
            var image = Resources.Load<Texture2D>(FileName); // 커서 그림
            if (image == null) return; // 그림이 없으면 기본 화살표를 그대로 쓴다
            Cursor.SetCursor(image, new Vector2(image.width, image.height) * 0.5f, CursorMode.Auto);
        }
        #endregion
    }
}
