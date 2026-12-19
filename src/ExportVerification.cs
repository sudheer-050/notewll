using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Notewll
{
    static class ExportVerification
    {
        // --export-formats-smoke <dir>: one meeting written in every export format, with a redaction applied.
        internal static void Run(string root)
        {
            Directory.CreateDirectory(root);
            var store = new NoteStore(Path.Combine(root, "notes"));
            var note = store.Create("Weekly sync", "Both", "Sudheer"); note.Kind = "Meeting"; note.DurationSeconds = 95;
            note.Participants.Add("Dana"); note.WrittenNotes = "Follow up on the budget.";
            note.Segments.Add(new NoteSegment { Source = "Microphone", StartFrame = 0, Frames = 16000 * 4, Text = "Hello, the code is 4471.", RawText = "Hello, the code is 4471.", Complete = true });
            note.Segments.Add(new NoteSegment { Source = "Computer", StartFrame = 16000 * 5, Frames = 16000 * 3, Text = "Thanks, \"see\" you Monday.", RawText = "Thanks, \"see\" you Monday.", Complete = true });
            var record = NoteExport.Redact(NoteExport.Scope(note, 2, true), new[] { "4471" });
            foreach (var format in NoteExport.Formats)
            {
                string path = Path.Combine(root, "export" + format[1]);
                NoteExport.Save(record, path, NoteExport.FromPreview(format[1]) ? NoteExport.PreviewText(record) : null);
                var bytes = File.ReadAllBytes(path); if (bytes.Length < 40) throw new Exception(format[0] + " export is empty.");
                string text = format[1] == ".xlsx" || format[1] == ".docx" ? ZipText(path) : format[1] == ".pdf" ? "" : File.ReadAllText(path);
                if (format[1] != ".pdf" && text.Contains("4471")) throw new Exception(format[0] + " kept redacted text.");
                if (format[1] != ".pdf" && !text.Contains("Monday")) throw new Exception(format[0] + " lost the conversation.");
            }
            var json = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(File.ReadAllText(Path.Combine(root, "export.json"))) as System.Collections.Generic.Dictionary<string, object>;
            var lines = (object[])json["conversation"];
            if (lines.Length != 2 || (string)((System.Collections.Generic.Dictionary<string, object>)lines[1])["text"] != "Thanks, \"see\" you Monday.") throw new Exception("JSON conversation is wrong.");
            var srt = File.ReadAllText(Path.Combine(root, "export.srt"));
            if (!srt.Contains("00:00:05,000 --> 00:00:08,000")) throw new Exception("Subtitle timing is wrong.");
            if (!File.ReadAllText(Path.Combine(root, "export.csv")).Contains("00:00:05")) throw new Exception("CSV timing missing.");
            Console.Write("export-formats-ok|" + String.Join("|", NoteExport.FormatNames) + "|redacted|json-parses|srt-timing");
        }
        static string ZipText(string path)
        {
            using (var zip = ZipFile.OpenRead(path)) return String.Concat(zip.Entries.Where(e => e.FullName.EndsWith(".xml")).Select(e => { using (var r = new StreamReader(e.Open())) return r.ReadToEnd(); }));
        }
    }
}
