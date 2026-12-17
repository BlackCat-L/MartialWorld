using EdgeGap.Gameplay.Actors;
using EdgeGap.Gameplay.Combat;
using EdgeGap.Presentation.Ui;
using UnityEngine;

namespace EdgeGap.Gameplay.LevelFlow
{
    /// <summary>
    /// Ties wave clear / player death to MatchResultView.
    /// </summary>
    public sealed class LevelFlowController : MonoBehaviour
    {
        [SerializeField] WaveDirector waves;
        [SerializeField] Health playerHealth;
        [SerializeField] MatchResultView resultView;
        [SerializeField] HudView hud;
        [SerializeField] CombatMotor playerCombat;
        [SerializeField] PlayerMotor playerMotor;

        bool _ended;

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (waves != null)
            {
                waves.OnAllWavesCleared -= HandleVictory;
                waves.OnWaveStarted -= HandleWaveStarted;
                waves.OnAllWavesCleared += HandleVictory;
                waves.OnWaveStarted += HandleWaveStarted;
            }

            if (playerHealth != null)
            {
                playerHealth.OnDied -= HandleDefeat;
                playerHealth.OnDied += HandleDefeat;
            }
        }

        void Unsubscribe()
        {
            if (waves != null)
            {
                waves.OnAllWavesCleared -= HandleVictory;
                waves.OnWaveStarted -= HandleWaveStarted;
            }
            if (playerHealth != null)
                playerHealth.OnDied -= HandleDefeat;
        }

        void HandleWaveStarted(int wave)
        {
            if (hud != null)
                hud.SetObjective($"Wave {wave} — clear the inn");
        }

        void HandleVictory()
        {
            if (_ended)
                return;
            _ended = true;
            LockPlayer();
            if (hud != null)
                hud.SetObjective("Cleared!");
            if (resultView != null)
                resultView.ShowVictory();
        }

        void HandleDefeat()
        {
            if (_ended)
                return;
            _ended = true;
            LockPlayer();
            if (resultView != null)
                resultView.ShowDefeat();
        }

        void LockPlayer()
        {
            if (playerCombat != null)
                playerCombat.SetInputLocked(true);
            if (playerMotor != null)
                playerMotor.enabled = false;
        }
    }
}
