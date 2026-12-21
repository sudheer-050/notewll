# Notewll 0.14.4 - Export button and new Store screenshots

- The note toolbar button now reads "Export..." instead of "Export PDF", since it offers every format (PDF, Word, Excel, CSV, JSON, Markdown, Text, HTML, SRT).
- New Microsoft Store screenshots and description showing meetings with separated speakers, export formats, the save-or-discard prompt and the stick-to-walls ball.

## Notewll 0.14.3 - you, kept apart from the call; Notewll Clarity

- Your words and other people's words are kept apart in meetings. Your microphone is always you and the call audio is always the others. When you use speakers instead of headphones, your microphone also hears the call; those lines repeat what the call audio already has at the same moment, so Notewll now takes them out of the transcript and exports instead of showing them as yours. Lines where you actually speak stay yours. (Tested with call audio leaking into the microphone: every leaked line was removed and every one of your lines was kept.)
- The meeting and multilingual speech engine is now called Notewll Clarity throughout Notewll and its guides. If it is not set up, notes say which option to turn on in Preferences > Optional features instead of naming a model file.
- The README gains a Credits section for the open-source speech components Notewll uses.

## Notewll 0.14.2 - export in any format, clearer speakers

- Export now lets you choose the format: PDF, Word, Excel, CSV, JSON, Markdown, Text, HTML or Subtitles (SRT). Notewll offers your last choice first. PDF, Word and Text save the preview exactly as shown; Excel and CSV list each spoken line with its time and speaker; JSON keeps the full record (meeting details, each line with start and end times, speaker and source); SRT gives timed captions.
- Redactions apply to every format: each passage you redact in the preview is replaced with [REDACTED] wherever it appears.
- Speakers in a meeting are separated more accurately. A turn now ends where the speaker pauses, so two people are no longer merged into one line; short replies such as "Yes." are attributed to a speaker instead of left unassigned; and when the meeting ends Notewll regroups every turn using the whole recording, which corrects early guesses and stops one person being split into several speakers. In a meeting recorded from microphone and computer, your own lines are labeled with your name and are not counted as a call participant. Names from introductions and your corrections are kept.
- Choose the format of the meeting copy Notewll keeps in Documents\Notewll Meetings (Preferences, next to automatic meeting recording). Discarding or deleting a meeting removes its copy as well.

## Notewll 0.14.1 - choose whether to keep each meeting

- When a meeting that Notewll recorded automatically ends, a popup in the corner shows its name and length and asks Save or Discard. Save (or closing the popup) keeps the recording and transcript; Discard moves them to Notewll's .deleted folder, where they can still be recovered. Discard waits for the transcript to finish if it is still being written.
- Meetings are still found automatically - Teams, Zoom, Webex and Slack apps, and Google Meet, Teams, Zoom and Webex in a browser - and record your microphone and computer audio when the meeting source is Both.

## Notewll 0.14.0 - Notewll Edit, a smoother ball and a cleaner Preferences

- New optional Notewll Edit plugin (Preferences > AI prompts > Enable the Notewll Edit plugin). Pick a mode from the ball, the tray or the hub: Regular types what you say, Prompt turns it into a prompt for the AI you are using, and Coding edits the code you have selected. Say the change you want and Notewll shows only the lines it would replace in a review window; say "apply this change" or "keep the original". It uses the AI engine you chose; nothing changes in your editor until you apply it. Off by default.
- The ball opens and closes in under a fifth of a second and no longer stutters: each frame draws the ball once instead of five times, and the window moves and resizes in one step.
- New Ball setting "When thrown": Bounce like a ball (as before) or Stick to walls, where a thrown ball flies the way you threw it and stays on the first screen edge it hits, the top included.
- Shortcuts made only of ordinary keys, such as PgDn+Down, no longer leak their first key into your app: Notewll holds it back for a moment and only lets it through if the rest of the combination does not follow. A key whose release Windows never reported can no longer block a shortcut.
- Live dictation never removes words that are already right: an unchanged sentence sends no keystrokes, and a brief step back in the live transcript waits for new words instead of erasing the ending.
- Preferences reorganized: Recording, Speech (language and speech quality), Writing, AI prompts, Notes, App, Hands-free, Ball, Optional features (every download with its Installed status, Repair and Remove) and About. Text stays sharp when the hub moves between monitors with different scaling.

