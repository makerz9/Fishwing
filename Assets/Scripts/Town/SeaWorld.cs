using System.Collections.Generic;
using Fishwing.Stages;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Fishwing.Town
{
    /// <summary>
    /// 해 지도의 3D 바다. 바다, 마을, 해역 모형, 배를 마을 씬에서 멀리 떨어진 곳에 놓고, 전용 카메라로 찍은 화면을 SeaMap의 판(RawImage)에 보여 준다.
    /// 이름표, 별, 버튼은 SeaMap이 이 화면 위에 UI로 그린다. SeaMap이 매 프레임 Tick을 부르고, ToScreen으로 모형이 화면의 어디에 보이는지 물어본다.
    /// 씬을 따로 만들지 않고 화면을 찍어 붙이는 이유: 출항 창은 UI라서 3D 모델을 바로 끼워 넣을 수 없고, 씬을 바꾸면 구름 줌이 끊긴다.
    /// 무엇을 놓을지는 SeaChart 에셋이, 모형의 크기는 프리팹의 SeaModel이 정한다. 물 위의 거품과 고리는 SeaMapWater 셰이더가 그린다.
    /// </summary>
    public class SeaWorld : MonoBehaviour
    {
        private const int Slots = 8; // 셰이더가 받는 섬과 고리의 최대 수. SeaMapWater.shader의 배열 크기와 같아야 한다
        private const float Distance = 94f; // 줌이 끝났을 때 카메라와 바라보는 곳 사이의 거리
        private const float Pitch = 38f; // 카메라가 내려다보는 각도. 작으면 섬끼리 가리고, 크면 지붕만 보인다
        private const float Fov = 32f; // 카메라의 시야각. 작을수록 멀리서 망원경으로 본 것처럼 납작해진다
        private const float TurnRange = 5f, TiltRange = 2.5f; // 마우스를 화면 끝에 두었을 때 카메라가 도는 각도. 가까운 것과 먼 것이 다르게 움직여서 입체로 느껴진다
        private const float PickedSize = 1.08f; // 고른 해역이 커지는 배율
        private const float Bend = 11f; // 배가 가는 길이 마을 바깥쪽으로 휘는 정도. 작으면 마을 모래밭을 스치고 지나간다
        private const float WakeFade = 4f; // 배의 물살이 생기고 사라지는 빠르기

        private static readonly Vector3 Place = new Vector3(0f, -1000f, 0f); // 바다를 놓는 곳. 마을 카메라에 비치지 않게 멀리 둔다. 셰이더가 x, z를 그대로 쓰므로 둘은 0이어야 한다
        private static readonly Vector3 Look = new Vector3(9.5f, 0f, -1.5f); // 카메라가 바라보는 곳. 오른쪽에 미션 칸이 들어가게 마을(0, 0)이 왼쪽에 온다
        private static readonly Vector3 Dock = new Vector3(3.4f, 0f, -11.2f); // 배를 대 두는 곳. 마을 부두의 오른쪽
        private static readonly Color Shut = new Color(0.5f, 0.56f, 0.7f, 1f); // 잠긴 모형에 곱하는 어두운 색
        private static readonly Color OpenPick = new Color(1f, 0.72f, 0.1f, 1f); // 갈 수 있는 해역을 골랐을 때의 테두리
        private static readonly Color ShutPick = new Color(0.5f, 0.65f, 0.8f, 1f); // 잠긴 해역을 골랐을 때의 테두리

        // 셰이더에 값을 넣을 때 쓰는 번호. 이름으로 매번 찾으면 느려서 한 번만 바꿔 둔다
        private static readonly int TimeId = Shader.PropertyToID("_SeaMapTime"), ShoresId = Shader.PropertyToID("_SeaMapShores"), RingsId = Shader.PropertyToID("_SeaMapRings");
        private static readonly int PickId = Shader.PropertyToID("_SeaMapPick"), PickColorId = Shader.PropertyToID("_SeaMapPickColor"), BoatId = Shader.PropertyToID("_SeaMapBoat");
        private static readonly int WakeId = Shader.PropertyToID("_SeaMapWake"), TintId = Shader.PropertyToID("_BaseColor");

        private Camera eye; // 바다를 찍는 카메라
        private RawImage screen; // 찍은 화면을 보여 주는 판. SeaMap이 만들어 준다
        private RenderTexture picture; // 카메라가 찍은 그림. 지도가 닫히면 메모리를 돌려준다
        private SeaModel[] models; // 해역 모형들. SeaChart.Stages와 순서가 같다
        private float[] distances; // 해역마다 마을에서의 거리. 같은 거리의 고리를 찾을 때 쓴다
        private SeaModel town; // 마을 모형
        private Transform boat; // 출항할 때 움직이는 배. 평소에는 부두에 있다
        private readonly Vector4[] shores = new Vector4[Slots]; // 셰이더에 넘길 섬들
        private readonly Vector4[] rings = new Vector4[Slots]; // 셰이더에 넘길 고리들
        private MaterialPropertyBlock tint; // 재질을 복사하지 않고 모형마다 색만 다르게 하는 묶음

        private int picked = -1; // 고른 해역의 번호. 아직 없으면 -1
        private Color pickColor = OpenPick; // 지금 테두리의 색
        private float pickStrength; // 테두리의 세기(0~1). 고를 때마다 0에서 다시 진해진다
        private float zoom = 1f; // 카메라가 다가간 배율. 1이면 지도 전체, 3이면 마을 가까이
        private int focus = -1; // 다가갈 해역의 번호. 마을로 다가갈 때는 -1
        private Vector2 turn; // 마우스를 따라 도는 정도(-1~1). 천천히 따라가게 하려고 기억한다
        private float wake; // 배 뒤 물살의 세기(0~1)
        private bool sailing; // 배가 가는 중인지

        #region Create - 바다 만들기
        /// <summary>
        /// chart대로 바다를 만들고 screen에 보여 준다. SeaMap.Create가 한 번 호출한다.
        /// 카메라 그림을 화면에 겹쳐 그리는 방식(카메라 스택)을 쓰지 않은 이유: 출항 창은 UI라 모든 카메라보다 앞에 그려져서, 판에 붙여야 그 사이에 넣을 수 있다.
        /// </summary>
        public static SeaWorld Create(SeaChart chart, RawImage screen)
        {
            var root = new GameObject("SeaWorld");
            root.SetActive(false); // 다 만들기 전에 OnEnable이 불리지 않게
            root.transform.position = Place;
            SeaWorld world = root.AddComponent<SeaWorld>();
            world.screen = screen;
            world.tint = new MaterialPropertyBlock();
            world.BuildCamera();
            Instantiate(chart.Sea, root.transform);
            world.town = Instantiate(chart.Town, root.transform);
            world.boat = Instantiate(chart.Boat, root.transform).transform;
            world.models = new SeaModel[chart.Stages.Length];
            world.distances = new float[chart.Stages.Length];
            for (int i = 0; i < chart.Stages.Length; i++)
            {
                SeaChart.Stage stage = chart.Stages[i]; // 놓을 해역
                float angle = stage.angle * Mathf.Deg2Rad; // 고리 위의 방향
                world.models[i] = Instantiate(stage.model, root.transform);
                world.models[i].transform.localPosition = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * stage.distance;
                world.distances[i] = stage.distance;
            }
            world.DockBoat();
            world.FillShores();
            return world;
        }

        /// <summary>
        /// 바다만 찍는 카메라를 만든다. Create가 호출한다. depth를 낮게 두어 마을 카메라보다 먼저 찍는다.
        /// </summary>
        private void BuildCamera()
        {
            eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(transform, false);
            eye.orthographic = false;
            eye.fieldOfView = Fov;
            eye.nearClipPlane = 1f;
            eye.farClipPlane = 600f; // 마을 씬까지 닿지 않는 거리
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.72f, 0.945f, 0.925f, 1f); // 먼 바다의 안개색(셰이더의 Haze Color)과 같다
            eye.depth = -10f;
        }

        /// <summary>
        /// 땅이 있는 모형의 물가를 셰이더에 넘길 목록에 적는다. 섬은 움직이지 않아서 한 번이면 된다. Create가 호출한다.
        /// </summary>
        private void FillShores()
        {
            int count = 0; // 적은 섬의 수
            foreach (SeaModel model in GetComponentsInChildren<SeaModel>(true))
            {
                if (model.ShoreRadius <= 0f || count >= Slots) continue;
                Vector3 place = model.transform.localPosition; // 섬의 자리
                shores[count++] = new Vector4(place.x, place.z, model.ShoreRadius, model.ShoreShape);
            }
        }
        #endregion

        #region OnEnable / OnDisable - 화면 켜고 끄기
        /// <summary>
        /// 화면 크기에 맞는 그림을 만들어 카메라와 판에 끼운다. 지도가 열릴 때마다 SeaMap이 이 오브젝트를 켜면 불린다.
        /// 화면보다 크게(세로 최대 2160) 찍는 이유: 줄여서 보여 주면 가장자리의 계단이 부드러워진다. 이 프로젝트의 렌더러 설정은 계단 줄이기(MSAA)가 꺼져 있다.
        /// </summary>
        private void OnEnable()
        {
            int height = Mathf.Min(Screen.height * 2, 2160); // 찍을 그림의 세로 크기
            float aspect = (float)Screen.width / Screen.height; // 화면의 가로 ÷ 세로
            picture = new RenderTexture(Mathf.RoundToInt(height * aspect), height, 24); // 24 = 깊이 버퍼. 없으면 뒤의 모델이 앞으로 튀어나온다
            eye.targetTexture = picture;
            eye.aspect = aspect;
            screen.texture = picture;
            screen.rectTransform.sizeDelta = new Vector2(1080f * aspect, 1080f); // 캔버스는 세로를 1080으로 맞추므로 가로만 화면을 따라간다
            sailing = false;
            wake = 0f;
            DockBoat();
        }

        /// <summary>그림의 메모리를 돌려준다. 지도가 닫히거나 씬이 바뀔 때 Unity가 호출한다. RenderTexture는 저절로 지워지지 않는다</summary>
        private void OnDisable()
        {
            if (picture == null) return;
            eye.targetTexture = null;
            screen.texture = null;
            picture.Release();
            Destroy(picture);
            picture = null;
        }
        #endregion

        #region SetOpen / SetPicked - 잠금과 고르기
        /// <summary>
        /// 해역마다 갈 수 있는지를 받아 잠긴 모형을 어둡게 하고, 갈 수 있는 거리의 고리를 밝힌다. SeaMap.Refresh가 지도를 열 때마다 호출한다.
        /// MaterialPropertyBlock을 쓰는 이유: 재질의 색을 직접 바꾸면 같은 재질을 쓰는 다른 모형(전투 맵의 배)까지 어두워진다.
        /// </summary>
        public void SetOpen(bool[] open)
        {
            var brightness = new Dictionary<float, float>(); // 거리마다 고리의 밝기. 같은 거리의 해역은 고리를 같이 쓴다
            for (int i = 0; i < models.Length; i++)
            {
                tint.SetColor(TintId, open[i] ? Color.white : Shut);
                foreach (MeshRenderer part in models[i].GetComponentsInChildren<MeshRenderer>()) part.SetPropertyBlock(tint);
                float bright = open[i] ? 0.7f : 0.28f; // 잠긴 고리는 흐리게
                if (!brightness.TryGetValue(distances[i], out float now) || now < bright) brightness[distances[i]] = bright; // 하나라도 열렸으면 밝다
            }
            System.Array.Clear(rings, 0, Slots);
            int count = 0; // 적은 고리의 수
            foreach (KeyValuePair<float, float> ring in brightness)
                if (count < Slots) rings[count++] = new Vector4(ring.Key, ring.Value, 0f, 0f);
        }

        /// <summary>index번 해역에 테두리를 두른다. 잠긴 해역(open이 false)은 차가운 색이다. SeaMap.Pick이 호출한다</summary>
        public void SetPicked(int index, bool open)
        {
            if (picked != index) pickStrength = 0f; // 새로 고르면 넓은 곳에서 조여 드는 연출을 다시 한다
            picked = index;
            pickColor = open ? OpenPick : ShutPick;
        }
        #endregion

        #region SetZoom - 카메라 다가가기
        /// <summary>
        /// 카메라가 마을에 다가간 배율을 정한다. 1이면 지도 전체, 클수록 마을에 가깝다. 구름 줌에서 SeaMapMotion이 SeaMap을 거쳐 호출한다.
        /// index를 주면 마을 대신 그 해역으로 다가간다. 해역에 들어갈 때 SeaDive가 SeaMap을 거쳐 쓴다.
        /// 그림을 키우지 않고 카메라를 옮기는 이유: 키우면 흐려지고 납작하지만, 카메라가 다가가면 또렷하고 섬의 입체가 보인다.
        /// </summary>
        public void SetZoom(float value, int index = -1)
        {
            zoom = value;
            focus = index;
        }
        #endregion

        #region DockBoat / MoveBoat - 배
        /// <summary>배를 부두 옆에 대 둔다. 지도가 열릴 때와 출항이 취소됐을 때(SeaMap.CancelSail) 호출된다</summary>
        public void DockBoat()
        {
            sailing = false;
            boat.localPosition = Dock;
            boat.localRotation = Quaternion.Euler(0f, 12f, 0f);
        }

        /// <summary>
        /// 배를 부두에서 index번 해역까지 가는 길의 t(0~1) 지점에 놓는다. 출항하는 동안 SeaMapMotion.Sail이 매 프레임 호출한다.
        /// 길을 베지어 곡선으로 구부리는 이유: 똑바로 가면 마을 섬을 뚫고 지나가는 해역이 있다. 가운데 점(bend)을 마을 바깥쪽으로 밀면 섬을 돌아서 간다.
        /// 뱃머리는 길이 나아가는 방향(ahead)으로 돌린다. 배 모델은 오른쪽(+x)을 보고 만들어져 있다.
        /// </summary>
        public void MoveBoat(int index, float t)
        {
            sailing = t < 1f;
            Vector3 goal = models[index].transform.localPosition; // 해역의 가운데
            goal += (Dock - goal).normalized * (models[index].Radius + 1.5f); // 모형을 뚫지 않게 바로 앞에서 멈춘다
            Vector3 middle = (Dock + goal) * 0.5f; // 길의 한가운데
            Vector3 bend = middle + middle.normalized * Bend; // 마을에서 먼 쪽으로 민 점
            boat.localPosition = Vector3.Lerp(Vector3.Lerp(Dock, bend, t), Vector3.Lerp(bend, goal, t), t);
            Vector3 ahead = Vector3.Lerp(bend - Dock, goal - bend, t); // 곡선이 이 순간 나아가는 방향
            boat.localRotation = Quaternion.Euler(0f, -Mathf.Atan2(ahead.z, ahead.x) * Mathf.Rad2Deg, 0f);
        }
        #endregion

        #region Tick - 매 프레임 움직이기
        /// <summary>
        /// 카메라, 고른 해역의 크기와 테두리, 물살을 움직이고 셰이더에 값을 넣는다. 지도가 켜져 있는 동안 SeaMap.Update가 매 프레임 호출한다.
        /// Update를 직접 쓰지 않는 이유: 카메라가 먼저 움직인 다음에 이름표 자리를 구해야 이름표가 한 프레임씩 밀리지 않는다. 순서를 SeaMap이 정한다.
        /// unscaledDeltaTime을 쓰는 이유: 창이 열린 동안 게임 시간은 멈춰 있다.
        /// </summary>
        public void Tick()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // 이번 프레임의 시간. 처음 열 때 멈칫해도 한 번에 튀지 않게 막는다
            AimCamera(step);

            pickStrength = Mathf.MoveTowards(pickStrength, picked >= 0 ? 1f : 0f, step * 4f);
            for (int i = 0; i < models.Length; i++)
            {
                float size = i == picked ? PickedSize : 1f; // 되어야 할 크기
                Transform model = models[i].transform;
                model.localScale = Vector3.Lerp(model.localScale, Vector3.one * size, 1f - Mathf.Exp(-12f * step));
            }
            wake = Mathf.MoveTowards(wake, sailing ? 1f : 0f, step * WakeFade);

            Shader.SetGlobalFloat(TimeId, Shader.GetGlobalFloat(TimeId) + step);
            Shader.SetGlobalVectorArray(ShoresId, shores);
            Shader.SetGlobalVectorArray(RingsId, rings);
            if (picked >= 0)
            {
                Vector3 center = models[picked].transform.localPosition; // 테두리의 가운데
                float room = 1.2f + (1f - pickStrength) * 3f; // 모형과 테두리 사이의 틈. 넓은 데서 조여 든다
                Shader.SetGlobalVector(PickId, new Vector4(center.x, center.z, models[picked].Radius + room, models[picked].Depth + room));
            }
            Color shown = pickColor.linear; // 셰이더에 넘길 테두리 색
            shown.a = pickStrength;
            Shader.SetGlobalVector(PickColorId, shown); // 셰이더는 linear 색으로 계산한다. SetGlobalVector는 색을 바꿔 주지 않는다
            Vector3 heading = boat.right; // 뱃머리 방향
            Shader.SetGlobalVector(BoatId, new Vector4(boat.localPosition.x, boat.localPosition.z, heading.x, heading.z));
            Shader.SetGlobalFloat(WakeId, wake);
        }

        /// <summary>
        /// 배율과 마우스에 맞춰 카메라를 놓는다. Tick이 호출한다.
        /// 거리와 바라보는 곳을 함께 배율로 나누는 이유: 그러면 마을이 화면의 같은 자리에서 커지고 작아진다. 거리만 줄이면 마을이 옆으로 밀려난다.
        /// 해역으로 다가갈 때는 배율로 두 번 나눈다. 이유: 구석에 있던 해역이 화면 가운데로 끌려와야 그 안으로 들어가는 느낌이 난다.
        /// </summary>
        private void AimCamera(float step)
        {
            Vector2 goal = Vector2.zero; // 마우스가 화면 가운데에서 벗어난 정도(-1~1)
            if (Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue(); // 마우스의 픽셀 자리
                goal = new Vector2(Mathf.Clamp(mouse.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(mouse.y / Screen.height * 2f - 1f, -1f, 1f));
            }
            turn = Vector2.Lerp(turn, goal, 1f - Mathf.Exp(-3f * step)); // 프레임 수와 상관없이 같은 빠르기로 따라간다
            Quaternion angle = Quaternion.Euler(Pitch - turn.y * TiltRange, -turn.x * TurnRange, 0f);
            eye.transform.localRotation = angle;
            Vector3 at = Look / zoom; // 바라보는 곳
            if (focus >= 0)
            {
                Vector3 stage = models[focus].transform.localPosition + Vector3.up * (models[focus].LabelHeight * 0.4f); // 해역의 가운데. 물 높이보다 조금 위다
                at = stage + (Look - stage) / (zoom * zoom);
            }
            eye.transform.localPosition = at - angle * Vector3.forward * (Distance / zoom);
        }
        #endregion

        #region ToScreen - 화면에서의 자리
        /// <summary>
        /// 바다 위의 점(local)이 지도 화면의 어디에 보이는지, 화면 가운데를 (0, 0)으로 하는 UI 좌표로 돌려준다. SeaMap이 이름표와 별을 놓을 때 부른다.
        /// </summary>
        public Vector2 ToScreen(Vector3 local)
        {
            Vector3 view = eye.WorldToViewportPoint(transform.TransformPoint(local)); // 왼쪽 아래가 0, 오른쪽 위가 1
            Vector2 size = screen.rectTransform.sizeDelta; // 판의 크기
            return new Vector2((view.x - 0.5f) * size.x, (view.y - 0.5f) * size.y);
        }

        /// <summary>index번 해역의 자리와 크기 정보. SeaMap이 이름표, 별, 누르는 자리를 정할 때 읽는다</summary>
        public SeaModel ModelAt(int index) => models[index];

        /// <summary>마을 모형. SeaMap이 이름표를 놓을 때 읽는다</summary>
        public SeaModel Town => town;
        #endregion
    }
}
