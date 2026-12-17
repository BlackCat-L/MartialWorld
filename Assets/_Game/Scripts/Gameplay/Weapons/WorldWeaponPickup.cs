using UnityEngine;

namespace EdgeGap.Gameplay.Weapons
{
    /// <summary>
    /// Walk into trigger (or press E nearby) to pick up a dagger.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class WorldWeaponPickup : MonoBehaviour
    {
        [SerializeField] float autoPickupRadius = 1.6f;
        [SerializeField] bool requireInteractKey;

        void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        void Update()
        {
            var player = GameObject.Find("Player");
            if (player == null)
                return;

            float dist = Vector3.Distance(player.transform.position, transform.position);
            if (dist > autoPickupRadius)
                return;

            if (requireInteractKey && !Input.GetKeyDown(KeyCode.E))
                return;

            TryPickup(player);
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<WeaponSlots>() == null && other.name != "Player")
            {
                var root = other.transform.root;
                if (root == null || root.name != "Player")
                    return;
            }

            var player = other.attachedRigidbody != null
                ? other.attachedRigidbody.gameObject
                : other.transform.root.gameObject;
            TryPickup(player.name == "Player" ? player : GameObject.Find("Player"));
        }

        void TryPickup(GameObject player)
        {
            if (player == null)
                return;

            var slots = player.GetComponent<WeaponSlots>();
            if (slots == null)
                slots = player.GetComponentInChildren<WeaponSlots>();
            if (slots == null)
                return;

            slots.PickupDagger();
            Destroy(gameObject);
        }
    }
}
