using System;
using System.Collections.Generic;
using System.Text;

namespace LinuxTerminal
{
    /// <summary>Draws the tables of `help`, `moons`, `store` and `tv list`.</summary>
    internal static class Table
    {
        private const int NarrowestColumn = 10;

        internal sealed class Row
        {
            /// <summary>A line across the table.</summary>
            internal static readonly Row Line = new Row();

            internal string[] Cells;
            internal string[] Colors; // One per cell. Null for no color.
        }

        internal static void Draw(StringBuilder text, string[] headers, List<Row> rows, int columns)
        {
            int[] widths = new int[headers.Length];
            for (int i = 0; i < widths.Length; i++)
            {
                widths[i] = headers[i].Length;
                foreach (Row row in rows)
                {
                    if (row != Row.Line)
                    {
                        widths[i] = Math.Max(widths[i], row.Cells[i].Length);
                    }
                }
            }

            // Borders if they fit, plain columns if not.
            int[] narrowed = (int[])widths.Clone();
            bool boxed = Narrow(narrowed, columns);
            if (boxed)
            {
                widths = narrowed;
            }

            string line = boxed ? "+" : "";
            foreach (int width in widths)
            {
                line += boxed ? new string('-', width + 2) + "+" : new string('-', width) + "  ";
            }
            line = line.TrimEnd() + "\n";

            if (boxed)
            {
                text.Append(line);
            }
            DrawRow(text, headers, new string[headers.Length], widths, boxed);
            text.Append(line);
            foreach (Row row in rows)
            {
                if (row == Row.Line)
                {
                    text.Append(line);
                }
                else
                {
                    DrawRow(text, row.Cells, row.Colors, widths, boxed);
                }
            }
            if (boxed)
            {
                text.Append(line);
            }
        }

        /// <summary>Takes from the widest column until everything fits with borders. False if it never does.</summary>
        private static bool Narrow(int[] widths, int columns)
        {
            int total = 1;
            foreach (int width in widths)
            {
                total += width + 3;
            }

            for (; total > columns; total--)
            {
                int widest = 0;
                for (int i = 1; i < widths.Length; i++)
                {
                    if (widths[i] > widths[widest])
                    {
                        widest = i;
                    }
                }
                if (widths[widest] <= NarrowestColumn)
                {
                    return false;
                }
                widths[widest]--;
            }
            return true;
        }

        private static void DrawRow(StringBuilder text, string[] cells, string[] colors, int[] widths, bool boxed)
        {
            List<string>[] wrapped = new List<string>[cells.Length];
            int height = 1;
            for (int i = 0; i < cells.Length; i++)
            {
                wrapped[i] = Wrap(cells[i], widths[i]);
                height = Math.Max(height, wrapped[i].Count);
            }

            for (int y = 0; y < height; y++)
            {
                for (int i = 0; i < cells.Length; i++)
                {
                    string part = y < wrapped[i].Count ? wrapped[i][y] : "";
                    text.Append(boxed ? "| " : "");
                    text.Append(part.Length == 0 ? "" : Theme.Paint(part, colors[i]));
                    text.Append(' ', widths[i] - part.Length + (boxed ? 1 : 2));
                }
                text.Append(boxed ? "|\n" : "\n");
            }
        }

        private static List<string> Wrap(string text, int width)
        {
            List<string> lines = new List<string>();
            while (text.Length > width)
            {
                int end = text.LastIndexOf(' ', width);
                if (end <= 0)
                {
                    end = width; // One long word.
                }
                lines.Add(text.Substring(0, end).TrimEnd());
                text = text.Substring(end).TrimStart();
            }
            lines.Add(text);
            return lines;
        }

        internal static string Clip(string text, int length)
        {
            return text.Length <= length ? text : text.Substring(0, length - 1) + ".";
        }
    }
}
