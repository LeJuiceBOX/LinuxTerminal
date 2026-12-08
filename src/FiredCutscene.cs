using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>Skips the "you're fired" cutscene when `sudo restart` caused it.</summary>
    internal static class FiredCutscene
    {
        // Sent after the run's four stats, which the game shows on the fired screen. Players without the mod ignore it
        // and get the cutscene. The game waits until everyone is done.
        internal const int SkipMarker = 0x5B00756;

        private static bool skip;

        [HarmonyPatch]
        internal static class FiredPatch
        {
            private static MethodBase TargetMethod()
            {
                return GameControl.FindMethod("FirePlayersAfterDeadline");
            }

            private static void Prefix(object[] __args)
            {
                // Also when `sudo restart` is waiting to reach orbit, and the game fires everyone for missing the quota.
                skip = Plugin.InstantRestart.Value && Shell.Current != null && Shell.Current.Restarting;
                foreach (object argument in __args)
                {
                    int[] stats = argument as int[];
                    if (stats != null && stats.Length > 4 && stats[stats.Length - 1] == SkipMarker)
                    {
                        skip = true;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(StartOfRound), "playersFiredGameOver")]
        internal static class CutscenePatch
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(ref IEnumerator __result)
            {
                if (skip)
                {
                    skip = false;
                    __result = WithoutPauses(__result);
                }
            }
        }

        /// <summary>Everything the game does to reset the run, in the same order, one frame apart instead of seconds.</summary>
        private static IEnumerator WithoutPauses(IEnumerator cutscene)
        {
            while (cutscene.MoveNext())
            {
                // Otherwise the sound of being sucked into space plays over the new run.
                if (HUDManager.Instance != null && HUDManager.Instance.UIAudio != null)
                {
                    HUDManager.Instance.UIAudio.Stop();
                }

                object step = cutscene.Current;
                bool pause = step is WaitForSeconds || step is WaitForSecondsRealtime;
                yield return pause ? null : step;
            }
        }
    }
}
