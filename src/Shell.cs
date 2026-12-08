using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LinuxTerminal
{
    /// <summary>
    /// Turns the game's "one page at a time" terminal into a scrolling shell session.
    ///
    /// The game keeps everything in one text box and treats the last `terminal.textAdded` characters as
    /// what the player typed. Other mods rely on that too, so this class keeps it true at all times.
    /// Screen text is always: scrollback + prompt + typed line.
    /// </summary>
    internal sealed partial class Shell : MonoBehaviour
    {
        internal static Shell Current { get; private set; }

        private Terminal terminal;
        private TMP_InputField screen;

        // Everything above the prompt. Empty, or ends with a newline.
        private string scrollback = "";

        // Set while an image is up (bestiary, radar). Like `less`: takes over the screen, then gives it back.
        private string fullScreen;

        // The last text this class put on screen. If the screen differs, another mod or the game wrote to it.
        private string rendered;

        // Prompt and command of a submit in progress, not yet moved into scrollback.
        private string pending;
        private string submitted;

        // Set while waiting for y or n to one of this mod's own commands. Runs on y, and returns what to print.
        private Func<string> onYes;

        /// <summary>`sudo restart` is under way.</summary>
        internal bool Restarting;

        private bool opening;
        private bool clearRequested;
        private bool typingBlocked;
        private float typingBlockedUntil;
        private int quitInFrames;

        // Where to hold the view. Free means the player has scrolled away.
        private enum ScrollGoal { Bottom, Top, Free }
        private ScrollGoal scrollGoal;
        private ScrollRect scrollArea;
        private bool layoutDirty;

        private float gameFontSize;
        private float measuredFontSize;
        private float characterWidth;

        private static string Motd
        {
            get
            {
                return "FORTUNE-9 OS 22.04 LTS ship tty1\n\nType 'help' for commands"
                    + (Plugin.ShipCommands.Value ? ", 'systemctl' for ship controls." : ".");
            }
        }

        internal bool InUse
        {
            get { return terminal != null && terminal.terminalInUse; }
        }

        internal static void Attach(Terminal terminal)
        {
            Shell shell = terminal.gameObject.AddComponent<Shell>();
            shell.terminal = terminal;
            shell.screen = terminal.screenText;
            shell.gameFontSize = terminal.screenText.textComponent.fontSize;
            Current = shell;
            Theme.Apply(terminal);
            shell.ApplyTextSize();
            terminal.gameObject.AddComponent<MonitorResolution>();
            Tv.Connect();
        }

        internal static Shell For(Terminal terminal)
        {
            return Current != null && Current.terminal == terminal ? Current : null;
        }

        // ---------------------------------------------------------------- opening and closing

        internal void BeforeOpen()
        {
            opening = true;
            onYes = null;
        }

        internal void AfterOpen()
        {
            opening = false;
            pending = null;
            quitInFrames = 0;
            CommandHistory.Rewind();

            if (rendered == null)
            {
                Print(Motd);
                Render("", 0);
            }

            // The game waits a full second before it accepts typing. Focus now, but ignore keys still held
            // from walking up to the terminal.
            terminal.terminalUIScreen.gameObject.SetActive(true);
            screen.Select();
            screen.ActivateInputField();
            typingBlocked = true;
            typingBlockedUntil = Time.unscaledTime + 0.6f;

            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ChangeControlTip(0, "Quit terminal : [Esc]", true);
            }
        }

        // ---------------------------------------------------------------- submitting

        internal void BeforeSubmit()
        {
            if (!InUse)
            {
                return;
            }

            AdoptForeignText();
            string line = Line.Trim();
            string echo = Prompt() + line;

            if (line.Length == 0)
            {
                Print(echo);
                Render("", 0);
                ScrollToBottom();
                return;
            }

            submitted = line;
            pending = echo;

            if (onYes == null && IsQuestion(terminal.currentNode))
            {
                line = TranslateAnswer(terminal.currentNode, line);
            }
            else if (onYes == null)
            {
                CommandHistory.Add(line);
            }

            if (line != Line)
            {
                SetLine(line, line.Length);
            }
        }

        internal void AfterSubmit()
        {
            if (pending != null)
            {
                // Nothing was loaded for this input.
                Print(pending);
                pending = null;
                Render("", 0);
                ScrollToBottom();
            }
            submitted = null;
        }

        internal void Leave()
        {
            if (InUse)
            {
                terminal.QuitTerminal();
            }
        }

        /// <summary>Asks the player to confirm. Return the result from a command.</summary>
        internal string Ask(string question, Func<string> yes)
        {
            onYes = yes;
            return question;
        }

        /// <summary>Runs shell builtins and ship commands. Returns null to let the game handle the line.</summary>
        internal TerminalNode RunBuiltin()
        {
            string[] words = Line.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (!InUse || words.Length == 0)
            {
                return null;
            }

            if (onYes != null)
            {
                Func<string> yes = onYes;
                onYes = null;
                bool agreed = words.Length == 1 && (words[0] == "y" || words[0] == "yes" || words[0] == "confirm");
                return Page(agreed ? yes() : "Cancelled.");
            }

            if (IsQuestion(terminal.currentNode))
            {
                return null;
            }

            string output = null;
            switch (words[0])
            {
                case "help" when words.Length == 1:
                case "other" when words.Length == 1:
                    output = Help.Build(terminal, Columns);
                    break;
                case "clear":
                    clearRequested = true;
                    output = "";
                    break;
                case "history":
                    output = CommandHistory.Format();
                    break;
                case "exit":
                    quitInFrames = 2;
                    output = "logout";
                    break;
                case "land" when Plugin.ShipCommands.Value:
                    output = GameControl.Land(this);
                    break;
                case "sudo" when Plugin.ShipCommands.Value:
                    bool restart = words.Length == 2 && words[1] == "restart";
                    output = restart ? GameControl.Restart(this) : "usage: sudo restart";
                    break;
                case "tv" when Tv.Available || (Plugin.TvCommand.Value && !Completion.IsKeyword(terminal, "tv")):
                    output = Tv.Run(words, Columns);
                    break;
                default:
                    if (Plugin.ShipCommands.Value && (words[0] == "systemctl" || !Completion.IsKeyword(terminal, words[0])))
                    {
                        output = ShipControl.Run(words);
                    }
                    break;
            }

            return output == null ? null : Page(output);
        }

        private static TerminalNode Page(string output)
        {
            TerminalNode node = ScriptableObject.CreateInstance<TerminalNode>();
            node.name = "LinuxTerminalOutput";
            node.displayText = output;
            node.clearPreviousText = true;
            node.terminalEvent = "";
            node.terminalOptions = new CompatibleNoun[0];
            return node;
        }

        // ---------------------------------------------------------------- output

        /// <summary>Called after the game (or another mod) has drawn a page, to turn it into shell output.</summary>
        internal void NodeLoaded(TerminalNode node)
        {
            if (screen.text == rendered)
            {
                return; // Already handled: some mods load a page from inside another page load.
            }

            // LethalLevelLoader resets the text size on every page.
            ApplyTextSize();

            int blankLines;
            string output = SkipBlankLines(screen.text.Replace("\r", ""), out blankLines).TrimEnd();

            bool list = string.Equals(submitted, "help", StringComparison.OrdinalIgnoreCase)
                || string.Equals(submitted, "other", StringComparison.OrdinalIgnoreCase);
            if (submitted != null && node != null && node.name.Contains("ParserError"))
            {
                output = Completion.ExplainError(terminal, submitted);
            }
            else if (Help.IsGamePage(terminal, node))
            {
                // The game and some mods load the old help page as filler. Only answer if the player asked.
                list = Help.WasAskedFor(submitted);
                output = list ? Help.Build(terminal, Columns) : "";
            }
            else if (Moons.IsPage(terminal, node))
            {
                list = true;
                output = Moons.Build(terminal, output, Columns) ?? output;
            }
            else if (Store.IsPage(terminal, node))
            {
                list = true;
                output = Store.Build(terminal, output, Columns) ?? output;
            }

            fullScreen = null;
            if (terminal.terminalImage != null && terminal.terminalImage.enabled)
            {
                // The game's leading blank lines hold the text below the image. Smaller text needs more of them.
                blankLines = Mathf.RoundToInt(blankLines / Plugin.TextSize.Value);
                fullScreen = new string('\n', blankLines) + (opening || output.Length == 0 ? "" : output + "\n");
            }

            if (opening || clearRequested)
            {
                if (clearRequested || !Plugin.KeepSession.Value)
                {
                    scrollback = "";
                }
                if (opening && scrollback.Length == 0)
                {
                    Print(Plugin.ShowMotd.Value ? Motd : output);
                }
                clearRequested = false;
                pending = null;
                Render("", 0);
                ScrollToBottom();
                return;
            }

            if (list && submitted != null && Plugin.ClearFirst.Value)
            {
                scrollback = "";
                pending = null;
            }

            string block = pending == null ? output : pending + "\n" + output;
            pending = null;
            Print(block.TrimEnd('\n'));
            Render("", 0);

            // Bestiary pages are read from the top. Everything else follows the prompt.
            bool article = fullScreen != null && terminal.displayingPersistentImage == null;
            scrollGoal = article ? ScrollGoal.Top : ScrollGoal.Bottom;
        }

        /// <summary>Also skips a stray "n" line that the base game has in its radar page by mistake.</summary>
        private static string SkipBlankLines(string text, out int blankLines)
        {
            blankLines = 0;
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == '\n')
                {
                    blankLines++;
                }
                else if (text[i] != 'n' || i + 1 >= text.Length || text[i + 1] != '\n')
                {
                    break;
                }
                i++;
            }
            return text.Substring(i);
        }

        private void Print(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            scrollback += text;
            if (scrollback[scrollback.Length - 1] != '\n')
            {
                scrollback += "\n";
            }

            // Never cut into the text just printed, however long it is.
            int keep = 1;
            foreach (char c in text)
            {
                if (c == '\n')
                {
                    keep++;
                }
            }
            keep = Math.Max(keep, Plugin.ScrollbackLines.Value);

            int lines = 0;
            for (int i = scrollback.Length - 2; i >= 0; i--)
            {
                if (scrollback[i] == '\n' && ++lines >= keep)
                {
                    scrollback = scrollback.Substring(i + 1);
                    break;
                }
            }
        }

        private void Render(string line, int cursorAt)
        {
            WriteScreen((fullScreen ?? scrollback) + Prompt() + line, line.Length);
            cursor = Mathf.Clamp(cursorAt, 0, line.Length);
            PlaceCaret();
        }

        private void WriteScreen(string text, int typed)
        {
            // Bypass the game's change handler: it enforces a 15-35 character limit and fights the caret.
            screen.SetTextWithoutNotify(text);
            terminal.currentText = text;
            terminal.textAdded = typed;
            rendered = screen.text;
            layoutDirty = true;

            // Still call it, flagged as our own edit, because TerminalApi listens there.
            terminal.modifyingText = true;
            try
            {
                terminal.TextChanged(text);
            }
            finally
            {
                terminal.modifyingText = false;
            }
        }

        /// <summary>Copes with other mods writing to the screen without loading a page.</summary>
        private void AdoptForeignText()
        {
            string text = screen.text;
            if (text == rendered)
            {
                return;
            }

            bool appended = rendered != null && terminal.textAdded == 0 && text.Length > rendered.Length
                && text.StartsWith(rendered, StringComparison.Ordinal);
            if (appended)
            {
                // Output landed after our prompt. Move it above.
                string extra = text.Substring(rendered.Length).Trim('\n') + "\n";
                Print(extra);
                if (fullScreen != null)
                {
                    fullScreen += extra;
                }
                Render("", 0);
                ScrollToBottom();
                return;
            }

            rendered = text;
            cursor = Mathf.Clamp(terminal.textAdded, 0, text.Length);
        }

        // ---------------------------------------------------------------- prompt

        internal static bool IsQuestion(TerminalNode node)
        {
            return node != null && node.overrideOptions && node.terminalOptions != null && node.terminalOptions.Length > 0;
        }

        private static bool Accepts(TerminalNode node, string word)
        {
            foreach (CompatibleNoun option in node.terminalOptions)
            {
                if (option != null && option.noun != null && option.noun.word == word)
                {
                    return true;
                }
            }
            return false;
        }

        private static string TranslateAnswer(TerminalNode node, string line)
        {
            string answer = line.ToLowerInvariant();
            if ((answer == "y" || answer == "yes") && Accepts(node, "confirm"))
            {
                return "confirm";
            }
            if ((answer == "n" || answer == "no") && Accepts(node, "deny"))
            {
                return "deny";
            }
            return line;
        }

        private string Prompt()
        {
            if (onYes != null)
            {
                return "[y/n] ";
            }
            if (IsQuestion(terminal.currentNode))
            {
                return Accepts(terminal.currentNode, "confirm") ? "[y/n] " : "> ";
            }

            string user = "crew";
            if (GameNetworkManager.Instance != null && GameNetworkManager.Instance.localPlayerController != null)
            {
                user = Slug(GameNetworkManager.Instance.localPlayerController.playerUsername, "crew", 12);
            }

            string directory = "~";
            StartOfRound round = StartOfRound.Instance;
            if (round != null && !round.inShipPhase && round.currentLevel != null)
            {
                string planet = (round.currentLevel.PlanetName ?? "").TrimStart("0123456789 ".ToCharArray());
                directory = "/" + Slug(planet, "moon", 16);
            }

            return Theme.Current.FormatPrompt(user, Slug(Plugin.Hostname.Value, "ship", 16), directory);
        }

        private static string Slug(string text, string fallback, int maxLength)
        {
            StringBuilder slug = new StringBuilder();
            foreach (char c in text ?? "")
            {
                if (c < 128 && char.IsLetterOrDigit(c))
                {
                    slug.Append(char.ToLowerInvariant(c));
                }
                else if ((c == ' ' || c == '-' || c == '_') && slug.Length > 0 && slug[slug.Length - 1] != '-')
                {
                    slug.Append('-');
                }
            }
            if (slug.Length > maxLength)
            {
                slug.Length = maxLength;
            }
            string result = slug.ToString().Trim('-');
            return result.Length == 0 ? fallback : result;
        }

        // ---------------------------------------------------------------- per-frame upkeep

        private void LateUpdate()
        {
            if (terminal == null || screen == null)
            {
                return;
            }
            UpdateStatusBar();
            UpdateWalkie();
            if (!InUse)
            {
                HideCursor();
                LeaveRadarOn();
                return;
            }
            radarLeftOn = false;

            if (quitInFrames > 0 && --quitInFrames == 0)
            {
                terminal.QuitTerminal();
                return;
            }

            if (typingBlocked && (Time.unscaledTime > typingBlockedUntil
                || Keyboard.current == null || !Keyboard.current.anyKey.isPressed))
            {
                typingBlocked = false;
            }

            // Not interactable means another mod's menu owns the screen. Leave it alone.
            if (screen.interactable)
            {
                AdoptForeignText();
                ApplyTextSize();
                PlaceCaret();
                if (layoutDirty)
                {
                    // Let the page grow to fit new text now, so everything below works with where it ended up.
                    layoutDirty = false;
                    Canvas.ForceUpdateCanvases();
                }
                MeasureFont();
                HoldScroll();
                DrawCursor();
            }
            else
            {
                HideCursor();
            }
        }

        private void PlaceCaret()
        {
            int target = InputStart + Mathf.Clamp(cursor, 0, terminal.textAdded);
            if (screen.stringPosition != target || screen.selectionStringAnchorPosition != target)
            {
                screen.stringPosition = target;
                screen.ForceLabelUpdate();
            }
        }

        private void ApplyTextSize()
        {
            TMP_Text text = screen.textComponent;
            float size = gameFontSize * Plugin.TextSize.Value;
            if (!Mathf.Approximately(text.fontSize, size))
            {
                text.fontSize = size;
                text.ForceMeshUpdate();
                layoutDirty = true;
            }
        }

        private void MeasureFont()
        {
            TMP_Text text = screen.textComponent;
            if (Mathf.Approximately(text.fontSize, measuredFontSize) || text.textInfo == null)
            {
                return;
            }

            for (int i = 0; i < text.textInfo.characterCount; i++)
            {
                TMP_CharacterInfo character = text.textInfo.characterInfo[i];
                float width = character.xAdvance - character.origin;

                // Right after a size change the letters can still be the old size. Wait for new ones.
                bool current = Mathf.Abs(character.pointSize - text.fontSize) < 0.01f;
                if (character.isVisible && current && width > 0f)
                {
                    characterWidth = width;
                    measuredFontSize = text.fontSize;
                    return;
                }
            }
        }

        private int Columns
        {
            get
            {
                if (characterWidth <= 0f)
                {
                    return 48;
                }
                TMP_Text text = screen.textComponent;
                float width = text.rectTransform.rect.width - text.margin.x - text.margin.z;
                return Mathf.Clamp(Mathf.FloorToInt(width / characterWidth) - 1, 24, 120);
            }
        }

        // ---------------------------------------------------------------- scrolling

        internal void ScrollLines(float lines)
        {
            float hidden = HiddenLines();
            if (hidden < 0.01f)
            {
                return;
            }
            Scrollbar bar = terminal.scrollBarVertical;
            bar.value = Mathf.Clamp01(bar.value + lines / hidden);
            scrollGoal = bar.value < 0.001f ? ScrollGoal.Bottom : ScrollGoal.Free;
        }

        private void ScrollPage(int direction)
        {
            Scrollbar bar = terminal.scrollBarVertical;
            TMP_TextInfo info = screen.textComponent.textInfo;
            if (bar != null && info != null)
            {
                ScrollLines(direction * Mathf.Max(1f, info.lineCount * bar.size * 0.8f));
            }
        }

        private void ScrollToBottom()
        {
            scrollGoal = ScrollGoal.Bottom;
        }

        /// <summary>
        /// Runs every frame, because the game forces the scrollbar to the top for a while after every command.
        /// </summary>
        private void HoldScroll()
        {
            if (scrollGoal == ScrollGoal.Free)
            {
                return;
            }

            float value = scrollGoal == ScrollGoal.Top ? 1f : 0f;
            Scrollbar bar = terminal.scrollBarVertical;
            if (ScrollArea != null)
            {
                ScrollArea.verticalNormalizedPosition = value;
            }
            if (bar != null)
            {
                bar.value = value;
            }
        }

        private ScrollRect ScrollArea
        {
            get
            {
                if (scrollArea == null && terminal.scrollBarVertical != null)
                {
                    scrollArea = terminal.scrollBarVertical.GetComponentInParent<ScrollRect>();
                }
                return scrollArea;
            }
        }

        /// <summary>How many lines do not fit on screen. The scrollbar covers exactly this distance.</summary>
        private float HiddenLines()
        {
            Scrollbar bar = terminal.scrollBarVertical;
            TMP_TextInfo info = screen.textComponent.textInfo;
            if (bar == null || info == null)
            {
                return 0f;
            }
            return info.lineCount * (1f - Mathf.Clamp01(bar.size));
        }
    }
}
