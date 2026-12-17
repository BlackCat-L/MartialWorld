#if UNITY_EDITOR
using System.IO;
using UnityEditor;

namespace EdgeGap.DevTools
{
    [InitializeOnLoad]
    static class EdgeGapForceMeteorAnimRebuild
    {
        const string Flag = "Assets/_Game/EditorTriggers/ForceMeteorAnimRebuild.now";

        static EdgeGapForceMeteorAnimRebuild()
        {
            EditorApplication.delayCall += Run;
        }

        static void Run()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += Run;
                return;
            }

            if (!File.Exists(Flag))
                return;

            try { File.Delete(Flag); } catch { /* */ }
            if (File.Exists(Flag + ".meta"))
            {
                try { File.Delete(Flag + ".meta"); } catch { /* */ }
            }

            EdgeGapBakeMeteorPoses.Bake();
            EdgeGapSn04PlayableSetup.Build();
            UnityEngine.Debug.Log("[研究动画] Force rebuild: Pose 烘焙 + Animator + Sn04_Playable 已刷新。");
        }
    }
}
#endif
