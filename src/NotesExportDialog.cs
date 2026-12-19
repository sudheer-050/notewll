using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Notewll
{
    sealed partial class NotesPane
    {
        static string lastExportFormat; // the format chosen last, offered first next time
        void ShowExportDialog()
        {
            if (selected == null) { uiError = "Choose a saved note to export."; return; }
            if (Busy && ReferenceEquals(selected, session.Document)) { uiError = "Stop and save this recording before exporting it."; return; }
            SaveEdits(); var note = selected;
            using (var dialog = DialogUi.Create("Export", new Size(760, 690)))
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
                for (int i = 0; i < 6; i++) layout.RowStyles.Add(new RowStyle(i == 4 ? SizeType.Percent : SizeType.AutoSize, i == 4 ? 100 : 0));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); dialog.Controls.Add(layout);
                layout.Controls.Add(DialogUi.Text("Export this note or conversation"), 0, 0);
                var choices = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1 };
                var scope = new ThemedComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Export content" };
                scope.Items.AddRange(new object[] { "Conversation only", "Personal notes only", "Full record" }); scope.SelectedIndex = ActivityHistory.Kind(note) == "Note" ? 1 : 0;
                var names = new ThemedCheckBox { Text = "Include participant and speaker labels", AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 10, 0, 8) };
                var format = new ThemedComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Export format", Margin = new Padding(0, 0, 0, 8) };
                format.Items.AddRange(NoteExport.Formats.Select(f => (object)(f[0] + " (" + f[1] + ")")).ToArray());
                format.SelectedIndex = Math.Max(0, Array.IndexOf(NoteExport.FormatNames, lastExportFormat ?? config.ExportFormat));
                choices.Controls.Add(format); choices.Controls.Add(scope); choices.Controls.Add(names); layout.Controls.Add(choices, 0, 1);
                layout.Controls.Add(DialogUi.Text("Spoken names remain in the text. This choice only controls participant and speaker labels."), 0, 2);
                layout.Controls.Add(DialogUi.Text("Select text in the preview and choose Redact selected text. PDF, Word and Text save the preview as shown; the other formats replace each redacted passage wherever it appears. Audio is NOT redacted or included. Changing content choices resets redactions."), 0, 3);
                var preview = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, DetectUrls = false, WordWrap = true, AccessibleName = "Export content preview", Margin = new Padding(0, 8, 0, 12) }; layout.Controls.Add(preview, 0, 4);
                Func<NoteDocument> snapshot = () => NoteExport.Scope(note, scope.SelectedIndex, names.Checked);
                var redactions = new System.Collections.Generic.List<string>();
                Action refresh = () => { redactions.Clear(); preview.Text = DialogUi.Lines(NoteExport.PreviewText(snapshot())); };
                scope.SelectedIndexChanged += (s, e) => refresh(); names.CheckedChanged += (s, e) => refresh();
                bool writingFile = false; dialog.FormClosing += (s, e) => { if (writingFile) e.Cancel = true; };
                var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = true };
                Func<string[]> chosen = () => NoteExport.Formats[Math.Max(0, format.SelectedIndex)];
                var save = DialogUi.Button("Save...", async (s, e) =>
                {
                    var kind = chosen(); lastExportFormat = kind[0];
                    using (var file = new SaveFileDialog { Filter = kind[2], DefaultExt = kind[1].TrimStart('.'), AddExtension = true, FileName = String.Concat(note.Title.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) })
                    {
                        if (file.ShowDialog(dialog) != DialogResult.OK) return;
                        string approvedText = preview.Text, path = file.FileName; var record = NoteExport.Redact(snapshot(), redactions.ToList());
                        writingFile = true; var button = (Button)s; button.Enabled = false; button.Text = "Saving " + kind[0] + "...";
                        try { await Task.Run(() => NoteExport.Save(record, path, NoteExport.FromPreview(kind[1]) ? approvedText : null)); button.Text = "Save another..."; if (MessageBox.Show(dialog, kind[0] + " saved. Open it now?", "Export complete", MessageBoxButtons.YesNo) == DialogResult.Yes) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true }); }
                        catch (Exception ex) { MessageBox.Show(dialog, ex.Message, "Export could not finish"); button.Text = "Retry export"; }
                        finally { writingFile = false; button.Enabled = true; }
                    }
                }, true);
                footer.Controls.Add(DialogUi.Button("Redact selected text", (s, e) => { if (preview.SelectionLength == 0) return; int start = preview.SelectionStart; redactions.Add(preview.SelectedText.Replace("\n", "\r\n").Replace("\r\r\n", "\r\n")); redactions.Add(preview.SelectedText); string redacted = preview.Text.Remove(start, preview.SelectionLength).Insert(start, "[REDACTED]"); preview.Text = redacted; preview.Select(start, 10); }));
                footer.Controls.Add(save); footer.Controls.Add(DialogUi.Button("Close", (s, e) => dialog.Close())); layout.Controls.Add(footer, 0, 5);
                refresh(); ThemeColors.Apply(dialog, config.Theme); dialog.ShowDialog(FindForm());
            }
        }
    }
}
