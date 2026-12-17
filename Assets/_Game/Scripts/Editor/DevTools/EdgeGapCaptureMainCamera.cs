#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    public static class EdgeGapCaptureMainCamera
    {
        const string TriggerPath = "Assets/_Game/EditorTriggers/CaptureMainCamera.now";
        const string OutPath = "Temp/sn04_cam_capture.png";
        static double _nextCheck;

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextCheck)
                return;
            _nextCheck = EditorApplication.timeSinceStartup + 0.25;
            if (!File.Exists(TriggerPath))
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            try { File.Delete(TriggerPath); } catch { /* */ }
            if (File.Exists(TriggerPath + ".meta"))
                try { File.Delete(TriggerPath + ".meta"); } catch { /* */ }

            Capture();
        }

        static void Capture()
        {
            var camGo = GameObject.Find("ModelCamera");
            var cam = camGo != null ? camGo.GetComponent<Camera>() : Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[Capture] No ModelCamera / Main Camera");
                return;
            }

            int w = 1280;
            int h = 720;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            rt.Release();
            Object.DestroyImmediate(rt);

            Directory.CreateDirectory("Temp");
            File.WriteAllBytes(OutPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("[Capture] wrote " + Path.GetFullPath(OutPath) + " cam=" + cam.transform.position);
        }
    }
}
#endif
