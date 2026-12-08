using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LinuxTerminal
{
    /// <summary>Leaves `view monitor` showing on the terminal after you walk away from it.</summary>
    internal sealed partial class Shell
    {
        private bool radarLeftOn;

        /// <summary>The radar camera has to keep filming while this is true.</summary>
        internal bool RadarShowing
        {
            get { return terminal != null && terminal.displayingPersistentImage != null && terminal.terminalUIScreen.isActiveAndEnabled; }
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
