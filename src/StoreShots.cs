using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace Notewll
{
    // --store-shots <dir>: Microsoft Store screenshots of the current version, captured from the real windows
    // with a sample meeting (no personal data). Each image is at least 1366 x 768 as the Store requires.
    static class StoreShots
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static object Field(object target, string name) { return target.GetType().GetField(name, Flags).GetValue(target); }
        static System.Collections.Generic.IEnumerable<Control> All(Control parent) { foreach (Control c in parent.Controls) { yield return c; foreach (var n in All(c)) yield return n; } }
        static Bitmap Capture(Form form)
        {
            for (int i = 0; i < 3; i++) { Application.DoEvents(); foreach (var c in All(form)) if (c.Visible) c.Refresh(); form.Refresh(); }
            var image = new Bitmap(form.Width, form.Height);
            using (var g = Graphics.FromImage(image)) { IntPtr dc = g.GetHdc(); try { Native.PrintWindow(form.Handle, dc, 2); } finally { g.ReleaseHdc(dc); } }
            return image;
        }
        // Window captures carry dark strips from the invisible resize border; drop them.
        static bool Dark(Color c) { return c.R < 40 && c.G < 40 && c.B < 40; }
        static Bitmap Trim(Bitmap image)
        {
            int left = 0, right = image.Width, bottom = image.Height, mid = image.Height / 2, center = image.Width / 2;
            while (left < 20 && Dark(image.GetPixel(left, mid))) left++;
            while (right > image.Width - 20 && Dark(image.GetPixel(right - 1, mid))) right--;
            while (bottom > image.Height - 20 && Dark(image.GetPixel(center, bottom - 1))) bottom--;
            if (left == 0 && right == image.Width && bottom == image.Height) return image;
            var cropped = image.Clone(new Rectangle(left, 0, right - left, bottom), image.PixelFormat); image.Dispose(); return cropped;
        }
        static void Save(Bitmap image, string root, string name) { using (var trimmed = Trim(image)) trimmed.Save(Path.Combine(root, name), System.Drawing.Imaging.ImageFormat.Png); }
        // A dialog shown over its window, the way users see it.
        static Bitmap Over(Bitmap background, Bitmap dialog, bool corner)
        {
            var result = Trim(new Bitmap(background));
            using (var g = Graphics.FromImage(result))
            {
                if (!corner) using (var dim = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillRectangle(dim, 0, 0, result.Width, result.Height);
                double scale = Math.Min(1.0, Math.Min(0.86 * result.Height / dialog.Height, 0.86 * result.Width / dialog.Width));
                int w = (int)(dialog.Width * scale), h = (int)(dialog.Height * scale);
                int x = corner ? result.Width - w - 60 : (result.Width - w) / 2, y = corner ? result.Height - h - 60 : (result.Height - h) / 2;
                using (var shadow = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillRectangle(shadow, x + 8, y + 10, w, h);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; using (var clean = Trim(new Bitmap(dialog))) g.DrawImage(clean, new Rectangle(x, y, w, h));
            }
            return result;
        }

        internal static void Run(string root)
        {
            Directory.CreateDirectory(root); Config.DiagnosticDataRoot(Path.Combine(root, "settings"));
            string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LocalDictation");
            if (!SpeechEngine.Available && File.Exists(Path.Combine(installed, "model-small-en-us", "am", "final.mdl"))) SpeechEngine.DiagnosticRoot(installed);
            Application.EnableVisualStyles();
            var config = new Config { MeetingCopyFormat = "Word", AutoRecordMeetings = true, BallMovement = BallCatalog.Stick };
            foreach (var pair in new[] { new[] { "note will", "Notewll" }, new[] { "dana", "Dana" }, new[] { "cube control", "kubectl" }, new[] { "post gress", "PostgreSQL" }, new[] { "sue deer", "Sudheer" } })
                config.Personalization.Add(new PersonalRule { Kind = "Word", Trigger = pair[0], Replacement = pair[1], CreatedUtc = DateTime.UtcNow.ToString("o"), Origin = "User" });
            var store = new NoteStore(Path.Combine(root, "notes"));
            var note = store.Create("Weekly planning call", "Both", "Sudheer");
            note.Kind = "Meeting"; note.Status = "Saved"; note.DurationSeconds = 1860;
            note.Meeting = new MeetingInfo { App = "Zoom", Name = "Weekly planning call", StartedAutomatically = true, CallStartedUtc = DateTime.UtcNow.AddMinutes(-40).ToString("o"), CallEndedUtc = DateTime.UtcNow.AddMinutes(-9).ToString("o") };
            note.Participants.Add("Dana"); note.Participants.Add("Alex");
            note.WrittenNotes = "Budget: ask the vendor for a revised estimate.\nLaunch moved to the second week of January - email marketing.";
            var lines = new[] {
                new { S = "Computer", Who = "Dana", T = 2, L = "Good morning everyone, thanks for joining the weekly planning call." },
                new { S = "Microphone", Who = "", T = 7, L = "Morning. I have the budget numbers ready if you want to start there." },
                new { S = "Computer", Who = "Dana", T = 13, L = "Sure, go ahead." },
                new { S = "Microphone", Who = "", T = 16, L = "We spent about 80% of the quarterly budget, mostly on cloud hosting and contractors." },
                new { S = "Computer", Who = "Alex", T = 24, L = "That is higher than I expected. Can we cut the contractor hours next month?" },
                new { S = "Microphone", Who = "", T = 31, L = "Yes. I will talk to the vendor on Thursday and send you a revised estimate." },
                new { S = "Computer", Who = "Dana", T = 39, L = "Great. Next item is the product launch, which moved to the second week of January." },
                new { S = "Computer", Who = "Alex", T = 46, L = "Does marketing know about the new date?" },
                new { S = "Microphone", Who = "", T = 50, L = "Not yet. I will email them after this call." },
                new { S = "Computer", Who = "Dana", T = 55, L = "Thanks everyone, see you next week." },
            };
            foreach (var l in lines)
                note.Segments.Add(new NoteSegment { Source = l.S, StartFrame = l.T * 16000L, Frames = 4 * 16000, Text = l.L, RawText = l.L, Complete = true, SpeakerLabel = l.Who, VoiceId = l.Who == "" ? "" : (l.Who == "Dana" ? "Speaker 1" : "Speaker 2") });
            foreach (var source in new[] { "Microphone", "Computer" }) using (var track = new WaveTrack(store.AudioPath(note, source))) track.WriteAt(0, new byte[16000 * 2 * 60]);
            store.Save(note);
            var voice = store.Create("Ideas for the onboarding guide", "Microphone", "Sudheer"); voice.Kind = "Note"; voice.Status = "Saved"; voice.DurationSeconds = 95;
            voice.Segments.Add(new NoteSegment { Source = "Microphone", Frames = 16000 * 6, Text = "Start with a two minute tour, then let people try dictation in the editor.", RawText = "Start with a two minute tour, then let people try dictation in the editor.", Complete = true });
            store.Save(voice);
            var said = new[] { "Draft the release notes for the January launch.", "Thanks for the update, I will review the budget numbers today.", "Can we move the design review to Thursday afternoon?", "Summarize the customer feedback from this week in three bullet points.", "Please send the revised estimate to Dana and Alex.", "Add a reminder to email marketing about the new launch date." };
            for (int day = 0; day < 6; day++) for (int i = 0; i < 4 + day % 3; i++) { var text = said[(day + i) % said.Length]; ActivityHistory.Record(store, text.ToLowerInvariant().TrimEnd('.', '?'), text, "outlook", DateTime.UtcNow.AddDays(-day).AddMinutes(-30 * i), "Mail - Outlook"); }

            using (var hub = new SettingsForm(config, "", "", store))
            {
                hub.Show(); hub.Size = new Size(1600, 940); hub.StartPosition = FormStartPosition.Manual; hub.Location = new Point(0, 0);
                hub.UpdateTranscript("lets meet on friday", "Let's meet on Friday.");
                hub.ShowPage("Home"); Save(Capture(hub), root, "01-home.png");

                hub.ShowPage("Notes"); hub.Notes.SelectNote(note.Id); Application.DoEvents();
                ((AppTabs)Field(hub.Notes, "tabs")).SelectedIndex = 1; Application.DoEvents();
                var conversation = Capture(hub); Save(new Bitmap(conversation), root, "02-meeting-speakers.png");

                // Export dialog with the format list.
                Bitmap exportShot = null;
                using (var timer = new Timer { Interval = 300 })
                {
                    timer.Tick += (s, e) =>
                    {
                        var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f != hub && f.Visible); if (dialog == null) return; timer.Stop();
                        var format = All(dialog).OfType<ComboBox>().First(c => c.AccessibleName == "Export format");
                        format.SelectedIndex = Array.IndexOf(NoteExport.FormatNames, "Excel");
                        var names = All(dialog).OfType<CheckBox>().FirstOrDefault(c => c.Text.StartsWith("Include participant")); if (names != null) names.Checked = true;
                        exportShot = Capture(dialog); dialog.Close();
                    };
                    timer.Start(); hub.Notes.GetType().GetMethod("ShowExportDialog", Flags).Invoke(hub.Notes, null); timer.Stop();
                }
                if (exportShot == null) throw new Exception("Export dialog did not open.");
                Save(Over(conversation, exportShot, false), root, "03-export-formats.png"); exportShot.Dispose();

                using (var prompt = DictationApp.BuildMeetingPrompt(note, "Zoom meeting", () => { }))
                {
                    prompt.Show(); for (int i = 0; i < 15; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(40); } var popup = Capture(prompt); prompt.Close();
                    Save(Over(conversation, popup, true), root, "04-meeting-save-or-discard.png"); popup.Dispose();
                }
                conversation.Dispose();

                hub.ShowPage("Preferences"); hub.SelectSettingsCategory("Notes"); Application.DoEvents();
                var copy = All(hub).OfType<ComboBox>().First(c => c.AccessibleName != null && c.AccessibleName.StartsWith("Format of the meeting copy"));
                var scroll = copy.Parent as ScrollableControl; if (scroll != null) scroll.ScrollControlIntoView(copy);
                Save(Capture(hub), root, "05-preferences-meetings.png");

                hub.SelectSettingsCategory("Ball"); Save(Capture(hub), root, "06-ball.png");
                hub.ShowPage("Style"); Save(Capture(hub), root, "07-style.png");
                hub.ShowPage("Dictionary"); Save(Capture(hub), root, "08-dictionary.png");
                hub.ShowPage("Notes"); hub.Notes.ShowLibrary(); Save(Capture(hub), root, "09-history.png");
                hub.CloseToTray = false;
            }
            foreach (var file in Directory.GetFiles(root, "*.png")) using (var image = Image.FromFile(file)) if (image.Width < 1366 || image.Height < 768) throw new Exception(Path.GetFileName(file) + " is smaller than 1366x768.");
            Console.Write("store-shots-ok|" + Directory.GetFiles(root, "*.png").Length);
        }
    }
}
