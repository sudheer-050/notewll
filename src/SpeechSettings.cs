using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Notewll
{
    // Optional local speech downloads: where they are, whether they are installed, and installing them.
    static class SpeechSetup
    {
        public static readonly string[] Features = { "Accurate", "Enhanced", "Multilingual" };
        const string AccurateRevision = "0bbb45a3365852604aef28b538a8f066f4ccaa85";
        static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        static string Whisper(string model) { return Path.Combine(Home, ".cache", "whisper", model + ".pt"); }
        static string AccurateModel { get { return Path.Combine(Home, ".cache", "huggingface", "hub", "models--istupakov--parakeet-tdt-0.6b-v2-onnx", "snapshots", AccurateRevision); } }
        public static string Title(string feature) { return feature == "Accurate" ? "Accurate English dictation" : feature == "Enhanced" ? "Enhanced meeting speech" : "Other languages"; }
        public static string Detail(string feature) { return feature == "Accurate" ? "Better live dictation in English. About 2.5 GB." : feature == "Enhanced" ? "Better meeting transcripts and speaker names. 500 MB." : "13 languages plus Detect language. About 150 MB."; }
        public static bool Installed(string feature, Config c)
        {
            if (String.IsNullOrWhiteSpace(c.QualityPython) || !File.Exists(c.QualityPython)) return false;
            if (feature == "Accurate") return Directory.Exists(AccurateModel);
            if (feature == "Enhanced") return File.Exists(Whisper("small.en"));
            return File.Exists(Whisper("base"));
        }
        static bool HasModule(string python, string module)
        {
            if (String.IsNullOrWhiteSpace(python) || !File.Exists(python)) return false;
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(python, "-c \"import " + module + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true }))
                {
                    p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(90000)) { try { p.Kill(); } catch { } return false; }
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }
        static void RunPython(string python, string code, string failure)
        {
            using (var p = Process.Start(new ProcessStartInfo(python, "-c \"" + code.Replace("\"", "\\\"") + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true }))
            {
                var error = p.StandardError.ReadToEndAsync(); p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(3600000)) { try { p.Kill(); } catch { } throw new IOException(failure + " It took too long."); }
                if (p.ExitCode != 0) throw new IOException(failure + " " + Tail(error.Result));
            }
        }
        public static string Tail(string text)
        {
            text = (text ?? "").Trim(); if (text.Length <= 300) return text;
            int cut = text.LastIndexOf('\n', text.Length - 300); return "..." + text.Substring(cut < 0 ? text.Length - 300 : cut + 1);
        }
        // Reuses a speech environment that already has the needed packages; otherwise builds Notewll's own one.
        // Returns the Python that now runs the feature.
        public static string Install(string feature, Config c)
        {
            string python = c.QualityPython;
            bool reuse = HasModule(python, feature == "Accurate" ? "onnx_asr" : "whisper");
            if (!reuse)
            {
                bool fresh = String.IsNullOrWhiteSpace(python) || !File.Exists(python);
                // A new environment must also carry the speech features already switched on, or they would stop working.
                NotesStorageDialog.RunSetup("setup_optional_speech.ps1", " -Feature " + feature + (!fresh && c.AccurateDictationEnabled && feature != "Accurate" ? " -IncludeAccurate" : "") + (!fresh && c.QualityEnabled && feature != "Enhanced" ? " -IncludeEnhanced" : ""));
                python = Path.Combine(Config.DirectoryPath, "SpeechRuntime", "Scripts", "python.exe");
                if (!File.Exists(python)) throw new IOException("The speech download did not finish. Check your internet connection and try again.");
                return python;
            }
            if (feature == "Accurate") RunPython(python, "from huggingface_hub import snapshot_download; snapshot_download('istupakov/parakeet-tdt-0.6b-v2-onnx', revision='" + AccurateRevision + "', allow_patterns=['config.json','vocab.txt','encoder-model.onnx','encoder-model.onnx.data','decoder_joint-model.onnx'])", "The accurate English model could not be downloaded.");
            else RunPython(python, "import whisper; whisper.load_model('" + (feature == "Enhanced" ? "small.en" : "base") + "', device='cpu')", "The speech model could not be downloaded.");
            return python;
        }
    }
    sealed partial class SettingsForm
    {
        // Everything optional Notewll can download, in one place: what it does, whether it is installed, install / repair / remove.
        static readonly string[] OptionalFeatures = { "Accurate", "Enhanced", "Multilingual", "SmartSearch", "VoiceMatching" };
        readonly Label[] featureStatus = new Label[5];
        readonly HubButton[] featureInstall = new HubButton[5], featureRemove = new HubButton[5];
        Label featureProgress; bool featureBusy;
        static string VoiceRoot { get { return Path.Combine(Config.DirectoryPath, "VoiceMatching"); } }
        static string FeatureTitle(string id) { return id == "SmartSearch" ? "Smart search" : id == "VoiceMatching" ? "Voice matching" : SpeechSetup.Title(id); }
        static string FeatureDetail(string id)
        {
            return id == "SmartSearch" ? "Finds notes by meaning, not just exact words." : id == "VoiceMatching" ? "Lets hands-free mode type only your voice." : SpeechSetup.Detail(id);
        }
        bool FeatureInstalled(string id)
        {
            if (id == "SmartSearch") return NotesStorageDialog.SemanticInstalled;
            if (id == "VoiceMatching") return File.Exists(Path.Combine(VoiceRoot, "Scripts", "python.exe"));
            return SpeechSetup.Installed(id, source);
        }
        void BuildSpeechTab()
        {
            var page = SettingsTab("Speech");
            BuildSpeechLanguages(page, 16);
            Label(page, "Speech engine", 20, 168, 620, 26, 11, true, Ink);
            Setting(page, accurateMode, 202); Setting(page, quality, 238);
            Label(page, "Each one needs its download in Preferences > Optional features. Wait for Ready before dictating.", 20, 276, 620, 48, 9, false, Muted);
            Button(page, "Optional features", 20, 330, 220, (s, e) => SelectSettingsCategory("Optional features"));
            testStt.Text = "Check speech engine"; testStt.SetBounds(256, 330, 220, 38); page.Controls.Add(testStt);
        }
        void BuildFeaturesTab()
        {
            var page = SettingsTab("Optional features");
            Label(page, "Optional features", 20, 16, 620, 28, 11, true, Ink);
            Label(page, "English dictation works without any of these. Each one downloads once and then runs on this PC. Downloads need Python 3.10 or later.", 20, 48, 620, 48, 9, false, Muted);
            for (int i = 0; i < OptionalFeatures.Length; i++)
            {
                int index = i, top = 108 + i * 78; string id = OptionalFeatures[i];
                Label(page, FeatureTitle(id), 20, top, 300, 24, 10, true, Ink);
                featureStatus[i] = Label(page, "", 20, top + 26, 300, 44, 9, false, Muted);
                featureInstall[i] = Button(page, "Download", 330, top + 8, 150, (s, e) => InstallFeature(index));
                if (id == "SmartSearch" || id == "VoiceMatching") featureRemove[i] = Button(page, "Remove", 492, top + 8, 148, (s, e) => RemoveFeature(index));
            }
            featureProgress = Label(page, "", 20, 108 + OptionalFeatures.Length * 78, 620, 48, 9, false, Muted);
            RefreshFeatures();
        }
        void RefreshFeatures()
        {
            for (int i = 0; i < OptionalFeatures.Length; i++)
            {
                if (featureStatus[i] == null) return;
                string id = OptionalFeatures[i]; bool installed = FeatureInstalled(id);
                featureStatus[i].Text = (installed ? "Installed. " : "Not installed. ") + FeatureDetail(id);
                featureInstall[i].Text = installed ? "Repair" : "Download"; featureInstall[i].Enabled = !featureBusy;
                if (featureRemove[i] != null) featureRemove[i].Enabled = installed && !featureBusy;
            }
        }
        async void InstallFeature(int index)
        {
            if (featureBusy) return;
            string id = OptionalFeatures[index]; featureBusy = true; RefreshFeatures();
            featureProgress.ForeColor = Ink; featureProgress.Text = "Downloading " + FeatureTitle(id).ToLowerInvariant() + ". This can take several minutes; keep Notewll open.";
            try
            {
                if (id == "SmartSearch") await Task.Run(() => NotesStorageDialog.RunSetup("setup_semantic.ps1"));
                else if (id == "VoiceMatching") { if (PauseHandsFree != null) PauseHandsFree(); await Task.Run(() => NotesStorageDialog.RunSetup("setup_handsfree.ps1")); }
                else
                {
                    var draft = source.Copy();
                    string python = await Task.Run(() => SpeechSetup.Install(id, draft));
                    source.QualityPython = python; var saved = Config.Load(); saved.QualityPython = python; saved.Save();
                    // Switch the feature on in the form; Save preferences keeps it.
                    if (id == "Accurate") accurateMode.Checked = true;
                    else if (id == "Enhanced") quality.Checked = true;
                    else if (speechLanguage.SelectedIndex == 0) speechLanguage.SelectedIndex = Array.IndexOf(SpeechLanguages.Codes, "auto");
                }
                featureProgress.ForeColor = Muted;
                featureProgress.Text = FeatureTitle(id) + " is installed. " + (dirty ? "Select Save preferences to start using it." : "Ready to use.");
            }
            catch (Exception ex) { featureProgress.ForeColor = Ink; featureProgress.Text = "Download failed: " + SpeechSetup.Tail(ex.Message); }
            finally { featureBusy = false; if (!IsDisposed) RefreshFeatures(); }
        }
        async void RemoveFeature(int index)
        {
            string id = OptionalFeatures[index]; if (featureBusy) return;
            if (MessageBox.Show(this, "Remove " + FeatureTitle(id).ToLowerInvariant() + "? Notes, recordings and your voice profile are kept. You can download it again later.", "Remove optional feature", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            featureBusy = true; RefreshFeatures();
            try
            {
                if (id == "SmartSearch") await Task.Run(() => NotesData.DeleteTree(SemanticSearch.Root, Config.DirectoryPath));
                else await Task.Run(() => { MyVoiceMatcher.Shutdown(); NotesData.DeleteTree(VoiceRoot, Config.DirectoryPath); });
                featureProgress.ForeColor = Muted; featureProgress.Text = FeatureTitle(id) + " removed.";
            }
            catch (Exception ex) { featureProgress.ForeColor = Ink; featureProgress.Text = ex.Message; }
            finally { featureBusy = false; if (!IsDisposed) RefreshFeatures(); }
        }
    }
}