## Notewll 0.13.2 - long dictations stop retyping themselves

- Live dictation no longer erases and retypes text that is already on screen. When a word changes, Notewll steps back to just that word, fixes it and returns to the end; adding a comma only types the comma.
- With accurate speech on, words are kept once they settle and finished sentences are set aside, so only the last word or two you are still speaking can change.
- Long dictations stay quick: only the speech after the last finished sentence is recognized again on each update.

## Notewll 0.13.1 - AI prompts guide you the first time

- The first time you use the AI prompt shortcut, a short window explains it and asks how prompts should be written: the AI you're typing into (free and private, recommended) or your own API key. Your request is kept and continues as soon as you choose.
- If you chose your own API key but have not added it yet, the shortcut opens the same window instead of quietly typing your words as spoken.
- Not now types your words as spoken and asks again next time.

## Notewll 0.13.0 - speak to an AI, get a better prompt and the answer

- New AI prompt shortcut (default Ctrl+Alt+Space; change it in Preferences > Recording). Hold it, say your request, release: Notewll types it into the AI you are using - ChatGPT, Claude, Gemini, Copilot, Grok, Perplexity, Meta AI or any other - asking that AI to show an improved version of your prompt using its maker's own prompting best practices, offer a few optional questions (reply "go" to skip them), and then answer it.
- Free and private: the AI you already use does the work in your own chat. Notewll runs no AI model, sends nothing anywhere and adds almost nothing to its size.
- Works out which AI you are in from the browser's address bar (chatgpt.com, claude.ai, gemini.google.com and more) or the desktop app, even when the tab is named after the conversation. Elsewhere it uses a general prompt guide.
- Your normal dictation key keeps typing exactly what you say. Optional: wake words ("Claude, ..." with the dictation key, including common mishearings) or Automatic mode, in Preferences > Writing.
- Prompt guides are plain files in Documents\Notewll\Prompt guides that you can read and edit. Check all AIs for updates downloads the latest guides; Add an AI... adds one; guides you edited are never overwritten.
- Optional: use your own API key (Google Gemini, Anthropic Claude, OpenAI or any OpenAI-compatible provider) to have the prompt written and shown in an edit window before it is typed; keys are stored encrypted on your PC.
- Multi-line requests use Shift+Enter for line breaks so chat boxes do not send early.
- The Notewll window now fits on screen at high display scaling.
- Includes 0.12.1: your dictation stays out of meeting recordings, and note saving retries when a file is briefly locked.

## Notewll 0.12.1 - your dictation stays out of meeting transcripts

- While you dictate during a meeting recording (shortcut, floating ball or action menu), the meeting's microphone track records silence, plus half a second after you release. Your prompts never reach the meeting audio or transcript; computer audio keeps recording.
- Saving a note retries briefly when antivirus, search indexing or another program has the file open, instead of reporting "Access is denied".

## Notewll 0.12.0 - meetings record themselves

- Optional automatic meeting recording (Preferences > Notes): when Teams, Google Meet, Zoom, Webex or a Slack huddle opens the microphone, Notewll starts recording the meeting and stops 30 seconds after the call ends. A short notice ("Zoom meeting - Recording started") appears; click it to stop. Off by default.
- Each meeting keeps its details: app, meeting name (from the call window), Google Meet code and link, call start, end and length, speakers heard, and - when the meeting is in an imported calendar file - the organizer and invited people.
- Finished meetings are also saved as plain text files in Documents\Notewll Meetings, ready to open in Notepad.
- Calendar import now keeps organizers, attendees, locations and meeting links.
- Shortcut dictation keeps working while a meeting records.

## Notewll 0.11.2 - meetings transcribe without the enhanced model

- Online meetings and conversations no longer fail every section with "Install the Whisper small.en model first" when only the base speech model is installed. English falls back to the local base model; installing the enhanced model still gives the most accurate meeting text.
- The Holly local speech launcher points at the current Projects folder.
- Adds a Windows App Certification Kit helper for Store submissions.

## Notewll 0.11.1 - floating ball at startup

- Fresh installations start with Windows by default and show the floating ball without opening the dashboard.
- Setup launches the app automatically after installation. Existing startup and ball preferences are preserved.
- A repeated background launch keeps the dashboard closed. Windows startup can be turned off in Preferences.

