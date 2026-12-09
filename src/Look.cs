// Bark Park - how it looks: text size, high contrast, and the dog pictures.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>White on black menus.</summary>
    class BlackColors : ProfessionalColorTable
    {
        static readonly Color Black = Color.Black, Blue = Color.FromArgb(0, 0, 150);
        public BlackColors() { UseSystemColors = false; }
        public override Color MenuStripGradientBegin { get { return Black; } }
        public override Color MenuStripGradientEnd { get { return Black; } }
        public override Color ToolStripDropDownBackground { get { return Black; } }
        public override Color ImageMarginGradientBegin { get { return Black; } }
        public override Color ImageMarginGradientMiddle { get { return Black; } }
        public override Color ImageMarginGradientEnd { get { return Black; } }
        public override Color MenuBorder { get { return Color.White; } }
        public override Color MenuItemBorder { get { return Color.White; } }
        public override Color MenuItemSelected { get { return Blue; } }
        public override Color MenuItemSelectedGradientBegin { get { return Blue; } }
        public override Color MenuItemSelectedGradientEnd { get { return Blue; } }
        public override Color MenuItemPressedGradientBegin { get { return Blue; } }
        public override Color MenuItemPressedGradientMiddle { get { return Blue; } }
        public override Color MenuItemPressedGradientEnd { get { return Blue; } }
        public override Color SeparatorDark { get { return Color.White; } }
        public override Color SeparatorLight { get { return Color.White; } }
        public override Color CheckBackground { get { return Blue; } }
        public override Color CheckSelectedBackground { get { return Blue; } }
        public override Color CheckPressedBackground { get { return Blue; } }
        public override Color ButtonSelectedHighlight { get { return Blue; } }
    }

    static class Look
    {
        /// <summary>0 normal, 1 larger, 2 largest.</summary>
        public static int Size;
        public static bool High;

        public static float MainPoints { get { return Size == 2 ? 20f : Size == 1 ? 15f : 11f; } }
        public static float DialogPoints { get { return Size == 2 ? 16f : Size == 1 ? 12f : SystemFonts.MessageBoxFont.Size; } }
        /// <summary>How much bigger than normal windows and columns are drawn.</summary>
        public static float Scale { get { return Size == 2 ? 1.8f : Size == 1 ? 1.35f : 1f; } }

        /// <summary>Windows' own high contrast theme already sets the colors, so it is left alone.</summary>
        static bool Own { get { return SystemInformation.HighContrast; } }

        public static void Theme(Control c)
        {
            if (Own) return;
            c.SuspendLayout();
            Paint(c);
            c.ResumeLayout();
        }

        static void Paint(Control c)
        {
            if (High)
            {
                c.BackColor = Color.Black;
                c.ForeColor = Color.White;
            }
            else
            {
                c.ResetBackColor();
                c.ResetForeColor();
                var text = c as TextBoxBase;
                if (text != null) { text.BackColor = text.ReadOnly ? SystemColors.Control : SystemColors.Window; text.ForeColor = SystemColors.WindowText; }
                if (c is ListBox || c is ComboBox) { c.BackColor = SystemColors.Window; c.ForeColor = SystemColors.WindowText; }
            }
            var b = c as Button;
            if (b != null)
            {
                b.FlatStyle = High ? FlatStyle.Flat : FlatStyle.Standard;
                b.FlatAppearance.BorderColor = Color.White;
                b.FlatAppearance.BorderSize = High ? 2 : 1;
            }
            var menu = c as MenuStrip;
            if (menu != null)
            {
                if (High) menu.Renderer = new ToolStripProfessionalRenderer(new BlackColors());
                else menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
                foreach (ToolStripItem i in menu.Items) PaintItem(i);
            }
            foreach (Control child in c.Controls) Paint(child);
        }

        static void PaintItem(ToolStripItem i)
        {
            i.BackColor = High ? Color.Black : SystemColors.Control;
            i.ForeColor = High ? Color.White : SystemColors.ControlText;
            var m = i as ToolStripMenuItem;
            if (m == null) return;
            m.DropDown.BackColor = High ? Color.Black : SystemColors.Menu;
            m.DropDown.ForeColor = High ? Color.White : SystemColors.MenuText;
            foreach (ToolStripItem d in m.DropDownItems) PaintItem(d);
        }

        /// <summary>A cartoon dog face, drawn here so there is nothing to download. Sleepy has closed eyes.</summary>
        public static Bitmap Dog(int size, bool sleepy)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float s = size;
                Func<float, float, float, float, RectangleF> box = (cx, cy, rx, ry) => new RectangleF((cx - rx) * s, (cy - ry) * s, 2 * rx * s, 2 * ry * s);
                using (var brown = new SolidBrush(Color.FromArgb(120, 76, 40)))
                using (var tan = new SolidBrush(Color.FromArgb(196, 140, 84)))
                using (var cream = new SolidBrush(Color.FromArgb(250, 236, 214)))
                using (var dark = new SolidBrush(Color.FromArgb(40, 28, 24)))
                using (var pink = new SolidBrush(Color.FromArgb(236, 112, 130)))
                using (var pen = new Pen(Color.FromArgb(40, 28, 24), Math.Max(2f, s / 40f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.FillEllipse(brown, box(.17f, .38f, .12f, .24f));
                    g.FillEllipse(brown, box(.83f, .38f, .12f, .24f));
                    g.FillEllipse(tan, box(.5f, .52f, .34f, .36f));
                    g.FillEllipse(cream, box(.5f, .68f, .21f, .17f));
                    if (!sleepy) g.FillEllipse(pink, box(.5f, .86f, .07f, .1f));
                    g.FillEllipse(dark, box(.5f, .58f, .07f, .05f));
                    g.DrawArc(pen, (.5f - .08f) * s, .6f * s, .08f * s, .1f * s, 0, 180);
                    g.DrawArc(pen, .5f * s, .6f * s, .08f * s, .1f * s, 0, 180);
                    if (sleepy)
                    {
                        g.DrawArc(pen, .3f * s, .38f * s, .13f * s, .07f * s, 0, 180);
                        g.DrawArc(pen, .57f * s, .38f * s, .13f * s, .07f * s, 0, 180);
                    }
                    else
                    {
                        g.FillEllipse(dark, box(.37f, .42f, .045f, .055f));
                        g.FillEllipse(dark, box(.63f, .42f, .045f, .055f));
                    }
                }
            }
            return bmp;
        }
    }
}
