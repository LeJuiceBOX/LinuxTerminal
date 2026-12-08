using System;
using GameNetcodeStuff;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace LinuxTerminal
{
    internal static class Patches
    {
        internal static readonly Type[] All =
        {
            typeof(StartPatch),
            typeof(OpenPatch),
            typeof(QuitPatch),
            typeof(TabPatch),
            typeof(KeyPatch),
            typeof(SubmitPatch),
            typeof(ParsePatch),
            typeof(LoadNodePatch),
            typeof(WheelPatch),
            typeof(RadarPatch),
            typeof(WalkieButtonPatch),
            typeof(FiredCutscene.FiredPatch),
            typeof(FiredCutscene.CutscenePatch),
        };

        /// <summary>An exception in a hook must never lock the player into a dead terminal.</summary>
        private static void Safely(Terminal terminal, Action<Shell> action)
        {
            Shell shell = Shell.For(terminal);
            if (shell == null)
            {
                return;
            }
            try
            {
                action(shell);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError(e);
            }
        }

        [HarmonyPatch(typeof(Terminal), "Start")]
        internal static class StartPatch
        {
            private static void Postfix(Terminal __instance)
            {
                Shell.Attach(__instance);
            }
        }

        [HarmonyPatch(typeof(Terminal), "BeginUsingTerminal")]
        internal static class OpenPatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Terminal __instance)
            {
                Safely(__instance, shell => shell.BeforeOpen());
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Terminal __instance)
            {
                Safely(__instance, shell => shell.AfterOpen());
            }
        }

        [HarmonyPatch(typeof(Terminal), "QuitTerminal")]
        internal static class QuitPatch
        {
            private static void Postfix()
            {
                CommandHistory.Save();
            }
        }

        /// <summary>Esc and Tab both close the terminal in the base game. Tab is for completion now.</summary>
        [HarmonyPatch(typeof(Terminal), "PressESC")]
        internal static class TabPatch
        {
            private static bool Prefix(InputAction.CallbackContext __0)
            {
                KeyControl key = __0.control as KeyControl;
                return key == null || key.keyCode != Key.Tab;
            }
        }

        [HarmonyPatch(typeof(TMP_InputField), "KeyPressed")]
        internal static class KeyPatch
        {
            private static bool Prefix(TMP_InputField __instance, Event __0)
            {
                Shell shell = Shell.Current;
                if (shell == null || !shell.Owns(__instance))
                {
                    return true;
                }
                try
                {
                    // Skipping the original returns 0, which is EditState.Continue.
                    return !shell.HandleKey(__0);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError(e);
                    return true;
                }
            }
        }

        [HarmonyPatch(typeof(Terminal), "OnSubmit")]
        internal static class SubmitPatch
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Terminal __instance)
            {
                Safely(__instance, shell => shell.BeforeSubmit());
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Terminal __instance)
            {
                Safely(__instance, shell => shell.AfterSubmit());
            }
        }

        [HarmonyPatch(typeof(Terminal), "ParsePlayerSentence")]
        internal static class ParsePatch
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(Terminal __instance, ref TerminalNode __result)
            {
                TerminalNode node = null;
                Safely(__instance, shell => node = shell.RunBuiltin());
                if (node == null)
                {
                    return true;
                }
                __result = node;
                return false;
            }
        }

        [HarmonyPatch(typeof(Terminal), "LoadNewNode")]
        internal static class LoadNodePatch
        {
            /// <summary>
            /// Pages that append to the screen get only the last 250 characters of it. Make the game draw
            /// them as a clean page instead, since the shell does its own scrollback.
            /// </summary>
            [HarmonyPriority(Priority.First)]
            private static void Prefix(TerminalNode node, out TerminalNode __state)
            {
                __state = null;
                if (Shell.Current != null && node != null && !node.clearPreviousText)
                {
                    node.clearPreviousText = true;
                    __state = node;
                }
            }

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Terminal __instance, TerminalNode node, TerminalNode __state)
            {
                if (__state != null)
                {
                    __state.clearPreviousText = false;
                }
                Safely(__instance, shell => shell.NodeLoaded(node));
            }
        }

        /// <summary>The radar camera stops when the ship's monitor is out of view. Keep it on for the terminal.</summary>
        [HarmonyPatch(typeof(ManualCameraRenderer), "MeetsCameraEnabledConditions")]
        internal static class RadarPatch
        {
            private static void Postfix(ManualCameraRenderer __instance, ref bool __result)
            {
                if (!__result && Shell.Current != null && Shell.Current.RadarShowing
                    && StartOfRound.Instance != null && __instance == StartOfRound.Instance.mapScreen)
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(GrabbableObject), "UseItemOnClient")]
        internal static class WalkieButtonPatch
        {
            private static bool Prefix(GrabbableObject __instance, bool __0)
            {
                return Shell.Current == null || !Shell.Current.BlocksButton(__instance, __0);
            }
        }

        [HarmonyPatch(typeof(PlayerControllerB), "ScrollMouse_performed")]
        internal static class WheelPatch
        {
            private static bool Prefix(PlayerControllerB __instance, InputAction.CallbackContext __0)
            {
                Shell shell = Shell.Current;
                if (shell == null || !shell.InUse || !__instance.inTerminalMenu
                    || __instance != GameNetworkManager.Instance.localPlayerController)
                {
                    return true;
                }

                float direction = __0.ReadValue<float>();
                if (direction != 0f)
                {
                    shell.ScrollLines(Mathf.Sign(direction) * Plugin.WheelLines.Value);
                }
                return false;
            }
        }
    }
}
