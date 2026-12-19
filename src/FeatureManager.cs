using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Notewll
{
    static partial class NotesStorageDialog
    {
        internal static void RunSetup(string name, string arguments = "")
        {
            string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "engine", name); if (!File.Exists(script)) throw new IOException("Setup script missing.");
            using (var process = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -DataRoot \"" + Config.DirectoryPath + "\"" + arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
            {
                var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync(); if (!process.WaitForExit(3600000)) { process.Kill(); throw new IOException("Setup timed out."); } Task.WaitAll(output, error); if (process.ExitCode != 0) throw new IOException("Setup failed: " + SpeechSetup.Tail(error.Result));
            }
        }
        internal static bool SemanticInstalled { get { return File.Exists(SemanticSearch.Python) && Directory.Exists(Path.Combine(SemanticSearch.Root, "model")); } }
    }
}
