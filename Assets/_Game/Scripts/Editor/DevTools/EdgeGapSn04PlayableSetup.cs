#if UNITY_EDITOR
using System.IO;
using EdgeGap.Core.Data;
using EdgeGap.Core.Timeline;
using EdgeGap.Gameplay.Actors;
using EdgeGap.Gameplay.AI;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Gameplay.Weapons;
using EdgeGap.Presentation.CameraRig;
using EdgeGap.Presentation.Ui;
using EdgeGap.Research.Character;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// 以 Sn04 研究场景为底板，放入 p0 玩家 + 敌人，接线移动/攻击/掉血。
    /// 私人学习对照，勿二次分发原作美术。
    /// </summary>
    public static class EdgeGapSn04PlayableSetup
    {
        const string Sn04Path = "Assets/_Research/Sn04/Sn04_Research.scene";
        const string PlayablePath = "Assets/_Research/Sn04/Sn04_Playable.scene";
        const string CharactersPath = "Assets/_Research/Characters/Characters_Research.scene";
        const string PosePath = "Assets/_Game/Data/Poses/Pose_Blade_Light01.asset";
        const string PoseBlade2 = "Assets/_Game/Data/Poses/Pose_Blade_Light02.asset";
        const string PoseBlade3 = "Assets/_Game/Data/Poses/Pose_Blade_Light03.asset";
        const string PoseDagger1 = "Assets/_Game/Data/Poses/Pose_Dagger_Light01.asset";
        const string PoseDagger2 = "Assets/_Game/Data/Poses/Pose_Dagger_Light02.asset";
        const string PoseDagger3 = "Assets/_Game/Data/Poses/Pose_Dagger_Light03.asset";
        const string TriggerPath = "Assets/_Game/EditorTriggers/WireSn04Playable.now";
        const string UiFontPath = "Assets/Art/Font/思源宋体CN-REGULAR SDF.asset";
        const string UiFontGuid = "d59f1aee6fd7661488d76d113fca031e";

        // 角色导入 0.05、场景导入 0.01 → 相对原作偏大 5 倍（巨人进娃娃屋）。
        // 可玩场景用场景/角色比值对齐，才能接近原作客户端的人景比例。
        static float PlayableCharacterScale =>
            EdgeGapSceneResearchImporter.Scale / EdgeGapCharacterResearchImporter.Scale;

        [MenuItem("武林世界/研究导入/生成 Sn04 可玩场景（p0 战斗）", false, 40)]
        public static void Build()
        {
            if (!File.Exists(Sn04Path))
            {
                Debug.Log("[研究可玩] 缺少 Sn04，先导入场景…");
                EdgeGapSceneResearchImporter.ImportScene("sn04");
            }

            if (!File.Exists(Sn04Path))
            {
                EditorUtility.DisplayDialog("失败", "找不到 Sn04_Research.scene，请先导入 sn04。", "好的");
                return;
            }

            if (!File.Exists(CharactersPath))
            {
                EditorUtility.DisplayDialog("失败", "找不到 Characters_Research.scene，请先导入角色。", "好的");
                return;
            }

            EnsureCombatPoseAssets();
            if (File.Exists(PlayablePath))
                AssetDatabase.DeleteAsset(PlayablePath);
            if (!AssetDatabase.CopyAsset(Sn04Path, PlayablePath))
            {
                EditorUtility.DisplayDialog("失败", "无法复制 Sn04 场景到 Playable。", "好的");
                return;
            }

            var playable = EditorSceneManager.OpenScene(PlayablePath, OpenSceneMode.Single);

            // 根节点改名，避免和纯展示场景混淆
            var root = GameObject.Find("Sn04_Research");
            if (root != null)
                root.name = "Sn04_Playable";

            AddStaticColliders();
            EnableVolumeColliders();
            PolishSceneLook();
            PlaceCharacters(out var player, out var enemy);
            WirePlayer(player);
            WireEnemy(enemy, player.transform);
            BuildHud(player.GetComponent<Health>());
            SetupCamera(player.transform);
            PlaceSpawnHints(player.transform, enemy.transform);

            EditorSceneManager.MarkSceneDirty(playable);
            EditorSceneManager.SaveScene(playable);
            Debug.Log(
                "[研究可玩] Sn04_Playable 已生成。\n" +
                "· WASD 移动 / 右键锁视角 Esc 解锁 / 左键攻击\n" +
                $"· 角色缩放={PlayableCharacterScale}（适配街巷），相机带墙体回缩\n" +
                "· ModelCamera=角色跟拍，SceneCamera=场景俯瞰（已关闭）\n" +
                "场景：Assets/_Research/Sn04/Sn04_Playable.scene");
        }

        static double _nextTriggerCheck;

        [InitializeOnLoadMethod]
        static void AutoFromTrigger()
        {
            EditorApplication.delayCall += TryBuildFromTrigger;
            EditorApplication.update += PollTrigger;
        }

        static void PollTrigger()
        {
            if (EditorApplication.timeSinceStartup < _nextTriggerCheck)
                return;
            _nextTriggerCheck = EditorApplication.timeSinceStartup + 0.5;
            TryBuildFromTrigger();
        }

        static void TryBuildFromTrigger()
        {
            if (!File.Exists(TriggerPath))
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            try { File.Delete(TriggerPath); } catch { /* */ }
            if (File.Exists(TriggerPath + ".meta"))
                try { File.Delete(TriggerPath + ".meta"); } catch { /* */ }
            Build();
        }

        static void AddStaticColliders()
        {
            var geo = GameObject.Find("Sn04_Playable/Geometry") ?? GameObject.Find("Sn04_Research/Geometry");
            if (geo == null)
                return;

            int n = 0;
            var filters = geo.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
            {
                if (mf.sharedMesh == null)
                    continue;
                // 运行时网格需可读，否则 MeshCollider 可能无效导致人物穿地
                try
                {
                    var so = new SerializedObject(mf.sharedMesh);
                    var readable = so.FindProperty("m_IsReadable");
                    if (readable != null && !readable.boolValue)
                    {
                        readable.boolValue = true;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                catch { /* 内置 mesh 忽略 */ }

                var mc = mf.GetComponent<MeshCollider>();
                if (mc == null)
                    mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = null;
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                mc.isTrigger = false;
                n++;
            }

            // CharacterController 对复杂 MeshCollider 容易穿模：再铺一块稳妥的地面盒
            EnsureWalkableFloor(geo);

            Debug.Log($"[研究可玩] Geometry MeshCollider={n}，并已添加 WalkableFloor 盒碰撞。");
        }

        /// <summary>
        /// 原作 gmdl 里 Box* 是碰撞体积，导入时藏在 Volumes_Hidden（默认 inactive）且未挂 Collider。
        /// GameObject.Find 找不到未激活物体，必须从场景根/父节点 Find。
        /// 可玩时启用为 BoxCollider（对 CharacterController 比三角 MeshCollider 稳）。
        /// </summary>
        static void EnableVolumeColliders()
        {
            var volumes = FindVolumesHidden();
            if (volumes == null)
            {
                Debug.LogWarning("[研究可玩] 找不到 Volumes_Hidden，墙体碰撞可能不足。");
                return;
            }

            volumes.SetActive(true);
            int n = 0;
            foreach (Transform child in volumes.transform)
            {
                if (child == null) continue;

                var mr = child.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.enabled = false;

                var mc = child.GetComponent<MeshCollider>();
                if (mc != null)
                    Object.DestroyImmediate(mc);

                var box = child.GetComponent<BoxCollider>();
                if (box == null)
                    box = child.gameObject.AddComponent<BoxCollider>();

                var mf = child.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var b = mf.sharedMesh.bounds;
                    box.center = b.center;
                    // 略胀一点，减少角色贴墙抖动/缝隙穿出
                    box.size = b.size + Vector3.one * 0.04f;
                }

                box.isTrigger = false;
                n++;
            }

            Debug.Log($"[研究可玩] Volumes 碰撞盒已启用：{n}");
        }

        /// <summary>压掉 URP Lit 的塑料高光，略接近原作漫反射观感（不改网格）。</summary>
        static void PolishSceneLook()
        {
            var geo = GameObject.Find("Sn04_Playable/Geometry") ?? GameObject.Find("Geometry");
            if (geo == null) return;

            int n = 0;
            foreach (var r in geo.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || r.sharedMaterials == null) continue;
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_Smoothness"))
                        mat.SetFloat("_Smoothness", 0f);
                    if (mat.HasProperty("_Metallic"))
                        mat.SetFloat("_Metallic", 0f);
                    n++;
                }
            }

            // 简单环境光，避免纯 URP 默认光把低模照得发灰发硬
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.52f, 0.48f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.70f);
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 45f;

            Debug.Log($"[研究可玩] 场景材质去塑料高光 mat={n}，并加线性雾");
        }

        static GameObject FindVolumesHidden()
        {
            // 父节点通常是激活的 Sn04_Playable / Sn04_Research
            var root = GameObject.Find("Sn04_Playable") ?? GameObject.Find("Sn04_Research");
            if (root != null)
            {
                var t = root.transform.Find("Volumes_Hidden");
                if (t != null)
                    return t.gameObject;
            }

            // 回退：扫活动场景（含未激活）
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid())
                return null;
            foreach (var go in scene.GetRootGameObjects())
            {
                if (go.name == "Volumes_Hidden")
                    return go;
                var nested = go.transform.Find("Volumes_Hidden");
                if (nested != null)
                    return nested.gameObject;
            }

            return null;
        }

        static void EnsureWalkableFloor(GameObject geo)
        {
            DestroyIfExists("WalkableFloor");

            var di = geo.transform.Find("di");
            Bounds b;
            if (di != null && di.GetComponent<Renderer>() != null)
                b = di.GetComponent<Renderer>().bounds;
            else
            {
                var rends = geo.GetComponentsInChildren<Renderer>(true);
                if (rends == null || rends.Length == 0)
                    return;
                b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++)
                {
                    // 只要低空物体，避免把高墙包进地面盒
                    if (rends[i].bounds.center.y > 8f) continue;
                    b.Encapsulate(rends[i].bounds);
                }
            }

            float thickness = 0.4f;
            var floor = new GameObject("WalkableFloor");
            floor.transform.position = new Vector3(b.center.x, b.max.y - thickness * 0.5f, b.center.z);
            var box = floor.AddComponent<BoxCollider>();
            box.size = new Vector3(Mathf.Max(b.size.x, 8f) + 2f, thickness, Mathf.Max(b.size.z, 8f) + 2f);
            box.center = Vector3.zero;
            floor.isStatic = true;
        }

        static void PlaceCharacters(out GameObject player, out GameObject enemy)
        {
            DestroyIfExists("Player");
            DestroyIfExists("Enemy_P1");

            // 用场景几何包围盒估一个巷子中心出生点（避免死钉在世界原点）
            Vector3 spawn = EstimateTownSpawn();
            // 间距随角色世界尺度走，避免对齐后仍隔一条街
            float gap = 2.8f * PlayableCharacterScale;
            Vector3 enemySpawn = spawn + new Vector3(gap, 0f, gap * 1.05f);

            var charScene = EditorSceneManager.OpenScene(CharactersPath, OpenSceneMode.Additive);
            try
            {
                var srcP0 = FindInScene(charScene, "p0");
                var srcP1 = FindInScene(charScene, "p1");
                if (srcP0 == null)
                    throw new System.Exception("Characters 场景里找不到 p0");

                player = Object.Instantiate(srcP0);
                player.name = "Player";
                player.transform.position = spawn;
                // 与 Enemy 一致：流星网格朝 -Z，出生 yaw=180 背对默认镜头
                player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                player.transform.localScale = Vector3.one * PlayableCharacterScale;
                EditorSceneManager.MoveGameObjectToScene(player, EditorSceneManager.GetActiveScene());

                if (srcP1 != null)
                {
                    enemy = Object.Instantiate(srcP1);
                    enemy.name = "Enemy_P1";
                    enemy.transform.position = enemySpawn;
                    enemy.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    enemy.transform.localScale = Vector3.one * PlayableCharacterScale;
                    EditorSceneManager.MoveGameObjectToScene(enemy, EditorSceneManager.GetActiveScene());
                }
                else
                {
                    enemy = CreateCapsuleEnemy(enemySpawn);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(charScene, true);
            }

            // 保留 AMB 待机，仅关掉根位移以免和 CharacterController 抢高度
            ConfigureAmbForCombat(player);
            ConfigureAmbForCombat(enemy);
        }

        static Vector3 EstimateTownSpawn()
        {
            var geo = GameObject.Find("Sn04_Playable/Geometry") ?? GameObject.Find("Sn04_Research/Geometry");

            // 优先站在「di」地面顶面：勿贴到 y≈36 的背景高墙顶
            Transform di = null;
            if (geo != null)
                di = geo.transform.Find("di");
            if (di != null)
            {
                var r = di.GetComponent<Renderer>();
                if (r != null)
                {
                    var c = r.bounds.center;
                    return new Vector3(c.x, r.bounds.max.y + 0.2f, c.z);
                }
            }

            // 回退：在建筑附近采样，只认低空街道路面（y < 8）
            Vector3 center = Vector3.zero;
            if (geo != null)
            {
                var fangs = new System.Collections.Generic.List<Renderer>();
                foreach (var r in geo.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.StartsWith("fang"))
                        fangs.Add(r);
                }

                if (fangs.Count > 0)
                {
                    var b = fangs[0].bounds;
                    for (int i = 1; i < fangs.Count; i++)
                        b.Encapsulate(fangs[i].bounds);
                    center = new Vector3(b.center.x, 0f, b.center.z);
                }
            }

            Physics.SyncTransforms();
            var samples = new System.Collections.Generic.List<Vector3>(32);
            float[] offsets = { 0f, 1.5f, -1.5f, 3f, -3f };
            foreach (float ox in offsets)
            {
                foreach (float oz in offsets)
                {
                    var origin = new Vector3(center.x + ox, 12f, center.z + oz);
                    var hits = Physics.RaycastAll(origin, Vector3.down, 24f, ~0,
                        QueryTriggerInteraction.Ignore);
                    if (hits == null) continue;
                    System.Array.Sort(hits, (a, b) => b.point.y.CompareTo(a.point.y));
                    for (int i = 0; i < hits.Length; i++)
                    {
                        if (hits[i].normal.y < 0.55f) continue;
                        if (hits[i].point.y > 8f) continue; // 丢掉高墙顶
                        samples.Add(hits[i].point);
                        break;
                    }
                }
            }

            if (samples.Count == 0)
                return new Vector3(center.x, 0.5f, center.z);

            samples.Sort((a, b) => a.y.CompareTo(b.y));
            return samples[samples.Count / 2] + Vector3.up * 0.15f;
        }

        static GameObject FindInScene(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                    return root;
                var t = root.transform.Find(name);
                if (t != null)
                    return t.gameObject;
                // Characters_Research/p0
                foreach (Transform child in root.transform)
                {
                    if (child.name == name)
                        return child.gameObject;
                }
            }

            return null;
        }

        static void ConfigureAmbForCombat(GameObject go)
        {
            if (go == null) return;
            foreach (var amb in go.GetComponentsInChildren<ResearchAmbPlayer>(true))
            {
                amb.PlayOnStart = true;
                amb.enabled = true;
                amb.LockRootPosition = true;
            }
        }

        static void FitCharacterController(GameObject go)
        {
            var cc = go.GetComponent<CharacterController>();
            if (cc == null)
                cc = go.AddComponent<CharacterController>();

            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            float height = 1.7f;
            float radius = 0.32f;
            float centerY = 0.85f;

            float sx = Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.x));
            float sy = Mathf.Max(1e-4f, Mathf.Abs(go.transform.lossyScale.y));

            if (smrs != null && smrs.Length > 0)
            {
                var b = smrs[0].bounds;
                for (int i = 1; i < smrs.Length; i++)
                    b.Encapsulate(smrs[i].bounds);

                // bounds 是世界空间；CC 的 height/radius 会再乘 lossyScale，必须写成本地值
                float localMinY = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z)).y;
                float localMaxY = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y;
                height = Mathf.Max(0.6f, localMaxY - localMinY);
                float worldRadius = Mathf.Max(b.extents.x, b.extents.z) * 0.42f;
                radius = Mathf.Clamp(worldRadius / sx, 0.22f, 0.55f);
                centerY = (localMinY + localMaxY) * 0.5f;
            }

            cc.height = height;
            cc.radius = radius;
            cc.center = new Vector3(0f, centerY, 0f);
            // skinWidth 过小 + MeshCollider 容易直接穿墙
            cc.skinWidth = Mathf.Clamp(0.08f / sy, 0.05f, 0.12f);
            cc.stepOffset = Mathf.Min(0.28f, height * 0.22f);
            cc.slopeLimit = 45f;
            cc.minMoveDistance = 0f;
        }

        static void WirePlayer(GameObject player)
        {
            FitCharacterController(player);

            if (player.GetComponent<PlayerMotor>() == null)
                player.AddComponent<PlayerMotor>();

            if (player.GetComponent<GroundSnapOnStart>() == null)
                player.AddComponent<GroundSnapOnStart>();

            var health = player.GetComponent<Health>() ?? player.AddComponent<Health>();
            SetHealth(health, 100f);

            EnsureHurtbox(player, isFriendly: true);

            var blade1 = AssetDatabase.LoadAssetAtPath<CombatPose>(PosePath);
            var blade2 = AssetDatabase.LoadAssetAtPath<CombatPose>(PoseBlade2);
            var blade3 = AssetDatabase.LoadAssetAtPath<CombatPose>(PoseBlade3);
            var dagger1 = AssetDatabase.LoadAssetAtPath<CombatPose>(PoseDagger1);
            var dagger2 = AssetDatabase.LoadAssetAtPath<CombatPose>(PoseDagger2);
            var dagger3 = AssetDatabase.LoadAssetAtPath<CombatPose>(PoseDagger3);

            var motor = player.GetComponent<CombatMotor>() ?? player.AddComponent<CombatMotor>();
            var weapon = player.transform.Find("WeaponPoint");
            float reach = EstimateCharacterHeight(player) * 0.55f;
            Vector3 weaponLocal = new Vector3(0f, reach * 0.72f, reach * 0.55f);
            if (weapon == null)
            {
                var wp = new GameObject("WeaponPoint");
                wp.transform.SetParent(player.transform, false);
                wp.transform.localPosition = weaponLocal;
                weapon = wp.transform;
            }
            else
            {
                weapon.localPosition = weaponLocal;
            }

            var bladeChain = new[] { blade1, blade2, blade3 };
            motor.SetLightChain(bladeChain);

            var mso = new SerializedObject(motor);
            mso.FindProperty("lightPose").objectReferenceValue = blade1;
            var chainProp = mso.FindProperty("lightChain");
            if (chainProp != null)
            {
                chainProp.arraySize = 3;
                chainProp.GetArrayElementAtIndex(0).objectReferenceValue = blade1;
                chainProp.GetArrayElementAtIndex(1).objectReferenceValue = blade2;
                chainProp.GetArrayElementAtIndex(2).objectReferenceValue = blade3;
            }
            mso.FindProperty("weaponPoint").objectReferenceValue = weapon;
            mso.FindProperty("playerControlled").boolValue = true;
            mso.FindProperty("hurtboxMask").intValue = ~0;
            mso.ApplyModifiedPropertiesWithoutUndo();

            var slots = player.GetComponent<WeaponSlots>() ?? player.AddComponent<WeaponSlots>();
            slots.BindChains(
                new[] { blade1, blade2, blade3 },
                new[] { dagger1, dagger2, dagger3 });
            var sso = new SerializedObject(slots);
            sso.FindProperty("combatMotor").objectReferenceValue = motor;
            sso.FindProperty("bladePose").objectReferenceValue = blade1;
            sso.FindProperty("daggerPose").objectReferenceValue = dagger1;
            var bc = sso.FindProperty("bladeChain");
            var dc = sso.FindProperty("daggerChain");
            if (bc != null)
            {
                bc.arraySize = 3;
                bc.GetArrayElementAtIndex(0).objectReferenceValue = blade1;
                bc.GetArrayElementAtIndex(1).objectReferenceValue = blade2;
                bc.GetArrayElementAtIndex(2).objectReferenceValue = blade3;
            }
            if (dc != null)
            {
                dc.arraySize = 3;
                dc.GetArrayElementAtIndex(0).objectReferenceValue = dagger1;
                dc.GetArrayElementAtIndex(1).objectReferenceValue = dagger2;
                dc.GetArrayElementAtIndex(2).objectReferenceValue = dagger3;
            }
            sso.ApplyModifiedPropertiesWithoutUndo();

            // 速度按世界身高：约 2.4 身长/秒，对齐比例后不会「瞬移」
            float worldH = EstimateCharacterWorldHeight(player);
            var pso = new SerializedObject(player.GetComponent<PlayerMotor>());
            pso.FindProperty("moveSpeed").floatValue = Mathf.Clamp(worldH * 2.4f, 0.6f, 3.5f);
            pso.ApplyModifiedPropertiesWithoutUndo();

            WireCombatAnim(player);
        }

        /// <summary>本地空间身高（CharacterController.height）。</summary>
        static float EstimateCharacterHeight(GameObject go)
        {
            var cc = go != null ? go.GetComponent<CharacterController>() : null;
            if (cc != null && cc.height > 0.2f)
                return cc.height;

            var smrs = go != null ? go.GetComponentsInChildren<SkinnedMeshRenderer>(true) : null;
            if (smrs != null && smrs.Length > 0)
            {
                var b = smrs[0].bounds;
                for (int i = 1; i < smrs.Length; i++)
                    b.Encapsulate(smrs[i].bounds);
                float worldH = Mathf.Max(0.6f, b.size.y);
                float s = go.transform.lossyScale.y;
                return s > 1e-4f ? worldH / s : worldH;
            }

            return 1.6f;
        }

        /// <summary>世界空间身高（已含 localScale）。</summary>
        static float EstimateCharacterWorldHeight(GameObject go)
        {
            if (go == null) return 1.6f;
            return EstimateCharacterHeight(go) * go.transform.lossyScale.y;
        }

        static void WireEnemy(GameObject enemy, Transform player)
        {
            if (enemy == null) return;

            FitCharacterController(enemy);
            if (enemy.GetComponent<GroundSnapOnStart>() == null)
                enemy.AddComponent<GroundSnapOnStart>();

            var health = enemy.GetComponent<Health>() ?? enemy.AddComponent<Health>();
            SetHealth(health, 80f);
            EnsureHurtbox(enemy, isFriendly: false);

            var pose = AssetDatabase.LoadAssetAtPath<CombatPose>(PosePath);
            var motor = enemy.GetComponent<CombatMotor>() ?? enemy.AddComponent<CombatMotor>();
            var weapon = enemy.transform.Find("WeaponPoint");
            float reach = EstimateCharacterHeight(enemy) * 0.55f;
            Vector3 weaponLocal = new Vector3(0f, reach * 0.72f, reach * 0.55f);
            if (weapon == null)
            {
                var wp = new GameObject("WeaponPoint");
                wp.transform.SetParent(enemy.transform, false);
                wp.transform.localPosition = weaponLocal;
                weapon = wp.transform;
            }
            else
            {
                weapon.localPosition = weaponLocal;
            }

            var mso = new SerializedObject(motor);
            mso.FindProperty("lightPose").objectReferenceValue = pose;
            mso.FindProperty("weaponPoint").objectReferenceValue = weapon;
            mso.FindProperty("playerControlled").boolValue = false;
            mso.FindProperty("hurtboxMask").intValue = ~0;
            mso.ApplyModifiedPropertiesWithoutUndo();

            WireCombatAnim(enemy);

            var brain = enemy.GetComponent<SimpleEnemyBrain>() ?? enemy.AddComponent<SimpleEnemyBrain>();
            brain.SetTarget(player);
            float worldH = EstimateCharacterWorldHeight(enemy);
            var bso = new SerializedObject(brain);
            bso.FindProperty("target").objectReferenceValue = player;
            bso.FindProperty("moveSpeed").floatValue = Mathf.Clamp(worldH * 2.0f, 0.5f, 3.0f);
            bso.FindProperty("attackRange").floatValue = Mathf.Max(0.45f, worldH * 1.55f);
            bso.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireCombatAnim(GameObject go)
        {
            var amb = go.GetComponent<ResearchAmbPlayer>();
            if (amb == null)
                return;

#pragma warning disable CS0618
            var old = go.GetComponent<ResearchCombatAnimDriver>();
#pragma warning restore CS0618
            if (old != null)
                Object.DestroyImmediate(old);

            // FSM 接管播放；避免 AmbPlayer.Start 再盖一次
            amb.PlayOnStart = false;
            amb.LockRootPosition = true;

            var fsm = go.GetComponent<ResearchAnimFsm>() ?? go.AddComponent<ResearchAnimFsm>();
            string characterAmb = amb.AmbPath;
            string shared = MeteorPoseCatalog.FindSharedAmb() ?? characterAmb;

            // 流星 Pose：四向走 140–143 + 持武姿态 + 刀295 / 匕首248
            fsm.ApplyMeteorDefaults(characterAmb, shared);

            var so = new SerializedObject(fsm);
            so.FindProperty("amb").objectReferenceValue = amb;
            so.FindProperty("combat").objectReferenceValue = go.GetComponent<CombatMotor>();
            so.FindProperty("health").objectReferenceValue = go.GetComponent<Health>();
            so.FindProperty("controller").objectReferenceValue = go.GetComponent<CharacterController>();
            so.FindProperty("playerMotor").objectReferenceValue = go.GetComponent<PlayerMotor>();
            so.FindProperty("weapons").objectReferenceValue = go.GetComponent<WeaponSlots>();
            so.FindProperty("weapon").enumValueIndex = (int)WeaponFamily.Blade;
            WriteClipProp(so, "idleClip", MeteorPoseCatalog.Idle.ToClip(shared, characterAmb));
            WriteClipProp(so, "stanceBlade", MeteorPoseCatalog.StanceBlade.ToClip(shared, characterAmb));
            WriteClipProp(so, "stanceDagger", MeteorPoseCatalog.StanceDagger.ToClip(shared, characterAmb));
            WriteClipProp(so, "walkForward", MeteorPoseCatalog.WalkForward.ToClip(shared, characterAmb));
            WriteClipProp(so, "walkRight", MeteorPoseCatalog.WalkRight.ToClip(shared, characterAmb));
            WriteClipProp(so, "walkLeft", MeteorPoseCatalog.WalkLeft.ToClip(shared, characterAmb));
            WriteClipProp(so, "walkBack", MeteorPoseCatalog.WalkBack.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackBlade", MeteorPoseCatalog.BladeA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackBlade2", MeteorPoseCatalog.BladeAA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackBlade3", MeteorPoseCatalog.BladeAAA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackDagger", MeteorPoseCatalog.DaggerA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackDagger2", MeteorPoseCatalog.DaggerAA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackDagger3", MeteorPoseCatalog.DaggerAAA.ToClip(shared, characterAmb));
            WriteClipProp(so, "attackFallback", MeteorPoseCatalog.HiddenA.ToClip(shared, characterAmb));
            WriteClipProp(so, "hurtClip", MeteorPoseCatalog.HurtBack.ToClip(shared, characterAmb));
            WriteClipProp(so, "deadClip", MeteorPoseCatalog.HurtBack.ToClip(shared, characterAmb));
            so.ApplyModifiedPropertiesWithoutUndo();

            var motor = go.GetComponent<PlayerMotor>();
            if (motor != null)
            {
                var mso = new SerializedObject(motor);
                var face = mso.FindProperty("faceMoveDirection");
                if (face != null)
                {
                    face.boolValue = false; // 四向相对移动
                    mso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        static void WriteClipProp(SerializedObject so, string name, ResearchAnimFsm.ClipRef clip)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            p.FindPropertyRelative("ambPath").stringValue = clip.ambPath;
            p.FindPropertyRelative("start").intValue = clip.start;
            p.FindPropertyRelative("end").intValue = clip.end;
            p.FindPropertyRelative("loop").boolValue = clip.loop;
        }

        static void EnsureHurtbox(GameObject go, bool isFriendly)
        {
            float h = EstimateCharacterHeight(go);
            var cc = go.GetComponent<CharacterController>();
            float centerY = cc != null ? cc.center.y : h * 0.5f;
            float radius = cc != null ? Mathf.Max(0.2f, cc.radius * 1.15f) : h * 0.22f;

            var hurtRoot = go.transform.Find("Hurtbox");
            GameObject hurtGo;
            if (hurtRoot == null)
            {
                hurtGo = new GameObject("Hurtbox");
                hurtGo.transform.SetParent(go.transform, false);
            }
            else
            {
                hurtGo = hurtRoot.gameObject;
            }

            hurtGo.transform.localPosition = new Vector3(0f, centerY, 0f);

            var cap = hurtGo.GetComponent<CapsuleCollider>();
            if (cap == null)
                cap = hurtGo.AddComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.height = Mathf.Max(0.8f, h * 0.92f);
            cap.radius = radius;
            cap.center = Vector3.zero;

            var hurt = hurtGo.GetComponent<Hurtbox>() ?? hurtGo.AddComponent<Hurtbox>();
            var hso = new SerializedObject(hurt);
            hso.FindProperty("health").objectReferenceValue = go.GetComponent<Health>();
            hso.FindProperty("isFriendly").boolValue = isFriendly;
            hso.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject CreateCapsuleEnemy(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = "Enemy_P1";
            go.transform.position = pos + Vector3.up;
            Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
            return go;
        }

        static void SetupCamera(Transform player)
        {
            // 场景俯瞰相机与角色跟拍相机分开：旧相机改名 SceneCamera 并关掉
            DemoteSceneCameras();

            DestroyIfExists("ModelCamera");

            float worldH = EstimateCharacterWorldHeight(player.gameObject);
            float pivotY = worldH * 0.78f;
            // 跟距必须随角色世界身高走，否则对齐比例后镜头仍按「1.8m 人」拉远，又穿模
            float dist = Mathf.Clamp(worldH * 3.2f, worldH * 2.2f, worldH * 5.5f);

            float shoulder = worldH * 0.35f;
            float minDist = worldH * 0.55f;
            float collR = Mathf.Clamp(worldH * 0.22f, 0.04f, 0.2f);

            var go = new GameObject("ModelCamera");
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
            cam.nearClipPlane = Mathf.Clamp(worldH * 0.06f, 0.02f, 0.08f);
            cam.farClipPlane = 500f;
            cam.fieldOfView = 52f;
            cam.depth = 10f; // 盖过场景相机（若仍误开）

            var pivot = player.position + new Vector3(0f, pivotY, 0f);
            go.transform.position = pivot + new Vector3(shoulder, dist * 0.22f, -dist);
            go.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            go.transform.LookAt(pivot);

            var follow = go.AddComponent<ThirdPersonCameraFollow>();
            follow.SetTarget(player);
            var fso = new SerializedObject(follow);
            fso.FindProperty("target").objectReferenceValue = player;
            fso.FindProperty("distance").floatValue = dist;
            fso.FindProperty("minDistance").floatValue = minDist;
            fso.FindProperty("collisionRadius").floatValue = collR;
            fso.FindProperty("shoulderOffset").floatValue = shoulder;
            fso.FindProperty("pivotOffset").vector3Value = new Vector3(0f, pivotY, 0f);
            fso.FindProperty("mouseSensitivity").floatValue = 1.8f;
            fso.FindProperty("minPitch").floatValue = -8f;
            fso.FindProperty("maxPitch").floatValue = 48f;
            fso.ApplyModifiedPropertiesWithoutUndo();

            var motor = player.GetComponent<PlayerMotor>();
            if (motor != null)
            {
                var pso = new SerializedObject(motor);
                pso.FindProperty("cameraPivot").objectReferenceValue = go.transform;
                pso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void DemoteSceneCameras()
        {
            foreach (var cam in Object.FindObjectsOfType<Camera>(true))
            {
                if (cam == null) continue;
                if (cam.GetComponent<ThirdPersonCameraFollow>() != null)
                    continue;
                if (cam.name == "ModelCamera")
                    continue;

                // 保留场景相机物体，便于对照查看；可玩时不渲染
                if (cam.CompareTag("MainCamera"))
                    cam.tag = "Untagged";
                if (cam.name == "Main Camera" || cam.name.Contains("Camera"))
                {
                    if (cam.name == "Main Camera")
                        cam.gameObject.name = "SceneCamera";
                }

                var listener = cam.GetComponent<AudioListener>();
                if (listener != null)
                    listener.enabled = false;
                cam.enabled = false;
            }
        }

        static void PlaceSpawnHints(Transform player, Transform enemy)
        {
            // 编辑器里做一次贴地（运行时 GroundSnapOnStart 再校正）
            Physics.SyncTransforms();
            SnapTransformToGround(player);
            SnapTransformToGround(enemy);
        }

        static void SnapTransformToGround(Transform t)
        {
            if (t == null) return;

            float groundY;
            var di = GameObject.Find("Sn04_Playable/Geometry/di") ?? GameObject.Find("di");
            var diRend = di != null ? di.GetComponent<Renderer>() : null;
            if (diRend != null)
            {
                groundY = diRend.bounds.max.y;
            }
            else
            {
                var origin = t.position + Vector3.up * 40f;
                var hits = Physics.RaycastAll(origin, Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.PositiveInfinity;
                bool found = false;
                if (hits != null)
                {
                    for (int i = 0; i < hits.Length; i++)
                    {
                        var hit = hits[i];
                        if (hit.normal.y < 0.55f) continue;
                        if (hit.point.y > 8f) continue;
                        if (hit.point.y >= best) continue;
                        best = hit.point.y;
                        found = true;
                    }
                }

                if (!found) return;
                groundY = best;
            }

            var cc = t.GetComponent<CharacterController>();
            float bottom = 0f;
            if (cc != null)
            {
                float sy = Mathf.Abs(t.lossyScale.y);
                bottom = (cc.center.y - cc.height * 0.5f + cc.skinWidth) * sy;
            }
            var pos = t.position;
            pos.y = groundY - bottom + 0.08f;
            t.position = pos;
        }

        static void BuildHud(Health playerHealth)
        {
            DestroyIfExists("HudCanvas");
            DestroyIfExists("HudView");
            DestroyIfExists("PlayerHudBinder");
            DestroyIfExists("EventSystem");

            EnsureEventSystem();
            var canvas = CreateCanvas("HudCanvas");

            var hpBg = CreateUiPanel(canvas.transform, "HpBarBg", new Color(0.1f, 0.1f, 0.1f, 0.75f));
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

            var weaponLabel = CreateTmp(canvas.transform, "WeaponLabel", "武器：刀", 20,
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(280, 28),
                new Color(0.92f, 0.88f, 0.8f), new Vector2(16f, -48f));

            var objectiveLabel = CreateTmp(canvas.transform, "ObjectiveLabel",
                "Sn04：WASD 四向走，右键锁视角，左键连点 A/AA/AAA，打败敌人。", 18,
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(900, 28),
                new Color(0.78f, 0.74f, 0.66f), new Vector2(16f, -78f));

            var hudGo = new GameObject("HudView");
            var hud = hudGo.AddComponent<HudView>();
            var hso = new SerializedObject(hud);
            hso.FindProperty("hpFill").objectReferenceValue = hpFill;
            hso.FindProperty("weaponLabel").objectReferenceValue = weaponLabel;
            hso.FindProperty("objectiveLabel").objectReferenceValue = objectiveLabel;
            var defW = hso.FindProperty("defaultWeapon");
            if (defW != null) defW.stringValue = "武器：刀";
            var defO = hso.FindProperty("defaultObjective");
            if (defO != null) defO.stringValue = "Sn04：WASD 四向走，右键锁视角，左键连点 A/AA/AAA，打败敌人。";
            hso.ApplyModifiedPropertiesWithoutUndo();

            var binderGo = new GameObject("PlayerHudBinder");
            var binder = binderGo.AddComponent<PlayerHudBinder>();
            var bso = new SerializedObject(binder);
            bso.FindProperty("playerHealth").objectReferenceValue = playerHealth;
            bso.FindProperty("hud").objectReferenceValue = hud;
            bso.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>刀/匕首 AAA 招表（相对帧来自 ATKPose）。</summary>
        static void EnsureCombatPoseAssets()
        {
            Directory.CreateDirectory("Assets/_Game/Data/Poses");
            float s = PlayableCharacterScale;
            var box = new HitBoxProfile
            {
                size = new Vector3(0.85f * s, 0.85f * s, 1.55f * s),
                offset = new Vector3(0f, 0f, 0.85f * s)
            };

            // Pose295/296/297
            UpsertPose(PosePath, "blade.light_01", "蝕月斬", WeaponFamily.Blade, 0, 43, 13, 17, 10, 30, 20f, box);
            UpsertPose(PoseBlade2, "blade.light_02", "吞日斬", WeaponFamily.Blade, 0, 36, 10, 13, 4, 24, 22f, box);
            UpsertPose(PoseBlade3, "blade.light_03", "殞星斬", WeaponFamily.Blade, 0, 82, 36, 38, 18, 55, 28f, box);
            // Pose248/249/250
            UpsertPose(PoseDagger1, "dagger.light_01", "太歲", WeaponFamily.Dagger, 0, 44, 6, 9, 2, 23, 16f, box);
            UpsertPose(PoseDagger2, "dagger.light_02", "九尾", WeaponFamily.Dagger, 0, 37, 4, 8, 3, 23, 18f, box);
            UpsertPose(PoseDagger3, "dagger.light_03", "夜叉", WeaponFamily.Dagger, 0, 39, 9, 14, 8, 20, 22f, box);
            AssetDatabase.SaveAssets();
        }

        static void UpsertPose(
            string path, string id, string display, WeaponFamily family,
            int totalS, int totalE, int atkS, int atkE, int nextS, int nextE,
            float damage, HitBoxProfile box)
        {
            var pose = AssetDatabase.LoadAssetAtPath<CombatPose>(path);
            bool created = pose == null;
            if (created)
                pose = ScriptableObject.CreateInstance<CombatPose>();

            pose.poseId = id;
            pose.displayName = display;
            pose.family = family;
            pose.clipFps = 30;
            pose.total = new FrameRange { start = totalS, end = totalE };
            pose.action = new FrameRange { start = atkS, end = atkE };
            pose.nextPoseWindow = new FrameRange { start = nextS, end = nextE };
            pose.attackWindows = new[]
            {
                new AttackWindow
                {
                    start = atkS,
                    end = atkE,
                    damage = damage,
                    box = box
                }
            };
            pose.groundOk = true;
            pose.airOk = false;

            if (created)
                AssetDatabase.CreateAsset(pose, path);
            else
                EditorUtility.SetDirty(pose);
        }

        static void SetHealth(Health health, float max)
        {
            var so = new SerializedObject(health);
            so.FindProperty("maxHp").floatValue = max;
            so.FindProperty("currentHp").floatValue = max;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void DestroyIfExists(string name)
        {
            var go = GameObject.Find(name);
            if (go != null)
                Object.DestroyImmediate(go);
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
            return canvas;
        }

        static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null)
                return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        static GameObject CreateUiPanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        static void SetRect(GameObject go, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        static TMP_FontAsset _uiFont;

        static TMP_FontAsset UiFont
        {
            get
            {
                if (_uiFont != null)
                    return _uiFont;
                string path = AssetDatabase.GUIDToAssetPath(UiFontGuid);
                if (!string.IsNullOrEmpty(path))
                    _uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (_uiFont == null)
                    _uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiFontPath);
                return _uiFont;
            }
        }

        static TMP_Text CreateTmp(Transform parent, string name, string text, int size,
            TextAlignmentOptions align, Vector2 anchorMin, Vector2 anchorMax, Vector2 sizeDelta,
            Color color, Vector2 anchoredPos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (UiFont != null)
                tmp.font = UiFont;
            else
                Debug.LogWarning($"[研究可玩] 找不到中文字体：{UiFontPath}");
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = color;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return tmp;
        }
    }
}
#endif
