#if UNITY_EDITOR
using UnityEditor;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// 从 character.amb / p0.amb 烘焙战斗所需 Pose Clip（供 Animator 使用）。
    /// </summary>
    public static class EdgeGapBakeMeteorPoses
    {
        static readonly int[] PoseIds =
        {
            5, 8,
            140, 141, 142, 143,
            248, 249, 250,
            295, 296, 297,
            91, 92, 93, 94
        };

        [MenuItem("武林世界/研究导入/烘焙战斗 Pose Clips（p0）", false, 46)]
        public static void BakeMenu()
        {
            int n = Bake();
            if (n <= 0)
                EditorUtility.DisplayDialog("烘焙", "没有生成 Clip。请确认 pmodel / character.amb 路径可用。", "好的");
            else
                EditorUtility.DisplayDialog("烘焙", $"已烘焙 {n} 个 Pose Clip，并重建 AC_Research_Player。", "好的");
        }

        /// <summary>静默烘焙（供 Force rebuild 调用，不弹窗）。</summary>
        public static int Bake()
        {
            int n = EdgeGapCharacterResearchImporter.BakeP0Poses(PoseIds);
            EdgeGapCreatePlayerAnimator.Build();
            return n;
        }
    }
}
#endif
