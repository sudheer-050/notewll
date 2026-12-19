using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Notewll
{
    sealed partial class SettingsForm
    {
        const int WmDpiChanged = 0x02E0;
        bool monitorScaleReady;
        float systemUiScale = 1;
        readonly ConditionalWeakTable<Font, Font> designFonts = new ConditionalWeakTable<Font, Font>();
        readonly Dictionary<float, Dictionary<Font, Font>> monitorFonts = new Dictionary<float, Dictionary<Font, Font>>();

        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();
        static float WindowDpi(IntPtr window)
        {
            uint dpi = GetDpiForWindow(window);
            return dpi == 0 ? 96 : dpi;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorWindowBounds { public int Left, Top, Right, Bottom; }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg != WmDpiChanged || !monitorScaleReady)
            {
                base.WndProc(ref message);
                return;
            }

            float next = (message.WParam.ToInt64() & 0xffff) / 96f;
            if (next <= 0 || next == uiScale) { base.WndProc(ref message); return; }
            var suggested = (MonitorWindowBounds)Marshal.PtrToStructure(message.LParam, typeof(MonitorWindowBounds));
            SuspendLayout();
            try
            {
                float ratio = next / uiScale;
                uiScale = next;
                Scale(new SizeF(ratio, ratio));
                ScaleHubFonts();
                base.WndProc(ref message);
                if (WindowState == FormWindowState.Normal)
                    Bounds = Rectangle.FromLTRB(suggested.Left, suggested.Top, suggested.Right, suggested.Bottom);
            }
            finally { ResumeLayout(true); }
            FitToScreen();
            LayoutFooter();
            foreach (var page in pages) if (page.Visible) LayoutPage(page);
        }

        // .NET Framework still renders the hub's point fonts using the system DPI.
        // Capture inherited fonts before assigning any new fonts to their parent controls.
        void ScaleHubFonts()
        {
            var controls = HubControls(this).Select(control => new { Control = control, Font = control.Font }).ToArray();
            float ratio = uiScale / systemUiScale;
            Dictionary<Font, Font> nextFonts;
            if (!monitorFonts.TryGetValue(uiScale, out nextFonts))
            {
                nextFonts = new Dictionary<Font, Font>();
                monitorFonts.Add(uiScale, nextFonts);
            }
            foreach (var item in controls)
            {
                Font original;
                if (!designFonts.TryGetValue(item.Font, out original)) original = item.Font;
                Font scaled;
                if (ratio == 1) scaled = original;
                else if (!nextFonts.TryGetValue(original, out scaled))
                {
                    scaled = new Font(original.FontFamily, original.SizeInPoints * ratio, original.Style, GraphicsUnit.Point, original.GdiCharSet, original.GdiVerticalFont);
                    designFonts.Add(scaled, original);
                    nextFonts.Add(original, scaled);
                }
                item.Control.Font = scaled;
            }
        }

        static IEnumerable<Control> HubControls(Control root)
        {
            yield return root;
            foreach (Control child in root.Controls)
                foreach (var control in HubControls(child)) yield return control;
        }
    }
}
