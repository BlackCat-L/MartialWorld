#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// 生成对齐流星 Pose 的 Animator Controller：
    /// 2D 四向走 + 持武 Idle + 刀/匕首 AAA。
    /// </summary>
    public static class EdgeGapCreatePlayerAnimator
    {
        const string OutPath = "Assets/_Game/Animation/AC_Research_Player.controller";
        const string ClipDir = "Assets/_Game/Animation/Clips";
        const string ResearchClipDir = "Assets/_Research/Characters/Clips";
        const string TriggerPath = "Assets/_Game/EditorTriggers/CreatePlayerAnimator.now";

        [MenuItem("武林世界/研究导入/生成玩家 Animator Controller", false, 45)]
        public static void Build()
        {
            Directory.CreateDirectory(ClipDir);

            var idle = Ensure("p0_Idle", "p0_Pose0_s1", loop: true);
            var stanceBlade = Ensure("p0_StanceBlade", "p0_Pose8_s0", loop: true)
                              ?? Ensure("p0_StanceBlade", "p0_Pose1_s0", loop: true);
            var stanceDagger = Ensure("p0_StanceDagger", "p0_Pose5_s0", loop: true) ?? stanceBlade;
            var walkF = Ensure("p0_WalkF", "p0_Pose140_s1", loop: true) ?? Ensure("p0_WalkF", "p0_Pose7_s0", loop: true);
            var walkR = Ensure("p0_WalkR", "p0_Pose141_s0", loop: true) ?? walkF;
            var walkL = Ensure("p0_WalkL", "p0_Pose142_s0", loop: true) ?? walkF;
            var walkB = Ensure("p0_WalkB", "p0_Pose143_s0", loop: true) ?? walkF;

            var atkB1 = Ensure("p0_AtkBlade1", "p0_Pose295_s0", loop: false)
                        ?? Ensure("p0_AtkBlade1", "p0_Pose200_s0", loop: false);
            var atkB2 = Ensure("p0_AtkBlade2", "p0_Pose296_s0", loop: false) ?? atkB1;
            var atkB3 = Ensure("p0_AtkBlade3", "p0_Pose297_s0", loop: false) ?? atkB1;
            var atkD1 = Ensure("p0_AtkDagger1", "p0_Pose248_s0", loop: false) ?? atkB1;
            var atkD2 = Ensure("p0_AtkDagger2", "p0_Pose249_s0", loop: false) ?? atkD1;
            var atkD3 = Ensure("p0_AtkDagger3", "p0_Pose250_s0", loop: false) ?? atkD1;
            var hurt = Ensure("p0_Hurt", "p0_Pose94_s0", loop: false)
                       ?? Ensure("p0_Hurt", "p0_Pose32_s1", loop: false)
                       ?? idle;

            if (idle == null || walkF == null)
            {
                EditorUtility.DisplayDialog("失败", "缺少研究动画 Clip，请先导入角色 / 烘焙 Pose。", "好的");
                return;
            }

            if (File.Exists(OutPath))
                AssetDatabase.DeleteAsset(OutPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(OutPath);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Weapon", AnimatorControllerParameterType.Int);
            controller.AddParameter("ComboStep", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            var root = controller.layers[0].stateMachine;

            var stIdle = root.AddState("Idle", new Vector3(280, 0, 0));
            stIdle.motion = idle;
            root.defaultState = stIdle;

            var stIdleBlade = root.AddState("Idle_Blade", new Vector3(280, -90, 0));
            stIdleBlade.motion = stanceBlade != null ? stanceBlade : idle;
            var stIdleDagger = root.AddState("Idle_Dagger", new Vector3(280, 90, 0));
            stIdleDagger.motion = stanceDagger != null ? stanceDagger : idle;

            var walkTree = new BlendTree
            {
                name = "Walk_2D",
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveY",
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(walkTree, controller);
            walkTree.AddChild(walkF, new Vector2(0f, 1f));
            walkTree.AddChild(walkB, new Vector2(0f, -1f));
            walkTree.AddChild(walkR, new Vector2(1f, 0f));
            walkTree.AddChild(walkL, new Vector2(-1f, 0f));
            walkTree.AddChild(idle, new Vector2(0f, 0f));

            var stWalk = root.AddState("Walk", new Vector3(520, 0, 0));
            stWalk.motion = walkTree;

            AddFloatTrans(stIdle, stWalk, "Speed", true, 0.35f, 0.12f);
            AddFloatTrans(stIdleBlade, stWalk, "Speed", true, 0.35f, 0.12f);
            AddFloatTrans(stIdleDagger, stWalk, "Speed", true, 0.35f, 0.12f);
            AddFloatTrans(stWalk, stIdle, "Speed", false, 0.35f, 0.12f);

            AddIntTrans(stIdle, stIdleBlade, "Weapon", 3, 0.08f);
            AddIntTrans(stIdle, stIdleDagger, "Weapon", 1, 0.08f);
            AddIntTrans(stIdleBlade, stIdleDagger, "Weapon", 1, 0.08f);
            AddIntTrans(stIdleDagger, stIdleBlade, "Weapon", 3, 0.08f);

            // Blade AAA
            var stB1 = root.AddState("Blade_A", new Vector3(780, -120, 0));
            stB1.motion = atkB1 != null ? atkB1 : idle;
            var stB2 = root.AddState("Blade_AA", new Vector3(980, -120, 0));
            stB2.motion = atkB2 != null ? atkB2 : stB1.motion;
            var stB3 = root.AddState("Blade_AAA", new Vector3(1180, -120, 0));
            stB3.motion = atkB3 != null ? atkB3 : stB1.motion;

            // Dagger AAA
            var stD1 = root.AddState("Dagger_A", new Vector3(780, 40, 0));
            stD1.motion = atkD1 != null ? atkD1 : idle;
            var stD2 = root.AddState("Dagger_AA", new Vector3(980, 40, 0));
            stD2.motion = atkD2 != null ? atkD2 : stD1.motion;
            var stD3 = root.AddState("Dagger_AAA", new Vector3(1180, 40, 0));
            stD3.motion = atkD3 != null ? atkD3 : stD1.motion;

            var stHurt = root.AddState("Hurt", new Vector3(780, 160, 0));
            stHurt.motion = hurt != null ? hurt : idle;

            AddAttackAny(root, stB1, weapon: 3, combo: 0);
            AddAttackAny(root, stB2, weapon: 3, combo: 1);
            AddAttackAny(root, stB3, weapon: 3, combo: 2);
            AddAttackAny(root, stD1, weapon: 1, combo: 0);
            AddAttackAny(root, stD2, weapon: 1, combo: 1);
            AddAttackAny(root, stD3, weapon: 1, combo: 2);

            var anyHurt = root.AddAnyStateTransition(stHurt);
            anyHurt.hasExitTime = false;
            anyHurt.duration = 0.05f;
            anyHurt.AddCondition(AnimatorConditionMode.If, 0, "Hurt");

            ExitToIdle(stB1, stIdle, 0.92f);
            ExitToIdle(stB2, stIdle, 0.92f);
            ExitToIdle(stB3, stIdle, 0.92f);
            ExitToIdle(stD1, stIdle, 0.92f);
            ExitToIdle(stD2, stIdle, 0.92f);
            ExitToIdle(stD3, stIdle, 0.92f);
            ExitToIdle(stHurt, stIdle, 0.85f);

            // 连段：ComboStep 变化时 Any→对应段（Attack trigger + ComboStep）
            AddComboAdvance(stB1, stB2, 1);
            AddComboAdvance(stB2, stB3, 2);
            AddComboAdvance(stD1, stD2, 1);
            AddComboAdvance(stD2, stD3, 2);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = controller;
            EditorGUIUtility.PingObject(controller);
            Debug.Log(
                "[研究动画] AC_Research_Player 已生成\n" +
                "参数：MoveX/Y Speed Weapon ComboStep Attack Hurt Dead\n" +
                "刀/匕首 AAA + 四向 Walk Blend。缺烘焙 Clip 时会回退。");
        }

        [InitializeOnLoadMethod]
        static void Auto()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(TriggerPath)) return;
                if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
                try { File.Delete(TriggerPath); } catch { /* */ }
                Build();
            };
        }

        static void AddAttackAny(AnimatorStateMachine root, AnimatorState to, int weapon, int combo)
        {
            var t = root.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = 0.05f;
            t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            t.AddCondition(AnimatorConditionMode.Equals, weapon, "Weapon");
            t.AddCondition(AnimatorConditionMode.Equals, combo, "ComboStep");
        }

        static void AddComboAdvance(AnimatorState from, AnimatorState to, int combo)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0.08f;
            t.AddCondition(AnimatorConditionMode.Equals, combo, "ComboStep");
        }

        static void AddFloatTrans(AnimatorState from, AnimatorState to, string param, bool greater, float thr, float dur)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = dur;
            t.AddCondition(greater ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, thr, param);
        }

        static void AddIntTrans(AnimatorState from, AnimatorState to, string param, int value, float dur)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = dur;
            t.AddCondition(AnimatorConditionMode.Equals, value, param);
        }

        static void ExitToIdle(AnimatorState from, AnimatorState idle, float exitTime)
        {
            var t = from.AddTransition(idle);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = 0.1f;
        }

        static AnimationClip Ensure(string dstName, string researchClipName, bool loop)
        {
            string srcPath = $"{ResearchClipDir}/{researchClipName}.anim";
            string dstPath = $"{ClipDir}/{dstName}.anim";
            var src = AssetDatabase.LoadAssetAtPath<AnimationClip>(srcPath);
            if (src == null)
                return AssetDatabase.LoadAssetAtPath<AnimationClip>(dstPath);

            if (File.Exists(dstPath))
                AssetDatabase.DeleteAsset(dstPath);

            AssetDatabase.CopyAsset(srcPath, dstPath);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(dstPath);
            if (clip == null)
                return null;

            var so = new SerializedObject(clip);
            var legacy = so.FindProperty("m_Legacy");
            if (legacy != null)
            {
                legacy.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }
    }
}
#endif
