using GameNetcodeStuff;
using UnityEngine;

namespace GanvestCompany
{
    /// <summary>
    /// Keeps the vanilla critically-injured limp on a stunned player until they die
    /// or the crew returns to orbit. The component is attached locally on every peer
    /// after the server broadcasts the injury to all clients.
    /// </summary>
    internal sealed class GanvestLegInjury : MonoBehaviour
    {
        private static readonly int LimpParameter = Animator.StringToHash("Limp");

        private PlayerControllerB? _player;
        private bool _wasCriticallyInjured;
        private bool _wasLimping;

        internal static bool IsApplied(PlayerControllerB player)
        {
            return player != null && player.GetComponent<GanvestLegInjury>() != null;
        }

        internal static bool Apply(PlayerControllerB player)
        {
            if (player == null || player.isPlayerDead || player.criticallyInjured || IsApplied(player))
                return false;

            // Do not take over a limp state that may belong to vanilla or another mod.
            if (player.playerBodyAnimator != null && player.playerBodyAnimator.GetBool(LimpParameter))
                return false;

            GanvestLegInjury injury = player.gameObject.AddComponent<GanvestLegInjury>();
            injury._player = player;
            injury._wasCriticallyInjured = player.criticallyInjured;
            injury._wasLimping = player.playerBodyAnimator != null && player.playerBodyAnimator.GetBool(LimpParameter);
            injury.ApplyState();
            return true;
        }

        private void Update()
        {
            if (_player == null)
            {
                Destroy(this);
                return;
            }

            if (_player.isPlayerDead)
            {
                Destroy(this);
                return;
            }

            StartOfRound? round = StartOfRound.Instance;
            if (round != null && round.inShipPhase)
            {
                // Preserve a genuine vanilla critical injury if the player is still
                // below the game's normal health threshold when the round ends.
                if (_player.health > 20)
                {
                    _player.criticallyInjured = _wasCriticallyInjured;
                    if (_player.playerBodyAnimator != null)
                        _player.playerBodyAnimator.SetBool(LimpParameter, _wasLimping);
                }

                Destroy(this);
                return;
            }

        }

        private void ApplyState()
        {
            if (_player == null)
                return;

            if (!_player.criticallyInjured)
                _player.criticallyInjured = true;

            if (_player.playerBodyAnimator != null)
                _player.playerBodyAnimator.SetBool(LimpParameter, true);
        }
    }
}
