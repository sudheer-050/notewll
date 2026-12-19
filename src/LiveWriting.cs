using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Notewll
{
    // One change in place: move the caret Left, Backspace Remove characters, then type Insert.
    sealed class LiveStep
    {
        public int Left, Remove;
        public int LeftKeys, RemoveKeys;
        public string Insert = "";
    }
    // How to turn the text already typed into the new text. Steps edit only the words that changed (rightmost
    // first) and Right returns the caret to the end, so text that is already right is never erased and retyped.
    // Without steps it is a plain Backspace Remove + type Append at the caret.
    sealed class LiveEdit
    {
        public int Remove;
        public string Append = "";
        public List<LiveStep> Steps;
        public int Right;
        public int RightKeys;
        public int Erased { get { return Steps == null ? Remove : Steps.Sum(s => s.Remove); } }

        static readonly Regex Token = new Regex(@"\s+|[^\s]+");
        public static LiveEdit Between(string previous, string next)
        {
            previous = previous ?? ""; next = next ?? "";
            var edit = new LiveEdit { Steps = new List<LiveStep>() };
            if (previous == next) return edit;
            var changes = new List<Tuple<int, int, string>>(); // start/end in previous, replacement
            FindChanges(previous, Tokens(previous), Tokens(next), 0, true, changes);
            int caret = previous.Length;
            string lastInsert = "";
            for (int c = changes.Count - 1; c >= 0; c--)
            {
                var change = changes[c];
                edit.Steps.Add(new LiveStep
                {
                    Left = caret - change.Item2 + lastInsert.Length,
                    Remove = change.Item2 - change.Item1,
                    LeftKeys = KeyCount(previous, change.Item2, caret) + KeyCount(lastInsert, 0, lastInsert.Length),
                    RemoveKeys = KeyCount(previous, change.Item1, change.Item2),
                    Insert = change.Item3
                });
                // The first character of the replacement is still at the original offset.
                caret = change.Item1;
                lastInsert = change.Item3;
            }
            var first = changes[0];
            int finalCaret = first.Item1 + first.Item3.Length;
            edit.Right = next.Length - finalCaret;
            edit.RightKeys = KeyCount(next, finalCaret, next.Length);
            return edit;
        }

        static void FindChanges(string previous, List<string> a, List<string> b, int offset,
            bool words, List<Tuple<int, int, string>> changes)
        {
            // Words both texts share at the start and end need no work.
            int head = 0; while (head < a.Count && head < b.Count && a[head] == b[head]) head++;
            int tail = 0; while (tail < a.Count - head && tail < b.Count - head && a[a.Count - 1 - tail] == b[b.Count - 1 - tail]) tail++;
            // Longest common run of words in the middle; everything else is a change.
            int n = a.Count - head - tail, m = b.Count - head - tail;
            var keep = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    keep[i, j] = a[head + i] == b[head + j] ? keep[i + 1, j + 1] + 1 : Math.Max(keep[i + 1, j], keep[i, j + 1]);
            int pos = a.Take(head).Sum(t => t.Length), x = 0, y = 0;
            while (x < n || y < m)
            {
                if (x < n && y < m && a[head + x] == b[head + y]) { pos += a[head + x].Length; x++; y++; continue; }
                int start = pos; var insert = new System.Text.StringBuilder();
                while ((x < n || y < m) && !(x < n && y < m && a[head + x] == b[head + y]))
                {
                    if (y < m && (x >= n || keep[x, y + 1] >= keep[x + 1, y])) { insert.Append(b[head + y]); y++; }
                    else { pos += a[head + x].Length; x++; }
                }
                string removed = previous.Substring(start, pos - start), added = insert.ToString();
                // After aligning whole words, keep matching letters inside each small change.
                if (words && Math.Max(removed.Length, added.Length) <= 512)
                    FindChanges(removed, TextElements(removed), TextElements(added), offset + start, false, changes);
                else
                    changes.Add(Tuple.Create(offset + start, offset + pos, added));
            }
        }

        static List<string> Tokens(string text) { return Token.Matches(text).Cast<Match>().Select(t => t.Value).ToList(); }
        static List<string> TextElements(string text)
        {
            var elements = new List<string>();
            for (int i = 0; i < text.Length;)
            {
                string element = text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n'
                    ? "\r\n" : System.Globalization.StringInfo.GetNextTextElement(text, i);
                elements.Add(element);
                i += element.Length;
            }
            return elements;
        }
        static int KeyCount(string text, int start, int end)
        {
            return start == end ? 0 : TextElements(text.Substring(start, end - start)).Count;
        }
        // What the target shows after the edit, starting from previous with the caret at its end.
        public string ApplyTo(string previous)
        {
            var text = new System.Text.StringBuilder(previous ?? ""); int caret = text.Length;
            if (Steps == null) { text.Remove(text.Length - Remove, Remove); return text.Append(Append).ToString(); }
            foreach (var step in Steps)
            {
                caret -= step.Left; text.Remove(caret - step.Remove, step.Remove); caret -= step.Remove;
                text.Insert(caret, step.Insert); caret += step.Insert.Length;
            }
            if (caret + Right != text.Length) throw new InvalidOperationException("Live edit does not end at the end of the text.");
            return text.ToString();
        }
    }
    static class PastePolicy
    {
        public static string Resolve(string mode, string windowClass)
        {
            if (mode != "Auto") return mode;
            if ((windowClass ?? "").IndexOf("CASCADIA", StringComparison.OrdinalIgnoreCase) >= 0) return "CtrlShiftV";
            if (windowClass == "ConsoleWindowClass" || windowClass == "mintty" || windowClass == "PuTTY") return "ShiftInsert";
            return "CtrlV";
        }
    }
}