This patch changes startup behavior. Speech recognition behavior is unchanged.

## Notewll 0.11.0 - a simpler Windows workspace

Unsigned Windows x64 preview. Standard offline English speech is included in the installer.

- Home uses a compact Create menu: Dictate, Note, Meeting and Conversation. Analytics stay expanded, and Try Notewll opens the local editor.
- History focuses on saved work with search, category filters and entry actions.
- Dictionary and Snippets have matching centered search fields and clean two-column tables. Entries save immediately; select rows to edit, remove or export. Sort, favorites and the duplicate sentence-preview area are removed.
- Dropdown menus use consistent spacing, rounded highlights, selected-option marks and light/dark styling.
- Style centralizes raw text, light cleanup, modified text and app-specific writing preferences.
- Optional exact-trigger formatted snippets, reviewed correction suggestions, local voice-edit commands and local ICS meeting reminders.
- Optional multilingual speech uses a separately installed local model. Standard installation remains offline English.
- Backend fixes prevent cascading replacements and duplicate formatting, preserve committed notes when saving fails, validate imports atomically and reduce repeated startup history scans.

## Downloads

- Notewll-Setup-0.11.2.exe: full Windows x64 installer. Existing notes and preferences are preserved.
- Notewll-Setup.exe: the same installer with a convenient filename.
- SHA256SUMS-0.11.0.txt: SHA-256 checksums.

## Verification and limits

The applicable local suite passes 177 tests, with 3 skipped and 3 excluded checks. The excluded checks cover two physical microphone tests and a legacy test for the separate Holly repository. Final release validation is recorded in verification/RELEASE_0.11.0.md. Screenshots use isolated demonstration data.

Real microphone/call capture, cross-app insertion, multilingual accuracy, mixed-DPI hardware and Narrator still need desktop acceptance. Local voice editing supports explicit commands with a preview, not general AI rewriting. Calendar import accepts individual timed events, not recurring series or account sync. Formatted snippet paste is opt-in and clipboard restoration is best effort.

This is an unsigned preview, not a certified Microsoft Store release. No Store submission is made. Signing-based automatic installation is not enabled.

