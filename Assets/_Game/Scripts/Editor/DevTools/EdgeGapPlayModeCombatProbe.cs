#if UNITY_EDITOR
using System.IO;
using EdgeGap.Gameplay.Combat;
using UnityEditor;
using UnityEngine;

namespace EdgeGap.DevTools
{
    public static class EdgeGapPlayModeCombatProbe
    {
        const string Trigger = "Assets/_Game/EditorTriggers/ProbeCombat.now";

        [InitializeOnLoadMethod]
        static void Hook()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (!File.Exists(Trigger)) return;
            if (!EditorApplication.isPlaying) return;
            if (EditorApplication.isCompiling) return;
            try { File.Delete(Trigger); } catch { /* */ }

            var player = GameObject.Find("Player");
            var enemy = GameObject.Find("Enemy_P1");
            if (player == null || enemy == null)
            {
                Debug.LogWarning("[ProbeCombat] missing Player/Enemy");
                return;
            }

            // 拉近保证命中
            enemy.transform.position = player.transform.position + player.transform.forward * 1.4f + Vector3.up * 0.1f;
            var motor = player.GetComponent<CombatMotor>();
            if (motor == null)
            {
                Debug.LogWarning("[ProbeCombat] no CombatMotor");
                return;
            }

            bool ok = motor.RequestAttack();
            Debug.Log($"[ProbeCombat] RequestAttack={ok} enemyHp={enemy.GetComponent<Health>()?.CurrentHp}");
            EditorApplication.delayCall += () =>
            {
                EditorApplication.delayCall += () =>
                {
                    var hp = enemy.GetComponent<Health>();
                    Debug.Log($"[ProbeCombat] after hit enemyHp={hp?.CurrentHp}/{hp?.MaxHp}");
                };
            };
        }
    }
}
#endif
