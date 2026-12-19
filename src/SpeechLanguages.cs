using System;
using System.IO;
using System.Windows.Forms;
namespace Notewll
{
    static class SpeechLanguages
    {
        public static readonly string[] Codes = { "en", "auto", "es", "fr", "de", "it", "pt", "hi", "te", "ta", "ja", "ko", "zh", "ar" };
        public static readonly string[] Names = { "English (bundled)", "Detect language (local model)", "Spanish", "French", "German", "Italian", "Portuguese", "Hindi", "Telugu", "Tamil", "Japanese", "Korean", "Chinese", "Arabic" };
        public static bool Ready(Config c) { return File.Exists(c.QualityPython) && File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "whisper", "base.pt")); }
    }
    sealed partial class SettingsForm
    {
        readonly ComboBox speechLanguage = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Speech language" };
        void BuildSpeechLanguages(Panel page, int top)
        {
            Label(page, "Speech language", 20, top, 620, 26, 11, true, Ink);
            speechLanguage.Items.AddRange(SpeechLanguages.Names); speechLanguage.SelectedIndex = Array.IndexOf(SpeechLanguages.Codes, source.SpeechLanguage); Setting(page, speechLanguage, top + 34);
            Label(page, "Languages other than English need the Other languages download in Preferences > Optional features. Their text appears after you release the shortcut, and English cleanup is skipped.", 20, top + 80, 620, 50, 9, false, Muted);
            speechLanguage.SelectedIndexChanged += (s, e) => MarkDirty();
        }
    }
}
