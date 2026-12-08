using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using GameNetcodeStuff;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>
    /// systemctl, door, lights, tp, itp. Everything goes through the same buttons and switches players can
    /// press by hand, so it syncs to people who do not have the mod.
    /// </summary>
    internal static class ShipControl
    {
        internal static readonly string[] Commands = { "systemctl", "door", "lights", "tp", "itp", "land", "sudo" };
        internal static readonly string[] Verbs = { "status", "start", "stop", "toggle" };
        internal static readonly string[] Units = { "door", "lights", "teleporter", "inverse" };

        private const string Usage =
            "Usage: systemctl [status|start|stop|toggle] [door|lights|teleporter|inverse]\n" +
            "Short: door [open|close], lights [on|off], tp [player], itp";

        /// <summary>Returns the text to print, or null if this is not a ship command.</summary>
        internal static string Run(string[] words)
        {
            string argument = words.Length > 1 ? words[1] : "toggle";
            switch (words[0])
            {
                case "door":
                    return Door(argument);
                case "lights":
                    return Lights(argument);
                case "tp":
                    return Teleport(false, string.Join(" ", words, 1, words.Length - 1));
                case "itp":
                    return Teleport(true, "");
                case "systemctl":
                    return Systemctl(words);
                default:
                    return null;
            }
        }

        private static string Systemctl(string[] words)
        {
            if (words.Length == 1 || (words.Length == 2 && words[1] == "status"))
            {
                return Status();
            }
            if (words.Length != 3 || Array.IndexOf(Verbs, words[1]) < 0)
            {
                return Usage;
            }

            string verb = words[1];
            string unit = words[2].Replace(".service", "");
            if (verb == "status")
            {
                return Status();
            }

            switch (unit)
            {
                case "door":
                    return Door(verb);
                case "lights":
                    return Lights(verb);
                case "teleporter":
                case "inverse":
                    if (verb == "stop")
                    {
                        return "Failed to stop " + unit + ".service: it stops by itself.";
                    }
                    return Teleport(unit == "inverse", "");
                default:
                    return "Unit " + unit + ".service could not be found.";
            }
        }

        private static string Status()
        {
            StartOfRound ship = StartOfRound.Instance;
            StringBuilder text = new StringBuilder("UNIT         STATE\n");
            text.Append("door         ");
            if (!ship.shipDoorsEnabled)
            {
                text.Append("locked (in orbit)\n");
            }
            else
            {
                text.Append(ship.hangarDoorsClosed ? "closed\n" : "open\n");
            }
            text.Append("lights       ").Append(ship.shipRoomLights.areLightsOn ? "on\n" : "off\n");
            text.Append("teleporter   ").Append(TeleporterState(FindTeleporter(false))).Append('\n');
            text.Append("inverse      ").Append(TeleporterState(FindTeleporter(true))).Append("\n\n");
            text.Append(Usage);
            return text.ToString();
        }

        private static string Door(string action)
        {
            StartOfRound ship = StartOfRound.Instance;
            bool closed = ship.hangarDoorsClosed;

            bool open;
            switch (action)
            {
                case "open":
                case "start":
                    open = true;
                    break;
                case "close":
                case "stop":
                    open = false;
                    break;
                case "toggle":
                    open = closed;
                    break;
                default:
                    return "Usage: door [open|close]";
            }

            if (!ship.shipDoorsEnabled)
            {
                return "door: locked while in orbit";
            }
            if (open != closed)
            {
                return open ? "door: already open" : "door: already closed";
            }

            // StartButton opens, StopButton closes.
            string name = open ? "StartButton" : "StopButton";
            GameObject button = GameObject.Find("HangarDoorButtonPanel/" + name);
            if (button == null)
            {
                button = GameObject.Find(name);
            }
            InteractTrigger trigger = button == null ? null : button.GetComponentInChildren<InteractTrigger>();
            if (trigger == null)
            {
                return "door: button not found";
            }

            PlayerControllerB player = GameNetworkManager.Instance.localPlayerController;
            trigger.onInteract.Invoke(player);
            return open ? "Opening door." : "Closing door.";
        }

        private static string Lights(string action)
        {
            var lights = StartOfRound.Instance.shipRoomLights;

            bool on;
            switch (action)
            {
                case "on":
                case "start":
                    on = true;
                    break;
                case "off":
                case "stop":
                    on = false;
                    break;
                case "toggle":
                    on = !lights.areLightsOn;
                    break;
                default:
                    return "Usage: lights [on|off]";
            }

            if (on == lights.areLightsOn)
            {
                return on ? "lights: already on" : "lights: already off";
            }
            lights.ToggleShipLights();
            return on ? "Lights on." : "Lights off.";
        }

        private static string Teleport(bool inverse, string name)
        {
            string unit = inverse ? "inverse" : "teleporter";
            ShipTeleporter teleporter = FindTeleporter(inverse);
            if (teleporter == null)
            {
                return unit + ": not installed, buy one first";
            }
            if (inverse && StartOfRound.Instance.inShipPhase)
            {
                return unit + ": cannot be used in orbit";
            }
            if (!teleporter.buttonTrigger.interactable)
            {
                return unit + ": " + TeleporterState(teleporter);
            }

            if (name.Length > 0)
            {
                return TeleportPlayer(teleporter, name);
            }

            teleporter.PressTeleportButtonOnLocalClient();
            return inverse ? "Inverse teleporter started." : "Teleporting " + RadarTarget() + ".";
        }

        private static string TeleportPlayer(ShipTeleporter teleporter, string name)
        {
            List<TransformAndName> found = FindPlayers(name);
            if (found.Count == 0)
            {
                return "tp: no player called '" + name + "'";
            }
            if (found.Count > 1)
            {
                return "tp: which one? " + string.Join(", ", found.ConvertAll(target => target.name));
            }

            ManualCameraRenderer map = StartOfRound.Instance.mapScreen;
            PlayerControllerB player = PlayerOf(found[0]);
            if (map.targetedPlayer == player)
            {
                teleporter.PressTeleportButtonOnLocalClient();
            }
            else
            {
                map.SwitchRadarTargetAndSync(map.radarTargets.IndexOf(found[0]));
                teleporter.StartCoroutine(TeleportOnceOnRadar(teleporter, player));
            }
            return "Teleporting " + found[0].name + ".";
        }

        private static IEnumerator TeleportOnceOnRadar(ShipTeleporter teleporter, PlayerControllerB player)
        {
            ManualCameraRenderer map = StartOfRound.Instance.mapScreen;
            for (float waited = 0f; map.targetedPlayer != player && waited < 2f; waited += Time.deltaTime)
            {
                yield return null;
            }

            // The teleporter takes whoever is on the radar in each player's own game, so let everyone's catch up.
            yield return new WaitForSeconds(0.5f);

            // Someone may have switched it away again. Better to teleport nobody than the wrong player.
            if (map.targetedPlayer == player && teleporter.buttonTrigger.interactable)
            {
                teleporter.PressTeleportButtonOnLocalClient();
            }
        }

        internal static void AddPlayerNames(List<string> pool)
        {
            pool.AddRange(PlayersOnRadar().ConvertAll(target => target.name));
        }

        /// <summary>By full name, then by the start of it, then by any part of it.</summary>
        private static List<TransformAndName> FindPlayers(string name)
        {
            List<TransformAndName> players = PlayersOnRadar();
            List<TransformAndName> found = players.FindAll(target => string.Equals(target.name, name, StringComparison.OrdinalIgnoreCase));
            if (found.Count == 0)
            {
                found = players.FindAll(target => target.name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
            }
            if (found.Count == 0)
            {
                found = players.FindAll(target => target.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return found;
        }

        /// <summary>Not radar boosters, and not empty player slots. Dead players count, to get their bodies back.</summary>
        private static List<TransformAndName> PlayersOnRadar()
        {
            if (StartOfRound.Instance == null || StartOfRound.Instance.mapScreen == null)
            {
                return new List<TransformAndName>();
            }
            return StartOfRound.Instance.mapScreen.radarTargets.FindAll(target =>
            {
                PlayerControllerB player = PlayerOf(target);
                return player != null && target.name != null && (player.isPlayerControlled || player.isPlayerDead);
            });
        }

        private static PlayerControllerB PlayerOf(TransformAndName target)
        {
            return target == null || target.transform == null ? null : target.transform.GetComponent<PlayerControllerB>();
        }

        private static ShipTeleporter FindTeleporter(bool inverse)
        {
            foreach (ShipTeleporter teleporter in UnityEngine.Object.FindObjectsOfType<ShipTeleporter>())
            {
                if (teleporter.isInverseTeleporter == inverse)
                {
                    return teleporter;
                }
            }
            return null;
        }

        private static string TeleporterState(ShipTeleporter teleporter)
        {
            if (teleporter == null)
            {
                return "not installed";
            }
            if (teleporter.buttonTrigger.interactable)
            {
                return "ready";
            }
            int seconds = Mathf.CeilToInt(teleporter.cooldownTime);
            return seconds > 0 ? "cooling down, " + seconds + "s left" : "unavailable";
        }

        private static string RadarTarget()
        {
            ManualCameraRenderer map = StartOfRound.Instance.mapScreen;
            int index = map.targetTransformIndex;
            bool valid = index >= 0 && index < map.radarTargets.Count && map.radarTargets[index] != null;
            return valid ? map.radarTargets[index].name : "radar target";
        }
    }
}
