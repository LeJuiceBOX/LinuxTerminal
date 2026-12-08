using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>The `help` command: a table of every command, including ones added by other mods.</summary>
    internal static class Help
    {
        private static readonly string[] Headers = { "Command", "Description" };
        private const string NoDescription = "No description";

        // Words in capitals are placeholders.
        private static readonly string[][] Game =
        {
            new[] { "moons", "Moons you can fly to" },
            new[] { "route MOON", "Fly to a moon" },
            new[] { "store", "Items for sale" },
            new[] { "buy ITEM N", "Buy an item. N is how many, 1 if left out" },
            new[] { "info NAME", "Details on an item, moon or creature" },
            new[] { "storage", "Furniture in storage" },
            new[] { "bestiary", "Creatures scanned so far" },
            new[] { "sigurd", "Logs found so far" },
            new[] { "scan", "Loot left on this moon" },
            new[] { "view monitor", "Show or hide the radar here" },
            new[] { "switch PLAYER", "Point the radar at someone, or the next one" },
            new[] { "CODE", "Use a door, turret or mine. CODE is like b3" },
            new[] { "ping BOOSTER", "Make a radar booster beep" },
            new[] { "flash BOOSTER", "Make a radar booster flash" },
            new[] { "transmit TEXT", "Send a message with the signal translator" },
            new[] { "eject", "Fire the crew and start over. Asks first" },
            new[] { "help", "This list" },
        };

        private static readonly string[][] Ship =
        {
            new[] { "door", "Open or close the door" },
            new[] { "lights", "Turn the lights on or off" },
            new[] { "tp PLAYER", "Teleport someone, or who is on the radar" },
            new[] { "itp", "Start the inverse teleporter" },
        };

        private static readonly string[][] Builtins =
        {
            new[] { "clear", "Clear the screen" },
            new[] { "history", "Commands you typed" },
            new[] { "exit", "Leave the terminal" },
        };

        private static readonly Regex Tags = new Regex("<[^<>]+>");
        private static readonly Regex AliasNote = new Regex(@"\s*\(alias(es)?:[^)]*\)");
        private static readonly char[] HeaderExtras = { '{', '[', '(', ',', '/', '|' };

        internal static string Build(Terminal terminal, int columns)
        {
            List<string[]> shell = new List<string[]>();
            if (Plugin.ShipCommands.Value)
            {
                shell.Add(new[] { "land", "Land the ship. Asks first" });
                shell.Add(new[] { "systemctl", "Ship status and controls" });
                shell.Add(new[] { "sudo restart", "Start a new run. Host only, asks first" });
                foreach (string[] row in Ship)
                {
                    // If another mod owns the word, it belongs in the mods list instead.
                    if (!Completion.IsKeyword(terminal, FixedPart(row[0])))
                    {
                        shell.Add(row);
                    }
                }
            }
            if (Tv.Available)
            {
                shell.Add(new[] { "tv list", "Videos for the TV" });
                shell.Add(new[] { "tv VIDEO", "Play a video for everyone, by number or name" });
            }
            shell.AddRange(Builtins);

            HashSet<string> listed = new HashSet<string> { "view", "other", "confirm", "deny" };
            foreach (string[] row in Game)
            {
                listed.Add(FixedPart(row[0]));
            }
            foreach (string[] row in shell)
            {
                listed.Add(FixedPart(row[0]));
            }

            List<string[]> mods = new List<string[]>();
            try
            {
                mods = FindOthers(terminal, listed);
            }
            catch (Exception e)
            {
                // Reading other mods is best effort. The rest of the list is still worth showing.
                Plugin.Log.LogError(e);
            }

            List<Table.Row> rows = new List<Table.Row>();
            foreach (IList<string[]> section in new IList<string[]>[] { Game, shell, mods })
            {
                if (rows.Count > 0 && section.Count > 0)
                {
                    rows.Add(Table.Row.Line);
                }
                foreach (string[] row in section)
                {
                    rows.Add(new Table.Row { Cells = row, Colors = new[] { Theme.Green, Theme.LightGray } });
                }
            }

            StringBuilder text = new StringBuilder();
            Table.Draw(text, Headers, rows, columns);

            // The game's help page also says how many bought items are on the way. Keep that.
            if (terminal.numberOfItemsInDropship > 0)
            {
                text.Append(terminal.numberOfItemsInDropship).Append(" purchased items on route.");
            }
            return text.ToString().TrimEnd();
        }

        /// <summary>True for the base game's own help pages.</summary>
        internal static bool IsGamePage(Terminal terminal, TerminalNode node)
        {
            return node != null && (node == ResultOf(terminal, "help") || node == ResultOf(terminal, "other"));
        }

        /// <summary>The game accepts shortened and misspelled words, so "hel" and "othr" count too.</summary>
        internal static bool WasAskedFor(string line)
        {
            return line != null && (line.StartsWith("he", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("ot", StringComparison.OrdinalIgnoreCase));
        }

        // ---------------------------------------------------------------- commands from other mods

        private sealed class Entry
        {
            internal string Word; // What to type.
            internal string Extra = ""; // What the help page says can follow it.
            internal string Description;
            internal bool Described; // The description is the mod's own.
            internal bool Announced; // On the game's help pages.
            internal object Target; // What it runs, if known. Aliases run the same thing.
        }

        /// <summary>Commands that are in neither of the lists above, with the best description available.</summary>
        private static List<string[]> FindOthers(Terminal terminal, HashSet<string> listed)
        {
            Dictionary<string, Entry> found = new Dictionary<string, Entry>();
            HashSet<object> listedTargets = new HashSet<object>();

            // Mods announce commands on the help and other pages as ">NAME" with a description under it.
            Dictionary<string, string[]> announced = new Dictionary<string, string[]>();
            ReadPage(PageOf(terminal, "help"), announced);
            ReadPage(PageOf(terminal, "other"), announced);
            foreach (KeyValuePair<string, string[]> page in announced)
            {
                if (!listed.Contains(page.Key))
                {
                    string header = page.Value[0];
                    found[page.Key] = new Entry
                    {
                        Word = page.Key,
                        Extra = header.StartsWith(page.Key, StringComparison.Ordinal) ? AliasNote.Replace(header.Substring(page.Key.Length), "") : "",
                        Description = page.Value[1],
                        Described = page.Value[1] != NoDescription,
                        Announced = true,
                    };
                }
            }

            Dictionary<TerminalNode, Entry> api = TerminalApiCommands();
            foreach (TerminalKeyword keyword in terminal.terminalNodes.allKeywords)
            {
                if (keyword == null || string.IsNullOrEmpty(keyword.word))
                {
                    continue;
                }

                string word = keyword.word.ToLowerInvariant();
                TerminalNode result = keyword.specialKeywordResult != null ? keyword.specialKeywordResult : DefaultResult(keyword);
                Entry command = null;
                bool fromApi = result != null && api.TryGetValue(result, out command);
                object target = fromApi ? command.Target : result;

                Entry entry;
                if (listed.Contains(word))
                {
                    if (target != null)
                    {
                        listedTargets.Add(target);
                    }
                }
                else if (IsCatalogEntry(keyword.specialKeywordResult))
                {
                    continue;
                }
                else if (found.TryGetValue(word, out entry))
                {
                    entry.Target = entry.Target ?? target;
                }
                else if (keyword.isVerb || keyword.specialKeywordResult != null || fromApi)
                {
                    // Other nouns, such as moons and items, are not commands.
                    string description = fromApi ? command.Description : null;
                    found[word] = new Entry
                    {
                        Word = word,
                        Description = Describe(keyword, description),
                        Described = !string.IsNullOrEmpty(description),
                        Target = target,
                    };
                }
            }

            foreach (KeyValuePair<string, object> app in InteractiveApps())
            {
                Entry entry;
                if (listed.Contains(app.Key))
                {
                    continue;
                }
                if (found.TryGetValue(app.Key, out entry))
                {
                    entry.Target = entry.Target ?? app.Value;
                }
                else
                {
                    found[app.Key] = new Entry { Word = app.Key, Description = "Opens a menu", Target = app.Value };
                }
            }

            return MergeAliases(found.Values, listedTargets);
        }

        private static List<string[]> MergeAliases(IEnumerable<Entry> entries, HashSet<object> listedTargets)
        {
            Dictionary<object, List<Entry>> groups = new Dictionary<object, List<Entry>>();
            foreach (Entry entry in entries)
            {
                // Another word for something in the lists above.
                if (entry.Target != null && !entry.Announced && listedTargets.Contains(entry.Target))
                {
                    continue;
                }

                object key = entry.Target ?? entry;
                if (!groups.ContainsKey(key))
                {
                    groups[key] = new List<Entry>();
                }
                groups[key].Add(entry);
            }

            List<string[]> rows = new List<string[]>();
            foreach (List<Entry> group in groups.Values)
            {
                // Different descriptions mean different commands, even if a mod runs them from the same place.
                HashSet<string> descriptions = new HashSet<string>();
                foreach (Entry entry in group)
                {
                    if (entry.Described)
                    {
                        descriptions.Add(entry.Description);
                    }
                }

                if (descriptions.Count <= 1)
                {
                    rows.Add(MakeRow(group));
                }
                else
                {
                    foreach (Entry entry in group)
                    {
                        rows.Add(MakeRow(new List<Entry> { entry }));
                    }
                }
            }
            rows.Sort((a, b) => string.CompareOrdinal(a[0], b[0]));
            return rows;
        }

        /// <summary>The shortest word, and the best description any of them has.</summary>
        private static string[] MakeRow(List<Entry> aliases)
        {
            aliases.Sort((a, b) => a.Word.Length != b.Word.Length ? a.Word.Length.CompareTo(b.Word.Length) : string.CompareOrdinal(a.Word, b.Word));
            Entry described = aliases.Find(entry => entry.Described) ?? aliases.Find(entry => entry.Description != NoDescription) ?? aliases[0];
            Entry extra = aliases.Find(entry => entry.Extra.Length > 0);
            return new[] { aliases[0].Word + (extra == null ? "" : extra.Extra), described.Description };
        }

        private static string Describe(TerminalKeyword keyword, string description)
        {
            if (!string.IsNullOrEmpty(description))
            {
                return Clean(description);
            }

            // For "preview price" and the like, show what can follow.
            List<string> options = new List<string>();
            if (keyword.isVerb && keyword.compatibleNouns != null)
            {
                foreach (CompatibleNoun noun in keyword.compatibleNouns)
                {
                    if (noun != null && noun.noun != null && !options.Contains(noun.noun.word))
                    {
                        options.Add(noun.noun.word);
                    }
                }
            }
            if (options.Count == 0)
            {
                return NoDescription;
            }
            if (options.Count > 5)
            {
                options.RemoveRange(5, options.Count - 5);
                options.Add("...");
            }
            return "Options: " + string.Join(", ", options);
        }

        /// <summary>Items, moons, creatures and logs. They have lists of their own.</summary>
        private static bool IsCatalogEntry(TerminalNode node)
        {
            return node != null && (node.buyItemIndex != -1 || node.buyRerouteToMoon != -1 || node.shipUnlockableID != -1
                || node.creatureFileID != -1 || node.storyLogFileID != -1);
        }

        private static TerminalNode DefaultResult(TerminalKeyword keyword)
        {
            if (keyword.defaultVerb == null || keyword.defaultVerb.compatibleNouns == null)
            {
                return null;
            }
            foreach (CompatibleNoun noun in keyword.defaultVerb.compatibleNouns)
            {
                if (noun != null && noun.noun == keyword)
                {
                    return noun.result;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- reading help pages

        internal static TerminalNode ResultOf(Terminal terminal, string word)
        {
            TerminalKeyword keyword = Completion.FindKeyword(terminal, word);
            return keyword == null ? null : keyword.specialKeywordResult;
        }

        private static string PageOf(Terminal terminal, string word)
        {
            TerminalNode node = ResultOf(terminal, word);
            return node == null || node.displayText == null ? "" : node.displayText;
        }

        private static void ReadPage(string page, Dictionary<string, string[]> entries)
        {
            string header = null;
            string description = "";
            foreach (string rawLine in (page + "\n").Split('\n'))
            {
                string line = Clean(rawLine);
                if (line.Length > 0 && line[0] != '>')
                {
                    description = description.Length == 0 ? line : description + " " + line;
                    continue;
                }

                // A blank line or a new header ends the previous entry.
                AddEntry(header, description, entries);
                header = line.Length > 0 ? line.TrimStart('>').Trim().ToLowerInvariant() : null;
                description = "";
            }
        }

        private static void AddEntry(string header, string description, Dictionary<string, string[]> entries)
        {
            if (string.IsNullOrEmpty(header))
            {
                return;
            }
            string key = FixedPart(header);
            if (key.Length > 0 && !entries.ContainsKey(key))
            {
                entries[key] = new[] { header, description.Length == 0 ? NoDescription : description };
            }
        }

        /// <summary>The part you type as is: "switch" from "switch {radar}" or "switch PLAYER".</summary>
        private static string FixedPart(string command)
        {
            int end = command.IndexOfAny(HeaderExtras);
            string text = (end < 0 ? command : command.Substring(0, end)).Trim();

            List<string> words = new List<string>();
            foreach (string word in text.Split(' '))
            {
                if (word.Length > 0 && word == word.ToLowerInvariant())
                {
                    words.Add(word);
                }
            }
            return string.Join(" ", words);
        }

        internal static string StripTags(string text)
        {
            return Tags.Replace(text, "");
        }

        private static string Clean(string text)
        {
            return StripTags(text).Replace('\n', ' ').Replace("\r", "").Trim();
        }

        // ---------------------------------------------------------------- other mods, if installed

        private static Dictionary<TerminalNode, Entry> TerminalApiCommands()
        {
            Dictionary<TerminalNode, Entry> found = new Dictionary<TerminalNode, Entry>();
            IEnumerable commands = StaticField("TerminalApi", "TerminalApi.TerminalApi", "CommandInfos") as IEnumerable;
            if (commands == null)
            {
                return found;
            }

            foreach (object command in commands)
            {
                TerminalNode node = Property(command, "TriggerNode") as TerminalNode;
                if (node == null)
                {
                    continue;
                }

                // Aliases are separate commands here, but run the same code. So can all commands of a mod, so the
                // description has to match as well.
                string description = Property(command, "Description") as string;
                object code = Property(command, "DisplayTextSupplier");
                bool comparable = code != null && !string.IsNullOrEmpty(description);
                found[node] = new Entry { Description = description, Target = comparable ? Tuple.Create(code, description) : (object)node };
            }
            return found;
        }

        /// <summary>The words that open menus, and what kind of menu each one opens.</summary>
        private static Dictionary<string, object> InteractiveApps()
        {
            Dictionary<string, object> found = new Dictionary<string, object>();
            IDictionary apps = StaticField("InteractiveTerminalAPI", "InteractiveTerminalAPI.UI.InteractiveTerminalManager",
                "registeredApplications") as IDictionary;
            if (apps != null)
            {
                foreach (DictionaryEntry app in apps)
                {
                    // Each is a function made for one kind of menu, which shows in its type.
                    Delegate open = app.Value as Delegate;
                    Type type = open == null || open.Target == null ? null : open.Target.GetType();
                    found[app.Key.ToString()] = type != null && type.IsGenericType ? type.GetGenericArguments()[0] : null;
                }
            }
            return found;
        }

        /// <summary>Null if that mod is not installed.</summary>
        internal static Type FindType(string assemblyName, string typeName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == assemblyName)
                {
                    return assembly.GetType(typeName, false);
                }
            }
            return null;
        }

        private static object StaticField(string assemblyName, string typeName, string fieldName)
        {
            Type type = FindType(assemblyName, typeName);
            FieldInfo info = type == null ? null
                : type.GetField(fieldName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            return info == null ? null : info.GetValue(null);
        }

        private static object Property(object target, string name)
        {
            PropertyInfo info = target == null ? null : target.GetType().GetProperty(name);
            return info == null ? null : info.GetValue(target, null);
        }
    }
}
