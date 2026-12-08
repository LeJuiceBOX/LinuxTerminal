using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LinuxTerminal
{
    /// <summary>
    /// Switches `view monitor` between players with the arrow keys, and leaves it showing on the terminal after you
    /// walk away from it.
    /// </summary>
    internal sealed partial class Shell
    {
        private const float RadarSwitchSeconds = 0.15f;

        private bool radarLeftOn;
        private float radarSwitchedAt;

        /// <summary>The radar camera has to keep filming while this is true.</summary>
        internal bool RadarShowing
        {
            get { return terminal != null && terminal.displayingPersistentImage != null && terminal.terminalUIScreen.isActiveAndEnabled; }
        }

        /// <summary>To the next player or radar booster if 1, and to the previous one if -1.</summary>
        private void SwitchRadar(int direction)
        {
            // Switching takes the game a moment, and starts over if interrupted, such as by holding the key down.
            if (Time.unscaledTime - radarSwitchedAt < RadarSwitchSeconds)
            {
                return;
            }

            // TwoRadarMaps gives the terminal a radar of its own.
            ManualCameraRenderer radar = terminal.GetComponent<ManualCameraRenderer>();
            if (radar == null)
            {
                radar = StartOfRound.Instance.mapScreen;
            }

            int count = radar.radarTargets.Count;
            int from = Mathf.Clamp(radar.targetTransformIndex, 0, count - 1);
            for (int step = 1; step < count; step++)
            {
                int index = (from + direction * step + count) % count;
                if (CanWatch(radar.radarTargets[index]))
                {
                    radarSwitchedAt = Time.unscaledTime;
                    radar.SwitchRadarTargetAndSync(index);
                    return;
                }
            }
        }

        /// <summary>Empty player slots are on the list too.</summary>
        private static bool CanWatch(TransformAndName target)
        {
            if (target == null || target.transform == null)
            {
                return false;
            }
            PlayerControllerB player = target.transform.GetComponent<PlayerControllerB>();
            return player == null || player.isPlayerControlled || player.isPlayerDead || player.redirectToEnemy != null;
        }

        /// <summary>Runs every frame while nobody is typing here, because the game turns the screen off as you leave.</summary>
        private void LeaveRadarOn()
        {
            GameObject display = terminal.terminalUIScreen.gameObject;
            if (Plugin.KeepRadarOn.Value && terminal.displayingPersistentImage != null && LocalPlayerInShip())
            {
                radarLeftOn = true;
                if (!display.activeSelf)
                {
                    display.SetActive(true);
                }

                // Normally the screen turning off does this. Without it, walking around would type into the terminal.
                if (screen.isFocused)
                {
                    screen.DeactivateInputField();
                }
                EventSystem events = EventSystem.current;
                if (events != null && events.currentSelectedGameObject == screen.gameObject)
                {
                    events.SetSelectedGameObject(null);
                }
            }
            else if (radarLeftOn)
            {
                // Outside the ship nobody can see it, and the radar camera is not free.
                radarLeftOn = false;
                display.SetActive(false);
            }
        }

        private static bool LocalPlayerInShip()
        {
            PlayerControllerB player = GameNetworkManager.Instance == null ? null : GameNetworkManager.Instance.localPlayerController;
            return player != null && !player.isPlayerDead && player.isInHangarShipRoom;
        }
    }
}
