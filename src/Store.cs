using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace LinuxTerminal
{
    /// <summary>
    /// The `store` page as a table. What is for sale and at what price is read off the page that was about to be shown,
    /// so whatever other mods add, hide or discount there carries over.
    /// </summary>
    internal static class Store
    {
        private const int LongestName = 28;

        private static readonly string[] Headers = { "Category", "Item", "Price", "Discount" };

        // In the order they are listed.
        private const string Tool = "Tool";
        private const string Weapon = "Weapon";
        private const string Vehicle = "Vehicle";
        private const string Upgrade = "Upgrade";
        private const string Decor = "Decor";
        private const string Suit = "Suit";
        private const string Other = "Other";
        private static readonly string[] Categories = { Tool, Weapon, Vehicle, Upgrade, Decor, Suit, Other };

        // "* Shovel  //  Price: $21   (30% OFF!)"
        private static readonly Regex Listing = new Regex(
            @"^[\s*•-]*(?<name>\S.*?)\s*//\s*(?:Price\s*:?\s*\$?|\$)\s*(?<price>\d{1,3}(?:,\d{3})+|\d+)(?<rest>.*)$",
            RegexOptions.IgnoreCase);
        private static readonly Regex Percentage = new Regex(@"(\d+)\s*%");

        private static readonly FieldInfo WeaponField = typeof(Item).GetField("isDefensiveWeapon");

        internal static bool IsPage(Terminal terminal, TerminalNode node)
        {
            return node != null && node == Help.ResultOf(terminal, "store");
        }

        /// <summary>Returns null if the page does not look like a list of things for sale.</summary>
        internal static string Build(Terminal terminal, string page, int columns)
        {
            Dictionary<string, List<Table.Row>> groups = new Dictionary<string, List<Table.Row>>();
            foreach (string category in Categories)
            {
                groups[category] = new List<Table.Row>();
            }

            bool found = false;
            foreach (string rawLine in Help.StripTags(page).Split('\n'))
            {
                string line = rawLine.Trim();
                Match match = Listing.Match(line);
                if (match.Success)
                {
                    found = true;
                    string name = match.Groups["name"].Value;
                    UnlockableItem unlockable;
                    string category = CategoryOf(terminal, name, out unlockable);
                    groups[category].Add(MakeRow(terminal, category, name, unlockable, match));
                }
                else if (line.StartsWith("* ", StringComparison.Ordinal))
                {
                    // For sale too, but written some other way. Better to show it as it is than to drop it.
                    groups[Other].Add(new Table.Row
                    {
                        Cells = new[] { Other, line.Substring(2).Trim(), "", "" },
                        Colors = new[] { Theme.Gray, null, null, null },
                    });
                }
            }
            if (!found)
            {
                return null;
            }

            List<Table.Row> rows = new List<Table.Row>();
            foreach (string category in Categories)
            {
                if (rows.Count > 0 && groups[category].Count > 0)
                {
                    rows.Add(Table.Row.Line);
                }
                rows.AddRange(groups[category]);
            }

            StringBuilder text = new StringBuilder();
            Table.Draw(text, Headers, rows, columns);
            return text.ToString().TrimEnd();
        }

        private static Table.Row MakeRow(Terminal terminal, string category, string name, UnlockableItem unlockable, Match match)
        {
            name = Table.Clip(name, LongestName);
            if (unlockable != null && (unlockable.alreadyUnlocked || unlockable.hasBeenUnlockedByPlayer))
            {
                return new Table.Row
                {
                    Cells = new[] { category, name, "Owned", "" },
                    Colors = new[] { Theme.Gray, Theme.Gray, Theme.Gray, null },
                };
            }

            string price = match.Groups["price"].Value.Replace(",", "");
            int amount;
            bool affordable = !int.TryParse(price, out amount) || amount <= terminal.groupCredits;
            Match discount = Percentage.Match(match.Groups["rest"].Value);
            return new Table.Row
            {
                Cells = new[] { category, name, "$" + price, discount.Success ? "-" + discount.Groups[1].Value + "%" : "" },
                Colors = new[] { Theme.Gray, null, affordable ? Theme.Green : Theme.Red, Theme.Yellow },
            };
        }

        private static string CategoryOf(Terminal terminal, string name, out UnlockableItem unlockable)
        {
            unlockable = null;
            foreach (Item item in terminal.buyableItemsList)
            {
                if (item != null && Same(item.itemName, name))
                {
                    return WeaponField != null && WeaponField.GetValue(item) is true ? Weapon : Tool;
                }
            }

            if (terminal.buyableVehicles != null)
            {
                foreach (var vehicle in terminal.buyableVehicles)
                {
                    if (vehicle != null && Same(vehicle.vehicleDisplayName, name))
                    {
                        return Vehicle;
                    }
                }
            }

            if (StartOfRound.Instance == null || StartOfRound.Instance.unlockablesList == null)
            {
                return Other;
            }
            List<UnlockableItem> unlockables = StartOfRound.Instance.unlockablesList.unlockables;
            if (terminal.ShipDecorSelection != null)
            {
                foreach (TerminalNode node in terminal.ShipDecorSelection)
                {
                    if (node != null && Same(node.creatureName, name))
                    {
                        int id = node.shipUnlockableID;
                        unlockable = id >= 0 && id < unlockables.Count ? unlockables[id] : null;
                        return unlockable != null && unlockable.unlockableType == 0 ? Suit : Decor;
                    }
                }
            }
            foreach (UnlockableItem candidate in unlockables)
            {
                if (candidate != null && Same(candidate.unlockableName, name))
                {
                    unlockable = candidate;
                    return candidate.unlockableType == 0 ? Suit : candidate.alwaysInStock ? Upgrade : Decor;
                }
            }
            return Other;
        }

        private static bool Same(string a, string b)
        {
            return a != null && string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
