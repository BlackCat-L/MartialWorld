#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    [InitializeOnLoad]
    public static class EdgeGapVolumeOverlapProbe
    {
        const string TriggerPath = "Assets/_Game/EditorTriggers/ProbeVolumeOverlap.now";

        static EdgeGapVolumeOverlapProbe()
        {
            EditorApplication.delayCall += TryFromTrigger;
        }

        static void TryFromTrigger()
        {
            if (!File.Exists(TriggerPath))
                return;
            try { File.Delete(TriggerPath); } catch { /* */ }
            if (File.Exists(TriggerPath + ".meta"))
                try { File.Delete(TriggerPath + ".meta"); } catch { /* */ }
            Probe();
        }

        [MenuItem("武林世界/研究导入/探测 Volumes 与角色重叠")]
        public static void Probe()
        {
            var player = GameObject.Find("Player");
            Transform volumes = null;
            var root = GameObject.Find("Sn04_Playable");
            if (root != null)
                volumes = root.transform.Find("Volumes_Hidden");
            if (volumes == null)
            {
                var vh = GameObject.Find("Volumes_Hidden");
                if (vh != null) volumes = vh.transform;
            }

            if (player == null || volumes == null)
            {
                Debug.LogWarning("[重叠探测] 缺 Player 或 Volumes_Hidden");
                return;
            }

            var cc = player.GetComponent<CharacterController>();
            Bounds pb;
            if (cc != null)
            {
                float sy = Mathf.Abs(player.transform.lossyScale.y);
                float sx = Mathf.Abs(player.transform.lossyScale.x);
                Vector3 worldCenter = player.transform.TransformPoint(cc.center);
                float worldH = cc.height * sy;
                float worldR = cc.radius * sx;
                pb = new Bounds(worldCenter, new Vector3(worldR * 2f, worldH, worldR * 2f));
            }
            else
            {
                pb = new Bounds(player.transform.position, Vector3.one);
            }

            var sb = new StringBuilder();
            int hit = 0;
            int boxes = 0;
            foreach (Transform child in volumes)
            {
                var box = child.GetComponent<BoxCollider>();
                if (box == null) continue;
                boxes++;
                if (!box.bounds.Intersects(pb)) continue;
                hit++;
                sb.AppendLine($"  重叠: {child.name} size={box.bounds.size} center={box.bounds.center}");
            }

            Debug.Log($"[重叠探测] Volumes盒={boxes} Player@{pb.center} size={pb.size} 重叠={hit}\n{sb}");
        }
    }
}
#endif
