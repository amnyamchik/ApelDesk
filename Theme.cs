using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ApelDesk
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(22, 17, 36);
        public static readonly Color Card = Color.FromArgb(36, 28, 58);
        public static readonly Color Field = Color.FromArgb(56, 44, 88);
        public static readonly Color Fore = Color.FromArgb(242, 242, 245);
        public static readonly Color Muted = Color.FromArgb(176, 164, 210);
        public static readonly Color Accent = Color.FromArgb(139, 92, 246); // фиолетовый

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        public static void DarkTitle(Form form)
        {
            int on = 1;
            DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
        }

        public static void Round(Control c, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2, w = c.Width - d, h = c.Height - d;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w, 0, d, d, 270, 90);
            path.AddArc(w, h, d, d, 0, 90);
            path.AddArc(0, h, d, d, 90, 90);
            path.CloseFigure();
            c.Region = new Region(path);
        }
    }
}