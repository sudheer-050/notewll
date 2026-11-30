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
        public int Erased { get { return Steps == null ? Remove : Steps.Sum(s => s.Remove); } }

        static readonly Regex Token = new Regex(@"\s+|[^\s]+");
        public static LiveEdit Between(string previous, string next)
        {
            previous = previous ?? ""; next = next ?? "";
            var edit = new LiveEdit { Steps = new List<LiveStep>() };
            if (previous == next) return edit;
            var a = Tokens(previous); var b = Tokens(next);
            // Words both texts share at the start and end need no work.
            int head = 0; while (head < a.Count && head < b.Count && a[head] == b[head]) head++;
            int tail = 0; while (tail < a.Count - head && tail < b.Count - head && a[a.Count - 1 - tail] == b[b.Count - 1 - tail]) tail++;
            // Longest common run of words in the middle; everything else is a change.
            int n = a.Count - head - tail, m = b.Count - head - tail;
            var keep = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    keep[i, j] = a[head + i] == b[head + j] ? keep[i + 1, j + 1] + 1 : Math.Max(keep[i + 1, j], keep[i, j + 1]);
            var changes = new List<Tuple<int, int, string>>(); // start/end in previous, replacement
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
                // Inside the change keep the letters that stay the same, so "So" -> "So," only types the comma.
                string removed = previous.Substring(start, pos - start), added = insert.ToString(); int same = 0, end = 0;
                while (same < removed.Length && same < added.Length && removed[same] == added[same]) same++;
                while (end < removed.Length - same && end < added.Length - same && removed[removed.Length - 1 - end] == added[added.Length - 1 - end]) end++;
                if (same > 0 && same < removed.Length && Char.IsLowSurrogate(removed[same])) same--; // never split an emoji
                if (end > 0 && Char.IsLowSurrogate(removed[removed.Length - end])) end--;
                changes.Add(Tuple.Create(start + same, pos - end, added.Substring(same, added.Length - same - end)));
            }
            // Arrow keys over line breaks behave differently between apps; there, fall back to retyping from the change.
            int first = changes[0].Item1;
            if (previous.IndexOfAny(new[] { '\r', '\n' }, first) >= 0)
            {
                int shared = 0;
                while (shared < previous.Length && shared < next.Length && previous[shared] == next[shared]) shared++;
                if (shared > 0 && shared < previous.Length && Char.IsLowSurrogate(previous[shared])) shared--;
                return new LiveEdit { Remove = previous.Length - shared, Append = next.Substring(shared) };
            }
            int caret = previous.Length;
            for (int c = changes.Count - 1; c >= 0; c--)
            {
                var change = changes[c];
                edit.Steps.Add(new LiveStep { Left = caret - change.Item2, Remove = change.Item2 - change.Item1, Insert = change.Item3 });
                caret = change.Item1 + change.Item3.Length; // text left of this change is still the original
            }
            edit.Right = next.Length - caret;
            return edit;
        }
        static List<string> Tokens(string text) { return Token.Matches(text).Cast<Match>().Select(t => t.Value).ToList(); }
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
