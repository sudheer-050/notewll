using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace Notewll
{
    static class NoteExport
    {
        // Formats the person can choose when exporting a note or conversation: label, extension, file-dialog filter.
        internal static readonly string[][] Formats = {
            new[] { "PDF", ".pdf", "PDF document|*.pdf" },
            new[] { "Word", ".docx", "Word document|*.docx" },
            new[] { "Excel", ".xlsx", "Excel workbook|*.xlsx" },
            new[] { "CSV", ".csv", "CSV (comma separated)|*.csv" },
            new[] { "JSON", ".json", "JSON data|*.json" },
            new[] { "Markdown", ".md", "Markdown|*.md" },
            new[] { "Text", ".txt", "Plain text|*.txt" },
            new[] { "HTML", ".html", "Web page|*.html" },
            new[] { "Subtitles (SRT)", ".srt", "SubRip subtitles|*.srt" },
        };
        internal static string[] FormatNames { get { return Formats.Select(f => f[0]).ToArray(); } }
        // Formats written from the approved preview text, so redactions apply exactly as shown.
        internal static bool FromPreview(string extension) { return extension == ".pdf" || extension == ".docx" || extension == ".txt"; }
        // Apply preview redactions to every text field of a copy, for the structured formats.
        internal static NoteDocument Redact(NoteDocument note, IEnumerable<string> redactions)
        {
            var list = redactions.Where(r => !String.IsNullOrEmpty(r)).OrderByDescending(r => r.Length).ToList();
            if (list.Count == 0) return note;
            Func<string, string> clean = text => { if (String.IsNullOrEmpty(text)) return text; foreach (var r in list) text = text.Replace(r, "[REDACTED]"); return text; };
            note.Title = clean(note.Title); note.UserName = clean(note.UserName); note.WrittenNotes = clean(note.WrittenNotes); note.Summary = clean(note.Summary);
            note.Participants = note.Participants.Select(clean).ToList();
            foreach (var s in note.Segments) { s.Text = clean(s.Text); s.RawText = clean(s.RawText); s.SpeakerLabel = clean(s.SpeakerLabel); s.Introduction = clean(s.Introduction); }
            if (note.Meeting != null) { note.Meeting.Name = clean(note.Meeting.Name); note.Meeting.WindowTitle = clean(note.Meeting.WindowTitle); note.Meeting.Organizer = clean(note.Meeting.Organizer); if (note.Meeting.Invitees != null) note.Meeting.Invitees = note.Meeting.Invitees.Select(clean).ToList(); }
            return note;
        }
        sealed class Line { public double Start, End; public string Speaker, Source, Text; }
        static List<Line> Lines(NoteDocument note)
        {
            return note.Segments.Where(s => s.Complete && String.IsNullOrEmpty(s.Error) && !String.IsNullOrWhiteSpace(s.RawText ?? s.Text)).OrderBy(s => s.StartFrame).ThenBy(s => s.Source)
                .Select(s => { double start = (s.TranscriptStartFrame ?? s.StartFrame) / 16000.0; return new Line { Start = start, End = Math.Max(start + .5, (s.StartFrame + s.Frames) / 16000.0), Speaker = NoteStore.Speaker(note, s), Source = s.Source, Text = (s.RawText ?? s.Text).Trim() }; }).ToList();
        }
        static string Clock(double seconds) { return TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss"); }
        static string Html(string text) { return System.Net.WebUtility.HtmlEncode(text ?? ""); }
        static void Json(NoteDocument note, string path)
        {
            var record = new Dictionary<string, object> {
                { "title", note.Title }, { "createdUtc", note.CreatedUtc }, { "kind", ActivityHistory.Kind(note) }, { "audioSource", note.Mode },
                { "durationSeconds", Math.Round(note.DurationSeconds, 1) }, { "name", note.UserName }, { "participants", note.Participants },
                { "personalNotes", note.WrittenNotes ?? "" }, { "localReview", note.Summary ?? "" },
                { "conversation", Lines(note).Select(l => new Dictionary<string, object> { { "start", Clock(l.Start) }, { "startSeconds", Math.Round(l.Start, 2) }, { "endSeconds", Math.Round(l.End, 2) }, { "speaker", l.Speaker }, { "source", l.Source }, { "text", l.Text } }).ToList() }
            };
            if (note.Meeting != null) record["meeting"] = new Dictionary<string, object> { { "app", note.Meeting.App }, { "name", note.Meeting.Name }, { "organizer", note.Meeting.Organizer }, { "invitees", note.Meeting.Invitees ?? new List<string>() }, { "link", note.Meeting.Link } };
            File.WriteAllText(path, Pretty(new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.Serialize(record)), new UTF8Encoding(false));
        }
        // Indent compact JSON for people reading the file; strings are copied untouched.
        internal static string Pretty(string json)
        {
            var output = new StringBuilder(); int depth = 0; bool quoted = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (quoted) { output.Append(c); if (c == '\\') output.Append(json[++i]); else if (c == '"') quoted = false; continue; }
                if (c == '"') { quoted = true; output.Append(c); }
                else if (c == '{' || c == '[') { output.Append(c).Append('\n').Append(' ', ++depth * 2); }
                else if (c == '}' || c == ']') { output.Append('\n').Append(' ', --depth * 2).Append(c); }
                else if (c == ',') { output.Append(c).Append('\n').Append(' ', depth * 2); }
                else if (c == ':') output.Append(": ");
                else output.Append(c);
            }
            return output.Append('\n').ToString();
        }
        static void Markdown(NoteDocument note, string path)
        {
            var md = new StringBuilder("# ").Append(note.Title).Append("\n\n");
            DateTime created; if (DateTime.TryParse(note.CreatedUtc, out created)) md.Append(created.ToLocalTime().ToString("MMM d, yyyy - h:mm tt")).Append(" | ").Append(note.Mode).Append("\n\n");
            if (note.Participants.Count > 0) md.Append("**Participants:** ").Append(String.Join(", ", note.Participants)).Append("\n\n");
            if (!String.IsNullOrWhiteSpace(note.WrittenNotes)) md.Append("## Personal notes\n\n").Append(note.WrittenNotes.Trim()).Append("\n\n");
            var lines = Lines(note);
            if (lines.Count > 0) { md.Append("## Conversation\n\n"); foreach (var l in lines) md.Append("**[").Append(Clock(l.Start)).Append("] ").Append(l.Speaker).Append(":** ").Append(l.Text).Append("\n\n"); }
            if (!String.IsNullOrWhiteSpace(note.Summary)) md.Append("## Local review (source excerpts)\n\n").Append(note.Summary.Trim()).Append("\n");
            File.WriteAllText(path, md.ToString().Replace("\n", "\r\n"), new UTF8Encoding(false));
        }
        static void WebPage(NoteDocument note, string path)
        {
            var html = new StringBuilder("<!DOCTYPE html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><title>").Append(Html(note.Title)).Append("</title><style>body{font-family:Segoe UI,Arial,sans-serif;max-width:860px;margin:32px auto;padding:0 16px;color:#1f2430;line-height:1.5}td{vertical-align:top;padding:6px 10px;border-bottom:1px solid #e3e6ec}td.t{color:#667;white-space:nowrap}td.s{font-weight:600;white-space:nowrap}</style></head><body>");
            html.Append("<h1>").Append(Html(note.Title)).Append("</h1>");
            DateTime created; if (DateTime.TryParse(note.CreatedUtc, out created)) html.Append("<p>").Append(Html(created.ToLocalTime().ToString("MMM d, yyyy - h:mm tt"))).Append(" | ").Append(Html(note.Mode)).Append("</p>");
            if (note.Participants.Count > 0) html.Append("<p><b>Participants:</b> ").Append(Html(String.Join(", ", note.Participants))).Append("</p>");
            if (!String.IsNullOrWhiteSpace(note.WrittenNotes)) html.Append("<h2>Personal notes</h2><p>").Append(Html(note.WrittenNotes.Trim()).Replace("\n", "<br>")).Append("</p>");
            var lines = Lines(note);
            if (lines.Count > 0) { html.Append("<h2>Conversation</h2><table>"); foreach (var l in lines) html.Append("<tr><td class=\"t\">").Append(Clock(l.Start)).Append("</td><td class=\"s\">").Append(Html(l.Speaker)).Append("</td><td>").Append(Html(l.Text)).Append("</td></tr>"); html.Append("</table>"); }
            if (!String.IsNullOrWhiteSpace(note.Summary)) html.Append("<h2>Local review (source excerpts)</h2><p>").Append(Html(note.Summary.Trim()).Replace("\n", "<br>")).Append("</p>");
            File.WriteAllText(path, html.Append("</body></html>\n").ToString(), new UTF8Encoding(false));
        }
        static void Subtitles(NoteDocument note, string path)
        {
            Func<double, string> stamp = s => TimeSpan.FromSeconds(s).ToString(@"hh\:mm\:ss\,fff");
            var srt = new StringBuilder(); int n = 0;
            foreach (var l in Lines(note)) srt.Append(++n).Append("\r\n").Append(stamp(l.Start)).Append(" --> ").Append(stamp(l.End)).Append("\r\n").Append(String.IsNullOrWhiteSpace(l.Speaker) ? "" : l.Speaker + ": ").Append(l.Text).Append("\r\n\r\n");
            if (n == 0) throw new InvalidDataException("Subtitles need a spoken conversation. Choose Conversation only or Full record.");
            File.WriteAllText(path, srt.ToString(), new UTF8Encoding(false));
        }
        internal static NoteDocument Scope(NoteDocument note, int scope, bool names)
        {
            if (scope < 0 || scope > 2) throw new InvalidDataException("Choose an export scope.");
            NoteDocument copy; lock (note) { var json = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }; copy = json.Deserialize<NoteDocument>(json.Serialize(note)); }
            if (scope == 0) { copy.WrittenNotes = ""; copy.Summary = ""; }
            if (scope == 1) { copy.Segments.Clear(); copy.Summary = ""; }
            if (!names) { copy.UserName = ""; copy.Participants.Clear(); foreach (var segment in copy.Segments) { segment.Introduction = ""; segment.SpeakerLabel = ""; segment.VoiceId = null; segment.VoiceEmbedding = null; } }
            if (!names && !String.IsNullOrWhiteSpace(copy.Summary)) copy.Summary = NotesSummary.Generate(copy);
            return copy;
        }
        static string Xml(string text) { return SecurityElement.Escape(text ?? ""); }
        internal static string PreviewText(NoteDocument note)
        {
            DateTime created;
            string date = DateTime.TryParse(note.CreatedUtc, out created) ? created.ToLocalTime().ToString("MMM d, yyyy - h:mm tt") : note.CreatedUtc;
            return note.Title + "\n\n" + date + " | " + note.Mode + "\n\n" +
                (String.IsNullOrWhiteSpace(note.UserName) ? "" : "Name: " + note.UserName + "\n\n") +
                (note.Participants.Count == 0 ? "" : "Participants: " + String.Join(", ", note.Participants) + "\n\n") +
                (String.IsNullOrWhiteSpace(note.WrittenNotes) ? "" : "Personal notes\n\n" + note.WrittenNotes + "\n\n") + (String.IsNullOrWhiteSpace(NoteStore.Transcript(note)) ? "" : "Conversation\n\n" + NoteStore.Transcript(note)) + (String.IsNullOrWhiteSpace(note.Summary) ? "" : "\n\nLocal review (source excerpts)\n\n" + note.Summary);
        }
        static void Part(ZipArchive zip, string name, string xml)
        {
            using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(xml);
        }
        static string[][] Rows(NoteDocument note)
        {
            var rows = new List<string[]> {
                new[] { "Title", note.Title }, new[] { "Created UTC", note.CreatedUtc },
                new[] { "Name", note.UserName }, new[] { "Participants", String.Join(", ", note.Participants) },
                new[] { "Personal notes", note.WrittenNotes }, new[] { "Time", "Source", "Conversation (read-only in app)" }
            };
            if (!String.IsNullOrWhiteSpace(note.Summary)) rows.Insert(5, new[] { "Local review (source excerpts)", note.Summary });
            foreach (var segment in note.Segments.Where(s => s.Complete && String.IsNullOrEmpty(s.Error) && !String.IsNullOrWhiteSpace(s.RawText ?? s.Text)).OrderBy(s => s.StartFrame).ThenBy(s => s.Source))
                rows.Add(new[] { TimeSpan.FromSeconds((segment.TranscriptStartFrame ?? segment.StartFrame) / 16000.0).ToString(@"hh\:mm\:ss"), NoteStore.Speaker(note, segment), segment.RawText ?? segment.Text });
            return rows.ToArray();
        }
        public static void SavePreview(string approvedText, string path)
        {
            string full = Path.GetFullPath(path), temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { NotesPdf.Save(approvedText, temp); if (File.Exists(full)) File.Replace(temp, full, null); else File.Move(temp, full); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static void Save(NoteDocument note, string path, string approvedText = null)
        {
            string full = Path.GetFullPath(path); string temporary = Path.Combine(Path.GetDirectoryName(full), ".export-" + Guid.NewGuid().ToString("N") + Path.GetExtension(full));
            try { Write(note, temporary, approvedText); if (File.Exists(full)) File.Replace(temporary, full, null, true); else File.Move(temporary, full); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        static void Write(NoteDocument note, string path, string approvedText)
        {
            lock (note)
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension == ".csv")
                {
                    Func<string, string> cell = value => { value = value ?? ""; if (value.Length > 0 && "=+-@\t\r\n".Contains(value.TrimStart().FirstOrDefault())) value = "'" + value; return "\"" + value.Replace("\"", "\"\"") + "\""; };
                    File.WriteAllText(path, String.Join("\r\n", Rows(note).Select(row => String.Join(",", row.Select(cell)))), new UTF8Encoding(true));
                }
                else if (extension == ".xlsx") Excel(note, path);
                else if (extension == ".docx") Word(note, path, approvedText);
                else if (extension == ".pdf") NotesPdf.Save(approvedText ?? PreviewText(note), path);
                else if (extension == ".txt") File.WriteAllText(path, (approvedText ?? PreviewText(note)).Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
                else if (extension == ".json") Json(note, path);
                else if (extension == ".md") Markdown(note, path);
                else if (extension == ".html" || extension == ".htm") WebPage(note, path);
                else if (extension == ".srt") Subtitles(note, path);
                else throw new InvalidDataException("Choose PDF, Word, Excel, CSV, JSON, Markdown, Text, HTML or Subtitles.");
            }
        }
        static void Excel(NoteDocument note, string path)
        {
            using (var file = File.Create(path)) using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Part(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/></Types>");
                Part(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                Part(zip, "xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Conversation\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Part(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                Part(zip, "xl/styles.xml", "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><fonts count=\"1\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs><cellXfs count=\"1\"><xf applyAlignment=\"1\"><alignment wrapText=\"1\" vertical=\"top\"/></xf></cellXfs></styleSheet>");
                var xml = new StringBuilder("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><cols><col min=\"1\" max=\"1\" width=\"25\" customWidth=\"1\"/><col min=\"2\" max=\"2\" width=\"32\" customWidth=\"1\"/><col min=\"3\" max=\"3\" width=\"100\" customWidth=\"1\"/></cols><sheetData>");
                int index = 0;
                foreach (var row in Rows(note))
                {
                    xml.Append("<row r=\"").Append(++index).Append("\">");
                    for (int col = 0; col < row.Length; col++) xml.Append("<c r=\"").Append((char)('A' + col)).Append(index).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(Xml(row[col])).Append("</t></is></c>");
                    xml.Append("</row>");
                }
                xml.Append("</sheetData><sheetProtection sheet=\"1\" objects=\"1\" scenarios=\"1\"/></worksheet>");
                Part(zip, "xl/worksheets/sheet1.xml", xml.ToString());
            }
        }
        static void Word(NoteDocument note, string path, string approvedText = null)
        {
            using (var file = File.Create(path)) using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Part(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/><Override PartName=\"/word/settings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml\"/></Types>");
                Part(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/></Relationships>");
                Part(zip, "word/_rels/document.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings\" Target=\"settings.xml\"/></Relationships>");
                Part(zip, "word/settings.xml", "<w:settings xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:documentProtection w:edit=\"readOnly\" w:enforcement=\"1\"/></w:settings>");
                var xml = new StringBuilder("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>");
                foreach (string line in (approvedText ?? PreviewText(note)).Replace("\r", "").Split('\n')) xml.Append("<w:p><w:r><w:rPr><w:rFonts w:ascii=\"Calibri\" w:hAnsi=\"Calibri\"/><w:sz w:val=\"22\"/></w:rPr><w:t xml:space=\"preserve\">").Append(Xml(line)).Append("</w:t></w:r></w:p>");
                xml.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\"/></w:sectPr></w:body></w:document>");
                Part(zip, "word/document.xml", xml.ToString());
            }
        }
    }
}
