using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LinuxTerminal
{
    /// <summary>
    /// The `moons` page as a table, easiest moons first. Which moons to show is read off the page that was about to be
    /// shown, so hidden moons stay hidden and the sort and filter commands of custom moon mods keep working.
    /// </summary>
    internal static class Moons
    {
        private const int MaxCell = 24;
        private const string Clear = "Clear";

        private static readonly string[] Headers = { "Moon", "Tier", "Weather", "Price" };

        private const string Safe = "#8AB4F8";
        private const string Easy = "#7CD992";
        private const string Mild = "#B8E068";
        private const string Medium = "#FFE066";
        private const string Hard = "#FFA940";
        private const string Deadly = "#FF5252";
        private const string Extreme = "#E070FF";

        // Worst first, because mods can combine several. Besides the base game's, these are names popular mods use.
        private static readonly string[][] WeatherDanger =
        {
            new[] { Deadly, "eclips", "flood", "majora", "blood", "meteor", "tornado", "hurricane" },
            new[] { Hard, "storm", "fog", "blizzard", "smog", "blackout", "heatwave", "solar", "earthquake" },
            new[] { Medium, "rain", "dust", "snow", "wind" },
            new[] { Easy, "clear", "none", "cloudy" },
        };

        // "A-", "S++", "SS" and so on.
        private static readonly Regex Grade = new Regex(@"^(S+|[A-F])([+-]*)$");

        // LethalLevelLoader's own `sort` command is in use.
        private static readonly Regex Sorted = new Regex(@"SORT:\s*(?!NONE\b)\w");

        internal static bool IsPage(Terminal terminal, TerminalNode node)
        {
            // LethalLevelLoader draws this page from other commands too, and then sets currentNode itself.
            TerminalNode page = Help.ResultOf(terminal, "moons");
            return page != null && (node == page || terminal.currentNode == page);
        }

        /// <summary>Returns null if the page does not look like a list of moons.</summary>
        internal static string Build(Terminal terminal, string page, int columns)
        {
            if (StartOfRound.Instance == null || StartOfRound.Instance.levels == null)
            {
                return null;
            }

            page = Help.StripTags(page);
            List<KeyValuePair<int, SelectableLevel>> listed = FindListed(page);
            if (listed.Count == 0)
            {
                return null;
            }

            if (!Sorted.IsMatch(page))
            {
                listed.Sort((a, b) =>
                {
                    int byTier = Difficulty(a.Value).CompareTo(Difficulty(b.Value));
                    return byTier != 0 ? byTier : a.Key.CompareTo(b.Key);
                });
            }

            Dictionary<int, int> prices = FindPrices(terminal);
            List<Table.Row> rows = new List<Table.Row> { CompanyRow() };
            foreach (KeyValuePair<int, SelectableLevel> entry in listed)
            {
                rows.Add(MoonRow(entry.Value, prices, RestOfLine(page, entry.Key)));
            }

            StringBuilder text = new StringBuilder();
            Table.Draw(text, Headers, rows, columns);

            // LethalLevelLoader shows its current sorting at the bottom.
            int sorting = page.IndexOf("SORT:", StringComparison.Ordinal);
            if (sorting >= 0)
            {
                text.Append(RestOfLine(page, sorting));
            }
            return text.ToString().TrimEnd();
        }

        // ---------------------------------------------------------------- rows

        private static Table.Row CompanyRow()
        {
            int rate = Mathf.RoundToInt(StartOfRound.Instance.companyBuyingRate * 100f);
            return new Table.Row
            {
                Cells = new[] { "Company", "Safe", "Buys at " + rate + "%", "" },
                Colors = new[] { Safe, Safe, null, null },
            };
        }

        private static Table.Row MoonRow(SelectableLevel level, Dictionary<int, int> prices, string pageLine)
        {
            string tier = (level.riskLevel ?? "").Trim();
            if (tier.Length == 0)
            {
                tier = "?";
            }
            string tierColor = TierColor(tier);
            string weather = WeatherName(level);
            string shownWeather = weather == Clear ? "" : Table.Clip(weather, MaxCell);

            int price;
            string cost = "?";
            if (pageLine.IndexOf("locked", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                cost = "Locked";
            }
            else if (prices.TryGetValue(level.levelID, out price))
            {
                cost = price <= 0 ? "" : "$" + price;
            }

            return new Table.Row
            {
                Cells = new[] { Table.Clip(NameOf(level), MaxCell), Table.Clip(tier, MaxCell), shownWeather, cost },
                Colors = new[] { tierColor, tierColor, WeatherColor(weather), null },
            };
        }

        /// <summary>"41 Experimentation" is listed as "Experimentation".</summary>
        internal static string NameOf(SelectableLevel level)
        {
            string name = level.PlanetName ?? "";
            int start = 0;
            while (start < name.Length && !char.IsLetter(name[start]))
            {
                start++;
            }
            return name.Substring(start).Trim();
        }

        internal static bool IsCompany(SelectableLevel level)
        {
            return NameOf(level) == "Gordion";
        }

        /// <summary>For sorting: F to A, then S, SS and so on, each with its minus first and its plus last.</summary>
        private static int Difficulty(SelectableLevel level)
        {
            string tier = (level.riskLevel ?? "").Trim().ToUpperInvariant();
            if (tier.StartsWith("SAFE", StringComparison.Ordinal))
            {
                return -1;
            }

            Match match = Grade.Match(tier);
            if (!match.Success)
            {
                return int.MaxValue; // Not a grade, so there is no telling. Last.
            }

            string letter = match.Groups[1].Value;
            int grade = letter[0] == 'S' ? 5 + letter.Length : 'F' - letter[0];
            int step = 0;
            foreach (char sign in match.Groups[2].Value)
            {
                step += sign == '+' ? 1 : -1;
            }
            return 100 * (grade + 1) + step;
        }

        private static string TierColor(string tier)
        {
            string name = tier.ToUpperInvariant();
            if (name.StartsWith("SAFE", StringComparison.Ordinal))
            {
                return Safe;
            }
            switch (name[0])
            {
                case 'F':
                case 'E':
                case 'D':
                    return Easy;
                case 'C':
                    return Mild;
                case 'B':
                    return Medium;
                case 'A':
                    return Hard;
                case 'S':
                    return name.Length == 1 || name == "S-" ? Deadly : Extreme;
                default:
                    return null;
            }
        }

        internal static string WeatherColor(string weather)
        {
            foreach (string[] danger in WeatherDanger)
            {
                for (int i = 1; i < danger.Length; i++)
                {
                    if (weather.IndexOf(danger[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return danger[0];
                    }
                }
            }
            return Extreme; // From a mod, and not one this list knows. Assume the worst.
        }

        internal static string WeatherName(SelectableLevel level)
        {
            string name = WeatherRegistryName(level);
            if (string.IsNullOrEmpty(name))
            {
                name = level.currentWeather.ToString();
            }

            name = Help.StripTags(name).Trim();
            if (name.Length == 0 || name == "None" || string.Equals(name, Clear, StringComparison.OrdinalIgnoreCase))
            {
                return Clear;
            }
            return name == "DustClouds" ? "Dust clouds" : name;
        }

        /// <summary>The WeatherRegistry mod knows the names of weathers that other mods add.</summary>
        private static string WeatherRegistryName(SelectableLevel level)
        {
            try
            {
                Type manager = Help.FindType("WeatherRegistry", "WeatherRegistry.WeatherManager");
                MethodInfo method = manager == null ? null : manager.GetMethod("GetCurrentWeatherName",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (method == null)
                {
                    return null;
                }

                // Newer versions have a second, true or false parameter.
                object[] arguments = method.GetParameters().Length == 1 ? new object[] { level } : new object[] { level, false };
                return method.Invoke(null, arguments) as string;
            }
            catch (Exception)
            {
                return null; // The game's own name is good enough.
            }
        }

        /// <summary>Price by level number, from the nodes that `route` leads to.</summary>
        private static Dictionary<int, int> FindPrices(Terminal terminal)
        {
            Dictionary<int, int> prices = new Dictionary<int, int>();
            TerminalKeyword route = Completion.FindKeyword(terminal, "route");
            if (route == null || route.compatibleNouns == null)
            {
                return prices;
            }

            foreach (CompatibleNoun noun in route.compatibleNouns)
            {
                if (noun == null || noun.result == null)
                {
                    continue;
                }
                if (noun.result.buyRerouteToMoon >= 0)
                {
                    prices[noun.result.buyRerouteToMoon] = noun.result.itemCost;
                }
                if (noun.result.terminalOptions == null)
                {
                    continue;
                }
                foreach (CompatibleNoun option in noun.result.terminalOptions)
                {
                    if (option != null && option.result != null && option.result.buyRerouteToMoon >= 0)
                    {
                        prices[option.result.buyRerouteToMoon] = noun.result.itemCost;
                    }
                }
            }
            return prices;
        }

        // ---------------------------------------------------------------- reading the original page

        /// <summary>Moons named on the page, with where, in order of appearance.</summary>
        private static List<KeyValuePair<int, SelectableLevel>> FindListed(string page)
        {
            List<SelectableLevel> levels = new List<SelectableLevel>();
            foreach (SelectableLevel level in StartOfRound.Instance.levels)
            {
                if (level != null && NameOf(level).Length > 0 && !IsCompany(level))
                {
                    levels.Add(level);
                }
            }

            // Longest names first, and cross out what was found, so "Mesa" is not seen inside "Black Mesa".
            levels.Sort((a, b) => NameOf(b).Length.CompareTo(NameOf(a).Length));

            List<KeyValuePair<int, SelectableLevel>> found = new List<KeyValuePair<int, SelectableLevel>>();
            foreach (SelectableLevel level in levels)
            {
                string name = NameOf(level);
                int at = IndexOfWord(page, name);
                if (at >= 0)
                {
                    found.Add(new KeyValuePair<int, SelectableLevel>(at, level));
                    page = page.Remove(at, name.Length).Insert(at, new string('#', name.Length));
                }
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            return found;
        }

        private static int IndexOfWord(string text, string word)
        {
            int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                int end = at + word.Length;
                bool startsClean = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                bool endsClean = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (startsClean && endsClean)
                {
                    return at;
                }
                at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase);
            }
            return -1;
        }

        private static string RestOfLine(string text, int from)
        {
            int end = text.IndexOf('\n', from);
            return end < 0 ? text.Substring(from) : text.Substring(from, end - from);
        }
    }
}
