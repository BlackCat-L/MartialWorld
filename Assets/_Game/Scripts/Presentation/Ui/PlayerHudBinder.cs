using EdgeGap.Gameplay.Combat;
using UnityEngine;

namespace EdgeGap.Presentation.Ui
{
    /// <summary>
    /// Pushes player Health into HudView.
    /// </summary>
    public sealed class PlayerHudBinder : MonoBehaviour
    {
        [SerializeField] Health playerHealth;
        [SerializeField] HudView hud;

        void Awake()
        {
            if (hud == null)
                hud = FindObjectOfType<HudView>();
            if (playerHealth == null)
            {
                var player = GameObject.Find("Player");
                if (player != null)
                    playerHealth = player.GetComponent<Health>();
            }
        }

        void OnEnable()
        {
            if (playerHealth != null)
                playerHealth.OnDamaged += HandleDamaged;
            Refresh();
        }

        void OnDisable()
        {
            if (playerHealth != null)
                playerHealth.OnDamaged -= HandleDamaged;
        }

        void HandleDamaged(float amount, float remaining) => Refresh();

        void Refresh()
        {
            if (hud == null || playerHealth == null)
                return;
            hud.SetHpNormalized(playerHealth.Normalized);
        }
    }
}
