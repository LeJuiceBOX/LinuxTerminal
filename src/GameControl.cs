using System;
using System.Collections;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>
    /// `land` and `sudo restart`. Both use what the game already does when you pull the lever or get fired, so they
    /// work for players who do not have the mod.
    /// </summary>
    internal static class GameControl
    {
        // ---------------------------------------------------------------- land

        internal static string Land(Shell shell)
        {
            string problem = LandingProblem();
            if (problem != null)
            {
                return "land: " + problem;
            }

            SelectableLevel level = StartOfRound.Instance.currentLevel;
            string question = "Land at the Company building?";
            if (!Moons.IsCompany(level))
            {
                string weather = Moons.WeatherName(level);
                question = "Land on " + Moons.NameOf(level) + "? Weather: " + Theme.Paint(weather, Moons.WeatherColor(weather));
            }

            return shell.Ask(question, () =>
            {
                string newProblem = LandingProblem();
                if (newProblem != null)
                {
                    return "land: " + newProblem;
                }
                shell.StartCoroutine(PullLever());
                return "Landing.";
            });
        }

        /// <summary>Why the ship cannot land right now, or null if it can.</summary>
        private static string LandingProblem()
        {
            StartOfRound ship = StartOfRound.Instance;
            if (!ship.inShipPhase)
            {
                return ship.shipHasLanded ? "already landed" : "the ship is moving";
            }
            if (ship.travellingToNewLevel)
            {
                return "still on the way to " + Moons.NameOf(ship.currentLevel);
            }

            if (!GameNetworkManager.Instance.gameHasStarted && !GameNetworkManager.Instance.isHostingGame)
            {
                return "only the host can start the game";
            }

            StartMatchLever lever = UnityEngine.Object.FindObjectOfType<StartMatchLever>();
            if (lever == null)
            {
                return "lever not found";
            }
            if (lever.triggerScript != null && !lever.triggerScript.interactable)
            {
                // Such as players still loading a custom moon.
                string reason = (lever.triggerScript.disabledHoverTip ?? "").Trim('[', ']', ' ');
                return reason.Length == 0 ? "the lever is locked right now" : reason;
            }
            return null;
        }

        private static IEnumerator PullLever()
        {
            StartMatchLever lever = UnityEngine.Object.FindObjectOfType<StartMatchLever>();
            if (lever == null)
            {
                yield break;
            }
            lever.LeverAnimation();
            yield return new WaitForSeconds(0.3f);
            lever.PullLever();
        }

        // ---------------------------------------------------------------- sudo restart

        internal static string Restart(Shell shell)
        {
            string problem = RestartProblem(shell);
            if (problem != null)
            {
                return "sudo: " + problem;
            }

            string question = "This ends the run for everyone and starts a new one.\n"
                + "Credits, quota, items and ship upgrades are lost.";
            if (!StartOfRound.Instance.inShipPhase)
            {
                question += "\nThe ship takes off first. Anyone outside is left behind.";
            }
            return shell.Ask(question + " Restart?", () =>
            {
                string newProblem = RestartProblem(shell);
                if (newProblem != null)
                {
                    return "sudo: " + newProblem;
                }
                shell.Restarting = true;
                shell.StartCoroutine(RestartRun(shell));
                return StartOfRound.Instance.inShipPhase ? "Restarting." : "Taking off. The new run starts in orbit.";
            });
        }

        /// <summary>Why the run cannot be restarted right now, or null if it can.</summary>
        private static string RestartProblem(Shell shell)
        {
            StartOfRound ship = StartOfRound.Instance;
            if (!GameNetworkManager.Instance.isHostingGame)
            {
                return "only the host can restart the game";
            }
            if (ship.isChallengeFile)
            {
                return "not available on a challenge moon";
            }
            if (shell.Restarting || ship.firingPlayersCutsceneRunning)
            {
                return "already restarting";
            }
            return FindFireMethod() == null ? "this version of the game is not supported" : null;
        }

        private static IEnumerator RestartRun(Shell shell)
        {
            // The terminal has to finish with the command first, because the restart closes it.
            yield return Plugin.InstantRestart.Value ? null : new WaitForSeconds(1f);
            yield return ReachOrbit();

            // If that day ended with the quota missed, the game is already starting a new run.
            shell.Restarting = false;
            if (!StartOfRound.Instance.firingPlayersCutsceneRunning)
            {
                shell.Leave();
                FireEveryone();
            }
        }

        /// <summary>Finishes whatever the ship is doing, because the game can only start a new run from orbit.</summary>
        private static IEnumerator ReachOrbit()
        {
            StartOfRound ship = StartOfRound.Instance;
            bool wasOnMoon = false;
            while (!ship.inShipPhase || ship.travellingToNewLevel)
            {
                wasOnMoon |= !ship.inShipPhase;
                if (ship.firingPlayersCutsceneRunning)
                {
                    yield break;
                }

                PlayerControllerB player = GameNetworkManager.Instance.localPlayerController;
                if (ship.shipHasLanded && !ship.shipIsLeaving && player != null && !player.isPlayerDead)
                {
                    yield return PullLever();
                    yield return new WaitForSeconds(5f); // Long enough to take effect. If it did not, try again.
                }
                yield return null;
            }

            if (wasOnMoon)
            {
                // The game may still be ending the day, which takes one off the deadline and saves. Doing that after the
                // restart would cost the new run a day.
                float giveUp = Time.time + 20f;
                while (ship.shipIsLeaving && Time.time < giveUp)
                {
                    yield return null;
                }
                yield return new WaitForSeconds(3f);
            }
        }

        private static void FireEveryone()
        {
            MethodInfo method = FindFireMethod();
            StartOfRound ship = StartOfRound.Instance;
            int[] stats =
            {
                ship.gameStats.daysSpent,
                ship.gameStats.scrapValueCollected,
                ship.gameStats.deaths,
                ship.gameStats.allStepsTaken,
                Plugin.InstantRestart.Value ? FiredCutscene.SkipMarker : 0,
            };
            method.Invoke(ship, Array.ConvertAll(method.GetParameters(), parameter => Argument(parameter, stats)));
        }

        private static object Argument(ParameterInfo parameter, int[] stats)
        {
            if (parameter.ParameterType == typeof(int[]))
            {
                return stats;
            }
            if (parameter.HasDefaultValue)
            {
                return parameter.DefaultValue;
            }
            return parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null;
        }

        /// <summary>
        /// What the game calls when you miss the quota, which can skip the cutscene, or what its `eject` command calls.
        /// </summary>
        private static MethodInfo FindFireMethod()
        {
            MethodInfo fire = FindMethod("FirePlayersAfterDeadline");
            MethodInfo eject = FindMethod("ManuallyEjectPlayers");
            return Plugin.InstantRestart.Value ? fire ?? eject : eject ?? fire;
        }

        /// <summary>By the start of the name, because game updates have been changing the ends.</summary>
        internal static MethodInfo FindMethod(string start)
        {
            MethodInfo[] methods = typeof(StartOfRound).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return Array.Find(methods, method => method.Name.StartsWith(start, StringComparison.Ordinal));
        }
    }
}
