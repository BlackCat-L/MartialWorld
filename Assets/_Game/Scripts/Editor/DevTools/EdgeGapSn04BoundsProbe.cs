#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    public static class EdgeGapSn04BoundsProbe
    {
        const string Trigger = "Assets/_Game/EditorTriggers/ProbeSn04Bounds.now";

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (!File.Exists(Trigger)) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            try { File.Delete(Trigger); } catch { /* */ }
            Probe();
        }

        static void Probe()
        {
            var player = GameObject.Find("Player");
            var geo = GameObject.Find("Sn04_Playable/Geometry") ?? GameObject.Find("Sn04_Research/Geometry");
            Debug.Log($"[Probe] player={(player != null ? player.transform.position.ToString("F2") : "null")}");
            if (geo == null)
            {
                Debug.LogWarning("[Probe] Geometry missing");
                return;
            }

            var rends = geo.GetComponentsInChildren<Renderer>(true);
            Bounds? all = null;
            int active = 0, disabled = 0;
            foreach (var r in rends)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy)
                {
                    disabled++;
                    continue;
                }

                active++;
                if (all == null) all = r.bounds;
                else
                {
                    var b = all.Value;
                    b.Encapsulate(r.bounds);
                    all = b;
                }

                if (r.name == "di" || r.name == "fang01" || r.name == "fang03" ||
                    r.name == "ying" || r.name == "peng1")
                {
                    Debug.Log(
                        $"[Probe] {r.name} center={r.bounds.center.ToString("F2")} size={r.bounds.size.ToString("F2")} active={r.gameObject.activeInHierarchy}");
                }
            }

            if (all != null)
            {
                Debug.Log(
                    $"[Probe] activeR={active} disabledR={disabled} world center={all.Value.center.ToString("F2")} size={all.Value.size.ToString("F2")} min={all.Value.min.ToString("F2")} max={all.Value.max.ToString("F2")}");
            }

            var camGo = GameObject.Find("ModelCamera");
            var cam = camGo != null ? camGo.GetComponent<Camera>() : Camera.main;
            if (cam != null)
            {
                var urp = cam.GetComponent("UniversalAdditionalCameraData");
                Debug.Log(
                    $"[Probe] cam={cam.name} pos={cam.transform.position.ToString("F2")} fwd={cam.transform.forward.ToString("F2")} near={cam.nearClipPlane} far={cam.farClipPlane} urp={(urp != null)}");
            }
        }
    }
}
#endif
