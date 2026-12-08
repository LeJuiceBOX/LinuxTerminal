using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;

namespace LinuxTerminal
{
    /// <summary>Up/down arrow history. Survives restarts, like ~/.bash_history.</summary>
    internal static class CommandHistory
    {
        private const int Limit = 200;

        private static readonly List<string> Entries = new List<string>();
        private static int position;
        private static string draft = "";
        private static bool dirty;

        private static string FilePath
        {
            get { return Path.Combine(Paths.ConfigPath, "LinuxTerminal.history.txt"); }
        }

        internal static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    Entries.AddRange(File.ReadAllLines(FilePath));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not read history: " + e.Message);
            }
            Rewind();
        }

        internal static void Save()
        {
            if (!dirty)
            {
                return;
            }
            try
            {
                File.WriteAllLines(FilePath, Entries);
                dirty = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not save history: " + e.Message);
            }
        }

        internal static void Add(string line)
        {
            if (Entries.Count == 0 || Entries[Entries.Count - 1] != line)
            {
                Entries.Add(line);
                if (Entries.Count > Limit)
                {
                    Entries.RemoveAt(0);
                }
                dirty = true;
            }
            Rewind();
        }

        /// <summary>Forget where the arrows were; the next Up starts from the newest entry.</summary>
        internal static void Rewind()
        {
            position = Entries.Count;
            draft = "";
        }

        /// <summary>Moves through history. Returns null at either end.</summary>
        internal static string Step(int direction, string current)
        {
            int next = position + direction;
            if (next < 0 || next > Entries.Count)
            {
                return null;
            }
            if (position == Entries.Count)
            {
                draft = current;
            }
            position = next;
            return position == Entries.Count ? draft : Entries[position];
        }

        internal static string Format()
        {
            StringBuilder text = new StringBuilder();
            for (int i = Math.Max(0, Entries.Count - 25); i < Entries.Count; i++)
            {
                text.Append((i + 1).ToString().PadLeft(4)).Append("  ").Append(Entries[i]).Append('\n');
            }
            return text.ToString();
        }
    }
}
