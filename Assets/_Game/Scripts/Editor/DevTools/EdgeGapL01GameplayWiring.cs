#if UNITY_EDITOR
using System.IO;
using EdgeGap.Core.Data;
using EdgeGap.Core.Timeline;
using EdgeGap.Gameplay.Actors;
using EdgeGap.Gameplay.AI;
using EdgeGap.Gameplay.Breakables;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Gameplay.LevelFlow;
using EdgeGap.Gameplay.Weapons;
using EdgeGap.Presentation.Ui;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Wires dagger loot, enemy prefab, waves, and win/lose into L01.
    /// Menu: EdgeGap/Wire L01 Gameplay Loop
    /// </summary>
    public static class EdgeGapL01GameplayWiring
    {
        const string L01Path = "Assets/_Game/Stages/L01_Inn/L01_Inn.scene";
        const string BladePosePath = "Assets/_Game/Data/Poses/Pose_Blade_Light01.asset";
        const string DaggerPosePath = "Assets/_Game/Data/Poses/Pose_Dagger_Light01.asset";
        const string EnemyPrefabPath = "Assets/_Game/Prefabs/Characters/WB_Enemy.prefab";
        const string DaggerPickupPath = "Assets/_Game/Prefabs/Weapons/WB_DaggerPickup.prefab";
        const string TriggerPath = "Assets/_Game/EditorTriggers/WireGameplay.now";

        [MenuItem("武林世界/白盒/接线 L01 玩法循环", false, 60)]
        public static void Wire()
        {
            EnsureAssets();
            var scene = EditorSceneManager.OpenScene(L01Path, OpenSceneMode.Single);

            var bladePose = AssetDatabase.LoadAssetAtPath<CombatPose>(BladePosePath);
            var daggerPose = AssetDatabase.LoadAssetAtPath<CombatPose>(DaggerPosePath);
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            var daggerPickup = AssetDatabase.LoadAssetAtPath<GameObject>(DaggerPickupPath);

            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[EdgeGap] Player missing.");
                return;
            }

            // Dagger visual on player
            var blade = player.transform.Find("Blade");
            Transform daggerVis = player.transform.Find("Dagger");
            if (daggerVis == null)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cube);
                d.name = "Dagger";
                d.transform.SetParent(player.transform, false);
                d.transform.localPosition = new Vector3(0.32f, 0.4f, 0.35f);
                d.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
                d.transform.localScale = new Vector3(0.08f, 0.08f, 0.55f);
                Object.DestroyImmediate(d.GetComponent<Collider>());
                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Whitebox/WB_Weapon.mat");
                if (mat != null)
                    d.GetComponent<MeshRenderer>().sharedMaterial = mat;
                daggerVis = d.transform;
                daggerVis.gameObject.SetActive(false);
            }

            var slots = player.GetComponent<WeaponSlots>() ?? player.AddComponent<WeaponSlots>();
            slots.BindPoses(bladePose, daggerPose);
            slots.BindVisuals(blade, daggerVis);
            var sso = new SerializedObject(slots);
            sso.FindProperty("combatMotor").objectReferenceValue = player.GetComponent<CombatMotor>();
            sso.FindProperty("hud").objectReferenceValue = Object.FindObjectOfType<HudView>();
            sso.FindProperty("hasDagger").boolValue = false;
            sso.ApplyModifiedPropertiesWithoutUndo();

            // One breakable drops dagger
            var crate = GameObject.Find("Crate_01");
            if (crate != null)
            {
                var br = crate.GetComponent<BreakableProp>() ?? crate.AddComponent<BreakableProp>();
                br.SetLootPrefab(daggerPickup);
                var bso = new SerializedObject(br);
                bso.FindProperty("lootPrefab").objectReferenceValue = daggerPickup;
                bso.ApplyModifiedPropertiesWithoutUndo();
            }

            // Wave director + flow
            var waveGo = GameObject.Find("WaveDirector") ?? new GameObject("WaveDirector");
            var waves = waveGo.GetComponent<WaveDirector>() ?? waveGo.AddComponent<WaveDirector>();

            var spawnA = GameObject.Find("EnemySpawn_A");
            var spawnB = GameObject.Find("EnemySpawn_B");
            var spawnC = GameObject.Find("EnemySpawn_C");
            var spawns = new[]
            {
                spawnA != null ? spawnA.transform : null,
                spawnB != null ? spawnB.transform : null,
                spawnC != null ? spawnC.transform : null
            };

            waves.Configure(spawns, enemyPrefab, player.transform);
            var wso = new SerializedObject(waves);
            wso.FindProperty("autoStart").boolValue = true;
            wso.FindProperty("startDelay").floatValue = 2f;
            var spawnProp = wso.FindProperty("spawnPoints");
            spawnProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
                spawnProp.GetArrayElementAtIndex(i).objectReferenceValue = spawns[i];
            wso.FindProperty("enemyPrefab").objectReferenceValue = enemyPrefab;
            wso.FindProperty("player").objectReferenceValue = player.transform;

            var wavesProp = wso.FindProperty("waves");
            wavesProp.arraySize = 2;
            wavesProp.GetArrayElementAtIndex(0).FindPropertyRelative("count").intValue = 2;
            wavesProp.GetArrayElementAtIndex(0).FindPropertyRelative("delayBefore").floatValue = 1.5f;
            wavesProp.GetArrayElementAtIndex(1).FindPropertyRelative("count").intValue = 3;
            wavesProp.GetArrayElementAtIndex(1).FindPropertyRelative("delayBefore").floatValue = 2f;
            wso.ApplyModifiedPropertiesWithoutUndo();

            var flowGo = GameObject.Find("LevelFlowController") ?? new GameObject("LevelFlowController");
            var flow = flowGo.GetComponent<LevelFlowController>() ?? flowGo.AddComponent<LevelFlowController>();
            var fso = new SerializedObject(flow);
            fso.FindProperty("waves").objectReferenceValue = waves;
            fso.FindProperty("playerHealth").objectReferenceValue = player.GetComponent<Health>();
            fso.FindProperty("resultView").objectReferenceValue = Object.FindObjectOfType<MatchResultView>();
            fso.FindProperty("hud").objectReferenceValue = Object.FindObjectOfType<HudView>();
            fso.FindProperty("playerCombat").objectReferenceValue = player.GetComponent<CombatMotor>();
            fso.FindProperty("playerMotor").objectReferenceValue = player.GetComponent<PlayerMotor>();
            fso.ApplyModifiedPropertiesWithoutUndo();

            // Ensure blade pose still on combat motor after weapon slots added
            var playerMotorCombat = player.GetComponent<CombatMotor>();
            if (playerMotorCombat != null && bladePose != null)
                playerMotorCombat.SetLightPose(bladePose);

            var hud = Object.FindObjectOfType<HudView>();
            if (hud != null)
                hud.SetObjective("Break Crate_01 for dagger, then clear waves");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EdgeGap] L01 gameplay loop wired: dagger loot + 2 waves + win/lose.");
        }

        [InitializeOnLoadMethod]
        static void AutoFromTrigger()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    return;
                if (!File.Exists(TriggerPath))
                    return;
                try { File.Delete(TriggerPath); } catch { /* ignore */ }
                if (File.Exists(TriggerPath + ".meta"))
                    try { File.Delete(TriggerPath + ".meta"); } catch { /* ignore */ }
                Wire();
            };
        }

        static void EnsureAssets()
        {
            EnsureDaggerPose();
            EnsureDaggerPickupPrefab();
            EnsureEnemyPrefab();
        }

        static void EnsureDaggerPose()
        {
            if (AssetDatabase.LoadAssetAtPath<CombatPose>(DaggerPosePath) != null)
                return;

            Directory.CreateDirectory("Assets/_Game/Data/Poses");
            var pose = ScriptableObject.CreateInstance<CombatPose>();
            pose.poseId = "dagger.light_01";
            pose.displayName = "Quick Stab";
            pose.family = WeaponFamily.Dagger;
            pose.clipFps = 30;
            pose.total = new FrameRange { start = 0, end = 12 };
            pose.attackWindows = new[]
            {
                new AttackWindow
                {
                    start = 2,
                    end = 7,
                    damage = 12f,
                    box = new HitBoxProfile
                    {
                        size = new Vector3(0.35f, 0.35f, 0.9f),
                        offset = new Vector3(0f, 0f, 0.5f)
                    }
                }
            };
            AssetDatabase.CreateAsset(pose, DaggerPosePath);
            AssetDatabase.SaveAssets();
        }

        static void EnsureDaggerPickupPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(DaggerPickupPath) != null)
                return;

            Directory.CreateDirectory("Assets/_Game/Prefabs/Weapons");
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "WB_DaggerPickup";
            go.transform.localScale = new Vector3(0.15f, 0.15f, 0.7f);
            var col = go.GetComponent<Collider>();
            col.isTrigger = true;
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Whitebox/WB_Accent.mat");
            if (mat != null)
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<WorldWeaponPickup>();

            PrefabUtility.SaveAsPrefabAsset(go, DaggerPickupPath);
            Object.DestroyImmediate(go);
        }

        static void EnsureEnemyPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath) != null)
                return;

            Directory.CreateDirectory("Assets/_Game/Prefabs/Characters");
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "WB_Enemy";
            Object.DestroyImmediate(go.GetComponent<Collider>());

            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Whitebox/WB_Enemy.mat");
            if (mat != null)
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 2f;
            cc.radius = 0.35f;
            cc.center = Vector3.zero;

            var health = go.AddComponent<Health>();
            var hso = new SerializedObject(health);
            hso.FindProperty("maxHp").floatValue = 45f;
            hso.FindProperty("currentHp").floatValue = 45f;
            hso.ApplyModifiedPropertiesWithoutUndo();

            go.AddComponent<Hurtbox>();

            var motor = go.AddComponent<CombatMotor>();
            var bladePose = AssetDatabase.LoadAssetAtPath<CombatPose>(BladePosePath);
            var mso = new SerializedObject(motor);
            mso.FindProperty("lightPose").objectReferenceValue = bladePose;
            mso.FindProperty("playerControlled").boolValue = false;
            mso.FindProperty("weaponPoint").objectReferenceValue = go.transform;
            mso.ApplyModifiedPropertiesWithoutUndo();

            go.AddComponent<SimpleEnemyBrain>();

            PrefabUtility.SaveAsPrefabAsset(go, EnemyPrefabPath);
            Object.DestroyImmediate(go);
        }
    }
}
#endif
