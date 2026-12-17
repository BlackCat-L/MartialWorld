using UnityEngine;

namespace EdgeGap.Gameplay.Combat
{
    /// <summary>
    /// Marks a damageable body. Hit queries resolve Health on this object or parents.
    /// </summary>
    public sealed class Hurtbox : MonoBehaviour
    {
        [SerializeField] Health health;
        [SerializeField] bool isFriendly;

        public Health Health => health != null ? health : (health = GetComponentInParent<Health>());
        public bool IsFriendly => isFriendly;

        void Awake()
        {
            if (health == null)
                health = GetComponentInParent<Health>();
        }
    }
}
