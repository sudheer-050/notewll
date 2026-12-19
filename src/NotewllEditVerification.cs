using System;
using System.Linq;
using System.Windows.Forms;

namespace Notewll
{
    static class NotewllEditVerification
    {
        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        public static void Run()
        {
            const string original = "def clean(value):\n    return value.strip()\n";
            string requested = NotewllEdit.ApplyReplacements(original, new[] { new NotewllEdit.Replacement
            {
                before = "    return value.strip()",
                after = "    if not value:\n        return \"\"\n    return value.strip()"
            } });
            Require(requested == "def clean(value):\n    if not value:\n        return \"\"\n    return value.strip()\n",
                "A targeted edit changed surrounding code.");
            bool rejected = false;
            try { NotewllEdit.ApplyReplacements("same\nsame\n", new[] { new NotewllEdit.Replacement { before = "same", after = "new" } }); }
            catch (InvalidOperationException) { rejected = true; }
            Require(rejected, "An ambiguous edit was accepted.");
            var answer = NotewllEdit.Parse("{\"kind\":\"answer\",\"answer\":\"A short explanation.\"}", original);
            Require(answer.answer == "A short explanation." && answer.code == null, "An answer became code.");
            var plan = PromptCrafter.PlanForShortcut("Claude is a project name in this request", "notepad", "", null,
                PromptCrafter.ShippedGuides(), false);
            Require(plan.Guide.Name == "General AI" && plan.Text.StartsWith("Claude is"), "Direct Prompt mode consumed a wake word.");
            Require(!new Config().EditPluginEnabled, "The plugin must be opt-in.");
            Require(NotewllEdit.Command("Apply this change.") == "apply this change", "Voice approval parsing failed.");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var dock = new FloatingDock())
            {
                dock.SetEditMode(true, EditMode.Coding);
                dock.SetExpanded(true, true);
                Require(dock.Controls.Cast<Control>().Any(c => c.AccessibleName == "Notewll Edit mode: Coding"), "The coding mode button was missing.");
                dock.SetEditMode(false, EditMode.Regular);
                Require(!dock.Controls.Cast<Control>().Any(c => (c.AccessibleName ?? "").StartsWith("Notewll Edit mode")), "Disabling the plugin left the button in the toolbar.");
            }
            using (var review = new NotewllEditReview(EditMode.Coding, null, original, "Light", () => {}, () => {}, () => {}, () => {}))
            {
                review.Show(); Application.DoEvents();
                review.SetDraft(requested);
                review.SetAlternative("A broader version can use a default value.");
                review.SetAlternativeDraft("def clean(value=''):\n    return (value or '').strip()\n");
                Require(review.Draft.Contains("value=''") && review.Pending, "The alternative was lost.");
                review.ToggleAlternativeDraft();
                Require(review.Draft == requested && review.Pending, "Switching alternatives lost the requested edit.");
                review.Reject();
                Require(!review.Pending && review.Draft == original, "Keep original left a change pending.");
            }
            Console.WriteLine("NOTEWLL_EDIT_PASS");
        }

    }
}
