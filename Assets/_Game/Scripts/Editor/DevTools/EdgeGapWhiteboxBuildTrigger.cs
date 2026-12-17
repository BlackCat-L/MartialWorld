#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Drop / touch Assets/_Game/EditorTriggers/BuildWhitebox.now to rebuild whitebox scenes.
    /// File contents: "l01" builds L01 only; anything else builds all.
    /// </summary>
    [InitializeOnLoad]
    public static class EdgeGapWhiteboxBuildTrigger
    {
        const string TriggerPath = "Assets/_Game/EditorTriggers/BuildWhitebox.now";

        static EdgeGapWhiteboxBuildTrigger()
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

            string mode = "all";
            try
            {
                mode = File.ReadAllText(TriggerPath).Trim().ToLowerInvariant();
            }
            catch
            {
                // ignore
            }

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

            if (mode.Contains("l01"))
            {
                Debug.Log("[EdgeGap] Trigger found — building L01 only…");
                EdgeGapWhiteboxSceneBuilder.BuildL01Only();
            }
            else
            {
                Debug.Log("[EdgeGap] Trigger found — building whitebox scenes…");
                EdgeGapWhiteboxSceneBuilder.BuildAll();
            }
        }
    }
}
#endif
