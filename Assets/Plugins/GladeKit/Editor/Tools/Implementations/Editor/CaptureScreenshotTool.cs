using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GladeAgenticAI.Core.Tools;
using Cam = UnityEngine.Camera;

namespace GladeAgenticAI.Core.Tools.Implementations.Editor
{
    public class CaptureScreenshotTool : ITool
    {
        public string Name => "capture_screenshot";

        public string Execute(Dictionary<string, object> args)
        {
            string view = args.ContainsKey("view") ? args["view"]?.ToString()?.ToLower() : "game";
            string filename = args.ContainsKey("filename") ? args["filename"]?.ToString() : "screenshot.png";

            // Resolve save path
            string savePath = filename;
            if (!Path.IsPathRooted(savePath))
                savePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", savePath));

            string dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            if (view == "game" || view == "gameview")
            {
                return CaptureGameView(savePath);
            }
            else if (view == "scene" || view == "sceneview")
            {
                return CaptureSceneView(savePath);
            }
            else
            {
                return ToolUtils.CreateErrorResponse($"Unknown view: {view}. Supported: game, scene");
            }
        }

        private string CaptureGameView(string savePath)
        {
            // During Play Mode, ScreenCapture.CaptureScreenshotAsTexture works
            // because end-of-frame occurs naturally in the game loop.
            if (EditorApplication.isPlaying)
            {
                try
                {
                    Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                    byte[] bytes = tex.EncodeToPNG();
                    Object.DestroyImmediate(tex);
                    File.WriteAllBytes(savePath, bytes);
                    return ToolUtils.CreateSuccessResponse("Game View screenshot captured", new Dictionary<string, object>
                    {
                        { "path", savePath.Replace('\\', '/') },
                        { "view", "game" },
                        { "method", "ScreenCapture" }
                    });
                }
                catch (System.Exception ex)
                {
                    return ToolUtils.CreateErrorResponse($"Failed to capture during Play Mode: {ex.Message}");
                }
            }

            // Edit Mode: use RenderTexture approach for synchronous capture
            Cam cam = Cam.main;
            if (cam == null)
                cam = Cam.allCameras.FirstOrDefault(c => c.isActiveAndEnabled);
            if (cam == null)
                return ToolUtils.CreateErrorResponse("No active camera found in the scene.");

            return RenderAndSave(cam, savePath, "game", 1280, 720);
        }

        private string CaptureSceneView(string savePath)
        {
            SceneView sceneView = SceneView.lastActiveSceneView;
            if (sceneView == null)
                return ToolUtils.CreateErrorResponse("No active Scene View found. Open a Scene View tab first.");

            Cam cam = sceneView.camera;
            if (cam == null)
                return ToolUtils.CreateErrorResponse("Scene View camera not available");

            return RenderAndSave(cam, savePath, "scene",
                (int)sceneView.position.width,
                (int)sceneView.position.height);
        }

        private string RenderAndSave(Cam cam, string savePath, string view, int width, int height)
        {
            // Clamp to minimum reasonable size to avoid errors with uninitialized render targets
            int w = Mathf.Max(width, 320);
            int h = Mathf.Max(height, 180);

            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24);
            RenderTexture prevRT = cam.targetTexture;

            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            cam.targetTexture = prevRT;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);

            byte[] bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(savePath, bytes);

            return ToolUtils.CreateSuccessResponse("Screenshot captured", new Dictionary<string, object>
            {
                { "path", savePath.Replace('\\', '/') },
                { "view", view },
                { "width", w },
                { "height", h }
            });
        }
    }
}
