using System;
using UnityEngine;

namespace EdgeGap.Gameplay.Combat
{
    public sealed class Health : MonoBehaviour
    {
        [SerializeField] float maxHp = 100f;
        [SerializeField] float currentHp = 100f;

        public float MaxHp => maxHp;
        public float CurrentHp => currentHp;
        public float Normalized => maxHp <= 0f ? 0f : Mathf.Clamp01(currentHp / maxHp);
        public bool IsDead => currentHp <= 0f;

        public event Action<float, float> OnDamaged; // amount, remaining
        public event Action OnDied;

        public void ResetFull()
        {
            currentHp = maxHp;
        }

        public void ApplyDamage(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            currentHp = Mathf.Max(0f, currentHp - amount);
            OnDamaged?.Invoke(amount, currentHp);
            if (currentHp <= 0f)
                OnDied?.Invoke();
        }
    }
}
