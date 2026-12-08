using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace LinuxTerminal
{
    [BepInPlugin(Id, "Linux Terminal", "1.11.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Id = "linuxterminal";

        internal static ManualLogSource Log;

        internal static ConfigEntry<string> ThemeName;
        internal static ConfigEntry<string> PromptFormat;
        internal static ConfigEntry<string> Hostname;
        internal static ConfigEntry<bool> BlockCursor;
        internal static ConfigEntry<float> TextSize;
        internal static ConfigEntry<bool> StatusBar;

        internal static ConfigEntry<bool> KeepSession;
        internal static ConfigEntry<bool> ShowMotd;
        internal static ConfigEntry<bool> ClearFirst;
        internal static ConfigEntry<int> ScrollbackLines;
        internal static ConfigEntry<int> WheelLines;

        internal static ConfigEntry<bool> ShipCommands;
        internal static ConfigEntry<bool> InstantRestart;

        internal static ConfigEntry<bool> TvCommand;

        internal static ConfigEntry<bool> TalkOnWalkie;

        internal static ConfigEntry<bool> KeepRadarOn;
        internal static ConfigEntry<int> MapResolution;
        internal static ConfigEntry<int> BodycamResolution;

        private void Awake()
        {
            Log = Logger;

            ThemeName = Config.Bind("Look", "Theme", "ubuntu", new ConfigDescription(
                "Color scheme. 'vanilla' keeps the game's own colors.",
                new AcceptableValueList<string>(Theme.Names)));
            PromptFormat = Config.Bind("Look", "Prompt", "{user}@{host}:{dir}$",
                "{user} is your Steam name, {dir} is ~ in orbit or the moon you are on.");
            Hostname = Config.Bind("Look", "Hostname", "ship", "The {host} part of the prompt.");
            BlockCursor = Config.Bind("Look", "BlockCursor", true, "Block cursor instead of a thin line.");
            TextSize = Config.Bind("Look", "TextSize", 0.75f, new ConfigDescription(
                "Text size compared to the base game. 1 is the game's own size.",
                new AcceptableValueRange<float>(0.4f, 1.5f)));

            StatusBar = Config.Bind("Look", "StatusBar", true,
                "Row at the top with the ship's credits and the time, instead of the game's credits box. Restart the game after changing this.");

            KeepSession = Config.Bind("Shell", "KeepSession", true,
                "Keep the screen contents when you leave the terminal and come back.");
            ShowMotd = Config.Bind("Shell", "ShowMotd", true,
                "Show a short login message instead of the game's welcome page.");
            ClearFirst = Config.Bind("Shell", "ClearFirst", false,
                "Clear the screen before showing moons, store or help.");
            ScrollbackLines = Config.Bind("Shell", "ScrollbackLines", 120, new ConfigDescription(
                "How many lines to keep. Lower this if typing stutters.",
                new AcceptableValueRange<int>(20, 400)));
            WheelLines = Config.Bind("Shell", "WheelLines", 3, new ConfigDescription(
                "Lines per mouse wheel notch. The unmodded game jumps a third of the page.",
                new AcceptableValueRange<int>(1, 20)));

            ShipCommands = Config.Bind("Ship", "ShipCommands", true,
                "Enable systemctl, door, lights, tp, itp, land and sudo restart.");
            InstantRestart = Config.Bind("Ship", "InstantRestart", true,
                "Make sudo restart skip the fired cutscene. Players without this mod still see it, and the game waits for them.");

            TvCommand = Config.Bind("TV", "TvCommand", true,
                "Add a tv command that lists the videos of Mortar's Television mod and plays one for everyone. Does nothing without that mod.");

            TalkOnWalkie = Config.Bind("Walkie", "TalkOnWalkie", true,
                "Hold left Alt in the terminal to talk on a walkie talkie you carry. Shows a hint in the bottom left of your HUD if you have one.");

            KeepRadarOn = Config.Bind("Monitor", "KeepRadarOn", true,
                "Leave view monitor showing on the terminal after you walk away. Only you see it.");
            MapResolution = Config.Bind("Monitor", "MapResolution", 2, new ConfigDescription(
                "How many times sharper to make the radar map. 1 is the game's own resolution.",
                new AcceptableValueRange<int>(1, 4)));
            BodycamResolution = Config.Bind("Monitor", "BodycamResolution", 3, new ConfigDescription(
                "How many times sharper to make the body cam. 1 is the game's own resolution. Costs the most FPS.",
                new AcceptableValueRange<int>(1, 4)));

            CommandHistory.Load();

            // Patch one class at a time, so a game update that breaks one hook does not take the rest with it.
            Harmony harmony = new Harmony(Id);
            int failed = 0;
            foreach (Type patch in Patches.All)
            {
                try
                {
                    harmony.CreateClassProcessor(patch).Patch();
                }
                catch (Exception e)
                {
                    failed++;
                    Log.LogError("Patch " + patch.Name + " failed: " + e);
                }
            }

            Log.LogInfo(failed == 0 ? "Loaded." : "Loaded with " + failed + " failed patches, see above.");
        }
    }
}
