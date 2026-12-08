using System;
using System.Collections.Generic;
using System.Text;

namespace LinuxTerminal
{
    /// <summary>
    /// Tab completion and "command not found" hints. Reads the terminal's live keyword list, so custom moons,
    /// shop items and TerminalApi commands are included without knowing about them.
    /// </summary>
    internal static class Completion
    {
        private const int MaxListed = 80;

        private static readonly string[] Builtins = { "clear", "exit", "history" };

        /// <summary>Finds words that could finish `head`. `start` is where the word being completed begins.</summary>
        internal static List<string> Find(Terminal terminal, string head, out int start)
        {
            List<string> pool = new List<string>();
            start = head.Length - head.TrimStart().Length;

            if (Shell.IsQuestion(terminal.currentNode))
            {
                AddNouns(terminal.currentNode.terminalOptions, pool);
                return Filter(pool, head.Substring(start));
            }

            int space = head.IndexOf(' ', start);
            if (space < 0)
            {
                // With nothing typed yet, listing every moon and item as well would just be noise.
                AddCommands(terminal, pool, head.Length > start);
                return Filter(pool, head.Substring(start));
            }

            string verb = head.Substring(start, space - start).ToLowerInvariant();
            start = SkipSpaces(head, space);

            switch (verb)
            {
                case "systemctl":
                    int second = head.IndexOf(' ', start);
                    if (second < 0)
                    {
                        pool.AddRange(ShipControl.Verbs);
                    }
                    else
                    {
                        start = SkipSpaces(head, second);
                        pool.AddRange(ShipControl.Units);
                    }
                    break;
                case "sudo":
                    pool.Add("restart");
                    break;
                case "tv" when Tv.Available:
                    Tv.AddNames(pool);
                    break;
                case "switch":
                case "ping":
                case "flash":
                    AddRadarTargets(pool);
                    break;
                default:
                    TerminalKeyword keyword = FindKeyword(terminal, verb);
                    if (keyword != null)
                    {
                        AddNouns(keyword.compatibleNouns, pool);
                    }
                    else if (verb == "door")
                    {
                        pool.Add("open");
                        pool.Add("close");
                    }
                    else if (verb == "lights")
                    {
                        pool.Add("on");
                        pool.Add("off");
                    }
                    else if (verb == "tp")
                    {
                        ShipControl.AddPlayerNames(pool);
                    }
                    break;
            }

            return Filter(pool, head.Substring(start));
        }

        internal static bool IsKeyword(Terminal terminal, string word)
        {
            return FindKeyword(terminal, word) != null;
        }

        internal static string CommonPrefix(List<string> words)
        {
            string prefix = words[0];
            foreach (string word in words)
            {
                int length = 0;
                while (length < prefix.Length && length < word.Length && prefix[length] == word[length])
                {
                    length++;
                }
                prefix = prefix.Substring(0, length);
            }
            return prefix;
        }

        internal static string InColumns(List<string> words, int width)
        {
            int shown = Math.Min(words.Count, MaxListed);
            int cell = 2;
            for (int i = 0; i < shown; i++)
            {
                cell = Math.Max(cell, words[i].Length + 2);
            }
            int perRow = Math.Max(1, width / cell);

            StringBuilder text = new StringBuilder();
            for (int i = 0; i < shown; i++)
            {
                bool endOfRow = (i + 1) % perRow == 0 || i == shown - 1;
                text.Append(endOfRow ? words[i] + "\n" : words[i].PadRight(cell));
            }
            if (shown < words.Count)
            {
                text.Append("... and ").Append(words.Count - shown).Append(" more\n");
            }
            return text.ToString();
        }

        internal static string ExplainError(Terminal terminal, string line)
        {
            string[] words = line.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string first = words[0];
            List<string> pool = new List<string>();
            string error;
            string typed;

            TerminalKeyword keyword = FindKeyword(terminal, first);
            if (keyword != null && keyword.isVerb)
            {
                if (words.Length == 1)
                {
                    return first + ": missing operand";
                }
                typed = string.Join(" ", words, 1, words.Length - 1);
                error = first + ": invalid argument '" + typed + "'";
                AddNouns(keyword.compatibleNouns, pool);
            }
            else
            {
                typed = first;
                error = "bash: " + first + ": command not found";
                AddCommands(terminal, pool, true);
            }

            string suggestion = Closest(typed, pool);
            return suggestion == null ? error : error + "\nDid you mean '" + suggestion + "'?";
        }

        private static void AddCommands(Terminal terminal, List<string> pool, bool includeNouns)
        {
            pool.AddRange(Builtins);
            if (Plugin.ShipCommands.Value)
            {
                pool.AddRange(ShipControl.Commands);
            }
            if (Tv.Available)
            {
                pool.Add("tv");
            }

            foreach (TerminalKeyword keyword in terminal.terminalNodes.allKeywords)
            {
                if (keyword == null)
                {
                    continue;
                }
                bool command = keyword.isVerb || keyword.specialKeywordResult != null;
                if (command || (includeNouns && keyword.defaultVerb != null))
                {
                    pool.Add(keyword.word);
                }
            }
        }

        private static void AddNouns(CompatibleNoun[] nouns, List<string> pool)
        {
            if (nouns == null)
            {
                return;
            }
            foreach (CompatibleNoun noun in nouns)
            {
                if (noun != null && noun.noun != null)
                {
                    pool.Add(noun.noun.word);
                }
            }
        }

        private static void AddRadarTargets(List<string> pool)
        {
            if (StartOfRound.Instance == null || StartOfRound.Instance.mapScreen == null)
            {
                return;
            }
            foreach (var target in StartOfRound.Instance.mapScreen.radarTargets)
            {
                if (target != null)
                {
                    pool.Add(target.name);
                }
            }
        }

        internal static TerminalKeyword FindKeyword(Terminal terminal, string word)
        {
            foreach (TerminalKeyword keyword in terminal.terminalNodes.allKeywords)
            {
                if (keyword != null && string.Equals(keyword.word, word, StringComparison.OrdinalIgnoreCase))
                {
                    return keyword;
                }
            }
            return null;
        }

        private static List<string> Filter(List<string> pool, string prefix)
        {
            SortedSet<string> found = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string word in pool)
            {
                if (!string.IsNullOrEmpty(word) && word.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(word.ToLowerInvariant());
                }
            }
            return new List<string>(found);
        }

        private static int SkipSpaces(string text, int from)
        {
            int i = from;
            while (i < text.Length && text[i] == ' ')
            {
                i++;
            }
            return i;
        }

        private static string Closest(string typed, List<string> pool)
        {
            int best = typed.Length <= 3 ? 2 : 3; // Accept fewer edits than this.
            string closest = null;
            foreach (string word in pool)
            {
                if (string.IsNullOrEmpty(word))
                {
                    continue;
                }
                int distance = EditDistance(typed, word.ToLowerInvariant());
                if (distance < best)
                {
                    best = distance;
                    closest = word.ToLowerInvariant();
                }
            }
            return closest;
        }

        private static int EditDistance(string a, string b)
        {
            int[] previous = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++)
            {
                previous[j] = j;
            }
            for (int i = 1; i <= a.Length; i++)
            {
                int[] row = new int[b.Length + 1];
                row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int substitute = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                    row[j] = Math.Min(substitute, Math.Min(previous[j], row[j - 1]) + 1);
                }
                previous = row;
            }
            return previous[b.Length];
        }
    }
}
