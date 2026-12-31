using Fishwing.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 출항 준비와 해 지도(SeaMap) 사이에서 뚫고 지나가는 구름. 올라갈 때는 구름이 눈앞에서 나타나 아래로 멀어지고, 내려올 때는 다가와 화면 밖으로 갈라진다.
    /// StageSelect.Build가 만들고, 줌이 움직이는 동안 SeaMapMotion이 매 프레임 Apply(t)를 부른다. 해역에 들어갈 때는 SeaDive가 하나 더 만들어 쓴다.
    /// 구름을 시간이 아니라 숫자 t 하나로 놓는 이유: 같은 계산을 거꾸로 돌리면 내려오는 연출이 되어서, 줌인을 따로 만들지 않아도 된다.
    /// </summary>
    public class SeaClouds : MonoBehaviour
    {
        private const int Count = 42; // 구름 수. 적으면 화면이 구름이 아니라 흰 막으로만 덮인다
        private const float Life = 0.3f; // 구름 하나가 눈앞에서 나타나 멀리 사라지기까지(전체 1 중에서)
        private const float LastStart = 0.69f; // 마지막 구름이 나타나는 때. Life와 더해 1보다 작아야 지도에 구름이 남지 않는다
        private const float Lens = 0.5f; // 원근의 세기. 크면 구름이 모두 커진다
        private const float Closest = 0.11f; // 가장 가까운 거리. 0에 가까우면 나타나는 순간 끝없이 커진다
        public const float CoverStart = 0.2f, CoverEnd = 0.7f; // 구름과 안개가 화면을 다 덮고 있는 동안. 사이를 넓히면 구름 속에 더 오래 머문다
        private const float FadeIn = 0.115f, FadeOut = 0.16f; // 안개가 짙어지는 동안과 걷히는 동안
        private static readonly Vector2 Size = new Vector2(760f, 376f); // 배율이 1일 때 구름 그림의 크기

        private Image[] clouds; // 구름들. 뒤 번호일수록 늦게 나타나고 앞에 그려진다
        private HudPanel mist; // 구름 사이의 빈틈을 메우는 옅은 안개

        #region Create - 구름 만들기
        /// <summary>
        /// 안개와 구름을 만들고 숨겨 둔다. sprites를 차례로 돌려 쓴다. StageSelect.Build가 지도 다음에 한 번 호출한다.
        /// </summary>
        public static SeaClouds Create(Transform parent, Sprite[] sprites)
        {
            RectTransform root = HudParts.NewRect("SeaClouds", parent, HudParts.Middle, Vector2.zero, new Vector2(1920f, 1080f));
            SeaClouds made = root.gameObject.AddComponent<SeaClouds>();
            made.mist = HudParts.NewPanel("Mist", root, HudParts.Middle, Vector2.zero, new Vector2(4000f, 1300f), Color.white, 0f);
            made.clouds = new Image[sprites.Length > 0 ? Count : 0]; // 그림이 없으면 안개만으로 가린다
            for (int i = 0; i < made.clouds.Length; i++)
            {
                made.clouds[i] = HudParts.NewImage("Cloud" + i, root, Size);
                HudParts.SetSprite(made.clouds[i], sprites[i % sprites.Length]);
            }
            made.Apply(0f);
            return made;
        }
        #endregion

        #region Apply - t 때의 구름 놓기
        /// <summary>
        /// 줌이 t(0 = 출항 준비, 1 = 지도)만큼 진행됐을 때의 안개와 구름을 그린다. SeaMapMotion.Apply가 호출한다.
        /// 원근은 "크기 = 1 / 거리"로 낸다. 자리도 같은 배율로 곱하는 이유: 가까울수록 크고 화면 바깥쪽에 있어야, 구름이 양옆으로 갈라지며 그 사이를 지나는 느낌이 난다.
        /// 방향을 137.5도씩 돌리는 이유: 해바라기씨처럼 겹치지 않고 고르게 퍼진다. Random을 쓰면 가끔 한쪽이 비어 뒤의 화면이 보인다.
        /// </summary>
        public void Apply(float t)
        {
            float cover = Mathf.Min(Mathf.SmoothStep(0f, 1f, (t - CoverStart + FadeIn) / FadeIn), Mathf.SmoothStep(0f, 1f, (CoverEnd + FadeOut - t) / FadeOut)); // 다 덮은 동안 1. 이때 뒤의 화면이 바뀐다
            mist.SetFill(new Color(0.9f, 0.96f, 1f, cover));
            for (int i = 0; i < clouds.Length; i++)
            {
                float age = (t - LastStart * i / (Count - 1)) / Life; // 이 구름이 멀어진 정도. 0 = 눈앞, 1 = 멀리
                bool seen = age > 0f && age < 1f; // 지금 보이는 구름인지
                clouds[i].enabled = seen;
                if (!seen) continue;
                float scale = Lens / (Closest + age); // 거리로 나눈 크기
                float angle = i * 137.5f * Mathf.Deg2Rad; // 뻗어 나가는 방향
                float reach = 240f + 60f * (i % 4); // 가운데에서 떨어진 거리. 네 가지로 섞어 고리처럼 보이지 않게
                RectTransform rect = clouds[i].rectTransform;
                rect.anchoredPosition = new Vector2(Mathf.Cos(angle) * 1.5f, Mathf.Sin(angle)) * (reach * scale); // 화면이 가로로 길어서 옆으로 더 퍼뜨린다
                rect.localScale = new Vector3(i % 2 == 0 ? scale : -scale, scale, 1f); // 하나 걸러 뒤집어 같은 그림이 티 나지 않게
                float alpha = Mathf.Min(Mathf.Clamp01(age / 0.12f), Mathf.Clamp01((1f - age) / 0.45f)); // 눈앞에서 스르르 나타나고 멀리서 천천히 사라진다
                clouds[i].color = new Color(1f, 1f, 1f, alpha);
            }
        }
        #endregion
    }
}
