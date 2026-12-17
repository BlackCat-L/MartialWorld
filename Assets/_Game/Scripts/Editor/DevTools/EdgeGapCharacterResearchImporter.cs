#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using EdgeGap.Research.Character;
using EdgeGap.Research.Gmdl;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Private research import: Meteor .skc/.bnc/.amb/.pos → skinned characters + clips.
    /// Menu: EdgeGap/Research/Import Characters (Private)
    /// </summary>
    [InitializeOnLoad]
    public static class EdgeGapCharacterResearchImporter
    {
        const string ScenePath = "Assets/_Research/Characters/Characters_Research.scene";
        const string MeshFolder = "Assets/_Research/Characters/Meshes";
        const string MatFolder = "Assets/_Research/Characters/Materials";
        const string ClipFolder = "Assets/_Research/Characters/Clips";
        const string TriggerPath = "Assets/_Game/EditorTriggers/ImportCharacters.now";
        /// <summary>与场景导入不一致：场景用 0.01。可玩时应用 SceneScale/CharacterScale。</summary>
        public const float Scale = 0.05f;

        // Shared character.amb poses to bake (source 0). Keep small for research.
        static readonly int[] SharedPoseIds = { 10, 7, 1, 200 };

        static readonly string[] SkcFolderCandidates =
        {
            "Assets/Art/流星素材/01-美术/模型-角色骨骼皮肤/pmodel",
            @"F:\流星蝴蝶剑\流星素材\01-美术\模型-角色骨骼皮肤\pmodel",
            @"F:\流星蝴蝶剑\Meteor\pmodel"
        };

        static readonly string[] TexFolderCandidates =
        {
            "Assets/Art/流星素材/01-美术/贴图-角色与道具/ptexture/ptexture",
            @"F:\流星蝴蝶剑\流星素材\01-美术\贴图-角色与道具\ptexture\ptexture",
            @"F:\流星蝴蝶剑\Meteor\texture"
        };

        static readonly string[] CommonFolderCandidates =
        {
            "Assets/Art/流星素材/01-美术/模型-角色骨骼皮肤/Common",
            @"F:\流星蝴蝶剑\流星素材\01-美术/模型-角色骨骼皮肤/Common",
            @"F:\流星蝴蝶剑\Meteor\Common"
        };

        static EdgeGapCharacterResearchImporter()
        {
            EditorApplication.delayCall += TryConsumeTrigger;
        }

        static void TryConsumeTrigger()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryConsumeTrigger;
                return;
            }

            if (!File.Exists(TriggerPath))
                return;

            try
            {
                File.Delete(TriggerPath);
                if (File.Exists(TriggerPath + ".meta"))
                    File.Delete(TriggerPath + ".meta");
            }
            catch
            {
                // ignore
            }

            Debug.Log("[Research] Trigger found — importing characters…");
            ImportCharacters();
        }

        [MenuItem("武林世界/研究导入/导入角色（私人学习）", false, 30)]
        public static void ImportCharacters()
        {
            string skcFolder = ResolveExisting(SkcFolderCandidates);
            if (skcFolder == null)
            {
                Debug.LogError("[Research] pmodel folder not found.");
                return;
            }

            string texFolder = ResolveExisting(TexFolderCandidates);
            string commonFolder = ResolveExisting(CommonFolderCandidates);

            EnsureFolder("Assets/_Research");
            EnsureFolder("Assets/_Research/Characters");
            EnsureFolder(MeshFolder);
            EnsureFolder(MatFolder);
            EnsureFolder(ClipFolder);
            EnsureFolder("Assets/_Research/Characters/Textures");

            // Only keep path+header for shared amb — never load all 17k frames into RAM.
            string sharedAmbPath = commonFolder != null
                ? FindFile(commonFolder, "character.amb")
                : null;
            AmbReader.Header sharedHeader = null;
            if (sharedAmbPath != null)
            {
                try
                {
                    sharedHeader = AmbReader.ReadHeader(sharedAmbPath);
                    Debug.Log($"[Research] character.amb header frames={sharedHeader.FrameCount} (streamed)");
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("[Research] character.amb header failed: " + ex.Message);
                    sharedAmbPath = null;
                }
            }

            var skcFiles = ListBaseSkc(skcFolder);
            if (skcFiles.Count == 0)
            {
                Debug.LogError("[Research] No p*.skc found in " + skcFolder);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject("Characters_Research");
            var note = new GameObject("_PRIVATE_RESEARCH_ONLY");
            note.transform.SetParent(root.transform, false);

            int cols = 5;
            float spacing = 2.2f;
            int built = 0;

            for (int i = 0; i < skcFiles.Count; i++)
            {
                string path = skcFiles[i];
                string id = Path.GetFileNameWithoutExtension(path);
                try
                {
                    EditorUtility.DisplayProgressBar("Research Characters", id, (float)i / skcFiles.Count);
                    var go = BuildAnimatedCharacter(skcFolder, id, texFolder, sharedAmbPath, sharedHeader);
                    if (go == null) continue;
                    go.transform.SetParent(root.transform, false);
                    int row = i / cols;
                    int col = i % cols;
                    go.transform.position = new Vector3(col * spacing, 0f, -row * spacing);
                    built++;
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[Research] Failed {id}: {ex}");
                }
            }

            EditorUtility.ClearProgressBar();
            FrameCamera(root);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Research] Characters+anims imported: {built} → {ScenePath}");

            PlaceP0IntoSn01(texFolder, skcFolder, sharedAmbPath, sharedHeader);
        }

        static void PlaceP0IntoSn01(string texFolder, string skcFolder, string sharedAmbPath, AmbReader.Header sharedHeader)
        {
            const string sn01 = "Assets/_Research/Sn01/Sn01_Research.scene";
            if (!File.Exists(sn01))
                return;

            var scene = EditorSceneManager.OpenScene(sn01, OpenSceneMode.Single);
            var existing = GameObject.Find("Sn01_Research/Characters");
            if (existing != null)
                Object.DestroyImmediate(existing);

            var parent = GameObject.Find("Sn01_Research");
            if (parent == null)
                return;

            var holder = new GameObject("Characters");
            holder.transform.SetParent(parent.transform, false);

            var go = BuildAnimatedCharacter(skcFolder, "p0", texFolder, sharedAmbPath, sharedHeader);
            if (go != null)
            {
                go.transform.SetParent(holder.transform, false);
                go.transform.position = Vector3.zero;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Research] Placed animated p0 into Sn01_Research.");
        }

        static GameObject BuildAnimatedCharacter(
            string folder, string id, string texFolder, string sharedAmbPath, AmbReader.Header sharedHeader)
        {
            string skcPath = FindFile(folder, id + ".skc");
            if (skcPath == null) return null;

            string bncPath = FindFile(folder, id + ".bnc") ?? FindFile(folder, id.ToUpperInvariant() + ".bnc");
            // P0.bnc style
            if (bncPath == null)
            {
                string full = ToFull(folder);
                foreach (var f in Directory.GetFiles(full, "*.bnc"))
                {
                    if (string.Equals(Path.GetFileNameWithoutExtension(f), id, System.StringComparison.OrdinalIgnoreCase))
                    {
                        bncPath = f;
                        break;
                    }
                }
            }

            var model = SkcReader.Read(skcPath);
            if (model.Skins.Count == 0) return null;

            BncReader.Skeleton skel = null;
            if (bncPath != null)
                skel = BncReader.Read(bncPath);

            var root = new GameObject(id);
            Transform[] boneTransforms = null;
            Transform[] dummyTransforms = null;
            string[] bonePaths = null;
            string[] dummyPaths = null;

            if (skel != null && skel.Bones.Count > 0)
            {
                BuildSkeleton(root.transform, root.transform, skel,
                    out boneTransforms, out dummyTransforms, out bonePaths, out dummyPaths);
            }

            for (int si = 0; si < model.Skins.Count; si++)
            {
                var skin = model.Skins[si];
                if (skin.Vertices.Count == 0 || skin.Triangles.Count == 0)
                    continue;

                bool skinned = boneTransforms != null && boneTransforms.Length > 0;
                var mesh = BuildSkinnedMesh(skin, id + "_" + skin.Name, boneTransforms, root.transform, skinned);
                string meshPath = $"{MeshFolder}/{Sanitize(id)}_{Sanitize(skin.Name)}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                if (existing != null)
                    AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);

                var mats = BuildMaterials(skin, id, texFolder);
                var go = new GameObject(skin.Name);
                go.transform.SetParent(root.transform, false);

                if (skinned)
                {
                    var smr = go.AddComponent<SkinnedMeshRenderer>();
                    smr.sharedMesh = mesh;
                    smr.sharedMaterials = mats;
                    smr.bones = boneTransforms;
                    // meteor_for_unity uses d_base as rootBone
                    smr.rootBone = dummyTransforms != null && dummyTransforms.Length > 0
                        ? dummyTransforms[0]
                        : boneTransforms[0];
                    smr.updateWhenOffscreen = true;
                }
                else
                {
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                }
            }

            // Runtime AMB player (reliable). Clip bake optional / slower — skip for now.
            if (skel != null && boneTransforms != null)
            {
                string ambPath = FindFile(folder, id + ".amb");
                if (ambPath != null)
                {
                    int start = 1, end = 65;
                    bool loop = true;
                    string posPath = FindPos(folder, id);
                    if (posPath != null)
                    {
                        var poses = PosReader.Read(posPath);
                        foreach (var pose in poses)
                        {
                            if (pose.Source == 1 && pose.Id == 0)
                            {
                                start = pose.Start;
                                end = pose.End;
                                loop = pose.Loop;
                                break;
                            }
                        }
                    }

                    var pivots = new Vector3[skel.Bones.Count];
                    for (int i = 0; i < skel.Bones.Count; i++)
                        pivots[i] = skel.Bones[i].Pivot;

                    var player = root.AddComponent<ResearchAmbPlayer>();
                    // Skip dummy[0] (d_base) — it parents bone b; keep BNC bind for it.
                    Transform[] dummiesForAnim = null;
                    if (dummyTransforms != null && dummyTransforms.Length > 1)
                    {
                        dummiesForAnim = new Transform[dummyTransforms.Length];
                        dummiesForAnim[0] = null; // freeze d_base
                        for (int i = 1; i < dummyTransforms.Length; i++)
                            dummiesForAnim[i] = dummyTransforms[i];
                    }

                    player.Setup(boneTransforms, dummiesForAnim, pivots, ambPath, Scale, start, end, loop);
                }
            }

            return root;
        }

        static void BuildSkeleton(
            Transform skeletonParent,
            Transform animRoot,
            BncReader.Skeleton skel,
            out Transform[] boneTransforms,
            out Transform[] dummyTransforms,
            out string[] bonePaths,
            out string[] dummyPaths)
        {
            var armature = new GameObject("Armature").transform;
            armature.SetParent(skeletonParent, false);

            var byName = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
            boneTransforms = new Transform[skel.Bones.Count];
            dummyTransforms = new Transform[skel.Dummies.Count];
            bonePaths = new string[skel.Bones.Count];
            dummyPaths = new string[skel.Dummies.Count];

            for (int i = 0; i < skel.Bones.Count; i++)
            {
                var b = skel.Bones[i];
                var t = new GameObject(b.Name).transform;
                byName[b.Name] = t;
                boneTransforms[i] = t;
            }

            for (int i = 0; i < skel.Dummies.Count; i++)
            {
                var d = skel.Dummies[i];
                var t = new GameObject(d.Name).transform;
                byName[d.Name] = t;
                dummyTransforms[i] = t;
            }

            void Wire(BncReader.Bone bone, Transform t)
            {
                Transform parent = armature;
                if (!string.IsNullOrEmpty(bone.ParentName) && byName.TryGetValue(bone.ParentName, out var p))
                    parent = p;
                else if (!string.IsNullOrEmpty(bone.ParentName))
                {
                    var resolved = ResolveParentRef(bone.ParentName, skel, byName);
                    if (resolved != null) parent = resolved;
                }

                t.SetParent(parent, false);
                // Joe/meteor_for_unity: YZ swap on pivot; quat already converted in BncReader.
                t.localPosition = MeteorCoord.ToUnity(bone.Pivot, Scale);
                t.localRotation = bone.Rotation;
                t.localScale = Vector3.one;
            }

            for (int i = 0; i < skel.Bones.Count; i++)
                Wire(skel.Bones[i], boneTransforms[i]);
            for (int i = 0; i < skel.Dummies.Count; i++)
                Wire(skel.Dummies[i], dummyTransforms[i]);

            for (int i = 0; i < boneTransforms.Length; i++)
                bonePaths[i] = AnimationUtility.CalculateTransformPath(boneTransforms[i], animRoot);
            for (int i = 0; i < dummyTransforms.Length; i++)
                dummyPaths[i] = AnimationUtility.CalculateTransformPath(dummyTransforms[i], animRoot);
        }

        static Transform ResolveParentRef(
            string parentName,
            BncReader.Skeleton skel,
            Dictionary<string, Transform> byName)
        {
            if (byName.TryGetValue(parentName, out var t))
                return t;

            // "b13" → bone index 13, "d3" → dummy index 3
            if (parentName.Length >= 2)
            {
                char kind = parentName[0];
                if ((kind == 'b' || kind == 'B' || kind == 'd' || kind == 'D') &&
                    int.TryParse(parentName.Substring(1), out int idx))
                {
                    if ((kind == 'b' || kind == 'B') && idx >= 0 && idx < skel.Bones.Count)
                        return byName[skel.Bones[idx].Name];
                    if ((kind == 'd' || kind == 'D') && idx >= 0 && idx < skel.Dummies.Count)
                        return byName[skel.Dummies[idx].Name];
                }
            }

            return null;
        }

        static Mesh BuildSkinnedMesh(
            SkcReader.Skin skin, string name, Transform[] bones, Transform meshSpace, bool skinned)
        {
            int vc = skin.Vertices.Count;
            var pos = new Vector3[vc];
            var uv = new Vector2[vc];
            var weights = new UnityEngine.BoneWeight[vc];

            for (int i = 0; i < vc; i++)
            {
                pos[i] = MeteorCoord.ToUnity(skin.Vertices[i].Position, Scale);
                // meteor_for_unity keeps vt as-is (no V flip).
                uv[i] = skin.Vertices[i].Uv;
                var w = skin.Vertices[i].Weight;
                int maxBone = bones != null ? bones.Length - 1 : 0;
                weights[i] = new UnityEngine.BoneWeight
                {
                    boneIndex0 = Mathf.Clamp(w.I0, 0, Mathf.Max(0, maxBone)),
                    boneIndex1 = Mathf.Clamp(w.I1, 0, Mathf.Max(0, maxBone)),
                    boneIndex2 = Mathf.Clamp(w.I2, 0, Mathf.Max(0, maxBone)),
                    boneIndex3 = Mathf.Clamp(w.I3, 0, Mathf.Max(0, maxBone)),
                    weight0 = w.W0,
                    weight1 = w.W1,
                    weight2 = w.W2,
                    weight3 = w.W3
                };
            }

            var buckets = new Dictionary<int, List<int>>();
            var order = new List<int>();
            foreach (var t in skin.Triangles)
            {
                int m = t.MaterialIndex;
                if (!buckets.ContainsKey(m))
                {
                    buckets[m] = new List<int>();
                    order.Add(m);
                }

                // YZ swap flips winding — use i0,i2,i1 like meteor_for_unity.
                buckets[m].Add(t.I0);
                buckets[m].Add(t.I2);
                buckets[m].Add(t.I1);
            }

            var mesh = new Mesh { name = name };
            if (vc > 65535)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetUVs(0, uv);
            mesh.boneWeights = weights;
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++)
                mesh.SetTriangles(buckets[order[i]], i, true);

            if (skinned && bones != null && bones.Length > 0 && meshSpace != null)
            {
                var bind = new Matrix4x4[bones.Length];
                Matrix4x4 spaceL2W = meshSpace.localToWorldMatrix;
                for (int i = 0; i < bones.Length; i++)
                    bind[i] = bones[i].worldToLocalMatrix * spaceL2W;
                mesh.bindposes = bind;
            }

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        static string FindPos(string folder, string id)
        {
            string p = FindFile(folder, id + ".pos") ?? FindFile(folder, id.ToUpperInvariant() + ".POS");
            if (p != null) return p;
            string full = ToFull(folder);
            if (!Directory.Exists(full)) return null;
            foreach (var f in Directory.GetFiles(full, "*.pos"))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(f), id, System.StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            foreach (var f in Directory.GetFiles(full, "*.POS"))
            {
                if (string.Equals(Path.GetFileNameWithoutExtension(f), id, System.StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            return null;
        }

        static AnimationClip BakeClip(
            string charId,
            PosReader.Pose pose,
            string ambPath,
            AmbReader.Header header,
            BncReader.Skeleton skel,
            string[] bonePaths,
            string[] dummyPaths)
        {
            int start = Mathf.Clamp(pose.Start, 0, header.FrameCount - 1);
            int end = Mathf.Clamp(pose.End, start, header.FrameCount - 1);
            float fps = header.Fps > 0 ? header.Fps : 30f;
            string clipName = $"{Sanitize(charId)}_Pose{pose.Id}_s{pose.Source}";
            string clipPath = $"{ClipFolder}/{clipName}.anim";

            AmbReader.Frame[] frames;
            try
            {
                frames = AmbReader.ReadFrameRange(ambPath, header, start, end);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[Research] BakeClip {clipName}: {ex.Message}");
                return null;
            }

            var clip = new AnimationClip
            {
                name = clipName,
                frameRate = fps,
                legacy = true,
                wrapMode = pose.Loop ? WrapMode.Loop : WrapMode.Once
            };

            int boneCount = Mathf.Min(skel.Bones.Count, header.BoneCount, bonePaths.Length);
            var posX = new AnimationCurve[boneCount];
            var posY = new AnimationCurve[boneCount];
            var posZ = new AnimationCurve[boneCount];
            var rotX = new AnimationCurve[boneCount];
            var rotY = new AnimationCurve[boneCount];
            var rotZ = new AnimationCurve[boneCount];
            var rotW = new AnimationCurve[boneCount];
            for (int b = 0; b < boneCount; b++)
            {
                posX[b] = new AnimationCurve();
                posY[b] = new AnimationCurve();
                posZ[b] = new AnimationCurve();
                rotX[b] = new AnimationCurve();
                rotY[b] = new AnimationCurve();
                rotZ[b] = new AnimationCurve();
                rotW[b] = new AnimationCurve();
            }

            int dummyCount = Mathf.Min(skel.Dummies.Count, header.DummyCount, dummyPaths != null ? dummyPaths.Length : 0);
            var dpx = new AnimationCurve[dummyCount];
            var dpy = new AnimationCurve[dummyCount];
            var dpz = new AnimationCurve[dummyCount];
            var drx = new AnimationCurve[dummyCount];
            var dry = new AnimationCurve[dummyCount];
            var drz = new AnimationCurve[dummyCount];
            var drw = new AnimationCurve[dummyCount];
            for (int d = 0; d < dummyCount; d++)
            {
                dpx[d] = new AnimationCurve();
                dpy[d] = new AnimationCurve();
                dpz[d] = new AnimationCurve();
                drx[d] = new AnimationCurve();
                dry[d] = new AnimationCurve();
                drz[d] = new AnimationCurve();
                drw[d] = new AnimationCurve();
            }

            Quaternion[] prev = new Quaternion[boneCount];
            Quaternion[] prevD = new Quaternion[dummyCount];
            for (int b = 0; b < boneCount; b++) prev[b] = Quaternion.identity;
            for (int d = 0; d < dummyCount; d++) prevD[d] = Quaternion.identity;

            for (int i = 0; i < frames.Length; i++)
            {
                float t = i / fps;
                var frame = frames[i];

                for (int b = 0; b < boneCount; b++)
                {
                    Vector3 lp = b == 0
                        ? MeteorCoord.ToUnity(frame.RootPosition, Scale)
                        : MeteorCoord.ToUnity(skel.Bones[b].Pivot, Scale);

                    Quaternion q = frame.BoneRotations[b];
                    if (i > 0 && Quaternion.Dot(prev[b], q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prev[b] = q;

                    posX[b].AddKey(t, lp.x);
                    posY[b].AddKey(t, lp.y);
                    posZ[b].AddKey(t, lp.z);
                    rotX[b].AddKey(t, q.x);
                    rotY[b].AddKey(t, q.y);
                    rotZ[b].AddKey(t, q.z);
                    rotW[b].AddKey(t, q.w);
                }

                for (int d = 0; d < dummyCount; d++)
                {
                    var dk = frame.Dummies[d];
                    Vector3 lp = MeteorCoord.ToUnity(dk.Position, Scale);
                    Quaternion q = dk.Rotation;
                    if (i > 0 && Quaternion.Dot(prevD[d], q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    prevD[d] = q;
                    dpx[d].AddKey(t, lp.x);
                    dpy[d].AddKey(t, lp.y);
                    dpz[d].AddKey(t, lp.z);
                    drx[d].AddKey(t, q.x);
                    dry[d].AddKey(t, q.y);
                    drz[d].AddKey(t, q.z);
                    drw[d].AddKey(t, q.w);
                }
            }

            for (int b = 0; b < boneCount; b++)
            {
                string path = bonePaths[b];
                // Only bone 0 gets animated position from AMB; others keep bind pivot (still keyed constant).
                SetCurve(clip, path, "localPosition.x", posX[b]);
                SetCurve(clip, path, "localPosition.y", posY[b]);
                SetCurve(clip, path, "localPosition.z", posZ[b]);
                SetCurve(clip, path, "localRotation.x", rotX[b]);
                SetCurve(clip, path, "localRotation.y", rotY[b]);
                SetCurve(clip, path, "localRotation.z", rotZ[b]);
                SetCurve(clip, path, "localRotation.w", rotW[b]);
            }

            for (int d = 0; d < dummyCount; d++)
            {
                string path = dummyPaths[d];
                SetCurve(clip, path, "localPosition.x", dpx[d]);
                SetCurve(clip, path, "localPosition.y", dpy[d]);
                SetCurve(clip, path, "localPosition.z", dpz[d]);
                SetCurve(clip, path, "localRotation.x", drx[d]);
                SetCurve(clip, path, "localRotation.y", dry[d]);
                SetCurve(clip, path, "localRotation.z", drz[d]);
                SetCurve(clip, path, "localRotation.w", drw[d]);
            }

            clip.EnsureQuaternionContinuity();

            var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (old != null)
                AssetDatabase.DeleteAsset(clipPath);
            AssetDatabase.CreateAsset(clip, clipPath);
            return clip;
        }

        static void SetCurve(AnimationClip clip, string path, string prop, AnimationCurve curve)
        {
            // Flatten keys for constants
            for (int i = 0; i < curve.length; i++)
            {
                var k = curve[i];
                k.tangentMode = (int)AnimationUtility.TangentMode.Linear;
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            clip.SetCurve(path, typeof(Transform), prop, curve);
        }

        static Material[] BuildMaterials(SkcReader.Skin skin, string id, string texFolder)
        {
            var used = new List<int>();
            var seen = new HashSet<int>();
            foreach (var t in skin.Triangles)
            {
                if (seen.Add(t.MaterialIndex))
                    used.Add(t.MaterialIndex);
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("URP/Lit")
                         ?? Shader.Find("Standard");

            var mats = new Material[used.Count];
            for (int i = 0; i < used.Count; i++)
            {
                int mi = used[i];
                var info = mi >= 0 && mi < skin.Materials.Count ? skin.Materials[mi] : null;
                string matName = $"{Sanitize(id)}_M{mi}";
                string matPath = $"{MatFolder}/{matName}.mat";
                var old = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (old != null)
                    AssetDatabase.DeleteAsset(matPath);

                var mat = new Material(shader) { name = matName };
                bool alpha = info != null &&
                             info.Option != null &&
                             info.Option.IndexOf("ALPHA", System.StringComparison.OrdinalIgnoreCase) >= 0;

                if (mat.HasProperty("_Cull"))
                    mat.SetFloat("_Cull", info != null && info.TwoSide ? 0f : 2f);
                // Meteor textures are baked-lit; keep URP Lit nearly matte.
                if (mat.HasProperty("_Smoothness"))
                    mat.SetFloat("_Smoothness", 0.05f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0f);

                if (alpha)
                {
                    // Only cut near-zero alpha (hair/edges); body TGA is ~98% opaque.
                    if (mat.HasProperty("_AlphaClip"))
                        mat.SetFloat("_AlphaClip", 1f);
                    if (mat.HasProperty("_Cutoff"))
                        mat.SetFloat("_Cutoff", 0.1f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = (int)RenderQueue.AlphaTest;
                }

                Texture2D tex = null;
                if (info != null && !string.IsNullOrEmpty(info.Texture) && texFolder != null)
                    tex = LoadTexture(texFolder, info.Texture);

                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap"))
                        mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex"))
                        mat.SetTexture("_MainTex", tex);
                }
                else
                {
                    var c = Color.HSVToRGB((mi * 0.2f) % 1f, 0.4f, 0.85f);
                    if (mat.HasProperty("_BaseColor"))
                        mat.SetColor("_BaseColor", c);
                }

                AssetDatabase.CreateAsset(mat, matPath);
                mats[i] = mat;
            }

            return mats;
        }

        static Texture2D LoadTexture(string folder, string fileName)
        {
            string assetFolder = folder.Replace('\\', '/');
            if (assetFolder.StartsWith("Assets/"))
            {
                string direct = $"{assetFolder}/{fileName}";
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(direct);
                if (t != null) return t;

                string[] guids = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName), new[] { assetFolder });
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (string.Equals(Path.GetFileName(p), fileName, System.StringComparison.OrdinalIgnoreCase))
                        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                }
            }

            string abs = Path.Combine(folder, fileName);
            if (!File.Exists(abs) && Directory.Exists(folder))
            {
                foreach (var f in Directory.GetFiles(folder))
                {
                    if (string.Equals(Path.GetFileName(f), fileName, System.StringComparison.OrdinalIgnoreCase))
                    {
                        abs = f;
                        break;
                    }
                }
            }

            if (!File.Exists(abs))
            {
                Debug.LogWarning("[Research] Missing character texture: " + fileName);
                return null;
            }

            string dest = $"Assets/_Research/Characters/Textures/{Path.GetFileName(abs)}";
            if (!File.Exists(dest))
                File.Copy(abs, dest, true);
            AssetDatabase.ImportAsset(dest);

            var importer = AssetImporter.GetAtPath(dest) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(dest);
        }

        static List<string> ListBaseSkc(string folder)
        {
            var list = new List<string>();
            string full = ToFull(folder);
            if (!Directory.Exists(full))
                return list;

            foreach (var f in Directory.GetFiles(full, "*.skc"))
            {
                string name = Path.GetFileNameWithoutExtension(f);
                if (name.IndexOf('_') >= 0) continue;
                if (!name.StartsWith("p", System.StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(f);
            }

            list.Sort((a, b) =>
            {
                string na = Path.GetFileNameWithoutExtension(a).ToLowerInvariant();
                string nb = Path.GetFileNameWithoutExtension(b).ToLowerInvariant();
                return ComparePlayerId(na, nb);
            });
            return list;
        }

        static int ComparePlayerId(string a, string b)
        {
            int ia = ParsePlayerNum(a);
            int ib = ParsePlayerNum(b);
            if (ia >= 0 && ib >= 0) return ia.CompareTo(ib);
            return string.CompareOrdinal(a, b);
        }

        static int ParsePlayerNum(string name)
        {
            if (name == "pt") return 100;
            if (name.Length < 2 || name[0] != 'p') return -1;
            if (int.TryParse(name.Substring(1), out int n)) return n;
            return -1;
        }

        static string FindFile(string folder, string fileName)
        {
            string full = ToFull(folder);
            if (!Directory.Exists(full)) return null;
            string p = Path.Combine(full, fileName);
            if (File.Exists(p)) return p;
            foreach (var f in Directory.GetFiles(full))
            {
                if (string.Equals(Path.GetFileName(f), fileName, System.StringComparison.OrdinalIgnoreCase))
                    return f;
            }
            return null;
        }

        static string ToFull(string folder)
        {
            return folder.StartsWith("Assets/")
                ? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), folder))
                : folder;
        }

        static void FrameCamera(GameObject root)
        {
            var rends = root.GetComponentsInChildren<Renderer>();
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
            float radius = Mathf.Max(3f, b.extents.magnitude);
            cam.transform.position = center + new Vector3(0f, radius * 0.35f, -radius * 1.1f);
            cam.transform.LookAt(center + Vector3.up * 0.4f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = Mathf.Max(100f, radius * 8f);
        }

        static string ResolveExisting(string[] candidates)
        {
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                if (c.StartsWith("Assets/"))
                {
                    string full = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), c));
                    if (Directory.Exists(full) || File.Exists(full))
                        return c.Replace('\\', '/');
                }
                if (Directory.Exists(c) || File.Exists(c))
                    return c;
            }
            return null;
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

        static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return string.IsNullOrEmpty(name) ? "Obj" : name;
        }

        /// <summary>
        /// 仅烘焙 p0 指定 Pose → Assets/_Research/Characters/Clips。
        /// 返回成功数量。
        /// </summary>
        public static int BakeP0Poses(int[] poseIds)
        {
            if (poseIds == null || poseIds.Length == 0)
                return 0;

            string skcFolder = ResolveExisting(SkcFolderCandidates);
            string commonFolder = ResolveExisting(CommonFolderCandidates);
            if (skcFolder == null)
            {
                Debug.LogError("[Research] BakeP0Poses: pmodel folder not found.");
                return 0;
            }

            string bncPath = FindFile(skcFolder, "p0.bnc") ?? FindFile(skcFolder, "P0.bnc");
            string posPath = FindPos(skcFolder, "p0");
            string charAmb = FindFile(skcFolder, "p0.amb") ?? FindFile(skcFolder, "P0.amb");
            string sharedAmb = commonFolder != null ? FindFile(commonFolder, "character.amb") : null;
            if (bncPath == null || posPath == null)
            {
                Debug.LogError("[Research] BakeP0Poses: missing p0.bnc / P0.POS");
                return 0;
            }

            EnsureFolder(ClipFolder);
            var skel = BncReader.Read(bncPath);
            var poses = PosReader.Read(posPath);
            var byId = new Dictionary<int, PosReader.Pose>();
            for (int i = 0; i < poses.Count; i++)
                byId[poses[i].Id] = poses[i];

            var temp = new GameObject("_BakePoseTemp");
            try
            {
                BuildSkeleton(temp.transform, temp.transform, skel,
                    out _, out _, out var bonePaths, out var dummyPaths);

                AmbReader.Header sharedHeader = null;
                AmbReader.Header charHeader = null;
                if (sharedAmb != null)
                {
                    try { sharedHeader = AmbReader.ReadHeader(sharedAmb); }
                    catch (System.Exception ex) { Debug.LogWarning("[Research] shared amb: " + ex.Message); }
                }
                if (charAmb != null)
                {
                    try { charHeader = AmbReader.ReadHeader(charAmb); }
                    catch (System.Exception ex) { Debug.LogWarning("[Research] p0 amb: " + ex.Message); }
                }

                int baked = 0;
                for (int i = 0; i < poseIds.Length; i++)
                {
                    int id = poseIds[i];
                    if (!byId.TryGetValue(id, out var pose))
                    {
                        Debug.LogWarning($"[Research] Pose {id} not in P0.POS");
                        continue;
                    }

                    string ambPath = pose.Source == 1 ? charAmb : sharedAmb;
                    AmbReader.Header header = pose.Source == 1 ? charHeader : sharedHeader;
                    if (string.IsNullOrEmpty(ambPath) || header == null)
                    {
                        Debug.LogWarning($"[Research] Pose {id}: missing amb source={pose.Source}");
                        continue;
                    }

                    EditorUtility.DisplayProgressBar("Bake Poses", $"Pose {id}", (float)i / poseIds.Length);
                    var clip = BakeClip("p0", pose, ambPath, header, skel, bonePaths, dummyPaths);
                    if (clip != null)
                        baked++;
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[Research] BakeP0Poses done: {baked}/{poseIds.Length}");
                return baked;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(temp);
            }
        }
    }
}
#endif
