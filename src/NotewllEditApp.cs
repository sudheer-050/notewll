using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Notewll
{
    sealed partial class DictationApp
    {
        EditMode editMode, sessionEditMode;
        EditSelection sessionEditSelection;
        int sessionEditRevision;
        ToolStripMenuItem editTrayMenu;
        NotewllEditReview editReview;
        IntPtr editReviewHandle;
        int editSpeechBusy, editRequestBusy;
        bool EditAudioPaused() { return Volatile.Read(ref editSpeechBusy) != 0 || Volatile.Read(ref editRequestBusy) != 0; }

        void AddEditMenu(ContextMenuStrip menu)
        {
            editTrayMenu = new ToolStripMenuItem("Notewll Edit");
            editTrayMenu.DropDownOpening += (s, e) => FillEditMenu(editTrayMenu.DropDownItems);
            // Give WinForms a drop-down to open before it is populated.
            editTrayMenu.DropDownItems.Add("Regular");
            menu.Items.Add(editTrayMenu);
            dock.ChooseEditMode = () =>
            {
                var popup = DialogUi.PopupMenu();
                FillEditMenu(popup.Items);
                popup.Show(Cursor.Position);
            };
            UpdateEditPlugin();
        }
        void FillEditMenu(ToolStripItemCollection items)
        {
            while (items.Count > 0) { var item = items[0]; items.RemoveAt(0); item.Dispose(); }
            foreach (EditMode mode in Enum.GetValues(typeof(EditMode)))
            {
                var item = new ToolStripMenuItem(mode.ToString()) { Checked = editMode == mode };
                item.Click += (s, e) => ChangeEditMode(mode);
                items.Add(item);
            }
            items.Add(new ToolStripSeparator());
            items.Add("Plugin settings", null, (s, e) =>
            {
                ShowHub("Preferences");
                hub.SelectSettingsCategory("AI prompts");
            });
        }
        void UpdateEditPlugin()
        {
            if (!config.EditPluginEnabled)
            {
                editMode = EditMode.Regular;
                if (editReview != null) editReview.Close();
            }
            editTrayMenu.Visible = config.EditPluginEnabled;
            editTrayMenu.Text = "Notewll Edit · " + editMode;
            dock.SetEditMode(config.EditPluginEnabled, editMode);
            if (hub != null && !hub.IsDisposed) hub.SetEditMode(config.EditPluginEnabled, editMode);
        }
        void ChangeEditMode(EditMode mode)
        {
            if (!config.EditPluginEnabled || mode == editMode) return;
            if (state.Current != AppState.Idle || editReview != null && editReview.Busy)
            {
                if (hub != null && !hub.IsDisposed) hub.SetEditMode(true, editMode);
                ReportIssue("Finish the current recording or edit request before switching modes.");
                return;
            }
            if (handsFree != null || handsFreeStarting) StopHandsFree("Mode changed. Start hands-free again when ready.");
            editMode = mode;
            UpdateEditPlugin(); UpdateDock();
        }

        EditSelection CaptureEditSelection(IntPtr window)
        {
            try { return EditSelection.Capture(window); }
            catch (InvalidOperationException ex) { ReportIssue(ex.Message); return null; }
        }
        bool IsEditReview(IntPtr window) { return window != IntPtr.Zero && window == Interlocked.CompareExchange(ref editReviewHandle, IntPtr.Zero, IntPtr.Zero); }
        NotewllEditReview OpenEditReview(EditMode mode, EditSelection selection, bool reuse)
        {
            if (reuse && editReview != null && editReview.Mode == mode && !editReview.IsDisposed) return editReview;
            if (editReview != null && editReview.Busy) return null;
            if (editReview != null) editReview.Close();
            NotewllEditReview view = null;
            string original = mode == EditMode.Coding && selection != null ? selection.Code : "";
            view = new NotewllEditReview(mode, selection, original, config.Theme, () => SubmitEditTurn(view, view.RequestText),
                () => ApplyEdit(view), () => view.Reject(), () => ShowEditAlternative(view, true));
            editReview = view;
            view.FormClosed += (s, e) =>
            {
                if (editReview == view) { editReview = null; Interlocked.Exchange(ref editReviewHandle, IntPtr.Zero); }
            };
            view.Show();
            Interlocked.Exchange(ref editReviewHandle, view.Handle);
            view.Activate();
            return view;
        }
        void CompleteEditRecording(EditMode mode, string raw, EditSelection selected, IntPtr window, int revision, string guideApp, string guideTitle, string address)
        {
            state.Move(AppState.Idle); HideVoiceIndicator(); recovery.Discard();
            if (String.IsNullOrWhiteSpace(raw)) return;
            bool fromReview = IsEditReview(window);
            if (IsEditReviewCommand(NotewllEdit.Command(raw)) && (!fromReview || revision != editReview.DraftRevision)) return;
            var view = OpenEditReview(mode, selected, fromReview);
            if (view == null) return;
            if (!fromReview && mode == EditMode.Coding && selected == null)
                view.ShowStatus("This field did not expose a selection or caret. You can copy the result.");
            SubmitEditTurn(view, raw, fromReview, guideApp, guideTitle, address);
        }

        void HandleHandsFreeEdit(HandsFreePhrase phrase, string text, EditMode mode)
        {
            if (EditAudioPaused()) return;
            var command = NotewllEdit.Command(text);
            if (command == "stop listening") { StopHandsFree(); return; }
            var window = phrase.Target.Window;
            bool fromReview = IsEditReview(window);
            if (!fromReview && IsEditReviewCommand(command)) return;
            var selection = fromReview ? null : CaptureEditSelection(window);
            if (Native.GetForegroundWindow() != window) return;
            var view = OpenEditReview(mode, selection, fromReview);
            if (view != null) SubmitEditTurn(view, text, fromReview, phrase.Target.AppName, Native.WindowTitle(window));
        }

        static bool IsEditReviewCommand(string command)
        {
            return command == "apply this change" || command == "apply this change to my editor"
                || command == "insert this code" || command == "insert this prompt"
                || command == "keep the original" || command == "keep the original code"
                || command == "show the alternative" || command == "show the requested change" || command == "read the changed lines";
        }
        async void SubmitEditTurn(NotewllEditReview view, string text, bool spokenInReview = false, string app = null, string title = null, string address = null, bool broader = false)
        {
            if (view == null || view.IsDisposed || view.Busy || EditAudioPaused() || String.IsNullOrWhiteSpace(text)) return;
            string command = NotewllEdit.Command(text);
            if (spokenInReview && Native.GetForegroundWindow() == view.Handle)
            {
                switch (command)
                {
                    case "apply this change": case "apply this change to my editor": case "insert this code": case "insert this prompt": ApplyEdit(view); return;
                    case "keep the original": case "keep the original code": view.Reject(); return;
                    case "show the alternative": ShowEditAlternative(view); return;
                    case "show the requested change": view.ShowAlternativeDraft(false); return;
                    case "read the changed lines": SpeakEditReply(view, view.ChangedLines()); return;
                }
            }
            if (IsEditReviewCommand(command)) return;
            view.RequestText = text;
            view.SetBusy(true);
            view.ShowStatus(view.Mode == EditMode.Prompt ? "Writing prompt…" : "Waiting for your model…");
            Interlocked.Exchange(ref editRequestBusy, 1);
            var snapshot = config.Copy();
            string current = view.Draft;
            try
            {
                if (view.Mode == EditMode.Prompt)
                {
                    var prompt = await Task.Run(() =>
                    {
                        var plan = PromptCrafter.PlanForShortcut(text, app, title, address, useWakeWord: false);
                        if (plan == null) return "";
                        return plan.Rewrite ? AiEngines.EditPrompt(snapshot, plan.Guide, plan.Text) : plan.Text;
                    });
                    if (view.IsDisposed) return;
                    view.SetDraft(prompt);
                    view.ShowStatus("Review the prompt, then copy or insert it.");
                }
                else
                {
                    var result = await Task.Run(() => NotewllEdit.Request(snapshot, text, current));
                    if (view.IsDisposed) return;
                    if (result.kind == "answer")
                    {
                        view.ShowAnswer(result.answer);
                        view.ShowStatus("Answer ready.");
                        SpeakEditReply(view, result.answer);
                    }
                    else if (broader) view.SetAlternativeDraft(result.code);
                    else
                    {
                        view.SetDraft(result.code);
                        view.SetAlternative(result.alternative);
                        view.ShowAnswer(result.alternative);
                        view.ShowStatus(view.Selection == null ? "Review the code, then copy it into your editor."
                            : "Review the code, then click Apply or say “Apply this change to my editor.”");
                    }
                }
            }
            catch (Exception ex) { if (!view.IsDisposed) view.ShowStatus(ex.Message); }
            finally
            {
                Interlocked.Exchange(ref editRequestBusy, 0);
                if (!view.IsDisposed) view.SetBusy(false);
            }
        }
        void ShowEditAlternative(NotewllEditReview view, bool toggle = false)
        {
            if (!view.HasAlternative) return;
            if (view.AlternativeGenerated) { if (toggle) view.ToggleAlternativeDraft(); else view.ShowAlternativeDraft(true); return; }
            SubmitEditTurn(view, "Show a separate revision based on this proposed improvement: " + view.Alternative, broader: true);
        }
        async void SpeakEditReply(NotewllEditReview view, string reply)
        {
            if (!view.SpeakReplies || String.IsNullOrWhiteSpace(reply) || Interlocked.CompareExchange(ref editSpeechBusy, 1, 0) != 0) return;
            int epoch = Interlocked.Increment(ref handsFreeInputEpoch);
            try { await Task.Run(() => NotewllEdit.Speak(reply)); }
            catch (Exception ex) { if (!view.IsDisposed) view.ShowStatus("Voice reply unavailable. " + ex.Message); }
            finally
            {
                Interlocked.CompareExchange(ref handsFreeInputEpoch, epoch + 1, epoch);
                Interlocked.Exchange(ref editSpeechBusy, 0);
            }
        }
        void ApplyEdit(NotewllEditReview view)
        {
            if (!view.Pending || view.Selection == null || Native.GetForegroundWindow() != view.Handle || EditAudioPaused()) return;
            var selection = view.Selection;
            if (String.IsNullOrWhiteSpace(view.Draft) || view.Draft.Length > NotewllEdit.CodeLimit)
            { view.ShowStatus("The draft is empty or too large to apply. You can copy it instead."); return; }
            try
            {
                if (!selection.Apply(view.Draft, config.PasteMethod))
                { view.ShowStatus("The original selection could not be verified. Copy the result or select the code again."); view.Activate(); return; }
                view.Accept();
                view.ShowStatus("Change sent to the editor.");
            }
            catch (Exception ex) { view.ShowStatus(ex.Message); view.Activate(); }
        }
    }
}
