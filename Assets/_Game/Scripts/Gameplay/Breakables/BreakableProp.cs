using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Gameplay.Breakables
{
    /// <summary>
    /// Whitebox breakable: HP → disable mesh/collider on death (loot later).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class BreakableProp : MonoBehaviour
    {
        [SerializeField] GameObject visualRoot;
        [SerializeField] Collider solidCollider;
        [SerializeField] GameObject lootPrefab;
        [SerializeField] Vector3 lootOffset = new Vector3(0f, 0.4f, 0f);

        Health _health;
        bool _broken;

        public void SetLootPrefab(GameObject prefab) => lootPrefab = prefab;

        void Awake()
        {
            _health = GetComponent<Health>();
            if (visualRoot == null)
                visualRoot = gameObject;
            if (solidCollider == null)
                solidCollider = GetComponent<Collider>();
        }

        void OnEnable()
        {
            _health.OnDied += HandleDied;
        }

        void OnDisable()
        {
            _health.OnDied -= HandleDied;
        }

        void HandleDied()
        {
            if (_broken)
                return;
            _broken = true;

            if (solidCollider != null)
                solidCollider.enabled = false;

            var hurt = GetComponent<Hurtbox>();
            if (hurt != null)
                hurt.enabled = false;

            if (lootPrefab != null)
            {
                var loot = Instantiate(lootPrefab, transform.position + lootOffset, Quaternion.identity);
                loot.SetActive(true);
            }

            if (visualRoot != null)
                visualRoot.SetActive(false);
        }
    }
}
