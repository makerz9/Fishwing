using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fishwing.CameraSystem;
using Fishwing.Combat;
using Fishwing.Economy;
using Fishwing.Enemy;
using Fishwing.Player;
using Fishwing.UI;
using Fishwing.Weapon;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Fishwing.EditorTools
{
    /// <summary>
    /// 메뉴 Fishwing > 플레이어 테스트 씬 만들기.
    /// 사각형 플레이어(몸통 + 마우스를 따라 도는 팔 + 낚싯대 + 줄 끝 추), 화면 2배 크기 테스트 지형, 추적 카메라가 들어간 씬을 새로 만든다.
    /// 메뉴 Fishwing > 열린 씬에 스킬과 허수아비 넣기: 씬을 다시 만들지 않고 스킬 칸, 허수아비, 타격 연출만 더한다. 맞춰 둔 값은 그대로 남는다.
    /// 메뉴 Fishwing > 열린 씬에 상점 넣기: 씬을 다시 만들지 않고 상점과 플레이어의 지갑만 더한다.
    /// 메뉴 Fishwing > 열린 씬에 스폰매니저 넣기: 씬을 다시 만들지 않고 물고기를 만드는 스폰매니저와 플레이어 피격만 더한다.
    /// 지형/카메라 범위는 기본 맵 이슈에서 실제 맵으로 바뀔 임시 배치다.
    /// </summary>
    public static class PlayerTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/PlayerMovementTest.unity"; // 만든 테스트 씬을 저장할 위치
        private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity"; // 카메라와 조명 설정을 가져올 원본 씬
        private const string ArtFolder = "Assets/Art/Placeholder"; // 임시 그림을 넣는 폴더
        private const string SquareSpritePath = ArtFolder + "/Square.png"; // 모든 블록과 플레이어에 쓰는 흰 사각형 그림
        private const string NoFrictionPath = "Assets/Settings/PlayerNoFriction.physicsMaterial2D"; // 플레이어가 벽에 붙지 않게 하는 마찰 0 재질
        private const string InputActionsPath = "Assets/Settings/FishwingControls.inputactions"; // PlayerInputReader에 연결할 입력 설정

        private const string SkillFolder = "Assets/Data/Skills"; // 스킬 에셋(내려찍기, 찌르기, 좌우 흔들기)이 있는 폴더

        // 1920x1080 기준: 100px = 1유닛, 화면 = 19.2 x 10.8 유닛
        private const float OrthoSize = 5.4f; // 카메라 세로 크기의 절반(유닛)
        // 맵 = 화면의 가로 2배 x 세로 2배
        private static readonly Rect WorldBounds = new Rect(-19.2f, -6f, 38.4f, 21.6f); // 지형 배치와 CameraFollow2D 경계에 함께 쓰는 맵 범위

        private static readonly Color GroundColor = new Color(0.62f, 0.42f, 0.27f); // 메인 발판 색
        private static readonly Color WallColor = new Color(0.3f, 0.25f, 0.22f); // 좌우 벽 색
        private static readonly Color WaterColor = new Color(0.45f, 0.78f, 0.92f, 0.85f); // 물 색 (반투명)
        private static readonly Color PlayerColor = new Color(0.95f, 0.45f, 0.2f); // 플레이어 색
        private static readonly Color ArmColor = new Color(0.25f, 0.6f, 0.95f); // 팔 색 (몸통과 구분되게)
        private static readonly Color RodColor = new Color(0.55f, 0.38f, 0.22f); // 낚싯대 색
        private static readonly Color LineColor = new Color(0.1f, 0.1f, 0.1f); // 낚싯줄 색
        private static readonly Color WeightColor = new Color(0.35f, 0.35f, 0.4f); // 줄 끝 추 색 (물고기 대신 임시)

        private static readonly Color DummyColor = new Color(0.9f, 0.75f, 0.35f); // 허수아비 색 (지푸라기 느낌)
        private static readonly Vector2 DummySize = new Vector2(0.8f, 1.5f); // 허수아비 크기(유닛). 플레이어와 비슷하게
        private const string EnemyPrefabFolder = "Assets/Prefabs/Enemies"; // 스폰매니저에 넣을 물고기 프리팹이 있는 폴더
        private static readonly (string name, float chance)[] SpawnChances = // 스폰매니저에 처음 넣을 물고기와 확률(%). 기본 무기 3종이 자주 나오게
        {
            ("Mackerel", 20f),
            ("Cod", 20f),
            ("Eel", 20f),
            ("Marlin", 10f),
            ("Blowfish", 10f),
            ("Hammerhead", 5f),
            ("FlyingFish", 15f),
        };
        private static readonly Vector2 SpawnerPosition = new Vector2(0f, -5.3f); // 스폰매니저 자리(물속, 맵 가운데). 여기서 좌우로 퍼져 나온다

        private const string ShopPrefabPath = "Assets/Prefabs/Shop.prefab"; // 맵에 놓을 상점
        private static readonly Vector2 ShopPosition = new Vector2(-14.4f, -2f); // 상점 자리(발판 왼쪽 끝, 윗면). 시작 위치 바로 옆

        private static readonly float[] DummyX = { -6f, -1f, 0.8f }; // 허수아비 x 위치. 하나는 혼자(찌르기), 둘은 붙여서(내려찍기 충격파) 놓는다

        private static readonly Vector2 BodySize = new Vector2(0.9f, 1.4f); // 몸통 크기(유닛). 충돌체도 같은 크기
        private static readonly Vector2 ShoulderOffset = new Vector2(0f, 0.3f); // 몸 중심에서 어깨(팔 회전축)까지
        private const float ArmLength = 1.05f; // 팔 길이(유닛). 낚싯대가 이 끝에 붙는다
        private const float RodLength = 1.44f; // 낚싯대 길이(유닛). 처음(1.8)의 80%. 끝에 RodTip이 있다
        private const float RodTiltAngle = 35f; // 팔 방향에서 낚싯대가 위로 꺾인 각도 (그림처럼 비스듬히 들게)

        #region Build - 메뉴 실행과 덮어쓰기 확인
        /// <summary>
        /// 메뉴를 눌렀을 때 실행된다. 기존 씬을 덮어써도 되는지 먼저 물어보고, 저장 안 된 씬도 확인한 뒤 BuildScene을 호출한다.
        /// 이유: 다시 만들면 씬에서 직접 바꾼 내용이 사라지므로 먼저 확인한다. 확인 창과 실제 작업을 나눠 창 없이도 만들 수 있게 했다.
        /// </summary>
        [MenuItem("Fishwing/플레이어 테스트 씬 만들기")]
        public static void Build()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog(
                    "플레이어 테스트 씬 만들기",
                    $"{ScenePath} 씬이 이미 있습니다.\n다시 만들면 이 씬에서 직접 바꾼 내용이 사라집니다.",
                    "덮어쓰기", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            BuildScene();
        }
        #endregion

        #region BuildScene - 테스트 씬 만들기
        /// <summary>
        /// 확인 창 없이 테스트 씬을 만들어 저장한다. Build가 호출한다. 기존 씬은 덮어쓰고 GUID(.meta)는 유지한다.
        /// BuildLevel로 지형을, BuildPlayer로 플레이어를 만들고, 카메라에 CameraFollow2D를 붙여 플레이어를 따라가게 연결한다.
        /// 이유: 씬을 지우고 다시 만들면 GUID가 바뀌어 빌드 설정이 깨지므로, 원본을 열어 구성한 뒤 같은 경로에 저장한다.
        /// </summary>
        private static void BuildScene()
        {
            if (!File.Exists(TemplateScenePath))
            {
                Debug.LogError($"원본 씬이 없습니다: {TemplateScenePath}");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath) == null)
            {
                Debug.LogError($"입력 액션 파일이 없습니다: {InputActionsPath}");
                return;
            }

            ApplyResolutionSettings();

            // SampleScene을 열어서 카메라/Global Light 2D 설정을 그대로 쓰고, 마지막에 ScenePath로 저장한다.
            // 기존 씬을 지우지 않으므로 GUID가 바뀌지 않고, 중간에 실패해도 기존 씬이 남는다.
            Scene scene = EditorSceneManager.OpenScene(TemplateScenePath, OpenSceneMode.Single);

            // OpenScene(Single)이 아직 참조되지 않은 에셋을 언로드하므로, 에셋은 씬을 연 뒤에 로드한다.
            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFrictionMaterial();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

            var level = new GameObject("Level").transform;
            BuildLevel(level, square);

            GameObject player = BuildPlayer(square, noFriction, actions, new Vector2(-12f, -1.2f), out Transform rodTip);
            BuildLineWeight(square, rodTip, player);

            Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = OrthoSize;
            cam.backgroundColor = new Color(0.86f, 0.93f, 0.97f);
            var follow = cam.GetComponent<CameraFollow2D>();
            if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow2D>();
            var so = new SerializedObject(follow);
            so.FindProperty("target").objectReferenceValue = player.transform;
            so.FindProperty("worldBounds").rectValue = WorldBounds;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddSkillTest(Object.FindAnyObjectByType<FishingLine>(), cam, square);
            AddSpawner();
            AddShop();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError($"씬을 저장하지 못했습니다: {ScenePath}");
                return;
            }
            AddToBuildSettings(ScenePath);
            Selection.activeGameObject = player;
            Debug.Log($"플레이어 테스트 씬을 만들었습니다: {ScenePath}");
        }
        #endregion

        #region AddSkillsToOpenScene - 열린 씬에 스킬 넣기
        /// <summary>
        /// 지금 열린 씬에 스킬 칸, 허수아비, 타격 연출을 더한다. 메뉴에서 실행하며, 이미 있는 것은 건드리지 않는다. 저장은 직접 한다(Ctrl+S).
        /// 이유: 테스트 씬을 다시 만들면 Inspector에서 맞춰 둔 값과 붙여 둔 물고기 그림이 사라진다.
        /// </summary>
        [MenuItem("Fishwing/열린 씬에 스킬과 허수아비 넣기")]
        public static void AddSkillsToOpenScene()
        {
            var line = Object.FindAnyObjectByType<FishingLine>(); // 스킬 칸을 붙일 찌
            Camera cam = Camera.main; // 타격 연출을 붙일 카메라
            if (line == null || cam == null)
            {
                Debug.LogError("열린 씬에 찌(FishingLine)나 메인 카메라가 없습니다. 플레이어 테스트 씬을 먼저 열어 주세요.");
                return;
            }
            AddSkillTest(line, cam, GetOrCreateSquareSprite());
            EditorSceneManager.MarkSceneDirty(line.gameObject.scene);
            Debug.Log("스킬과 허수아비를 넣었습니다. Ctrl+S로 씬을 저장하세요.");
        }
        #endregion

        #region AddFishingToOpenScene - 열린 씬에 낚시 넣기
        /// <summary>
        /// 지금 열린 씬의 찌에 낚시(FishingCatch)와 첫 획득 화면(FirstCatchReveal)을 붙인다. 메뉴에서 실행하며, 이미 있으면 건드리지 않는다. 저장은 직접 한다(Ctrl+S).
        /// 이유: 붙이지 않아도 실행하면 자동으로 붙지만, 그러면 Inspector에서 맞춘 값이 저장되지 않는다.
        /// </summary>
        [MenuItem("Fishwing/열린 씬에 낚시 넣기")]
        public static void AddFishingToOpenScene()
        {
            var line = Object.FindAnyObjectByType<FishingLine>(); // 낚시를 붙일 찌
            if (line == null)
            {
                Debug.LogError("열린 씬에 찌(FishingLine)가 없습니다. 플레이어 테스트 씬을 먼저 열어 주세요.");
                return;
            }
            if (line.GetComponent<FishingCatch>() == null) Undo.AddComponent<FishingCatch>(line.gameObject);
            if (line.GetComponent<FirstCatchReveal>() == null) Undo.AddComponent<FirstCatchReveal>(line.gameObject);
            EditorSceneManager.MarkSceneDirty(line.gameObject.scene);
            Selection.activeGameObject = line.gameObject;
            Debug.Log("찌에 낚시를 넣었습니다. Ctrl+S로 씬을 저장하세요.");
        }
        #endregion

        #region AddSkillTest - 스킬 칸, 연출, 허수아비 붙이기
        /// <summary>
        /// 찌에 MaceSkillSlots(때리기 판정 WeightHitter는 자동으로 붙음), 카메라에 HitFeedback을 붙이고 허수아비를 세운다.
        /// BuildScene과 AddSkillsToOpenScene이 호출한다. 이유: 새 씬과 기존 씬이 같은 구성이 되도록 한 곳에서 붙인다.
        /// </summary>
        private static void AddSkillTest(FishingLine line, Camera cam, Sprite square)
        {
            if (line.GetComponent<MaceSkillSlots>() == null)
            {
                var so = new SerializedObject(line.gameObject.AddComponent<MaceSkillSlots>());
                MaceSkill slam = LoadSkill("Slam"), stab = LoadSkill("Stab"), sweep = LoadSkill("Sweep");
                so.FindProperty("leftSkill").objectReferenceValue = slam;
                so.FindProperty("rightSkill").objectReferenceValue = stab;
                var list = so.FindProperty("swapList"); // Z/X로 바꿔 볼 목록
                list.arraySize = 3;
                list.GetArrayElementAtIndex(0).objectReferenceValue = slam;
                list.GetArrayElementAtIndex(1).objectReferenceValue = stab;
                list.GetArrayElementAtIndex(2).objectReferenceValue = sweep;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (line.GetComponent<FishingCatch>() == null) line.gameObject.AddComponent<FishingCatch>(); // 물고기가 없으면 스킬 대신 낚시
            if (line.GetComponent<FirstCatchReveal>() == null) line.gameObject.AddComponent<FirstCatchReveal>(); // 처음 얻은 생선을 크게 보여 주는 화면
            if (cam.GetComponent<HitFeedback>() == null) cam.gameObject.AddComponent<HitFeedback>();
            if (Object.FindAnyObjectByType<HitDummy>() != null) return;

            var group = new GameObject("Dummies").transform; // 허수아비를 한 번에 옮기거나 끌 수 있게 묶는다
            foreach (float x in DummyX)
            {
                var dummy = Block(group, "Dummy", square, new Vector2(x, -2f + DummySize.y * 0.5f), DummySize, DummyColor, true, 5); // 발판 윗면(-2)에 세운다
                var rb = dummy.AddComponent<Rigidbody2D>();
                rb.gravityScale = 3f; // 프로젝트 중력(9.81)만으로는 풍선처럼 천천히 떨어진다
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 빠르게 날아가다 발판을 뚫지 않게
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                dummy.AddComponent<HitDummy>();
            }
        }
        #endregion

        #region AddSpawnerToOpenScene - 열린 씬에 스폰매니저 넣기
        /// <summary>
        /// 지금 열린 씬에 스폰매니저와 플레이어 피격(PlayerHurt)을 더한다. 메뉴에서 실행하며, 이미 있으면 건드리지 않는다. 저장은 직접 한다(Ctrl+S).
        /// 이유: 테스트 씬을 다시 만들면 Inspector에서 맞춰 둔 값과 붙여 둔 물고기 그림이 사라진다.
        /// </summary>
        [MenuItem("Fishwing/열린 씬에 스폰매니저 넣기")]
        public static void AddSpawnerToOpenScene()
        {
            if (Object.FindAnyObjectByType<PlayerController2D>() == null)
            {
                Debug.LogError("열린 씬에 플레이어가 없습니다. 플레이어 테스트 씬을 먼저 열어 주세요.");
                return;
            }
            var spawner = AddSpawner();
            EditorSceneManager.MarkSceneDirty(spawner.scene);
            Selection.activeGameObject = spawner;
            Debug.Log("스폰매니저를 넣었습니다. Ctrl+S로 씬을 저장하세요.");
        }
        #endregion

        #region AddSpawner - 스폰매니저 만들기
        /// <summary>
        /// 플레이어에 PlayerHurt를 붙이고, 물고기 프리팹 7종과 확률을 넣은 SpawnManager를 물속에 놓는다. BuildScene과 AddSpawnerToOpenScene이 호출한다.
        /// 이유: 물고기를 씬에 직접 놓지 않고 프리팹으로 두어야, 값을 한 번 고치면 새로 나오는 물고기에 모두 적용된다.
        /// </summary>
        private static GameObject AddSpawner()
        {
            var player = Object.FindAnyObjectByType<PlayerController2D>(); // 몬스터에게 맞을 플레이어
            if (player != null && player.GetComponent<PlayerHurt>() == null) player.gameObject.AddComponent<PlayerHurt>();
            var existing = Object.FindAnyObjectByType<SpawnManager>(); // 이미 놓인 스폰매니저
            if (existing != null) return existing.gameObject;

            var go = new GameObject("SpawnManager");
            go.transform.position = SpawnerPosition;
            var so = new SerializedObject(go.AddComponent<SpawnManager>());
            var list = so.FindProperty("monsters"); // Inspector의 물고기 목록
            list.arraySize = SpawnChances.Length;
            for (int i = 0; i < SpawnChances.Length; i++)
            {
                string path = $"{EnemyPrefabFolder}/{SpawnChances[i].name}.prefab"; // 이 물고기의 프리팹 경로
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) Debug.LogError($"물고기 프리팹이 없습니다: {path}");
                var entry = list.GetArrayElementAtIndex(i); // 목록 한 줄
                entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                entry.FindPropertyRelative("chance").floatValue = SpawnChances[i].chance;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }
        #endregion

        #region AddShopToOpenScene - 열린 씬에 상점 넣기
        /// <summary>
        /// 지금 열린 씬에 상점과 지갑을 더한다. 메뉴에서 실행하며, 이미 있으면 건드리지 않는다. 저장은 직접 한다(Ctrl+S).
        /// 이유: 테스트 씬을 다시 만들면 Inspector에서 맞춰 둔 값이 사라진다.
        /// </summary>
        [MenuItem("Fishwing/열린 씬에 상점 넣기")]
        public static void AddShopToOpenScene()
        {
            GameObject shop = AddShop();
            if (shop == null) return;
            EditorSceneManager.MarkSceneDirty(shop.scene);
            Selection.activeGameObject = shop;
            Debug.Log("상점을 넣었습니다. Ctrl+S로 씬을 저장하세요.");
        }
        #endregion

        #region AddShop - 상점 놓기
        /// <summary>
        /// 플레이어에 지갑(Wallet)을 붙이고 상점 프리팹을 시작 위치 옆에 놓는다. BuildScene과 AddShopToOpenScene이 호출한다.
        /// 지갑은 실행하면 자동으로 붙지만, 미리 붙여 두어야 Inspector에서 바꾼 값이 저장된다.
        /// </summary>
        private static GameObject AddShop()
        {
            var player = Object.FindAnyObjectByType<PlayerController2D>(); // 골드를 벌 플레이어
            if (player != null && player.GetComponent<Wallet>() == null) player.gameObject.AddComponent<Wallet>();
            var existing = Object.FindAnyObjectByType<Shop>(); // 이미 놓인 상점
            if (existing != null) return existing.gameObject;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"상점 프리팹이 없습니다: {ShopPrefabPath}");
                return null;
            }
            var shop = (GameObject)PrefabUtility.InstantiatePrefab(prefab); // 프리팹과 연결된 채로 놓아야 프리팹을 고치면 같이 바뀐다
            shop.transform.position = ShopPosition;
            return shop;
        }
        #endregion

        #region LoadSkill - 스킬 에셋 불러오기
        /// <summary>
        /// SkillFolder에서 이름으로 스킬 에셋을 불러온다. AddSkillTest가 호출한다.
        /// 이유: 없으면 칸이 조용히 비어 버리므로 어느 파일이 없는지 에러로 알린다.
        /// </summary>
        private static MaceSkill LoadSkill(string fileName)
        {
            var skill = AssetDatabase.LoadAssetAtPath<MaceSkill>($"{SkillFolder}/{fileName}.asset");
            if (skill == null) Debug.LogError($"스킬 에셋이 없습니다: {SkillFolder}/{fileName}.asset");
            return skill;
        }
        #endregion

        #region BuildLevel - 지형 배치
        /// <summary>
        /// 물, 메인 발판, 좌우 벽을 배치한다. BuildScene이 호출하고, 블록은 모두 Block으로 만든다.
        /// 이유: 손으로 놓지 않고 코드로 배치하면 언제든 같은 테스트 지형을 다시 만들 수 있다.
        /// </summary>
        private static void BuildLevel(Transform parent, Sprite square)
        {
            float left = WorldBounds.xMin, right = WorldBounds.xMax;
            float bottom = WorldBounds.yMin, top = WorldBounds.yMax;

            // 물 (장식, 충돌 없음) - 떨어지면 리스폰
            Block(parent, "Water", square, new Vector2(0f, bottom + 0.75f), new Vector2(WorldBounds.width, 1.5f), WaterColor, false, -1);

            // 그림처럼 물 위에 떠 있는 긴 발판 + 오른쪽 끝 턱. 양 끝에서 떨어지며 코요테 점프 테스트
            Block(parent, "MainPlatform", square, new Vector2(-1f, -2.5f), new Vector2(30f, 1f), GroundColor);
            Block(parent, "MainPlatform_Lip", square, new Vector2(13.5f, -1.5f), new Vector2(1f, 1f), GroundColor);
            Block(parent, "MainPlatform_LegL", square, new Vector2(-15.5f, -3.5f), new Vector2(1f, 1f), GroundColor);
            Block(parent, "MainPlatform_LegR", square, new Vector2(13.5f, -3.5f), new Vector2(1f, 1f), GroundColor);

            // 맵 양옆 벽
            Block(parent, "Wall_Left", square, new Vector2(left + 0.25f, (bottom + top) * 0.5f + 1f), new Vector2(0.5f, WorldBounds.height - 2f), WallColor);
            Block(parent, "Wall_Right", square, new Vector2(right - 0.25f, (bottom + top) * 0.5f + 1f), new Vector2(0.5f, WorldBounds.height - 2f), WallColor);
        }
        #endregion

        #region BuildPlayer - 플레이어 만들기
        /// <summary>
        /// 플레이어 오브젝트를 만들고 필요한 컴포넌트를 모두 붙인다. BuildScene이 호출한다.
        /// PlayerInputReader에 입력 설정을, PlayerController2D에 낙사 높이를 넣고, 만든 오브젝트는 카메라 대상이 된다.
        /// 이유: private 필드는 코드에서 직접 넣을 수 없어 SerializedObject로 값을 넣는다. 이렇게 하면 필드를 public으로 열지 않아도 된다.
        /// </summary>
        private static GameObject BuildPlayer(Sprite square, PhysicsMaterial2D material, InputActionAsset actions, Vector2 position,
            out Transform rodTip)
        {
            var go = new GameObject("Player");
            go.transform.position = position;

            // 몸통 그림은 자식에 둔다. 루트 scale을 1로 둬야 팔이 회전할 때 찌그러지지 않는다.
            Block(go.transform, "Body", square, position, BodySize, PlayerColor, false, 10);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = BodySize;
            col.sharedMaterial = material;

            var reader = go.AddComponent<PlayerInputReader>();
            var so = new SerializedObject(reader);
            so.FindProperty("actions").objectReferenceValue = actions;
            so.ApplyModifiedPropertiesWithoutUndo();

            go.AddComponent<PlayerStats>(); // 캐릭터를 고르는 칸. 비워 두면 Inspector 값 그대로 움직인다
            var controller = go.AddComponent<PlayerController2D>();
            var cso = new SerializedObject(controller);
            cso.FindProperty("fallLimitY").floatValue = WorldBounds.yMin + 1f; // 물에 빠지면 리스폰
            cso.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<PlayerActionSlots>();

            Transform armPivot = BuildArmAndRod(go.transform, square, out rodTip);
            var aim = go.AddComponent<PlayerArmAim>();
            var aso = new SerializedObject(aim);
            aso.FindProperty("armPivot").objectReferenceValue = armPivot;
            aso.FindProperty("rod").objectReferenceValue = rodTip.parent; // RodTip의 부모가 Rod
            aso.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }
        #endregion

        #region BuildArmAndRod - 팔과 낚싯대 만들기
        /// <summary>
        /// 어깨(ArmPivot) 아래에 팔과 낚싯대를, 낚싯대 끝에 RodTip을 만든다. BuildPlayer가 호출한다.
        /// ArmPivot은 PlayerArmAim이 마우스 쪽으로 돌리고, RodTip은 FishingLine이 줄 시작점으로 쓴다.
        /// 이유: 회전축(어깨)과 그림을 나눠야 그림 scale이 회전에 섞이지 않고, 낚싯대를 팔 자식으로 두면 따로 계산하지 않아도 같이 돈다.
        /// </summary>
        private static Transform BuildArmAndRod(Transform player, Sprite square, out Transform rodTip)
        {
            var pivot = new GameObject("ArmPivot").transform;
            pivot.SetParent(player, false);
            pivot.localPosition = ShoulderOffset;

            var arm = Block(pivot, "Arm", square, Vector2.zero, new Vector2(ArmLength, 0.18f), ArmColor, false, 12);
            arm.transform.localPosition = new Vector3(ArmLength * 0.5f, 0f, 0f);

            var rod = new GameObject("Rod").transform;
            rod.SetParent(pivot, false);
            rod.localPosition = new Vector3(ArmLength - 0.05f, 0f, 0f); // 손 위치
            rod.localRotation = Quaternion.Euler(0f, 0f, RodTiltAngle);

            var rodSprite = Block(rod, "RodSprite", square, Vector2.zero, new Vector2(RodLength, 0.08f), RodColor, false, 11);
            rodSprite.transform.localPosition = new Vector3(RodLength * 0.5f, 0f, 0f);

            rodTip = new GameObject("RodTip").transform;
            rodTip.SetParent(rod, false);
            rodTip.localPosition = new Vector3(RodLength, 0f, 0f);
            return pivot;
        }
        #endregion

        #region BuildLineWeight - 줄 끝 추 만들기
        /// <summary>
        /// 낚싯대 끝에 줄로 매달린 추(나중에 물고기로 바뀜)를 씬 최상위에 만든다. BuildScene이 플레이어를 만든 뒤 호출한다.
        /// FishingLine에 RodTip과 플레이어 충돌체를 넣어, 줄이 낚싯대 끝을 따라가고 플레이어 몸에는 걸리지 않게 한다.
        /// 이유: 추 위치는 FishingLine이 줄 시뮬레이션으로 직접 정하므로, 플레이어 자식으로 두면 플레이어 이동이 한 번 더 더해져 어긋난다.
        /// 줄 재질은 몸통 SpriteRenderer의 기본 재질을 빌려 써서, 렌더 파이프라인이 달라도 분홍색으로 깨지지 않는다.
        /// </summary>
        private static void BuildLineWeight(Sprite square, Transform rodTip, GameObject player)
        {
            var go = Block(null, "LineWeight", square, (Vector2)rodTip.position + Vector2.down, new Vector2(0.4f, 0.4f), WeightColor, false, 11);
            go.AddComponent<CircleCollider2D>();

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic; // 위치는 FishingLine이 줄 시뮬레이션으로 직접 정한다

            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = player.GetComponentInChildren<SpriteRenderer>().sharedMaterial;
            line.startColor = line.endColor = LineColor;
            line.startWidth = line.endWidth = 0.04f;
            line.numCornerVertices = 2; // 마디가 꺾이는 곳을 둥글게 그린다
            line.sortingOrder = 9;

            var fishing = go.AddComponent<FishingLine>();
            var so = new SerializedObject(fishing);
            so.FindProperty("rodTip").objectReferenceValue = rodTip;
            var ignore = so.FindProperty("ignoreColliders");
            ignore.arraySize = 1;
            ignore.GetArrayElementAtIndex(0).objectReferenceValue = player.GetComponent<Collider2D>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        #endregion

        #region Block - 사각형 블록 만들기
        /// <summary>
        /// 색이 있는 사각형 하나를 만든다. BuildLevel이 지형 조각마다 호출한다. solid가 true면 밟을 수 있게 충돌체를 붙인다.
        /// 이유: 크기 1짜리 그림을 scale로 늘려 쓰면 그림 하나로 모든 크기의 지형을 만들 수 있고 충돌체 크기도 같이 맞는다.
        /// </summary>
        private static GameObject Block(Transform parent, string name, Sprite square, Vector2 center, Vector2 size,
            Color color, bool solid = true, int sortingOrder = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            if (solid) go.AddComponent<BoxCollider2D>();
            return go;
        }
        #endregion

        #region GetOrCreateSquareSprite - 사각형 그림 준비
        /// <summary>
        /// 흰 사각형 그림을 불러오고, 없으면 만든다. BuildScene이 호출하고 Block과 BuildPlayer가 이 그림에 색을 입혀 쓴다.
        /// 이유: 그림 파일이 없어도 메뉴만 누르면 되게 코드로 만든다. 32픽셀을 1유닛으로 맞춰 scale 값이 곧 유닛 크기가 된다.
        /// </summary>
        private static Sprite GetOrCreateSquareSprite()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder("Assets/Art", "Placeholder");

            if (!File.Exists(SquareSpritePath))
            {
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var pixels = Enumerable.Repeat(Color.white, 32 * 32).ToArray();
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(SquareSpritePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SquareSpritePath);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(SquareSpritePath);
            if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, 32f))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32f; // 1유닛 = 1칸
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
        }
        #endregion

        #region GetOrCreateNoFrictionMaterial - 마찰 0 재질 준비
        /// <summary>
        /// 마찰 0 재질을 불러오고, 없으면 만든다. BuildScene이 호출하고 BuildPlayer가 플레이어 충돌체에 넣는다.
        /// 이유: 마찰이 있으면 공중에서 벽 쪽으로 키를 누를 때 플레이어가 벽에 붙어 떨어지지 않는다.
        /// </summary>
        private static PhysicsMaterial2D GetOrCreateNoFrictionMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (mat != null) return mat;

            // 벽에 붙어서 안 떨어지는 문제를 막기 위해 마찰 0
            mat = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(mat, NoFrictionPath);
            return mat;
        }
        #endregion

        #region ApplyResolutionSettings - 기본 해상도 설정
        /// <summary>
        /// 게임 기본 해상도를 1920x1080으로 맞춘다. BuildScene이 호출하며, OrthoSize가 이 해상도를 기준으로 한다.
        /// 이유: 해상도 비율이 달라지면 화면에 보이는 맵 범위가 달라져 테스트 결과를 비교하기 어렵다.
        /// </summary>
        private static void ApplyResolutionSettings()
        {
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
        }
        #endregion

        #region AddToBuildSettings - 빌드 목록에 등록
        /// <summary>
        /// 테스트 씬을 빌드 목록에 넣는다. BuildScene이 저장한 뒤 호출한다. 이미 있으면 현재 GUID로 갱신하고 켜짐 상태는 유지한다.
        /// 이유: 경로만 확인하고 넘어가면 옛 GUID가 남을 수 있어, 이미 있는 항목도 새로 만들어 바꾼다.
        /// </summary>
        private static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var entry = new EditorBuildSettingsScene(path, true); // 현재 GUID로 만들어진다
            int index = scenes.FindIndex(s => s.path == path);
            if (index >= 0)
            {
                entry.enabled = scenes[index].enabled;
                scenes[index] = entry;
            }
            else
            {
                scenes.Insert(0, entry);
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        #endregion
    }
}
