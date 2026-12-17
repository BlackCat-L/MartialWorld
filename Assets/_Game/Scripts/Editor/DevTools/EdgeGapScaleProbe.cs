#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    [InitializeOnLoad]
    public static class EdgeGapScaleProbe
    {
        const string TriggerPath = "Assets/_Game/EditorTriggers/ProbeScale.now";

        static EdgeGapScaleProbe()
        {
            EditorApplication.delayCall += TryProbeFromTrigger;
        }

        static void TryProbeFromTrigger()
        {
            if (!File.Exists(TriggerPath))
                return;
            try { File.Delete(TriggerPath); } catch { /* */ }
            if (File.Exists(TriggerPath + ".meta"))
                try { File.Delete(TriggerPath + ".meta"); } catch { /* */ }
            Probe();
        }

        [MenuItem("武林世界/研究导入/探测 Sn04 比例")]
        public static void Probe()
        {
            var player = GameObject.Find("Player");
            var enemy = GameObject.Find("Enemy_P1");
            var fang = GameObject.Find("fang01") ?? GameObject.Find("Sn04_Playable/Geometry/fang01");
            var men = GameObject.Find("men01") ?? GameObject.Find("Sn04_Playable/Geometry/men01");
            var di = GameObject.Find("di") ?? GameObject.Find("Sn04_Playable/Geometry/di");
            var peng = GameObject.Find("peng1") ?? GameObject.Find("Sn04_Playable/Geometry/peng1");
            LogBounds("Player", player);
            LogBounds("Enemy_P1", enemy);
            LogBounds("fang01", fang);
            LogBounds("men01", men);
            LogBounds("di", di);
            LogBounds("peng1", peng);

            if (player != null && fang != null)
            {
                var pb = EncapsulateRenderers(player);
                var fb = EncapsulateRenderers(fang);
                Debug.Log($"[比例] 角色高={pb.size.y:F3}m  房高={fb.size.y:F3}m  角色/房={pb.size.y / Mathf.Max(0.001f, fb.size.y):F2}  场景Scale=0.01 角色Scale=0.05 比值={0.05f / 0.01f:F1}x");
            }
        }

        static void LogBounds(string label, GameObject go)
        {
            if (go == null)
            {
                Debug.Log($"[比例] {label}=null");
                return;
            }

            var b = EncapsulateRenderers(go);
            Debug.Log($"[比例] {label} pos={go.transform.position} lossyScale={go.transform.lossyScale} bounds.size={b.size} minY={b.min.y:F3} maxY={b.max.y:F3}");
        }

        static Bounds EncapsulateRenderers(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs == null || rs.Length == 0)
                return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++)
                b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}
#endif
