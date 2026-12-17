#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    /// <summary>
    /// Registers MainMenu + L01 in Editor Build Settings.
    /// Menu: EdgeGap/Setup Build Scenes
    /// </summary>
    public static class EdgeGapBuildScenesSetup
    {
        const string MainMenuPath = "Assets/_Game/Stages/Boot/MainMenu.scene";
        const string L01Path = "Assets/_Game/Stages/L01_Inn/L01_Inn.scene";

        [MenuItem("武林世界/工程/配置 Build 场景列表", false, 100)]
        public static void Setup()
        {
            var paths = new[] { MainMenuPath, L01Path };
            var scenes = new List<EditorBuildSettingsScene>();

            foreach (var path in paths)
            {
                if (!File.Exists(path))
                {
                    Debug.LogError("[EdgeGap] Missing scene: " + path);
                    continue;
                }

                scenes.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[EdgeGap] Build scenes set: MainMenu (0), L01_Inn (1).");
        }

        [InitializeOnLoadMethod]
        static void AutoSetupOnce()
        {
            const string key = "EdgeGap.BuildScenesAutoSetup.v1";
            if (SessionState.GetBool(key, false))
                return;

            if (!File.Exists(MainMenuPath) || !File.Exists(L01Path))
                return;

            Setup();
            SessionState.SetBool(key, true);
        }
    }
}
#endif
