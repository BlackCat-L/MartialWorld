#if UNITY_EDITOR
using System.IO;
using EdgeGap.Gameplay.Actors;
using EdgeGap.Gameplay.LevelFlow;
using EdgeGap.Presentation.CameraRig;
using EdgeGap.Presentation.Ui;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Builds v0.1 MainMenu + L01 whitebox scenes (geometry + UI shells).
    /// Menu: EdgeGap/Build Whitebox Scenes
    /// </summary>
    public static class EdgeGapWhiteboxSceneBuilder
    {
        const string MainMenuPath = "Assets/_Game/Stages/Boot/MainMenu.scene";
        const string L01Path = "Assets/_Game/Stages/L01_Inn/L01_Inn.scene";
        const string MatFloor = "Assets/_Game/Materials/Whitebox/WB_Floor.mat";
        const string MatWall = "Assets/_Game/Materials/Whitebox/WB_Wall.mat";
        const string MatPlayer = "Assets/_Game/Materials/Whitebox/WB_Player.mat";
        const string MatWeapon = "Assets/_Game/Materials/Whitebox/WB_Weapon.mat";
        const string MatDummy = "Assets/_Game/Materials/Whitebox/WB_Dummy.mat";
        const string MatBreakable = "Assets/_Game/Materials/Whitebox/WB_Breakable.mat";
        const string MatAccent = "Assets/_Game/Materials/Whitebox/WB_Accent.mat";

        [MenuItem("武林世界/白盒/生成全部白盒场景", false, 50)]
        public static void BuildAll()
        {
            EnsureFolders();
            TintMaterials();
            BuildMainMenu();
            BuildL01();
            EdgeGapBuildScenesSetup.Setup();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EdgeGap] Whitebox scenes built: MainMenu + L01_Inn.");
        }

        [MenuItem("武林世界/白盒/仅生成 L01 白盒", false, 51)]
        public static void BuildL01Only()
        {
            EnsureFolders();
            TintMaterials();
            BuildL01();
            EdgeGapBuildScenesSetup.Setup();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EdgeGap] L01_Inn whitebox built.");
        }

        // Intentionally no InitializeOnLoad auto-build (blocks editor / fights GladeKit).
        // Run manually: EdgeGap > Build Whitebox Scenes

        static void EnsureFolders()
        {
            EnsureFolder("Assets/_Game/Stages/Boot");
            EnsureFolder("Assets/_Game/Stages/L01_Inn");
            EnsureFolder("Assets/_Game/Materials/Whitebox");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void TintMaterials()
        {
            SetBaseColor(MatFloor, new Color(0.22f, 0.20f, 0.18f));
            SetBaseColor(MatWall, new Color(0.35f, 0.32f, 0.28f));
            SetBaseColor(MatPlayer, new Color(0.55f, 0.62f, 0.72f));
            SetBaseColor(MatWeapon, new Color(0.72f, 0.70f, 0.66f));
            SetBaseColor(MatDummy, new Color(0.55f, 0.38f, 0.22f));
            SetBaseColor(MatBreakable, new Color(0.48f, 0.34f, 0.22f));
            SetBaseColor(MatAccent, new Color(0.78f, 0.52f, 0.28f));
        }

        static void SetBaseColor(string path, Color color)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
                return;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
        }

        static void BuildMainMenu()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                var light = Object.FindObjectOfType<Light>();
                if (light != null)
                {
                    light.color = new Color(1f, 0.92f, 0.82f);
                    light.intensity = 0.85f;
                    light.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
                }
            }

            EnsureEventSystem();
            var canvas = CreateCanvas("MainMenuCanvas");
            var root = CreateUiPanel(canvas.transform, "Root", new Color(0.06f, 0.05f, 0.045f, 0.92f),
                stretch: true);

            CreateTmp(root.transform, "BrandTitle", "刃隙", 72, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(720, 100),
                new Color(0.93f, 0.88f, 0.78f));

            CreateTmp(root.transform, "Subtitle", "EDGEGAP  ·  第一关试玩", 22, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(520, 40),
                new Color(0.72f, 0.66f, 0.55f));

            var startBtn = CreateButton(root.transform, "StartButton", "开始第一关",
                new Vector2(0.5f, 0.42f), new Vector2(280, 56));
            var quitBtn = CreateButton(root.transform, "QuitButton", "退出",
                new Vector2(0.5f, 0.30f), new Vector2(280, 48));

            var controllerGo = new GameObject("MainMenuController");
            var controller = controllerGo.AddComponent<MainMenuController>();
            var so = new SerializedObject(controller);
            so.FindProperty("startButton").objectReferenceValue = startBtn;
            so.FindProperty("quitButton").objectReferenceValue = quitBtn;
            so.FindProperty("levelSceneName").stringValue = "L01_Inn";
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MainMenuPath);
        }

        static void BuildL01()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var light = Object.FindObjectOfType<Light>();
            if (light != null)
            {
                light.color = new Color(0.72f, 0.78f, 0.95f);
                light.intensity = 1.1f;
                light.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                light.shadows = LightShadows.Soft;
            }

            var env = new GameObject("Environment");
            var tutorial = new GameObject("TutorialZone");
            tutorial.transform.SetParent(env.transform);
            tutorial.transform.position = new Vector3(0f, 0f, -12f);

            var inn = new GameObject("InnZone");
            inn.transform.SetParent(env.transform);
            inn.transform.position = new Vector3(0f, 0f, 10f);

            // Ground
            var floor = CreatePrim("Floor", PrimitiveType.Cube, env.transform,
                new Vector3(0f, -0.25f, 0f), new Vector3(40f, 0.5f, 48f), MatFloor);

            // Tutorial arena ring
            CreatePrim("TutorialPad", PrimitiveType.Cube, tutorial.transform,
                new Vector3(0f, 0.02f, 0f), new Vector3(12f, 0.05f, 12f), MatAccent);

            var dummy = CreatePrim("TrainingDummy", PrimitiveType.Cylinder, tutorial.transform,
                new Vector3(0f, 1f, 2.5f), new Vector3(0.7f, 1f, 0.7f), MatDummy);
            dummy.name = "TrainingDummy";

            // Inn courtyard walls
            CreatePrim("Wall_N", PrimitiveType.Cube, inn.transform,
                new Vector3(0f, 1.5f, 10f), new Vector3(22f, 3f, 0.6f), MatWall);
            CreatePrim("Wall_S", PrimitiveType.Cube, inn.transform,
                new Vector3(0f, 1.5f, -10f), new Vector3(22f, 3f, 0.6f), MatWall);
            CreatePrim("Wall_E", PrimitiveType.Cube, inn.transform,
                new Vector3(10.5f, 1.5f, 0f), new Vector3(0.6f, 3f, 20f), MatWall);
            CreatePrim("Wall_W", PrimitiveType.Cube, inn.transform,
                new Vector3(-10.5f, 1.5f, 0f), new Vector3(0.6f, 3f, 20f), MatWall);
            // Gate opening on south wall toward tutorial
            Object.DestroyImmediate(GameObject.Find("Wall_S"));
            CreatePrim("Wall_S_L", PrimitiveType.Cube, inn.transform,
                new Vector3(-6.5f, 1.5f, -10f), new Vector3(8f, 3f, 0.6f), MatWall);
            CreatePrim("Wall_S_R", PrimitiveType.Cube, inn.transform,
                new Vector3(6.5f, 1.5f, -10f), new Vector3(8f, 3f, 0.6f), MatWall);

            // Breakable props
            var props = new GameObject("Breakables");
            props.transform.SetParent(inn.transform);
            CreatePrim("Table_01", PrimitiveType.Cube, props.transform,
                new Vector3(-3f, 0.45f, 2f), new Vector3(1.6f, 0.9f, 0.9f), MatBreakable);
            CreatePrim("Table_02", PrimitiveType.Cube, props.transform,
                new Vector3(3.2f, 0.45f, -1.5f), new Vector3(1.4f, 0.9f, 0.8f), MatBreakable);
            CreatePrim("Crate_01", PrimitiveType.Cube, props.transform,
                new Vector3(5f, 0.5f, 4f), new Vector3(1f, 1f, 1f), MatBreakable);
            CreatePrim("Crate_02", PrimitiveType.Cube, props.transform,
                new Vector3(-5.5f, 0.5f, -3f), new Vector3(1f, 1f, 1f), MatBreakable);
            CreatePrim("Jug_01", PrimitiveType.Cylinder, props.transform,
                new Vector3(-1f, 0.45f, 5f), new Vector3(0.45f, 0.45f, 0.45f), MatAccent);

            // Spawns
            var spawns = new GameObject("Spawns");
            var playerSpawn = new GameObject("PlayerSpawn");
            playerSpawn.transform.SetParent(spawns.transform);
            playerSpawn.transform.position = new Vector3(0f, 0f, -14f);

            var enemyA = new GameObject("EnemySpawn_A");
            enemyA.transform.SetParent(spawns.transform);
            enemyA.transform.position = new Vector3(-4f, 0f, 12f);

            var enemyB = new GameObject("EnemySpawn_B");
            enemyB.transform.SetParent(spawns.transform);
            enemyB.transform.position = new Vector3(4f, 0f, 14f);

            var enemyC = new GameObject("EnemySpawn_C");
            enemyC.transform.SetParent(spawns.transform);
            enemyC.transform.position = new Vector3(0f, 0f, 16f);

            var bootstrapGo = new GameObject("L01LevelBootstrap");
            var bootstrap = bootstrapGo.AddComponent<L01LevelBootstrap>();
            var bso = new SerializedObject(bootstrap);
            bso.FindProperty("tutorialZone").objectReferenceValue = tutorial.transform;
            bso.FindProperty("innZone").objectReferenceValue = inn.transform;
            bso.FindProperty("playerSpawn").objectReferenceValue = playerSpawn.transform;
            bso.FindProperty("dummyAnchor").objectReferenceValue = dummy.transform;
            var enemyProp = bso.FindProperty("enemySpawns");
            enemyProp.arraySize = 3;
            enemyProp.GetArrayElementAtIndex(0).objectReferenceValue = enemyA.transform;
            enemyProp.GetArrayElementAtIndex(1).objectReferenceValue = enemyB.transform;
            enemyProp.GetArrayElementAtIndex(2).objectReferenceValue = enemyC.transform;
            bso.ApplyModifiedPropertiesWithoutUndo();

            // Player
            var player = CreatePrim("Player", PrimitiveType.Capsule, null,
                playerSpawn.transform.position + Vector3.up, new Vector3(1f, 1f, 1f), MatPlayer);
            Object.DestroyImmediate(player.GetComponent<Collider>());
            var cc = player.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0f, 0f);
            player.AddComponent<PlayerMotor>();
            try { player.tag = "Player"; }
            catch (UnityException) { /* tag may be missing in fresh project */ }

            var blade = CreatePrim("Blade", PrimitiveType.Cube, player.transform,
                new Vector3(0.35f, 0.35f, 0.55f), new Vector3(0.08f, 0.08f, 1.35f), MatWeapon);
            blade.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);

            // Camera follow
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                cam = camGo.AddComponent<Camera>();
                cam.tag = "MainCamera";
                camGo.AddComponent<AudioListener>();
            }
            cam.transform.position = player.transform.position + new Vector3(0f, 3.5f, -6.5f);
            cam.transform.LookAt(player.transform.position + Vector3.up * 1.4f);
            var follow = cam.gameObject.AddComponent<ThirdPersonCameraFollow>();
            var fso = new SerializedObject(follow);
            fso.FindProperty("target").objectReferenceValue = player.transform;
            fso.ApplyModifiedPropertiesWithoutUndo();

            var motor = player.GetComponent<PlayerMotor>();
            var mso = new SerializedObject(motor);
            mso.FindProperty("cameraPivot").objectReferenceValue = cam.transform;
            mso.ApplyModifiedPropertiesWithoutUndo();

            BuildHud();
            EditorSceneManager.SaveScene(scene, L01Path);
        }

        static void BuildHud()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("HudCanvas");

            var hpBg = CreateUiPanel(canvas.transform, "HpBarBg",
                new Color(0.1f, 0.1f, 0.1f, 0.75f), stretch: false);
            SetRect(hpBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(280f, 22f));

            var hpFillGo = new GameObject("HpFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hpFillGo.transform.SetParent(hpBg.transform, false);
            var hpFill = hpFillGo.GetComponent<Image>();
            hpFill.color = new Color(0.78f, 0.28f, 0.22f, 1f);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = 1f;
            var hpRt = hpFillGo.GetComponent<RectTransform>();
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.one;
            hpRt.offsetMin = new Vector2(2f, 2f);
            hpRt.offsetMax = new Vector2(-2f, -2f);

            var weaponLabel = CreateTmp(canvas.transform, "WeaponLabel", "Weapon: Blade", 20,
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280, 28),
                new Color(0.92f, 0.88f, 0.8f), new Vector2(16f, -48f));

            var objectiveLabel = CreateTmp(canvas.transform, "ObjectiveLabel",
                "Tutorial: approach dummy, then enter the inn", 18,
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(560, 28),
                new Color(0.78f, 0.74f, 0.66f), new Vector2(16f, -78f));

            var result = CreateUiPanel(canvas.transform, "ResultPanel",
                new Color(0.05f, 0.045f, 0.04f, 0.92f), stretch: true);
            var resultTitle = CreateTmp(result.transform, "ResultTitle", "Victory", 48,
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f),
                new Vector2(480, 90), new Color(0.95f, 0.9f, 0.8f));
            var retryButton = CreateButton(result.transform, "RetryButton", "Retry",
                new Vector2(0.5f, 0.42f), new Vector2(240, 48));
            var menuButton = CreateButton(result.transform, "MenuButton", "Main Menu",
                new Vector2(0.5f, 0.30f), new Vector2(240, 48));

            var hudGo = new GameObject("HudView");
            var hud = hudGo.AddComponent<HudView>();
            var hso = new SerializedObject(hud);
            hso.FindProperty("hpFill").objectReferenceValue = hpFill;
            hso.FindProperty("weaponLabel").objectReferenceValue = weaponLabel;
            hso.FindProperty("objectiveLabel").objectReferenceValue = objectiveLabel;
            hso.ApplyModifiedPropertiesWithoutUndo();

            var resultGo = new GameObject("MatchResultView");
            var resultView = resultGo.AddComponent<MatchResultView>();
            var rso = new SerializedObject(resultView);
            rso.FindProperty("rootPanel").objectReferenceValue = result;
            rso.FindProperty("titleLabel").objectReferenceValue = resultTitle;
            rso.FindProperty("retryButton").objectReferenceValue = retryButton;
            rso.FindProperty("menuButton").objectReferenceValue = menuButton;
            rso.ApplyModifiedPropertiesWithoutUndo();

            // Hide after wiring — GameObject.Find cannot see inactive objects.
            result.SetActive(false);
        }

        static GameObject CreatePrim(string name, PrimitiveType type, Transform parent,
            Vector3 localPos, Vector3 scale, string matPath)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null)
                go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                var renderer = go.GetComponent<MeshRenderer>();
                if (renderer != null)
                    renderer.sharedMaterial = mat;
            }
            return go;
        }

        static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null)
                return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.name = "EventSystem";
        }

        static GameObject CreateUiPanel(Transform parent, string name, Color color, bool stretch)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var rt = go.GetComponent<RectTransform>();
            if (stretch)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.one;
            }
            return go;
        }

        static void SetRect(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMin.y);
            if (Mathf.Approximately(anchorMin.x, 0f) && Mathf.Approximately(anchorMin.y, 1f))
                rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        static TMP_Text CreateTmp(Transform parent, string name, string text, float fontSize,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, Color color,
            Vector2? anchoredPos = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            if (Mathf.Approximately(anchorMin.x, 0f) && Mathf.Approximately(anchorMin.y, 1f))
                rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos ?? Vector2.zero;
            return tmp;
        }

        static Button CreateButton(Transform parent, string name, string label, Vector2 anchorPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = new Color(0.28f, 0.22f, 0.16f, 1f);
            var btn = go.GetComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.4f, 0.32f, 0.22f, 1f);
            colors.pressedColor = new Color(0.18f, 0.14f, 0.1f, 1f);
            btn.colors = colors;

            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, anchorPos.y);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 0f);
            // reinterpret: anchorPos.x unused; y is normalized anchor
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, anchorPos.y);
            rt.sizeDelta = size;

            CreateTmp(go.transform, "Label", label, 24, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), size,
                new Color(0.95f, 0.9f, 0.82f));
            return btn;
        }
    }
}
#endif
