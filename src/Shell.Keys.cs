using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>Bash-style line editing. Replaces the game's free-roaming text box caret.</summary>
    internal sealed partial class Shell
    {
        private const int MaxLineLength = 200;

        // Caret offset within the typed line.
        private int cursor;

        // Last text cut with Ctrl+U/K/W, for Ctrl+Y.
        private string cut = "";

        private int InputStart
        {
            get { return Mathf.Clamp(screen.text.Length - terminal.textAdded, 0, screen.text.Length); }
        }

        private string Line
        {
            get { return screen.text.Substring(InputStart); }
        }

        private void SetLine(string line, int cursorAt)
        {
            WriteScreen(screen.text.Substring(0, InputStart) + line, line.Length);
            cursor = Mathf.Clamp(cursorAt, 0, line.Length);
            PlaceCaret();
            ScrollToBottom();
        }

        internal bool Owns(TMP_InputField other)
        {
            return screen == other && InUse && screen.interactable;
        }

        /// <summary>Returns true if the key was handled and the text box must not see it.</summary>
        internal bool HandleKey(Event e)
        {
            // Enter goes through the game's own path.
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                return false;
            }

            if (typingBlocked)
            {
                return true;
            }

            AdoptForeignText();
            cursor = Mathf.Clamp(cursor, 0, Line.Length);

            // AltGr arrives as Ctrl+Alt and has to keep producing characters.
            bool alt = e.alt;
            bool ctrl = (e.control || e.command) && !alt;

            if (e.keyCode != KeyCode.None && (HandleNavigation(e.keyCode, ctrl, alt) || (ctrl && HandleControl(e.keyCode))))
            {
                return true;
            }

            // Angle brackets would be read as rich text tags and vanish.
            char c = e.character;
            if (!ctrl && c >= ' ' && c != (char)127 && c != '<' && c != '>')
            {
                Insert(c.ToString());
            }
            return true;
        }

        private bool HandleNavigation(KeyCode key, bool ctrl, bool alt)
        {
            string line = Line;
            switch (key)
            {
                case KeyCode.Escape:
                    // The game closes the terminal from its own input action.
                    return true;
                case KeyCode.Tab:
                    if (!alt)
                    {
                        Complete();
                    }
                    return true;
                case KeyCode.Backspace:
                    // While talking on a walkie talkie, Alt is held for that instead.
                    if (ctrl || (alt && talkingOn == null))
                    {
                        Cut(WordLeft(line, cursor), cursor);
                    }
                    else if (cursor > 0)
                    {
                        SetLine(line.Remove(cursor - 1, 1), cursor - 1);
                    }
                    return true;
                case KeyCode.Delete:
                    DeleteForward();
                    return true;
                case KeyCode.LeftArrow:
                    if (RadarShowing && !ctrl)
                    {
                        SwitchRadar(-1);
                    }
                    else
                    {
                        MoveCursor(ctrl ? WordLeft(line, cursor) : cursor - 1);
                    }
                    return true;
                case KeyCode.RightArrow:
                    if (RadarShowing && !ctrl)
                    {
                        SwitchRadar(1);
                    }
                    else
                    {
                        MoveCursor(ctrl ? WordRight(line, cursor) : cursor + 1);
                    }
                    return true;
                case KeyCode.Home:
                    MoveCursor(0);
                    return true;
                case KeyCode.End:
                    MoveCursor(line.Length);
                    return true;
                case KeyCode.UpArrow:
                    StepHistory(-1);
                    return true;
                case KeyCode.DownArrow:
                    StepHistory(1);
                    return true;
                case KeyCode.PageUp:
                    ScrollPage(1);
                    return true;
                case KeyCode.PageDown:
                    ScrollPage(-1);
                    return true;
                default:
                    return false;
            }
        }

        private bool HandleControl(KeyCode key)
        {
            string line = Line;
            switch (key)
            {
                case KeyCode.A:
                    MoveCursor(0);
                    return true;
                case KeyCode.E:
                    MoveCursor(line.Length);
                    return true;
                case KeyCode.B:
                    MoveCursor(cursor - 1);
                    return true;
                case KeyCode.F:
                    MoveCursor(cursor + 1);
                    return true;
                case KeyCode.P:
                    StepHistory(-1);
                    return true;
                case KeyCode.N:
                    StepHistory(1);
                    return true;
                case KeyCode.U:
                    Cut(0, cursor);
                    return true;
                case KeyCode.K:
                    Cut(cursor, line.Length);
                    return true;
                case KeyCode.W:
                    Cut(WordLeft(line, cursor), cursor);
                    return true;
                case KeyCode.Y:
                    Insert(cut);
                    return true;
                case KeyCode.V:
                    Paste();
                    return true;
                case KeyCode.L:
                    scrollback = "";
                    Render(line, cursor);
                    ScrollToBottom();
                    return true;
                case KeyCode.C:
                    Interrupt();
                    return true;
                case KeyCode.D:
                    if (line.Length == 0)
                    {
                        quitInFrames = 2;
                    }
                    else
                    {
                        DeleteForward();
                    }
                    return true;
                default:
                    return false;
            }
        }

        private void Insert(string text)
        {
            string line = Line;
            if (text.Length > 0 && line.Length + text.Length <= MaxLineLength)
            {
                SetLine(line.Insert(cursor, text), cursor + text.Length);
            }
        }

        private void Cut(int from, int to)
        {
            if (to > from)
            {
                string line = Line;
                cut = line.Substring(from, to - from);
                SetLine(line.Remove(from, to - from), from);
            }
        }

        private void DeleteForward()
        {
            string line = Line;
            if (cursor < line.Length)
            {
                SetLine(line.Remove(cursor, 1), cursor);
            }
        }

        private void MoveCursor(int to)
        {
            cursor = Mathf.Clamp(to, 0, Line.Length);
            PlaceCaret();
        }

        private void StepHistory(int direction)
        {
            string entry = CommandHistory.Step(direction, Line);
            if (entry != null)
            {
                SetLine(entry, entry.Length);
            }
        }

        private void Paste()
        {
            StringBuilder clean = new StringBuilder();
            foreach (char c in GUIUtility.systemCopyBuffer ?? "")
            {
                if (c == '\n' || c == '\r')
                {
                    break; // First line only.
                }
                if (c >= ' ' && c != (char)127 && c != '<' && c != '>')
                {
                    clean.Append(c);
                }
            }
            Insert(clean.ToString());
        }

        /// <summary>Ctrl+C: abandon the line, or answer "deny" if the game is waiting for a confirmation.</summary>
        private void Interrupt()
        {
            if (onYes == null && IsQuestion(terminal.currentNode) && Accepts(terminal.currentNode, "deny"))
            {
                SetLine("deny", 4);
                terminal.OnSubmit();
                return;
            }

            CommandHistory.Rewind();
            Print(Prompt() + Line + "^C");
            onYes = null;
            Render("", 0);
            ScrollToBottom();
        }

        private void Complete()
        {
            if (onYes != null)
            {
                return;
            }

            string line = Line;
            string head = line.Substring(0, cursor);
            string tail = line.Substring(cursor);

            int start;
            List<string> matches = Completion.Find(terminal, head, out start);
            if (matches.Count == 0)
            {
                return;
            }

            string common = Completion.CommonPrefix(matches);
            if (matches.Count == 1 || common.Length > head.Length - start)
            {
                string completed = head.Substring(0, start) + common;
                if (matches.Count == 1 && tail.Length == 0)
                {
                    completed += " ";
                }
                SetLine(completed + tail, completed.Length);
                return;
            }

            // Ambiguous: list the options above a fresh prompt. No room for that next to an image.
            if (fullScreen == null)
            {
                int cursorBefore = cursor;
                Print(Prompt() + line + "\n" + Completion.InColumns(matches, Columns));
                Render(line, cursorBefore);
                ScrollToBottom();
            }
        }

        private static int WordLeft(string line, int from)
        {
            int i = from;
            while (i > 0 && line[i - 1] == ' ')
            {
                i--;
            }
            while (i > 0 && line[i - 1] != ' ')
            {
                i--;
            }
            return i;
        }

        private static int WordRight(string line, int from)
        {
            int i = from;
            while (i < line.Length && line[i] == ' ')
            {
                i++;
            }
            while (i < line.Length && line[i] != ' ')
            {
                i++;
            }
            return i;
        }
    }
}
