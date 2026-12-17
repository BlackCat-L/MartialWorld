using UnityEngine;

namespace EdgeGap.Gameplay.LevelFlow
{
    /// <summary>
    /// Marks L01 whitebox zones and spawn points. Combat/wave logic comes later.
    /// </summary>
    public sealed class L01LevelBootstrap : MonoBehaviour
    {
        [Header("Zones")]
        [SerializeField] Transform tutorialZone;
        [SerializeField] Transform innZone;

        [Header("Spawns")]
        [SerializeField] Transform playerSpawn;
        [SerializeField] Transform[] enemySpawns;

        [Header("Props")]
        [SerializeField] Transform dummyAnchor;

        public Transform TutorialZone => tutorialZone;
        public Transform InnZone => innZone;
        public Transform PlayerSpawn => playerSpawn;
        public Transform DummyAnchor => dummyAnchor;

        public Transform GetEnemySpawn(int index)
        {
            if (enemySpawns == null || enemySpawns.Length == 0)
                return null;
            if (index < 0 || index >= enemySpawns.Length)
                return null;
            return enemySpawns[index];
        }

        void OnDrawGizmos()
        {
            if (playerSpawn != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(playerSpawn.position + Vector3.up, 0.5f);
            }

            if (enemySpawns == null)
                return;

            Gizmos.color = new Color(0.9f, 0.3f, 0.25f);
            for (int i = 0; i < enemySpawns.Length; i++)
            {
                if (enemySpawns[i] == null)
                    continue;
                Gizmos.DrawWireSphere(enemySpawns[i].position + Vector3.up, 0.45f);
            }
        }
    }
}
