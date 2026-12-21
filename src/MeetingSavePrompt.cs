using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

namespace Notewll
{
    sealed partial class DictationApp
    {
        Form meetingSavePrompt;
        // After an automatically recorded call ends, ask whether to keep it. Closing the popup keeps it,
        // so a recording is never lost by accident; Discard moves it to the recoverable .deleted folder.
        void AskToKeepMeeting(NoteDocument doc, string app)
        {
            if (doc == null || hub == null || hub.IsDisposed) return;
            if (meetingSavePrompt != null && !meetingSavePrompt.IsDisposed) meetingSavePrompt.Close(); // an earlier prompt keeps its recording
            var form = BuildMeetingPrompt(doc, MeetingLabel(app), () =>
            {
                try { if (hub != null && !hub.IsDisposed) hub.Notes.Discard(doc); tray.ShowBalloonTip(3000, MeetingLabel(app), "Recording discarded", ToolTipIcon.Info); }
                catch (Exception ex) { ReportIssue("Could not discard the meeting: " + ex.Message); }
            });
            form.FormClosed += (s, e) => { if (meetingSavePrompt == form) meetingSavePrompt = null; form.Dispose(); };
            meetingSavePrompt = form;
            form.Show();
        }
        internal static Form BuildMeetingPrompt(NoteDocument doc, string label, Action discarded)
        {
            int minutes = Math.Max(1, (int)Math.Round(doc.DurationSeconds / 60));
            var form = DialogUi.Create("Meeting ended - Notewll", new Size(460, 160));
            form.MinimumSize = Size.Empty; form.TopMost = true; form.StartPosition = FormStartPosition.Manual;
            form.FormBorderStyle = FormBorderStyle.FixedDialog; form.MaximizeBox = form.MinimizeBox = false;
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            for (int row = 0; row < 3; row++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var heading = DialogUi.Text(label + " ended - " + minutes + " min recorded");
            heading.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            var detail = DialogUi.Text("Save the recording and transcript of \"" + (doc.Title ?? "this meeting") + "\"? Discard moves it to Notewll's .deleted folder, where it can still be recovered.");
            detail.MaximumSize = new Size(420, 0);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
            var save = DialogUi.Button("Save", (s, e) => form.Close(), true);
            var discard = DialogUi.Button("Discard", (s, e) => { form.Close(); discarded(); });
            buttons.Controls.Add(save); buttons.Controls.Add(discard);
            layout.Controls.Add(heading); layout.Controls.Add(detail); layout.Controls.Add(buttons);
            form.Controls.Add(layout); form.AcceptButton = save;
            form.Shown += (s, e) =>
            {
                // Fit the height to the text and buttons, so no empty band sits under them.
                int content = layout.Top + buttons.Top + buttons.GetPreferredSize(new Size(buttons.Width, 0)).Height + buttons.Margin.Bottom + layout.Padding.Bottom + form.Padding.Bottom + (int)(10 * form.DeviceDpi / 96f);
                if (content > 0 && content < form.ClientSize.Height) { form.MinimumSize = Size.Empty; form.ClientSize = new Size(form.ClientSize.Width, content); form.MinimumSize = form.Size; }
                var area = Screen.FromPoint(Cursor.Position).WorkingArea;
                form.Location = new Point(area.Right - form.Width - 16, area.Bottom - form.Height - 16);
            };
            return form;
        }
    }
    static class MeetingSaveVerification
    {
        // --meeting-save-smoke <dir>: a discarded meeting leaves the notes list and moves to .deleted; the popup renders.
        internal static void Run(string root)
        {
            Application.EnableVisualStyles();
            var store = new NoteStore(System.IO.Path.Combine(root, "notes"));
            var keep = store.Create("Kept call", "Both", "Me"); keep.Kind = "Meeting"; keep.DurationSeconds = 1500; store.Save(keep);
            var drop = store.Create("Weekly sync", "Both", "Me"); drop.Kind = "Meeting"; drop.DurationSeconds = 2520; store.Save(drop);
            string folder = store.Folder(drop);
            using (var pane = new NotesPane(new Config(), store))
            {
                pane.CreateControl();
                pane.Discard(drop);
                if (System.IO.Directory.Exists(folder)) throw new Exception("Discarded meeting folder still exists.");
                if (!System.IO.Directory.Exists(store.Folder(keep))) throw new Exception("Kept meeting was removed.");
                if (store.List(false).Any(n => n.Id == drop.Id)) throw new Exception("Discarded meeting still listed.");
                if (!System.IO.Directory.EnumerateDirectories(System.IO.Path.Combine(store.Root, ".deleted")).Any(d => System.IO.Path.GetFileName(d).StartsWith(drop.Id))) throw new Exception("Discarded meeting is not recoverable.");
            }
            bool discarded = false;
            using (var form = DictationApp.BuildMeetingPrompt(drop, "Teams meeting", () => discarded = true))
            {
                form.Show(); Application.DoEvents();
                using (var bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(System.IO.Path.Combine(root, "meeting-ended.png")); }
                var discard = Descendants(form).OfType<HubButton>().First(b => b.Text == "Discard");
                discard.PerformClick(); Application.DoEvents();
                if (!discarded) throw new Exception("Discard button did not discard.");
            }
            using (var hub = new SettingsForm(new Config(), "", "", store))
            {
                hub.Show(); Application.DoEvents(); hub.ShowPage("Preferences"); hub.SelectSettingsCategory("Notes"); Application.DoEvents();
                var copy = Descendants(hub).OfType<ComboBox>().First(c => c.AccessibleName != null && c.AccessibleName.StartsWith("Format of the meeting copy"));
                if (copy.Items.Count != NoteExport.Formats.Length || Convert.ToString(copy.SelectedItem) != "Text") throw new Exception("Meeting copy format choices are wrong.");
                var scroll = copy.Parent as ScrollableControl; if (scroll != null) scroll.ScrollControlIntoView(copy);
                Program.CaptureHub(hub, System.IO.Path.Combine(root, "preferences-meetings.png"));
                hub.CloseToTray = false;
            }
            Console.Write("meeting-save-ok|discard-removes|keep-untouched|recoverable|popup|copy-format-setting");
        }
        static System.Collections.Generic.IEnumerable<Control> Descendants(Control root) { foreach (Control c in root.Controls) { yield return c; foreach (var n in Descendants(c)) yield return n; } }
    }
}