[Product and screenshots](https://notewll.myhai.org/) ? [User guide](https://github.com/sudheer-050/notewll/blob/v0.11.0/USER_GUIDE.md)

---

# Notewll 0.10.0 — Speak naturally. Keep the words that matter.

Local dictation, voice notes and meeting transcripts for Windows.

## The headline: two text modes

Choose Raw text to keep recognized words unchanged, or Modified text to remove fillers and repeated starts with basic formatting. Original text remains available for review.

## Everything new in this preview

- Raw text and Modified text are the only text modes. Raw text bypasses cleanup and writing rules; Modified text applies basic cleanup.

- General repeated-prefix and abandoned-start cleanup, straight/curly apostrophe matching and two text modes.
- Find & act across conversations, optional local semantic retrieval with source playback, extractive highlights and reviewable action items.
- Timestamped live bookmarks: Ctrl+Alt+1/2/3 for Important, Question and Follow up.
- Projects, tags and person filters; clear correction-rule scopes and undo through rule removal.
- Experimental enrolled-voice hands-free mode with an app allowlist, visible state, lock/device-change pause and Escape to stop.
- Exact-text PDF preview redaction. Personal notes can be excluded; source audio is not redacted or included.
- Opt-in encrypted daily snapshots, authentication/tamper checks, restore previews and existing-ID protection.
- Managed optional-feature storage information and install/remove actions. Unknown download/RAM measurements stay labeled unknown.
- Current screenshots and an illustrative cleanup animation; the existing customizable physics ball remains.

## Downloads

- **Notewll-Setup-0.10.0.exe**: full Windows x64 installer with standard offline English speech included. Run it to install or update, preserving notes/preferences.
- **Notewll-Setup.exe**: the same installer under a convenient filename.
- **Notewll-Small-Update.zip**: compact update files and instructions for an existing installation. Not a full installer.
- **SHA256SUMS-0.10.0.txt**: checksums for those assets.


## Evidence and preview limits

The text-mode update passed 164 automated checks, with 2 skipped checks and 2 excluded live microphone checks. Original text, saved settings and installer packaging were checked. Physical microphone capture and typing into target applications still require desktop acceptance. This is an unsigned Windows preview.

[Product, demo and screenshots](https://notewll.myhai.org/) · [User guide](https://github.com/sudheer-050/notewll/blob/main/USER_GUIDE.md) · [Source](https://github.com/sudheer-050/notewll)


---

## 0.10.0 - local hands-free preview (not yet published)

- Separate opt-in hands-free mode with local three-sample voice enrollment and conservative matching before transcription or typing.
- Always-on mic uses bounded phrase/pre-roll buffers; rejected and overflow speech are discarded. No automatic listening at launch.
- Escape, the listening ball and tray menu pause immediately; normal dictation and note/mic tasks pause this mode.
- Focus/physical input changes invalidate queued text, and a changed-target utterance is suppressed until silence. Direct append only; no focus stealing, UI Automation or paste fallback.
- Voice vectors are encrypted with Windows per-user DPAPI; enrollment audio is not saved. Optional local voice-matching setup is included; speech model/runtime remain bundled for standard use.
- Packaging, regression, encrypted storage, voice worker and limited held-out speaker checks pass. Physical microphone, recognition quality in real rooms and cross-app typing acceptance remain pending; no perfect speaker exclusion claim.

# Notewll 0.9.0 - Speak. Write. Make it yours.

Your next thought should not get stuck behind a keyboard. Notewll brings voice typing, personal notes and meeting recordings into one private Windows workspace - with a floating ball that has a personality of its own.

## One download. Ready for offline English speech.

Download **Notewll-Setup-0.9.0.exe**, open it, and install. This single file includes the Windows app, native speech runtime, English model and uninstaller. The standard installation needs no internet connection, Python, Docker, terminal commands or cloud account.

## Your voice. Your orbit.

- **Speak into your workflow.** Hold your chosen shortcut to dictate into the focused text field. Keep personal notes and meeting recordings in the same workspace.
- **A ball you can actually throw.** Drag, release, watch it bounce and roll to the bottom edge. Click to open the animated half-circle menu.
- **Make it yours.** Choose from 19 appearances: sports balls, solar-system worlds, or plain Color and Gradient. Pick any color from a live color range.
- **Choose your gravity.** Nine environments change the fall and airtime; a live bounce sample makes the difference visible.
- **Pick your scale.** Separate size controls for the ball and expanded menu. Tiles and icons grow with the menu.
- **Put your own image in orbit.** Choose an image from a local folder. It stays local and spins with the ball.
- **Keep the controls clear.** Black icons sit on round white tiles at 50% opacity. Live previews show the ball and expanded tray while you customize.

## Installation and compatibility

Windows 10/11 x64 with .NET Framework 4.8. English speech model included. A microphone is needed for microphone capture; computer-audio recording uses the Windows output device. Existing notes, recordings and preferences are preserved during upgrades.

This is an **unsigned Windows preview**. Optional enhanced recognition and meeting-voice models require their separate local setup/model downloads; they are not included in this installer. Recognition accuracy depends on the audio and model. No accuracy percentage, universal latency guarantee or signed automatic-update claim is made.

SHA256SUMS.txt accompanies the installer. Build and isolated offline-bundle checks are documented in verification/RELEASE_0.9.0.md.

---

# Floating ball customization - source update

This source update adds a click-to-open floating ball, an animated half-circle menu, black icons on 50%-opacity white round tiles, and gravity-driven throw/bounce/settling behavior. No fire or trail effects remain.

Preferences > Ball adds 19 appearances, nine gravity environments, live solid-color and gradient pickers, automatic bounce samples, separate closed/expanded percentage sizes, and local image overlays that rotate with the surface. Existing configurations retain moon/Earth/default-size settings.

Focused checks cover all 171 appearance/gravity combinations, saved preferences, custom colors, independent expanded sizes and icons, local image copying/removal/rotation, click behavior, screen-edge positioning and reduced motion. Publishing source does not publish a new installer or satisfy the separate speech-accuracy release gate described below.

# Notewll 0.8.1 - local accuracy candidate


Measured controls: no text on 21 synthetic non-speech clips and two saved empty clips. Thirteen speech replays finished with median 248 ms release latency; 12 finished within one second and one took 2,077 ms. These are warm backend replay timings, not physical microphone-to-keyboard measurements. True word error rate remains unknown without human-verified references.

117 automated checks passed; four live desktop checks were excluded. See verification/ACCURACY_0.8.1.md for evidence and remaining acceptance checks. Public release is blocked until reviewed accuracy references pass the release gate.

## What changed and improved

- Recognition: optional accurate dictation replaces the small Vosk shortcut recognizer with local CPU Parakeet. It processes speech during recording and stays warm between uses.
- Silence: neural speech detection suppresses recognition on non-speech. All 21 measured silence/noise controls returned no text, compared with four false raw outputs in the earlier recognizer controls.
- Measured recognition comparison: disagreement with saved Wispr hypotheses decreased from 15 to 10 word edits over 51 baseline words. Wispr output is not ground truth, so this is not a verified accuracy score or proof of superiority.
- Responsiveness: background recognition overlaps speaking; release timing includes outstanding work. Cancellation avoids waiting on the recognition lock.
- Consistency: Practice, file checks and recovery use the selected dictation engine. Accurate dictation and enhanced meeting notes have independent settings.
- Installation: updater checks folder write access before closing the app, backs up changed files and verifies payload hashes. Existing notes, recordings and preferences are preserved.
- Release checks: publication requires human-reviewed references and a passing accuracy gate. Default targets are at least 300 speech cases, 3,000 reference words and at most 3% word error rate.

## Known limits and availability

This is a source preview, not a published installer release. The one-second target is not met for every clip. Startup takes several seconds while the engine warms; wait for Ready. Physical microphone/shortcut typing and human-verified accuracy still require acceptance testing. Optional setup downloads model files; recognition runs locally. Basic mode remains available.

The following notes describe the historical 0.8.0 release.

# Notewll 0.8.0 - faster local dictation


- Shortcut dictation now recognizes speech every 250 ms while you speak, including when live insertion is disabled or held modifier keys delay typing.
- Silence, quick shortcut taps and empty recognition results return quietly to idle without warning popups, inserted text or clipboard changes.
- Playground preview no longer clears a computed result when an empty optional result is supplied.
- Existing notes, recordings, shortcuts and preferences are retained. Installer, application metadata and About now report 0.8.0.


Verification: 91 application, installer, speech-worker and regression checks passed; four live microphone/keyboard checks were excluded. Direct empty-result/cancellation checks passed too. The full installer embeds the exact verified 0.8.0 application. A cleanup-preview failure found during packaging was fixed and both preview checks now pass. Real microphone capture returns MMSYSERR 1 in this managed session, and keyboard injection is unavailable. Physical shortcut timing, cross-app insertion and recognition accuracy still need desktop acceptance. The installer is unsigned and the certificate-verified automatic updater remains unconfigured; install this preview manually from GitHub Releases.

See verification/STREAMING_DICTATION.md for the measured scope and remaining checks.

---

# Notewll 0.7.0

Windows x64, English-only, offline speech after initial setup download.

- PDF-only conversation export with readable scope previews and explicit participant-label wording. Original words remain read-only; external PDF copies are not tamper-proof.
- Responsive export, playback, storage and backup interfaces; separate retention and deleted-record recovery.
- Saved-record review separated from new recording controls; actual saved audio sources only, device/activity feedback and grouped actions.
- Apply/Cancel for device changes; permanent toolbar hiding and snooze respected across note actions.
- Compact Home, contextual recovery, consistent Notewll branding, improved themed tabs/dropdowns, searchable word/snippet forms and explicit correction saving.
- Standard, Chat, Email and conservative Code styles; user-controlled Practice and guided first-use checks.

Verification: 85 automated checks passed, four live checks excluded. Isolated UI checks preserve original words and preferences. See FIX_REPORT_0.7.0.md for all 38 review findings and remaining acceptance work.

The installer is unsigned because no code-signing certificate was provided. Published as an unsigned preview. Installation and live desktop acceptance have not been verified in this managed session. Real microphone/call capture, browser/terminal injection, mixed-DPI pointer behavior, Narrator and consented speech-accuracy comparison require a normal desktop session. The managed session denies those operations. No macOS/mobile/cloud sync release is included.


October 22, 2026 update: renamed the application to Notewll across the UI, setup, shortcuts, exports and documentation. Dictation uses direct typing without reading the target field or an automatic paste retry. Existing LocalDictation data and installation identifiers are retained for upgrades. Shortcut preferences are preserved. The Windows preview installer is unsigned; real cross-app insertion still needs desktop acceptance.
