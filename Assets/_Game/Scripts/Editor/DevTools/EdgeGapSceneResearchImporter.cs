#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using EdgeGap.Research.Gmdl;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// 私人研究：把原作 snXX.gmb + 贴图 转成 Unity 可识别的研究场景。
    /// 仅学习对照，不用于发行 / 二次分发原作美术。
    /// </summary>
    [InitializeOnLoad]
    public static class EdgeGapSceneResearchImporter
    {
        public const float Scale = 0.01f;
        const string TriggerPrefix = "Assets/_Game/EditorTriggers/ImportScene_";

        static readonly string[] MeshRootCandidates =
        {
            "Assets/Art/流星素材/01-美术/关卡-场景网格与碰撞",
            @"F:\流星蝴蝶剑\流星素材\01-美术\关卡-场景网格与碰撞"
        };

        static readonly string[] TexRootCandidates =
        {
            "Assets/Art/流星素材/01-美术/贴图-场景",
            @"F:\流星蝴蝶剑\流星素材\01-美术\贴图-场景"
        };

        static EdgeGapSceneResearchImporter()
        {
            EditorApplication.delayCall += TryConsumeTriggers;
        }

        static void TryConsumeTriggers()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryConsumeTriggers;
                return;
            }

            // 兼容旧触发文件
            TryLegacyTrigger("Assets/_Game/EditorTriggers/ImportSn01.now", "sn01");
            TryLegacyTrigger("Assets/_Game/EditorTriggers/ImportSn02.now", "sn02");

            string triggerDir = "Assets/_Game/EditorTriggers";
            if (!Directory.Exists(triggerDir))
                return;

            foreach (var f in Directory.GetFiles(triggerDir, "ImportScene_*.now"))
            {
                string name = Path.GetFileNameWithoutExtension(f); // ImportScene_sn02.now → stem without .now oddly
                // GetFileNameWithoutExtension on "ImportScene_sn02.now" → "ImportScene_sn02"
                string stem = Path.GetFileName(f);
                if (!stem.StartsWith("ImportScene_", System.StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!stem.EndsWith(".now", System.StringComparison.OrdinalIgnoreCase))
                    continue;

                string id = stem.Substring("ImportScene_".Length);
                id = id.Substring(0, id.Length - ".now".Length);
                ConsumeFile(f);
                if (!string.IsNullOrEmpty(id))
                {
                    Debug.Log($"[研究导入] 触发文件 → 导入 {id}");
                    ImportScene(id);
                }
            }
        }

        static void TryLegacyTrigger(string path, string sceneId)
        {
            if (!File.Exists(path)) return;
            ConsumeFile(path);
            Debug.Log($"[研究导入] 旧触发文件 → 导入 {sceneId}");
            ImportScene(sceneId);
        }

        static void ConsumeFile(string path)
        {
            try
            {
                File.Delete(path);
                if (File.Exists(path + ".meta"))
                    File.Delete(path + ".meta");
            }
            catch
            {
                // ignore
            }
        }

        [MenuItem("武林世界/研究导入/打开场景一键导入窗口", false, 10)]
        public static void OpenWindow() => EdgeGapSceneImportWindow.Open();

        [MenuItem("武林世界/研究导入/导入场景 Sn01（私人学习）", false, 20)]
        public static void ImportSn01Menu() => ImportScene("sn01");

        [MenuItem("武林世界/研究导入/导入场景 Sn02（私人学习）", false, 21)]
        public static void ImportSn02Menu() => ImportScene("sn02");
        /// <summary>扫描素材库，列出可用 snXX。</summary>
        public static List<SceneEntry> DiscoverScenes()
        {
            var list = new List<SceneEntry>();
            string meshRoot = ResolveExisting(MeshRootCandidates);
            string texRoot = ResolveExisting(TexRootCandidates);
            if (meshRoot == null)
                return list;

            string fullMesh = ToFull(meshRoot);
            if (!Directory.Exists(fullMesh))
                return list;

            var rx = new Regex(@"^sn\d+$", RegexOptions.IgnoreCase);
            foreach (var dir in Directory.GetDirectories(fullMesh))
            {
                string id = Path.GetFileName(dir);
                if (!rx.IsMatch(id))
                    continue;

                string gmb = Path.Combine(dir, id + ".gmb");
                if (!File.Exists(gmb))
                {
                    // 大小写不敏感找 gmb
                    gmb = null;
                    foreach (var f in Directory.GetFiles(dir, "*.gmb"))
                    {
                        if (string.Equals(Path.GetFileNameWithoutExtension(f), id,
                                System.StringComparison.OrdinalIgnoreCase))
                        {
                            gmb = f;
                            break;
                        }
                    }
                }

                string texDir = null;
                if (texRoot != null)
                {
                    string t = Path.Combine(ToFull(texRoot), id);
                    if (Directory.Exists(t))
                        texDir = t;
                }

                list.Add(new SceneEntry
                {
                    Id = id.ToLowerInvariant(),
                    GmbhPath = gmb,
                    TexFolder = texDir,
                    HasGmbh = gmb != null && File.Exists(gmb),
                    HasTextures = texDir != null && Directory.Exists(texDir)
                });
            }

            list.Sort((a, b) => CompareSn(a.Id, b.Id));
            return list;
        }

        public sealed class SceneEntry
        {
            public string Id;
            public string GmbhPath;
            public string TexFolder;
            public bool HasGmbh;
            public bool HasTextures;
        }

        public static void ImportScene(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId))
            {
                Debug.LogError("[研究导入] 场景 ID 为空。");
                return;
            }

            sceneId = sceneId.Trim().ToLowerInvariant();
            string idTitle = "Sn" + sceneId.Substring(2); // sn01 → Sn01

            string meshRoot = ResolveExisting(MeshRootCandidates);
            string texRoot = ResolveExisting(TexRootCandidates);
            if (meshRoot == null)
            {
                Debug.LogError("[研究导入] 找不到关卡网格目录。");
                return;
            }

            string gmbPath = null;
            string meshDir = Path.Combine(ToFull(meshRoot), sceneId);
            if (Directory.Exists(meshDir))
            {
                string direct = Path.Combine(meshDir, sceneId + ".gmb");
                if (File.Exists(direct)) gmbPath = direct;
                else
                {
                    foreach (var f in Directory.GetFiles(meshDir, "*.gmb"))
                    {
                        if (string.Equals(Path.GetFileNameWithoutExtension(f), sceneId,
                                System.StringComparison.OrdinalIgnoreCase))
                        {
                            gmbPath = f;
                            break;
                        }
                    }
                }
            }

            if (gmbPath == null)
            {
                Debug.LogError($"[研究导入] 找不到 {sceneId}.gmb");
                return;
            }

            string texFolder = null;
            if (texRoot != null)
            {
                string t = Path.Combine(ToFull(texRoot), sceneId);
                if (Directory.Exists(t))
                    texFolder = t;
            }

            // 若素材在 Assets 下，优先用 Assets 相对路径方便贴图加载
            string gmbForRead = gmbPath;
            string assetsGmbh = $"Assets/Art/流星素材/01-美术/关卡-场景网格与碰撞/{sceneId}/{sceneId}.gmb";
            if (File.Exists(ToFull(assetsGmbh)))
                gmbForRead = assetsGmbh.Replace('\\', '/');

            string texForLoad = texFolder;
            string assetsTex = $"Assets/Art/流星素材/01-美术/贴图-场景/{sceneId}";
            if (Directory.Exists(ToFull(assetsTex)))
                texForLoad = assetsTex.Replace('\\', '/');

            string researchRoot = $"Assets/_Research/{idTitle}";
            string meshFolder = $"{researchRoot}/Meshes";
            string matFolder = $"{researchRoot}/Materials";
            string texOutFolder = $"{researchRoot}/Textures";
            string scenePath = $"{researchRoot}/{idTitle}_Research.scene";

            EnsureFolder("Assets/_Research");
            EnsureFolder(researchRoot);
            EnsureFolder(meshFolder);
            EnsureFolder(matFolder);
            EnsureFolder(texOutFolder);

            ClearGenerated(meshFolder, "*.asset");
            ClearGenerated(matFolder, "*.mat");

            Debug.Log($"[研究导入] 读取 {gmbForRead} …");
            var model = GmdlReader.Read(ToFull(gmbForRead));
            Debug.Log(
                $"[研究导入] {sceneId}: 物体={model.Objects.Count} 贴图名={model.Textures.Count} shader={model.Shaders.Count}");

            var materials = BuildMaterials(model, texForLoad, matFolder, texOutFolder, idTitle);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject($"{idTitle}_Research");
            var geo = new GameObject("Geometry");
            geo.transform.SetParent(root.transform, false);
            var volumes = new GameObject("Volumes_Hidden");
            volumes.transform.SetParent(root.transform, false);
            volumes.SetActive(false);

            int built = 0;
            foreach (var obj in model.Objects)
            {
                if (obj.Vertices.Count == 0 || obj.Faces.Count == 0)
                    continue;

                var mesh = BuildMesh(obj, out var shaderOrder);
                string meshAssetPath = $"{meshFolder}/{Sanitize(obj.Name)}.asset";
                AssetDatabase.CreateAsset(mesh, meshAssetPath);

                var go = new GameObject(obj.Name);
                bool isVolume = obj.Name.StartsWith("Box", System.StringComparison.OrdinalIgnoreCase);
                go.transform.SetParent(isVolume ? volumes.transform : geo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();

                var mats = new Material[shaderOrder.Count];
                for (int i = 0; i < shaderOrder.Count; i++)
                {
                    int s = shaderOrder[i];
                    if (s < 0) s = 0;
                    if (s >= materials.Length) s = materials.Length - 1;
                    mats[i] = materials[s];
                }

                mr.sharedMaterials = mats;
                built++;
            }

            FrameDefaultCamera(geo);

            var note = new GameObject("_PRIVATE_RESEARCH_ONLY_私人学习勿发行");
            note.transform.SetParent(root.transform, false);

            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[研究导入] {idTitle} 完成：{built} 个网格 → {scenePath}");
            EditorUtility.DisplayDialog(
                "研究导入完成",
                $"{idTitle} 已生成。\n网格数：{built}\n场景：{scenePath}\n\n（私人学习，勿二次分发原作美术）",
                "好的");
        }

        static Mesh BuildMesh(GmdlReader.GmdlObject obj, out List<int> shaderOrder)
        {
            int vc = obj.Vertices.Count;
            var positions = new Vector3[vc];
            var normals = new Vector3[vc];
            var uvs = new Vector2[vc];
            var colors = new Color32[vc];
            for (int i = 0; i < vc; i++)
            {
                var v = obj.Vertices[i];
                positions[i] = GmdlReader.ToUnity(v.Position, Scale);
                normals[i] = GmdlReader.ToUnity(v.Normal, 1f).normalized;
                uvs[i] = new Vector2(v.Uv.x, 1f - v.Uv.y);
                colors[i] = v.Color;
            }

            var buckets = new Dictionary<int, List<int>>();
            shaderOrder = new List<int>();
            foreach (var f in obj.Faces)
            {
                int s = f.ShaderIndex;
                if (!buckets.ContainsKey(s))
                {
                    buckets[s] = new List<int>();
                    shaderOrder.Add(s);
                }

                buckets[s].Add(f.I0);
                buckets[s].Add(f.I1);
                buckets[s].Add(f.I2);
            }

            var mesh = new Mesh { name = obj.Name };
            if (vc > 65535)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.subMeshCount = shaderOrder.Count;
            for (int i = 0; i < shaderOrder.Count; i++)
                mesh.SetTriangles(buckets[shaderOrder[i]], i, true);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }

        static Material[] BuildMaterials(
            GmdlReader.Model model, string texFolder, string matFolder, string texOutFolder, string idTitle)
        {
            int count = Mathf.Max(1, model.Shaders.Count);
            var mats = new Material[count];
            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("URP/Lit")
                         ?? Shader.Find("Standard");

            bool oneBased = model.TextureMap.Count > 0
                            && model.TextureMap.Exists(t => t > 0)
                            && !model.TextureMap.Exists(t => t == 0);

            for (int i = 0; i < count; i++)
            {
                var mat = new Material(shader) { name = $"{idTitle}_Shader_{i}" };
                if (mat.HasProperty("_Cull"))
                    mat.SetFloat("_Cull", 0f);
                // 原作偏漫反射；URP Lit 默认偏「塑料感」会显得建模更糙
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0f);

                int texIdx = -1;
                if (i < model.TextureMap.Count)
                    texIdx = model.TextureMap[i];
                else if (i < model.Textures.Count)
                    texIdx = oneBased ? i + 1 : i;

                if (oneBased && texIdx > 0)
                    texIdx -= 1;

                Texture2D tex = null;
                if (texIdx >= 0 && texIdx < model.Textures.Count && texFolder != null)
                    tex = LoadTexture(texFolder, model.Textures[texIdx], texOutFolder);

                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap"))
                        mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex"))
                        mat.SetTexture("_MainTex", tex);
                }
                else
                {
                    var c = Color.HSVToRGB((i * 0.17f) % 1f, 0.35f, 0.8f);
                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", c);
                    if (mat.HasProperty("_Color"))
                        mat.SetColor("_Color", c);
                }

                string path = $"{matFolder}/{idTitle}_Shader_{i}.mat";
                AssetDatabase.CreateAsset(mat, path);
                mats[i] = mat;
            }

            return mats;
        }

        static Texture2D LoadTexture(string folder, string fileName, string texOutFolder)
        {
            string resolvedName = ResolveTextureFileName(folder, fileName);
            string assetFolder = folder.Replace('\\', '/');
            if (assetFolder.StartsWith("Assets/"))
            {
                string direct = $"{assetFolder}/{resolvedName}";
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(direct);
                if (t != null) return t;

                string[] guids = AssetDatabase.FindAssets(
                    Path.GetFileNameWithoutExtension(resolvedName), new[] { assetFolder });
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (string.Equals(Path.GetFileName(p), resolvedName, System.StringComparison.OrdinalIgnoreCase))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    if (string.Equals(
                            Path.GetFileNameWithoutExtension(p),
                            Path.GetFileNameWithoutExtension(resolvedName),
                            System.StringComparison.OrdinalIgnoreCase) &&
                        IsImageExt(Path.GetExtension(p)))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                }
            }

            string abs = Path.Combine(folder, resolvedName);
            if (!File.Exists(abs) && Directory.Exists(folder))
            {
                foreach (var f in Directory.GetFiles(folder))
                {
                    if (string.Equals(Path.GetFileName(f), resolvedName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        abs = f;
                        break;
                    }
                }
            }

            if (!File.Exists(abs))
            {
                Debug.LogWarning($"[研究导入] 缺贴图：{fileName}（解析为 {resolvedName}）");
                return null;
            }

            EnsureFolder(texOutFolder);
            string dest = $"{texOutFolder}/{Path.GetFileName(abs)}";
            if (!File.Exists(dest))
                File.Copy(abs, dest, true);
            AssetDatabase.ImportAsset(dest);
            var importer = AssetImporter.GetAtPath(dest) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.filterMode != FilterMode.Bilinear)
                {
                    importer.filterMode = FilterMode.Bilinear;
                    dirty = true;
                }
                if (importer.anisoLevel < 4)
                {
                    importer.anisoLevel = 4;
                    dirty = true;
                }
                if (importer.mipmapEnabled != true)
                {
                    importer.mipmapEnabled = true;
                    dirty = true;
                }
                if (dirty)
                    importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(dest);
        }

        static string ResolveTextureFileName(string folder, string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return fileName;

            string ext = Path.GetExtension(fileName);
            if (!string.Equals(ext, ".ifl", System.StringComparison.OrdinalIgnoreCase))
                return fileName;

            string stem = Path.GetFileNameWithoutExtension(fileName);
            string[] tryExts = { ".JPG", ".jpg", ".jpeg", ".bmp", ".tga", ".png", ".TGA", ".BMP", ".PNG" };
            string fullFolder = ToFull(folder);
            if (Directory.Exists(fullFolder))
            {
                foreach (var e in tryExts)
                {
                    string candidate = stem + e;
                    foreach (var f in Directory.GetFiles(fullFolder))
                    {
                        if (string.Equals(Path.GetFileName(f), candidate, System.StringComparison.OrdinalIgnoreCase))
                            return Path.GetFileName(f);
                    }
                }
            }

            return stem + ".JPG";
        }

        static bool IsImageExt(string ext)
        {
            return string.Equals(ext, ".jpg", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(ext, ".jpeg", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(ext, ".png", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(ext, ".tga", System.StringComparison.OrdinalIgnoreCase)
                   || string.Equals(ext, ".bmp", System.StringComparison.OrdinalIgnoreCase);
        }

        static void FrameDefaultCamera(GameObject geo)
        {
            var rends = geo.GetComponentsInChildren<MeshRenderer>();
            if (rends.Length == 0) return;
            var b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
                b.Encapsulate(rends[i].bounds);

            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
                go.AddComponent<AudioListener>();
            }

            Vector3 center = b.center;
            float radius = Mathf.Max(5f, b.extents.magnitude);
            cam.transform.position = center + new Vector3(radius * 0.35f, radius * 0.85f, -radius * 0.9f);
            cam.transform.LookAt(center);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(500f, radius * 8f);
            cam.fieldOfView = 55f;
        }

        static int CompareSn(string a, string b)
        {
            int.TryParse(a.StartsWith("sn") ? a.Substring(2) : a, out int ia);
            int.TryParse(b.StartsWith("sn") ? b.Substring(2) : b, out int ib);
            return ia.CompareTo(ib);
        }

        static string ResolveExisting(string[] candidates)
        {
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                if (c.StartsWith("Assets/"))
                {
                    string full = ToFull(c);
                    if (File.Exists(full) || Directory.Exists(full))
                        return c.Replace('\\', '/');
                }

                if (File.Exists(c) || Directory.Exists(c))
                    return c;
            }

            return null;
        }

        static string ToFull(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            return path.StartsWith("Assets/")
                ? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path))
                : path;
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

        static void ClearGenerated(string folder, string pattern)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in Directory.GetFiles(folder, pattern))
                AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        }

        static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrEmpty(name) ? "Object" : name;
        }
    }

    /// <summary>研究场景一键导入窗口：选 snXX → 生成 Unity 场景。</summary>
    public sealed class EdgeGapSceneImportWindow : EditorWindow
    {
        Vector2 _scroll;
        List<EdgeGapSceneResearchImporter.SceneEntry> _scenes;
        int _selected = 0;

        public static void Open()
        {
            var w = GetWindow<EdgeGapSceneImportWindow>("研究场景导入");
            w.minSize = new Vector2(420, 360);
            w.RefreshList();
            w.Show();
        }

        void OnEnable() => RefreshList();

        void RefreshList()
        {
            _scenes = EdgeGapSceneResearchImporter.DiscoverScenes();
            if (_selected >= _scenes.Count)
                _selected = Mathf.Max(0, _scenes.Count - 1);
        }

        void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox(
                "说明：原作已有场景网格（.gmb）和贴图。本工具只做格式转换，" +
                "生成 Unity 能打开的研究场景。私人学习，勿二次分发原作美术。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("刷新列表", GUILayout.Width(100)))
                RefreshList();
            GUILayout.FlexibleSpace();
            EditorGUILayout.LabelField($"共 {_scenes?.Count ?? 0} 个关卡", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (_scenes == null || _scenes.Count == 0)
            {
                EditorGUILayout.HelpBox("未找到 snXX 网格目录。请确认素材库已放入工程。", MessageType.Warning);
            }
            else
            {
                for (int i = 0; i < _scenes.Count; i++)
                {
                    var e = _scenes[i];
                    string mark = e.HasGmbh ? (e.HasTextures ? "网格+贴图" : "仅网格") : "缺 gmb";
                    string label = $"{e.Id.ToUpperInvariant()}  [{mark}]";
                    bool on = EditorGUILayout.ToggleLeft(label, _selected == i);
                    if (on) _selected = i;
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(8);

            using (new EditorGUI.DisabledScope(_scenes == null || _scenes.Count == 0 ||
                                               _selected < 0 || _selected >= _scenes.Count ||
                                               !_scenes[_selected].HasGmbh))
            {
                var cur = _scenes != null && _selected >= 0 && _selected < _scenes.Count
                    ? _scenes[_selected]
                    : null;
                string btn = cur != null ? $"一键生成 {cur.Id.ToUpperInvariant()} 研究场景" : "一键生成";
                if (GUILayout.Button(btn, GUILayout.Height(36)))
                {
                    EdgeGapSceneResearchImporter.ImportScene(cur.Id);
                    RefreshList();
                }
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("输出目录：Assets/_Research/SnXX/", EditorStyles.miniLabel);
        }
    }
}
#endif
