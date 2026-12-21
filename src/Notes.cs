using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Notewll
{
    sealed class NoteSegment
    {
        public string Source { get; set; }
        public long StartFrame { get; set; }
        public long? TranscriptStartFrame { get; set; }
        public int Frames { get; set; }
        public string Text { get; set; }
        public string RawText { get; set; }
        public string Introduction { get; set; }
        public string SpeakerLabel { get; set; }
        public string VoiceId { get; set; }
        public double[] VoiceEmbedding { get; set; }
        public string Error { get; set; }
        public bool Complete { get; set; }
    }
    // What Notewll could learn about a call: the call app and its window, plus a matching imported calendar invite.
    sealed class MeetingInfo
    {
        public string App { get; set; }
        public string Name { get; set; }
        public string WindowTitle { get; set; }
        public string Code { get; set; }
        public string Link { get; set; }
        public string Organizer { get; set; }
        public List<string> Invitees { get; set; }
        public string ScheduledUtc { get; set; }
        public string CallStartedUtc { get; set; }
        public string CallEndedUtc { get; set; }
        public bool StartedAutomatically { get; set; }
        public MeetingInfo() { Invitees = new List<string>(); }
        [ScriptIgnore]
        public double? CallSeconds
        {
            get
            {
                DateTime a, b;
                if (!DateTime.TryParse(CallStartedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out a) || !DateTime.TryParse(CallEndedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out b)) return null;
                return Math.Max(0, (b - a).TotalSeconds);
            }
        }
        public static string Local(string utc) { DateTime t; return DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t) ? t.ToLocalTime().ToString("ddd, MMM d, yyyy HH:mm:ss") : ""; }
        public static List<string> Speakers(NoteDocument note)
        {
            var placeholders = new[] { "Unassigned speaker", "Microphone", "Computer audio", "Unknown" };
            return note.Segments.Where(s => !String.IsNullOrWhiteSpace(s.SpeakerLabel) && !placeholders.Contains(s.SpeakerLabel.Trim(), StringComparer.OrdinalIgnoreCase)).Select(s => s.SpeakerLabel.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        // Label/value rows shared by the Info dialog and notes.md.
        public static List<KeyValuePair<string, string>> Rows(NoteDocument note)
        {
            var rows = new List<KeyValuePair<string, string>>(); var m = note.Meeting;
            Action<string, string> add = (k, v) => { if (!String.IsNullOrWhiteSpace(v)) rows.Add(new KeyValuePair<string, string>(k, v)); };
            if (m == null) return rows;
            add("Meeting app", m.App); add("Meeting name", m.Name); add("Meeting code", m.Code); add("Meeting link", m.Link);
            add("Organizer", m.Organizer); add("Invited", m.Invitees.Count == 0 ? null : String.Join(", ", m.Invitees));
            add("Scheduled for", Local(m.ScheduledUtc)); add("Call started", Local(m.CallStartedUtc)); add("Call ended", Local(m.CallEndedUtc));
            var seconds = m.CallSeconds; add("Call length", seconds.HasValue ? TimeSpan.FromSeconds(Math.Round(seconds.Value)).ToString(@"h\:mm\:ss") : null);
            var speakers = Speakers(note); add("Speakers heard", speakers.Count == 0 ? null : String.Join(", ", speakers));
            add("Introduced themselves", note.Participants.Count == 0 ? null : String.Join(", ", note.Participants));
            add("Recording", m.StartedAutomatically ? "Started automatically when " + (m.App ?? "the call app") + " opened the microphone" : "Started by you");
            add("Window", m.WindowTitle);
            return rows;
        }
    }
    sealed class NoteDocument
    {
        public MeetingInfo Meeting { get; set; }
        public string Id { get; set; }
        public string Title { get; set; }
        public string CreatedUtc { get; set; }
        public bool AutoTitle { get; set; }
        public bool NameEdited { get; set; }
        public string Mode { get; set; }
        public string Kind { get; set; }
        public string Platform { get; set; }
        public string TargetWindowTitle { get; set; }
        public string UserName { get; set; }
        public string WrittenNotes { get; set; }
        public bool EditableTextInitialized { get; set; }
        public bool VoiceDraft { get; set; }
        public string Summary { get; set; }
        public string Tags { get; set; }
        public string Project { get; set; }
        public List<NoteBookmark> Bookmarks { get; set; }
        public List<NoteTask> Tasks { get; set; }
        public string DeletedUtc { get; set; }
        public string Status { get; set; }
        public string CaptureError { get; set; }
        public double DurationSeconds { get; set; }
        public double? CaptureSeconds { get; set; }
        public double? ProcessingSeconds { get; set; }
        public List<string> Participants { get; set; }
        public List<NoteSegment> Segments { get; set; }
        // Microphone lines that only repeated the call audio (others' voices heard through your speakers).
        // Kept for reference, never shown or exported as yours.
        public List<NoteSegment> Echoes { get; set; }
        public NoteDocument() { Bookmarks = new List<NoteBookmark>(); Tasks = new List<NoteTask>(); Project = ""; Participants = new List<string>(); Segments = new List<NoteSegment>(); Echoes = new List<NoteSegment>(); WrittenNotes = ""; Summary = Tags = ""; UserName = ""; }
    }
    static class Introductions
    {
        static readonly HashSet<string> NotNames = new HashSet<string>(new[] { "a", "an", "the", "not", "here", "going", "doing", "working", "happy", "glad", "ready", "sorry", "sure", "fine", "good", "well", "late", "back", "looking", "trying", "speaking", "calling", "recording", "taking", "thinking", "from", "in", "on", "at", "with", "and", "just", "very", "so", "really", "still", "also", "having", "being", "getting", "waiting", "excited", "tired", "interested", "available", "unable", "responsible", "aware", "done", "new", "only", "about", "using", "afraid", "confused", "concerned", "meeting", "offline", "online", "free", "busy", "okay", "ok" }, StringComparer.OrdinalIgnoreCase);
        public static List<string> Find(string text)
        {
            var names = new List<string>();
            // Deliberately use explicit introductions. This is name extraction, not voice identification.
            foreach (Match match in Regex.Matches(text ?? "", @"(?i)\b(?:my name is|i am|i['\u2019]m)\s+([\p{L}][\p{L}\p{M}'\u2019-]{1,39})\b"))
            {
                string word = match.Groups[1].Value;
                if (NotNames.Contains(word) || word.EndsWith("ing", StringComparison.OrdinalIgnoreCase)) continue;
                string name = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(word.ToLowerInvariant());
                if (!names.Contains(name)) names.Add(name);
            }
            return names;
        }
    }
    static class NoteMetadata
    {
        public static void UpdateTitle(NoteDocument note)
        {
            if (!note.AutoTitle) return;
            string text = String.Join(" ", note.Segments.OrderBy(s => s.StartFrame).Where(s => s.Complete).Select(s => s.RawText ?? s.Text));
            if (String.IsNullOrWhiteSpace(text)) text = note.WrittenNotes ?? "";
            text = Regex.Replace(text, @"(?i)^(?:(?:hi|hello|hey)[,.!]?\s+)?(?:my name is|i am|i['?]m)\s+[\p{L}\p{M}'?-]+[,.!]?\s*", "");
            text = Regex.Replace(text, @"(?i)^(?:um|uh|okay|so|well)[,.!]?\s+", "").Trim();
            var words = Regex.Matches(text, @"[\p{L}\p{N}][\p{L}\p{N}'?-]*").Cast<Match>().Select(m => m.Value).Take(8).ToArray();
            if (words.Length < 3) return;
            string title = String.Join(" ", words); title = Char.ToUpperInvariant(title[0]) + title.Substring(1);
            note.Title = title.Length > 60 ? title.Substring(0, 57).TrimEnd() + "..." : title;
        }
    }
    sealed class NoteStore
    {
        public readonly string Root;
        readonly bool readOnly;
        internal int ListReadCount;
        readonly object gate = new object();
        public NoteStore(string root = null, bool readOnly = false) { Root = Path.GetFullPath(root ?? Path.Combine(Config.DirectoryPath, "Notes")); this.readOnly = readOnly; }
        public string Folder(NoteDocument note)
        {
            Guid id; if (!Guid.TryParseExact(note.Id, "N", out id)) throw new InvalidDataException("Invalid note identifier.");
            return Path.Combine(Root, note.Id);
        }
        public string AudioPath(NoteDocument note, string source)
        {
            if (source != "Microphone" && source != "Computer") throw new InvalidDataException("Invalid audio source.");
            return Path.Combine(Folder(note), source.ToLowerInvariant() + ".wav");
        }
        public NoteDocument Create(string title, string mode, string userName)
        {
            if (mode != "Microphone" && mode != "Computer" && mode != "Both") throw new InvalidDataException("Choose an audio source.");
            var note = new NoteDocument { Id = Guid.NewGuid().ToString("N"), CreatedUtc = DateTime.UtcNow.ToString("o"), AutoTitle = String.IsNullOrWhiteSpace(title), Title = String.IsNullOrWhiteSpace(title) ? (mode == "Microphone" ? "Voice note" : "Meeting") + " \u00b7 " + DateTime.Now.ToString("MMM d, HH:mm") : title.Trim(), Mode = mode, Kind = mode == "Microphone" ? "Note" : "Meeting", UserName = userName ?? "", Status = "Recording" };
            Save(note); return note;
        }
        public void Save(NoteDocument note)
        {
            if (readOnly) throw new InvalidOperationException("This note store is open for read-only profiling.");
            lock (note) lock (gate)
            {
                Validate(note);
                Directory.CreateDirectory(Folder(note));
                string path = Path.Combine(Folder(note), "note.json");
                AtomicWrite(path, new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.Serialize(note));
                AtomicWrite(Path.Combine(Folder(note), "notes.md"), Markdown(note));
                ExportMeetingText(note);
            }
        }
        // Finished meetings also get a copy in Documents\Notewll Meetings, one file per meeting, kept current,
        // in the format chosen in Preferences (plain text unless changed).
        internal static string MeetingCopyFormat = "Text";
        public static string MeetingFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Notewll Meetings"); } }
        void ExportMeetingText(NoteDocument note)
        {
            if (note.Kind != "Meeting" || note.Status == "Recording") return;
            if (!String.Equals(Root, Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LocalDictation", "Notes")), StringComparison.OrdinalIgnoreCase)) return; // test and diagnostic stores stay private
            try
            {
                string folder = MeetingFolder; Directory.CreateDirectory(folder);
                var format = NoteExport.Formats.FirstOrDefault(f => f[0] == MeetingCopyFormat) ?? NoteExport.Formats.First(f => f[0] == "Text");
                string tag = "(" + note.Id.Substring(0, 8) + ")", extension = format[1];
                if (note.DeletedUtc != null) { foreach (var copy in Directory.GetFiles(folder, "*" + tag + ".*")) File.Delete(copy); return; } // deleted or discarded: no copy left behind
                DateTime created; DateTime.TryParse(note.CreatedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out created);
                string name = note.Meeting != null && !String.IsNullOrWhiteSpace(note.Meeting.Name) ? note.Meeting.Name : note.Meeting != null && note.Meeting.App != null ? note.Meeting.App + " meeting" : "Meeting";
                foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, ' ');
                name = Regex.Replace(name, @"\s+", " ").Trim(); if (name.Length > 80) name = name.Substring(0, 80).Trim();
                string path = Path.Combine(folder, created.ToLocalTime().ToString("yyyy-MM-dd HH-mm") + " " + name + " " + tag + extension);
                foreach (var old in Directory.GetFiles(folder, "*" + tag + ".*")) if (!String.Equals(old, path, StringComparison.OrdinalIgnoreCase)) File.Delete(old);
                if (extension != ".txt") { NoteExport.Save(note, path); return; }
                var text = new StringBuilder();
                text.AppendLine(note.Title).AppendLine(new string('=', Math.Min(60, Math.Max(10, note.Title.Length)))).AppendLine();
                foreach (var row in MeetingInfo.Rows(note)) text.AppendLine(row.Key + ": " + row.Value);
                text.AppendLine("Status: " + note.Status).AppendLine();
                if (!String.IsNullOrWhiteSpace(note.WrittenNotes)) text.AppendLine("NOTES").AppendLine("-----").AppendLine(note.WrittenNotes.Trim()).AppendLine();
                text.AppendLine("TRANSCRIPT").AppendLine("----------").AppendLine(Transcript(note).Trim());
                File.WriteAllText(path, text.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(true));
            }
            catch { } // the saved note is the source of truth; the text copy is a convenience
        }
        static void AtomicWrite(string path, string text)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".stage";
            try
            {
                File.WriteAllText(temporary, text, new UTF8Encoding(false)); NotesData.CommitFile(temporary, path);
                // The primary is committed first. A recovery-copy failure cannot invalidate a successful save.
                try { File.WriteAllText(temporary, text, new UTF8Encoding(false)); NotesData.CommitFile(temporary, path + ".tmp"); }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        static NoteDocument ReadSnapshot(string path)
        { var value = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue }.Deserialize<NoteDocument>(File.ReadAllText(path)); Validate(value); return value; }
        public List<NoteDocument> List(bool recover = true)
        {
            System.Threading.Interlocked.Increment(ref ListReadCount);
            recover = recover && !readOnly;
            var notes = new List<NoteDocument>(); if (!Directory.Exists(Root)) return notes;
            foreach (string folder in Directory.GetDirectories(Root).Where(f => { Guid id; return Guid.TryParseExact(Path.GetFileName(f), "N", out id); }))
            {
                string path = Path.Combine(folder, "note.json"); if (!File.Exists(path) && !File.Exists(path + ".tmp")) continue;
                try
                {
                    NoteDocument note;
                    try { note = ReadSnapshot(path); }
                    catch (Exception ex) { if (!(ex is IOException) && !(ex is ArgumentException) && !(ex is InvalidOperationException)) throw; note = ReadSnapshot(path + ".tmp"); }
                    if (note.Id != Path.GetFileName(folder)) throw new InvalidDataException("Note identity does not match its folder.");
                    Validate(note); Folder(note);
                    if (recover && (note.Status == "Recording" || note.Status == "Paused" || note.Status == "Transcribing")) { RecoverAudio(note); note.Status = "Interrupted - audio kept"; Save(note); }
                    notes.Add(note);
                }
                catch (IOException) { }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            return notes.OrderByDescending(n => n.CreatedUtc).ToList();
        }
        public void Delete(NoteDocument note)
        {
            lock (note) lock (gate)
            {
                note.DeletedUtc = DateTime.UtcNow.ToString("o"); Save(note);
                string source = Path.GetFullPath(Folder(note));
                string deleted = Path.Combine(Root, ".deleted");
                Directory.CreateDirectory(deleted);
                string target = Path.Combine(deleted, note.Id + "-" + DateTime.UtcNow.Ticks);
                if (!source.StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid note folder.");
                Directory.Move(source, target);
            }
        }
        internal static void Validate(NoteDocument note)
        {
            Guid id; DateTime created;
            if (note == null || !Guid.TryParseExact(note.Id, "N", out id) || !DateTime.TryParse(note.CreatedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out created) || note.Participants == null || note.Segments == null || note.Segments.Count > 100000 || note.Mode != "Microphone" && note.Mode != "Computer" && note.Mode != "Both" || Double.IsNaN(note.DurationSeconds) || Double.IsInfinity(note.DurationSeconds) || note.DurationSeconds < 0) throw new InvalidDataException("Note metadata is invalid.");
            ConversationTools.Validate(note);
            foreach (var timing in new[] { note.CaptureSeconds, note.ProcessingSeconds }) if (timing.HasValue && (Double.IsNaN(timing.Value) || Double.IsInfinity(timing.Value) || timing.Value < 0)) throw new InvalidDataException("Invalid dictation timing.");
            if (note.Segments.Any(s => s == null || s.StartFrame < 0 || s.Frames < 0 || s.StartFrame > Int64.MaxValue - s.Frames || s.TranscriptStartFrame < 0 || s.Source != "Microphone" && s.Source != "Computer" || s.SpeakerLabel != null && (s.SpeakerLabel.Length > 80 || s.SpeakerLabel.Any(Char.IsControl)))) throw new InvalidDataException("Note audio sections are invalid.");
            if (note.Segments.Any(s => s.VoiceId != null && s.VoiceId.Length > 80 || s.VoiceEmbedding != null && (s.VoiceEmbedding.Length != 256 || s.VoiceEmbedding.Any(v => Double.IsNaN(v) || Double.IsInfinity(v))))) throw new InvalidDataException("Note voice profiles are invalid.");
        }
        public int CleanupDeleted(int days)
        {
            if (readOnly) return 0;
            if (days <= 0) return 0; int count = 0; string root = Path.Combine(Root, ".deleted"); if (!Directory.Exists(root)) return 0;
            foreach (string folder in Directory.GetDirectories(root))
            {
                try { var note = new JavaScriptSerializer().Deserialize<NoteDocument>(File.ReadAllText(Path.Combine(folder, "note.json"))); DateTime deleted; if (DateTime.TryParse(note.DeletedUtc, out deleted) && deleted.ToUniversalTime() < DateTime.UtcNow.AddDays(-days)) { NotesData.DeleteTree(folder, root); count++; } }
                catch (IOException) { }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            return count;
        }
        void RecoverAudio(NoteDocument note)
        {
            foreach (string source in new[] { "Microphone", "Computer" })
            {
                string path = AudioPath(note, source); if (!File.Exists(path)) continue;
                long frames;
                using (var audio = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                using (var writer = new BinaryWriter(audio))
                {
                    if (audio.Length < 44) continue;
                    frames = (audio.Length - 44) / 2;
                    audio.Position = 4; writer.Write((uint)(36 + frames * 2)); audio.Position = 40; writer.Write((uint)(frames * 2));
                }
                long queued = note.Segments.Concat(note.Echoes ?? new List<NoteSegment>()).Where(s => s.Source == source).Select(s => s.StartFrame + s.Frames).DefaultIfEmpty(0).Max();
                while (queued < frames)
                {
                    int count = (int)Math.Min(320000, frames - queued);
                    note.Segments.Add(new NoteSegment { Source = source, StartFrame = queued, Frames = count }); queued += count;
                }
                note.DurationSeconds = Math.Max(note.DurationSeconds, frames / 16000.0);
            }
        }
        public string SavedName
        {
            get { string path = Path.Combine(Root, "name.txt"); lock (gate) return File.Exists(path) ? File.ReadAllText(path).Trim() : ""; }
            set { if (readOnly) throw new InvalidOperationException("This note store is read-only."); lock (gate) { Directory.CreateDirectory(Root); AtomicWrite(Path.Combine(Root, "name.txt"), value ?? ""); } }
        }
        public static string Transcript(NoteDocument note)
        {
            lock (note)
            {
                return MeetingVoices.ReviewIndex(note) + String.Join(Environment.NewLine + Environment.NewLine, note.Segments.Where(s => s.Complete && String.IsNullOrEmpty(s.Error) && !String.IsNullOrWhiteSpace(s.RawText ?? s.Text)).OrderBy(s => s.StartFrame).ThenBy(s => s.Source).Select(s =>
                {
                    string name = Speaker(note, s);
                    if (!String.IsNullOrEmpty(s.Introduction)) name += " (introduction: " + s.Introduction + ")";
                    return "[" + TimeSpan.FromSeconds((s.TranscriptStartFrame ?? s.StartFrame) / 16000.0).ToString(@"hh\:mm\:ss") + "] " + name + Environment.NewLine +
                        (s.RawText ?? s.Text);
                }));
            }
        }
        public static string Speaker(NoteDocument note, NoteSegment segment)
        {
            if (!String.IsNullOrWhiteSpace(segment.VoiceId) && String.IsNullOrWhiteSpace(segment.SpeakerLabel)) return segment.VoiceId;
            return !String.IsNullOrWhiteSpace(segment.SpeakerLabel) ? segment.SpeakerLabel + " [" + segment.Source + "]" : note.Kind == "Conversation" ? "Unassigned speaker" : segment.Source == "Microphone" && !String.IsNullOrWhiteSpace(note.UserName) ? note.UserName : segment.Source == "Computer" ? "Computer audio" : "Microphone";
        }
        public static string Markdown(NoteDocument note)
        {
            var meeting = MeetingInfo.Rows(note);
            return "# " + note.Title + "\n\n" + note.CreatedUtc + " | " + note.Mode + " | " + note.Status + "\n\n" +
                (meeting.Count == 0 ? "" : "## Meeting details\n\n" + String.Join("\n", meeting.Select(r => "- " + r.Key + ": " + r.Value)) + "\n\n") +
                (String.IsNullOrWhiteSpace(note.UserName) ? "" : "Your name: " + note.UserName + "\n\n") +
                (note.Participants.Count == 0 ? "" : "Introductions: " + String.Join(", ", note.Participants) + "\n\n") +
                "## Notes\n\n" + note.WrittenNotes + "\n\n## Transcript\n\n" + Transcript(note) + "\n" + (String.IsNullOrWhiteSpace(note.Summary) ? "" : "\n## Local review (source excerpts)\n\n" + note.Summary + "\n");
        }
    }
    // A seekable timeline: gaps in loopback capture become silence, not compressed meeting time.
    sealed class WaveTrack : IDisposable
    {
        readonly FileStream stream;
        readonly BinaryWriter writer;
        public long Frames { get; private set; }
        public WaveTrack(string path, bool append = false)
        {
            stream = new FileStream(path, append && File.Exists(path) ? FileMode.Open : FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite);
            writer = new BinaryWriter(stream); if (append && stream.Length >= 44) Frames = (stream.Length - 44) / 2; else { writer.Write(MicRecorder.ToWav(new byte[0])); writer.Flush(); }
        }
        public void WriteAt(long startFrame, byte[] pcm)
        {
            int skip = (int)Math.Min(pcm.Length, Math.Max(0, Frames - startFrame) * 2);
            if (skip >= pcm.Length) return;
            if (startFrame > Frames) PadTo(startFrame);
            if ((Frames * 2 + pcm.Length - skip) > UInt32.MaxValue - 44) throw new IOException("Recording reached the WAV size limit. Start a new note.");
            stream.Position = 44 + Frames * 2; writer.Write(pcm, skip, pcm.Length - skip); Frames += (pcm.Length - skip) / 2;
        }
        public void PadTo(long endFrame)
        {
            if (endFrame * 2 > UInt32.MaxValue - 44) throw new IOException("Recording reached the WAV size limit. Start a new note.");
            var zero = new byte[32000]; stream.Position = 44 + Frames * 2;
            while (Frames < endFrame) { int count = (int)Math.Min(zero.Length, (endFrame - Frames) * 2); writer.Write(zero, 0, count); Frames += count / 2; }
        }
        public void Flush()
        {
            stream.Position = 4; writer.Write((uint)(36 + Frames * 2)); stream.Position = 40; writer.Write((uint)(Frames * 2)); writer.Flush();
        }
        public void Dispose() { Flush(); writer.Dispose(); }
        public static byte[] ReadPcm(string path, long start, int frames)
        {
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                long available = Math.Max(0, input.Length - 44 - start * 2); int size = (int)Math.Min(frames * 2L, available);
                var pcm = new byte[size]; input.Position = 44 + start * 2; int offset = 0, n;
                while (offset < size && (n = input.Read(pcm, offset, size - offset)) > 0) offset += n;
                return pcm;
            }
        }
    }
}
