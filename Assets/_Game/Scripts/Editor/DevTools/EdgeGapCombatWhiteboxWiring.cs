#if UNITY_EDITOR
using System.IO;
using EdgeGap.Core.Data;
using EdgeGap.Gameplay.Actors;
using EdgeGap.Gameplay.Breakables;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Presentation.Ui;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Wires whitebox combat onto the existing L01 scene.
    /// Menu: EdgeGap/Wire L01 Combat Whitebox
    /// </summary>
    public static class EdgeGapCombatWhiteboxWiring
    {
        const string L01Path = "Assets/_Game/Stages/L01_Inn/L01_Inn.scene";
        const string PosePath = "Assets/_Game/Data/Poses/Pose_Blade_Light01.asset";
        const string TriggerPath = "Assets/_Game/EditorTriggers/WireCombat.now";

        [MenuItem("武林世界/白盒/接线 L01 战斗白盒", false, 61)]
        public static void Wire()
        {
            EnsurePoseAsset();
            var scene = EditorSceneManager.OpenScene(L01Path, OpenSceneMode.Single);
            var pose = AssetDatabase.LoadAssetAtPath<CombatPose>(PosePath);

            var player = GameObject.Find("Player");
            if (player == null)
            {
                Debug.LogError("[EdgeGap] Player missing in L01.");
                return;
            }

            var playerHealth = player.GetComponent<Health>() ?? player.AddComponent<Health>();
            SetHealth(playerHealth, 100f);

            var motor = player.GetComponent<CombatMotor>() ?? player.AddComponent<CombatMotor>();
            var blade = player.transform.Find("Blade");
            var mso = new SerializedObject(motor);
            mso.FindProperty("lightPose").objectReferenceValue = pose;
            mso.FindProperty("weaponPoint").objectReferenceValue = blade != null ? blade : player.transform;
            mso.ApplyModifiedPropertiesWithoutUndo();

            WireDummy();
            WireBreakables();
            WireHudBinder(playerHealth);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[EdgeGap] L01 combat whitebox wired. Left-click to attack.");
        }

        [InitializeOnLoadMethod]
        static void AutoWireFromTrigger()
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

        static void EnsurePoseAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<CombatPose>(PosePath) != null)
                return;

            Directory.CreateDirectory("Assets/_Game/Data/Poses");
            var pose = ScriptableObject.CreateInstance<CombatPose>();
            pose.poseId = "blade.light_01";
            pose.displayName = "Light Slash";
            pose.family = WeaponFamily.Blade;
            pose.clipFps = 30;
            pose.total = new EdgeGap.Core.Timeline.FrameRange { start = 0, end = 18 };
            pose.attackWindows = new[]
            {
                new AttackWindow
                {
                    start = 4,
                    end = 10,
                    damage = 20f,
                    box = new HitBoxProfile
                    {
                        size = new Vector3(0.5f, 0.5f, 1.4f),
                        offset = new Vector3(0f, 0f, 0.7f)
                    }
                }
            };
            AssetDatabase.CreateAsset(pose, PosePath);
            AssetDatabase.SaveAssets();
        }

        static void WireDummy()
        {
            var dummy = GameObject.Find("TrainingDummy");
            if (dummy == null)
                return;

            var health = dummy.GetComponent<Health>() ?? dummy.AddComponent<Health>();
            SetHealth(health, 60f);
            if (dummy.GetComponent<Hurtbox>() == null)
                dummy.AddComponent<Hurtbox>();
            if (dummy.GetComponent<TrainingDummy>() == null)
                dummy.AddComponent<TrainingDummy>();

            // Ensure trigger/collider for OverlapBox
            var col = dummy.GetComponent<Collider>();
            if (col != null)
                col.isTrigger = false;
        }

        static void WireBreakables()
        {
            string[] names = { "Table_01", "Table_02", "Crate_01", "Crate_02", "Jug_01" };
            for (int i = 0; i < names.Length; i++)
            {
                var go = GameObject.Find(names[i]);
                if (go == null)
                    continue;

                var health = go.GetComponent<Health>() ?? go.AddComponent<Health>();
                SetHealth(health, 30f);
                if (go.GetComponent<Hurtbox>() == null)
                    go.AddComponent<Hurtbox>();
                if (go.GetComponent<BreakableProp>() == null)
                    go.AddComponent<BreakableProp>();
            }
        }

        static void WireHudBinder(Health playerHealth)
        {
            var binderGo = GameObject.Find("PlayerHudBinder");
            if (binderGo == null)
                binderGo = new GameObject("PlayerHudBinder");

            var binder = binderGo.GetComponent<PlayerHudBinder>() ?? binderGo.AddComponent<PlayerHudBinder>();
            var hud = Object.FindObjectOfType<HudView>();
            var bso = new SerializedObject(binder);
            bso.FindProperty("playerHealth").objectReferenceValue = playerHealth;
            bso.FindProperty("hud").objectReferenceValue = hud;
            bso.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetHealth(Health health, float max)
        {
            var so = new SerializedObject(health);
            so.FindProperty("maxHp").floatValue = max;
            so.FindProperty("currentHp").floatValue = max;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
