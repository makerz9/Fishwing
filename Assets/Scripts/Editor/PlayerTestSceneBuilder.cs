using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fishwing.CameraSystem;
using Fishwing.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Fishwing.EditorTools
{
    /// <summary>
    /// 메뉴 Fishwing > 플레이어 테스트 씬 만들기.
    /// 사각형 플레이어, 화면 2배 크기 테스트 지형, 추적 카메라가 들어간 씬을 새로 만든다.
    /// 지형/카메라 범위는 기본 맵 이슈에서 실제 맵으로 바뀔 임시 배치다.
    /// </summary>
    public static class PlayerTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/PlayerMovementTest.unity";
        private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ArtFolder = "Assets/Art/Placeholder";
        private const string SquareSpritePath = ArtFolder + "/Square.png";
        private const string NoFrictionPath = "Assets/Settings/PlayerNoFriction.physicsMaterial2D";
        private const string InputActionsPath = "Assets/Settings/FishwingControls.inputactions";

        // 1920x1080 기준: 100px = 1유닛, 화면 = 19.2 x 10.8 유닛
        private const float OrthoSize = 5.4f;
        // 맵 = 화면의 가로 2배 x 세로 2배
        private static readonly Rect WorldBounds = new Rect(-19.2f, -6f, 38.4f, 21.6f);

        private static readonly Color GroundColor = new Color(0.62f, 0.42f, 0.27f);
        private static readonly Color PlatformColor = new Color(0.75f, 0.55f, 0.35f);
        private static readonly Color WallColor = new Color(0.3f, 0.25f, 0.22f);
        private static readonly Color WaterColor = new Color(0.45f, 0.78f, 0.92f, 0.85f);
        private static readonly Color PlayerColor = new Color(0.95f, 0.45f, 0.2f);

        [MenuItem("Fishwing/플레이어 테스트 씬 만들기")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ApplyResolutionSettings();
            if (AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath) == null)
            {
                Debug.LogError($"입력 액션 파일이 없습니다: {InputActionsPath}");
                return;
            }

            // SampleScene을 복사해서 카메라/Global Light 2D 설정을 그대로 쓴다.
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.CopyAsset(TemplateScenePath, ScenePath);
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // OpenScene(Single)이 아직 참조되지 않은 에셋을 언로드하므로, 에셋은 씬을 연 뒤에 로드한다.
            Sprite square = GetOrCreateSquareSprite();
            PhysicsMaterial2D noFriction = GetOrCreateNoFrictionMaterial();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

            var level = new GameObject("Level").transform;
            BuildLevel(level, square);

            GameObject player = BuildPlayer(square, noFriction, actions, new Vector2(-12f, -1.2f));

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

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettings(ScenePath);
            Selection.activeGameObject = player;
            Debug.Log($"플레이어 테스트 씬을 만들었습니다: {ScenePath}");
        }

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

            // 위로 올라가는 발판들 (세로 스크롤 테스트). 간격 3유닛 < 최대 점프 4유닛, > 짧은 점프 2유닛
            Block(parent, "Step_1", square, new Vector2(-7f, 0.5f), new Vector2(5f, 0.5f), PlatformColor);
            Block(parent, "Step_2", square, new Vector2(-1f, 3.5f), new Vector2(4f, 0.5f), PlatformColor);
            Block(parent, "Step_3", square, new Vector2(5.5f, 6.5f), new Vector2(5f, 0.5f), PlatformColor);
            Block(parent, "Step_4", square, new Vector2(12f, 9.5f), new Vector2(4f, 0.5f), PlatformColor);
            Block(parent, "Step_5", square, new Vector2(4f, 12.5f), new Vector2(7f, 0.5f), PlatformColor);
            Block(parent, "Step_Low", square, new Vector2(8f, 0f), new Vector2(3f, 0.5f), PlatformColor);

            // 맵 양옆 벽과 천장
            Block(parent, "Wall_Left", square, new Vector2(left + 0.25f, (bottom + top) * 0.5f + 1f), new Vector2(0.5f, WorldBounds.height - 2f), WallColor);
            Block(parent, "Wall_Right", square, new Vector2(right - 0.25f, (bottom + top) * 0.5f + 1f), new Vector2(0.5f, WorldBounds.height - 2f), WallColor);
            Block(parent, "Ceiling", square, new Vector2(0f, top - 0.25f), new Vector2(WorldBounds.width, 0.5f), WallColor);
        }

        private static GameObject BuildPlayer(Sprite square, PhysicsMaterial2D material, InputActionAsset actions, Vector2 position)
        {
            var go = new GameObject("Player");
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = PlayerColor;
            sr.sortingOrder = 10;
            go.transform.localScale = new Vector3(0.9f, 1.4f, 1f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            var col = go.AddComponent<BoxCollider2D>();
            col.sharedMaterial = material;

            var reader = go.AddComponent<PlayerInputReader>();
            var so = new SerializedObject(reader);
            so.FindProperty("actions").objectReferenceValue = actions;
            so.ApplyModifiedPropertiesWithoutUndo();

            var controller = go.AddComponent<PlayerController2D>();
            var cso = new SerializedObject(controller);
            cso.FindProperty("fallLimitY").floatValue = WorldBounds.yMin + 1f; // 물에 빠지면 리스폰
            cso.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<PlayerActionSlots>();
            return go;
        }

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

        private static PhysicsMaterial2D GetOrCreateNoFrictionMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (mat != null) return mat;

            // 벽에 붙어서 안 떨어지는 문제를 막기 위해 마찰 0
            mat = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(mat, NoFrictionPath);
            return mat;
        }

        private static void ApplyResolutionSettings()
        {
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Any(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
