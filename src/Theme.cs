using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LinuxTerminal
{
    internal sealed class Theme
    {
        internal static readonly string[] Names = { "ubuntu", "dracula", "gruvbox", "green", "vanilla" };

        private static readonly Dictionary<string, Theme> All = new Dictionary<string, Theme>
        {
            { "ubuntu", new Theme("#EEEEEC", "#8AE234", "#729FCF") },
            { "dracula", new Theme("#F8F8F2", "#50FA7B", "#BD93F9") },
            { "gruvbox", new Theme("#EBDBB2", "#B8BB26", "#83A598") },
            { "green", new Theme("#33FF66", "#CCFFCC", "#99FFCC") },
            { "vanilla", new Theme(null, null, null) },
        };

        // For tables, whatever the theme.
        internal const string Green = "#7CD992";
        internal const string Yellow = "#FFE066";
        internal const string Red = "#FF5252";
        internal const string LightGray = "#C8C8C8";
        internal const string Gray = "#9E9E9E";

        private readonly string foreground;
        private readonly string user;
        private readonly string directory;

        private Theme(string foreground, string user, string directory)
        {
            this.foreground = foreground;
            this.user = user;
            this.directory = directory;
        }

        internal static Theme Current
        {
            get
            {
                Theme theme;
                return All.TryGetValue(Plugin.ThemeName.Value, out theme) ? theme : All["ubuntu"];
            }
        }

        internal string FormatPrompt(string userName, string host, string dir)
        {
            return Plugin.PromptFormat.Value
                .Replace("{user}@{host}", Paint(userName + "@" + host, user))
                .Replace("{user}", Paint(userName, user))
                .Replace("{host}", Paint(host, user))
                .Replace("{dir}", Paint(dir, directory)) + " ";
        }

        /// <summary>The color of your name in the prompt.</summary>
        internal Color UserColor(Color otherwise)
        {
            Color color;
            return user != null && ColorUtility.TryParseHtmlString(user, out color) ? color : otherwise;
        }

        internal static void Apply(Terminal terminal)
        {
            TMP_InputField field = terminal.screenText;

            // Needed for the colored prompt, and so refocusing never selects the whole screen.
            field.richText = true;
            field.onFocusSelectAll = false;
            field.restoreOriginalTextOnEscape = false;

            Color color;
            if (Current.foreground != null && ColorUtility.TryParseHtmlString(Current.foreground, out color))
            {
                field.textComponent.color = color;
                if (terminal.topRightText != null)
                {
                    terminal.topRightText.color = color;
                }
                if (terminal.terminalLight != null)
                {
                    terminal.terminalLight.color = color;
                }
            }

            // Hidden, because Shell draws its own.
            field.customCaretColor = true;
            field.caretColor = Color.clear;
        }

        internal static string Paint(string text, string color)
        {
            return color == null ? text : "<color=" + color + ">" + text + "</color>";
        }
    }
}
