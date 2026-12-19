using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Notewll
{
    sealed partial class SettingsForm
    {
        AppTabs settingsTabs;
        Label readinessStatus;
        readonly ComboBox writingStyle = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        HubButton recoverButton;
        Label toolbarStatus, themePreviewStatus;
        public void SetToolbarStatus(string value) { if (toolbarStatus != null) toolbarStatus.Text = "Toolbar: " + value; }
        public void SetRecoveryAvailable(bool available) { if (recoverButton != null) recoverButton.Visible = available; }
        readonly CheckBox toolbarChoice = new ThemedCheckBox { Text = "Show the edge toolbar", AutoSize = true };
        readonly CheckBox indicatorChoice = new ThemedCheckBox { Text = "Show the separate voice animation while recording", AutoSize = true };
        readonly CheckBox motionChoice = new ThemedCheckBox { Text = "Reduce motion", AutoSize = true };
        readonly CheckBox noiseChoice = new ThemedCheckBox { Text = "Suppress quiet background noise in notes", AutoSize = true };
        readonly ComboBox themeChoice = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Application theme" };
        readonly TableLayoutPanel themePreviews = new TableLayoutPanel { ColumnCount = 4, RowCount = 2, AccessibleName = "Application theme previews" };
        readonly TextBox updateUrl = new ThemedTextBox(), updatePublisher = new ThemedTextBox();
        readonly CheckBox updateOnStart = new ThemedCheckBox { Text = "Check the configured signed-update feed on startup", AutoSize = true };
        bool dirty;
        System.Collections.Generic.List<PersonalRule> pendingRules;
        public Action OpenRecovery;
        public Action DismissIssues;
        string[] issues = new string[0];
        HubButton issuesButton;
        public void SetIssues(System.Collections.Generic.IEnumerable<string> entries) { issues = entries.ToArray(); if (issuesButton != null) { issuesButton.Text = "Issues (" + issues.Length + ")"; issuesButton.Visible = issues.Length > 0; } }
        public void ShowIssues()
        {
            using (var dialog = DialogUi.Create("Issues & recovery", new Size(680, 460)))
            {
                var text = new ThemedTextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = issues.Length == 0 ? "No unacknowledged issues this session." : String.Join("\r\n\r\n", issues) };
                var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 110, WrapContents = true, AutoScroll = true };
                var recover = new HubButton { Text = "Recover last dictation", AutoSize = true }; recover.Click += (s, e) => { dialog.Close(); if (OpenRecovery != null) OpenRecovery(); };
                var acknowledge = new HubButton { Text = "Acknowledge issues", AutoSize = true }; acknowledge.Click += (s, e) => { if (DismissIssues != null) DismissIssues(); dialog.Close(); };
                recover.Visible = recoverButton != null && recoverButton.Visible;
                actions.Controls.Add(DialogUi.Button("Microphone permissions", (s, e) => OpenPermissionSettings()));
                actions.Controls.Add(DialogUi.Button("Meeting audio help", (s, e) => { dialog.Close(); ShowPage("Notes"); notes.ShowRecordingHelp(); }));
                actions.Controls.Add(DialogUi.Button("Typing help", (s, e) => { dialog.Close(); ShowPage("Help"); }));
                actions.Controls.AddRange(new Control[] { recover, acknowledge }); dialog.Controls.Add(text); dialog.Controls.Add(actions); ThemeColors.Apply(dialog, source.Theme); dialog.ShowDialog(this);
            }
        }
        public void SetReadiness(string value) { if (readinessStatus != null) readinessStatus.Text = value; }
        void MarkDirty() { dirty = true; savePinned.Text = "Save changes *"; }
        void WireDirtyState()
        {
            themeChoice.SelectedIndexChanged += (s, e) => { if (themeChoice.SelectedItem != null) { foreach (ThemeCard card in themePreviews.Controls) { card.Selected = card.ThemeName == themeChoice.Text; card.Invalidate(); } ThemeColors.Apply(this, themeChoice.Text); if (themePreviewStatus != null) themePreviewStatus.Text = "Selected: " + themeChoice.Text + ". Save preferences to keep changes.\nSystem follows Windows. Your floating ball keeps its selected appearance."; RefreshHome(); MarkDirty(); } };
            updateUrl.TextChanged += (s, e) => MarkDirty(); updatePublisher.TextChanged += (s, e) => MarkDirty();
            updateOnStart.CheckedChanged += (s, e) => MarkDirty(); writingStyle.SelectedIndexChanged += (s, e) => { MarkDirty(); RefreshCleaned(); };
            foreach (var box in new[] { quality, accurateMode, cleanup, autoPaste, liveWriting, startup, toolbarChoice, indicatorChoice, motionChoice, noiseChoice }) box.CheckedChanged += (s, e) => MarkDirty();
            foreach (var box in new[] { mic, noteSource, meetingSource, pasteMethod }) box.SelectedIndexChanged += (s, e) => MarkDirty();
        }
        bool ConfirmUnsaved()
        {
            if (!dirty || !CloseToTray) return true;
            var result = MessageBox.Show(this, "Save your preference changes before closing?", "Unsaved preferences", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (result == DialogResult.Cancel) return false;
            if (result == DialogResult.Yes) { SavePreferences(); return !dirty; }
            selectedShortcut = source.Hotkey; hotkey.Text = ShortcutCaption(selectedShortcut);
            correctionMode.SelectedIndex = !source.CleanupEnabled ? 0 : source.CleanupLevel == "Light" ? 2 : 1; quality.Checked = source.QualityEnabled; accurateMode.Checked = source.AccurateDictationEnabled; cleanup.Checked = source.CleanupEnabled; autoPaste.Checked = source.AutoPaste; liveWriting.Checked = source.LiveWriting; startup.Checked = source.StartWithWindows;
            toolbarChoice.Checked = source.ShowToolbar; indicatorChoice.Checked = source.ShowVoiceIndicator; motionChoice.Checked = source.ReducedMotion; noiseChoice.Checked = source.ReduceNoise; writingStyle.SelectedItem = source.WritingStyle; themeChoice.SelectedItem = source.Theme;
            selectedNoteShortcut = source.NotesHotkey; noteShortcut.Text = ShortcutCaption(selectedNoteShortcut); selectedMeetingShortcut = source.MeetingHotkey; meetingShortcut.Text = ShortcutCaption(selectedMeetingShortcut); selectedPromptShortcut = source.PromptHotkey; promptShortcut.Text = ShortcutCaption(selectedPromptShortcut);
            noteSource.SelectedIndex = 0; meetingSource.SelectedIndex = source.MeetingSource == "Computer" ? 0 : 1;
            mic.SelectedIndex = Math.Max(0, mic.Items.IndexOf(source.Microphone)); pasteMethod.SelectedIndex = Array.IndexOf(new[] { "Auto", "CtrlV", "CtrlShiftV", "ShiftInsert" }, source.PasteMethod);
            updateUrl.Text = source.UpdateManifestUrl; updatePublisher.Text = source.UpdatePublisherThumbprint;
            updateOnStart.Checked = source.CheckUpdatesOnStart;
            speechLanguage.SelectedIndex = Array.IndexOf(SpeechLanguages.Codes, source.SpeechLanguage); appStyles.Checked = source.AppStylesEnabled; appStyleDraft = source.AppWritingStyles; richSnippetPaste.Checked = source.RichSnippetPaste; meetingReminders.Checked = source.MeetingReminders; autoRecordMeetings.Checked = source.AutoRecordMeetings; LoadPromptSettings();
            LoadBallChoices(source);
            pendingRules = source.Copy().Personalization; dirty = false; savePinned.Text = "Save preferences"; return true;
        }
        Panel SettingsTab(string name)
        {
            var tab = new TabPage(name) { Padding = new Padding(12), BackColor = Paper };
            settingsTabs.TabPages.Add(tab); var panel = new BufferedScrollPanel { Size = new Size(700, 520), Dock = DockStyle.Fill, AutoScroll = true, BackColor = Paper }; tab.Controls.Add(panel);
            panel.Resize += (s, e) => { float scale; using (var g = panel.CreateGraphics()) scale = g.DpiX / 96f; foreach (Control child in panel.Controls) if ((child.Anchor & AnchorStyles.Right) != 0) child.Width = Math.Max(1, panel.ClientSize.Width - child.Left - (int)(20 * scale)); };
            return panel;
        }
        void Setting(Panel parent, Control control, int top, int height = 32)
        {
            control.SetBounds(20, top, 630, height); control.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; parent.Controls.Add(control);
        }
        void BuildOrganizedPreferences()
        {
            var p = pages[2]; Heading(p, "Preferences", "Shortcuts, speech, writing and everything else - in one place.");
            settingsTabs = new AppTabs { Left = 40, Top = 112, Width = 760, Height = 580, Font = Font }; p.Controls.Add(settingsTabs);
            pendingRules = source.Copy().Personalization;
            // Recording: what starts a recording, and which microphone it uses.
            var recording = SettingsTab("Recording");
            Label(recording, "Dictate (hold to record)", 20, 20, 240, 32, 11, true, Ink); hotkey.SetBounds(280, 16, 350, 40); recording.Controls.Add(hotkey);
            Label(recording, "Note (press to start / stop)", 20, 76, 240, 32, 11, true, Ink); noteShortcut.SetBounds(280, 72, 350, 40); recording.Controls.Add(noteShortcut);
            Label(recording, "Meeting (press to start / stop)", 20, 132, 240, 32, 11, true, Ink); meetingShortcut.SetBounds(280, 128, 350, 40); recording.Controls.Add(meetingShortcut);
            Label(recording, "AI prompt (hold to record)", 20, 188, 240, 32, 11, true, Ink); promptShortcut.SetBounds(280, 184, 350, 40); recording.Controls.Add(promptShortcut);
            hotkey.Anchor = noteShortcut.Anchor = meetingShortcut.Anchor = promptShortcut.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            recording.Layout += (s, e) => { int width = Math.Max(80, recording.ClientSize.Width - hotkey.Left - (int)(20 * uiScale)); hotkey.Width = noteShortcut.Width = meetingShortcut.Width = promptShortcut.Width = width; };
            Label(recording, "Click a shortcut, press your keys, then release. Save preferences to apply.\nHands-free listening uses the ball or tray, without a shortcut.\nModifier keys can delay live typing until release.", 20, 240, 620, 65, 9, false, Muted);
            Label(recording, "Microphone", 20, 320, 620, 25, 11, true, Ink); Setting(recording, mic, 352);
            testMic.SetBounds(20, 398, 160, 36); recording.Controls.Add(testMic); meter.SetBounds(200, 410, 270, 12); recording.Controls.Add(meter);
            micStatus.SetBounds(20, 446, 620, 44); recording.Controls.Add(micStatus);
            Button(recording, "Windows microphone permissions", 20, 498, 294, (s, e) => OpenPermissionSettings());
            // Speech: language, engine choices and their downloads.
            BuildSpeechTab();
            // Writing: how text reaches the app you are using.
            var writing = SettingsTab("Writing");
            InitializeCorrectionModes();
            Label(writing, "Inserting text", 20, 16, 620, 26, 11, true, Ink);
            Setting(writing, autoPaste, 50); Setting(writing, liveWriting, 86);
            Label(writing, "Paste method", 20, 136, 620, 26, 11, true, Ink); Setting(writing, pasteMethod, 168);
            writingStyle.Items.AddRange(new object[] { "Standard", "Chat", "Email", "Code" }); writingStyle.SelectedItem = source.WritingStyle;
            Label(writing, "Style and vocabulary", 20, 226, 620, 26, 11, true, Ink);
            Button(writing, "Style & cleanup", 20, 262, 200, (s, e) => ShowPage("Style"));
            Button(writing, "Dictionary", 236, 262, 180, (s, e) => ShowPage("Dictionary")); Button(writing, "Snippets", 432, 262, 180, (s, e) => ShowPage("Snippets"));
            Label(writing, "Writing style, cleanup and app-specific styles are on the Style page. Words Notewll should always spell your way go in the Dictionary.", 20, 314, 620, 50, 9, false, Muted);
            // AI prompts: its own tab.
            BuildPromptControls(SettingsTab("AI prompts"), 16);
            // Notes: sources for notes and meetings, meeting automation, smart search.
            var noteSettings = SettingsTab("Notes");
            Label(noteSettings, "Voice notes and conversations", 20, 16, 620, 28, 11, true, Ink); Setting(noteSettings, noteSource, 52);
            Label(noteSettings, "Online meeting audio", 20, 106, 620, 28, 11, true, Ink); Setting(noteSettings, meetingSource, 142); Setting(noteSettings, noiseChoice, 192);
            Label(noteSettings, "Record meeting captures the output device used by Meet, Zoom or another call app. Choose Microphone + computer to include your voice.\nVoice notes and conversations use only your microphone. Speaker names are reviewable suggestions when enhanced meeting speech is on (Preferences > Speech).", 20, 232, 620, 90, 9, false, Muted);
            Label(noteSettings, "Meetings", 20, 334, 620, 28, 11, true, Ink);
            BuildCalendarControls(noteSettings, 368);
            Label(noteSettings, "Storage and backups", 20, 580, 620, 28, 11, true, Ink);
            Label(noteSettings, "See what notes and recordings take on disk, back up or restore them, recover recently deleted notes and choose how long they are kept. Everything stays on this PC.", 20, 612, 620, 50, 9, false, Muted);
            Button(noteSettings, "Storage & backups", 20, 668, 260, (s, e) => { if (notes != null && !notes.Busy) { if (PauseHandsFree != null) PauseHandsFree(); NotesStorageDialog.Show(this, notes.Store, source); notes.ReloadLibrary(); } else MessageBox.Show(this, "Finish the current recording/transcription before managing storage."); });
            // App: look, the edge toolbar and startup.
            var appearance = SettingsTab("App");
            themeChoice.Items.AddRange(ThemeColors.Names); themeChoice.SelectedItem = source.Theme;
            toolbarChoice.Checked = source.ShowToolbar; indicatorChoice.Checked = source.ShowVoiceIndicator; motionChoice.Checked = source.ReducedMotion; noiseChoice.Checked = source.ReduceNoise;
            Label(appearance, "Application theme", 20, 16, 620, 28, 11, true, Ink);
            themeChoice.Visible = false; themeChoice.TabStop = false; appearance.Controls.Add(themeChoice);
            Setting(appearance, themePreviews, 52, 224);
            for (int i = 0; i < 4; i++) themePreviews.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            for (int i = 0; i < 2; i++) themePreviews.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            foreach (string name in ThemeColors.Names)
            {
                var card = new ThemeCard(name) { Selected = name == source.Theme };
                card.Click += (s, e) => themeChoice.SelectedItem = card.ThemeName;
                themePreviews.Controls.Add(card);
            }
            themePreviewStatus = Label(appearance, "Selected: " + source.Theme + ". Save preferences to keep changes.\nSystem follows Windows. Your floating ball keeps its selected appearance.", 20, 288, 620, 50, 9, false, Muted);
            Label(appearance, "Edge toolbar", 20, 352, 620, 28, 11, true, Ink);
            Setting(appearance, toolbarChoice, 386); Setting(appearance, startup, 422);
            Label(appearance, "Click the ball to reveal its icons. Drag and release it to drop it to the bottom edge. Change its look in Preferences > Ball.\nKeyboard users can open the Windows tray action menu without changing the target text field.", 20, 460, 620, 66, 9, false, Muted);
            toolbarStatus = Label(appearance, "Toolbar: " + (source.ShowToolbar ? "Ready on the screen edge" : "Hidden in preferences"), 20, 528, 620, 26, 9, false, Muted);
            Label(appearance, "Motion", 20, 568, 620, 28, 11, true, Ink);
            Setting(appearance, indicatorChoice, 602); Setting(appearance, motionChoice, 638);
            BuildHandsFreePreferences();
            BuildBallPreferences();
            BuildFeaturesTab();
            var about = SettingsTab("About");
            Label(about, "Notewll " + StoreDistribution.DisplayVersion, 20, 20, 620, 38, 18, true, Ink);
            Label(about, "Windows x64 | English built in, 13 more languages optional | " + (StoreDistribution.Enabled ? "Microsoft Store edition" : "One-file offline setup") + "\nIncludes the app, speech runtime and English model.\n\nVoice typing, personal notes and meeting recordings.\nCustomizable floating ball with gravity, bounce and rolling.\nLive color/gradient previews, separate ball/menu sizes, and rotating local images.\n\nOptional speech downloads are in Preferences > Speech.\n" + (StoreDistribution.Enabled ? "Updates are managed by Microsoft Store." : "This Windows preview is unsigned."), 20, 82, 630, 220, 10, false, Muted);
            Button(about, "Open release notes", 20, 316, 220, (s, e) => ShowReleaseNotes());
            Button(about, "Check for updates", 260, 316, 220, async (s, e) => await ReleaseUpdates.Check(this, source));
            var updateInfo = String.IsNullOrWhiteSpace(source.UpdateManifestUrl) || String.IsNullOrWhiteSpace(source.UpdatePublisherThumbprint) ? "Check for updates opens GitHub Releases. Run the latest installer to update; your notes and preferences are kept." : "Signed updates are available from this publisher. Downloads are verified before installation.";
            if (StoreDistribution.Enabled) updateInfo = "Check for updates opens Microsoft Store. Store updates include the application and bundled English speech model.";
            Label(about, updateInfo, 20, 368, 620, 56, 10, false, Muted);
            Setting(about, updateOnStart, 430); updateOnStart.Checked = source.CheckUpdatesOnStart; updateOnStart.Enabled = !String.IsNullOrWhiteSpace(source.UpdateManifestUrl) && !String.IsNullOrWhiteSpace(source.UpdatePublisherThumbprint);
            if (!StoreDistribution.Enabled) Button(about, "Get installer to repair", 20, 474, 260, (s, e) => ReleaseUpdates.OpenDownloads(this));
            if (StoreDistribution.Enabled) { updateOnStart.Checked = false; updateOnStart.Enabled = false; updateOnStart.Text = "Microsoft Store manages automatic updates"; }
            updateUrl.Text = source.UpdateManifestUrl; updatePublisher.Text = source.UpdatePublisherThumbprint;

        }
        void EditRules()
        {
            var draft = source.Copy(); draft.Personalization = pendingRules;
            PersonalRule.Edit(this, draft, () => { pendingRules = draft.Personalization; MarkDirty(); });
        }
        void RememberCorrection()
        {
            var candidate = correctionSuggestion ?? new PersonalRule { Kind = "Word", Trigger = raw.SelectedText, Replacement = "" };
            var entry = PersonalRule.PromptText(this, candidate, source.Theme, source);
            if (entry == null) return; entry.Origin = "Confirmed correction";
            try { SaveLibrary(pendingRules.Where(rule => !rule.Trigger.Equals(entry.Trigger, StringComparison.OrdinalIgnoreCase)).Concat(new[] { entry }).ToList()); correctionSuggestion = null; sttStatus.Text = "Word correction saved."; } catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not remember correction"); }
        }
        async void TestAudioFile()
        {
            using (var file = new OpenFileDialog { Filter = "PCM WAV audio|*.wav", Title = "Choose a 16 kHz mono PCM16 speech sample" })
            {
                if (file.ShowDialog(this) != DialogResult.OK) return;
                if (new FileInfo(file.FileName).Length > 20 * 1024 * 1024) { MessageBox.Show(this, "Use a test clip smaller than 20 MB."); return; }
                try
                {
                    byte[] wav = File.ReadAllBytes(file.FileName); sttStatus.Text = "Transcribing the selected local test clip...";
                    var config = PracticeConfig();
                    string result = await System.Threading.Tasks.Task.Run(() => DictationSpeech.Transcribe(config, SpeechEngine.PcmFromWav(wav)));
                    if (!IsDisposed) { UpdateTranscript(result, result); sttStatus.Text = "Local test complete. Compare the recognized words against your reference transcript."; }
                }
                catch (Exception ex) { if (!IsDisposed) sttStatus.Text = ex.Message; }
            }
        }
        internal void SelectSettingsCategory(string name) { foreach (TabPage tab in settingsTabs.TabPages) if (tab.Text == name) { settingsTabs.SelectedTab = tab; break; } }
        static void OpenPermissionSettings() { try { System.Diagnostics.Process.Start("ms-settings:privacy-microphone"); } catch (Exception ex) { MessageBox.Show(ex.Message, "Open microphone settings"); } }
        void ShowReleaseNotes() { MessageBox.Show(this, StoreDistribution.DisplayVersion + "\n\nOptional hands-free mode with local voice enrollment.\nMatched phrases type after a pause into the text field you click.\nClick the listening ball or press Escape to pause the mic.\n\nOne-file offline installation for Windows x64.\nVoice typing, personal notes and meeting recordings.\nA floating ball you can throw, bounce and customize.\nSports and planet skins, nine gravity environments and live previews.\nIndependent ball/menu sizing, custom colors and rotating local images.\nReadable black icons on translucent round white tiles.\n\nThe installer includes the basic English speech engine and model. Enhanced recognition models are optional downloads. This Windows preview is unsigned; real microphone, call and cross-app typing acceptance still depends on the desktop environment.", "Release notes"); }

        public void ShowFirstRunGuide() { FirstRunSetup(); source.SetupGuideSeen = true; source.Save(); }
        void FirstRunSetup()
        {
            using (var dialog = DialogUi.Create("Check your setup", new Size(640, 510)))
            {
                string detail; bool available = SpeechEngine.Healthy(source, out detail);
                var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
                var status = DialogUi.Text("1. Voice files: " + (available ? "Ready - English, offline" : detail) + "\r\n\r\n2. Microphone: " + (source.SetupMicrophoneVerified ? "Input activity verified" : "Not tested yet") + "\r\n\r\n3. Practice sentence: " + (source.SetupSpeechVerified ? "Recognized successfully" : "Not verified yet") + "\r\n\r\n4. Other-app typing: " + (source.SetupInsertionConfirmed ? "Confirmed by you" : "Not confirmed yet")); flow.Controls.Add(status);
                flow.Controls.Add(DialogUi.Button("Microphone permissions", (s, e) => OpenPermissionSettings()));
                flow.Controls.Add(DialogUi.Button("Choose microphone", (s, e) => { dialog.Close(); ShowPage("Preferences"); SelectSettingsCategory("Recording"); }));
                flow.Controls.Add(DialogUi.Button("Open dictation editor", (s, e) => { dialog.Close(); ShowPage("Playground"); }));
                flow.Controls.Add(DialogUi.Text("For the last step, click a text field in Notepad or your browser, hold your dictation key, speak and release. Check that the text appears correctly."));
                var confirm = DialogUi.Button("I tested typing in another app", (s, e) => { source.SetupInsertionConfirmed = true; if (CloseToTray) source.Save(); dialog.Close(); }, true); confirm.Enabled = source.SetupSpeechVerified; flow.Controls.Add(confirm);
                flow.Controls.Add(DialogUi.Button("Do this later", (s, e) => dialog.Close()));
                flow.Resize += (s, e) => { foreach (Label label in flow.Controls.OfType<Label>()) label.MaximumSize = new Size(Math.Max(240, flow.ClientSize.Width - 32), 0); };
                dialog.Controls.Add(flow); ThemeColors.Apply(dialog, source.Theme); dialog.ShowDialog(this);
            }
        }
    }
}
