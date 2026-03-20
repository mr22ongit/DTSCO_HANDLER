using System.Drawing;
using System.Windows.Forms;

namespace DSTCO
{
    // Dark cyberpunk themed context menu renderer
    public class CpMenuRenderer : ToolStripProfessionalRenderer
    {
        public CpMenuRenderer() : base(new CpColorTable()) { }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var g = e.Graphics;
            var rect = new Rectangle(Point.Empty, e.Item.Size);

            if (e.Item.Selected)
            {
                using var brush = new SolidBrush(Color.FromArgb(25, 0, 255, 200));
                g.FillRectangle(brush, rect);
                using var pen = new Pen(Color.FromArgb(50, 0, 255, 200));
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
            }
            else
            {
                using var brush = new SolidBrush(Color.FromArgb(15, 15, 20));
                g.FillRectangle(brush, rect);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var g = e.Graphics;
            using var pen = new Pen(Color.FromArgb(40, 0, 255, 200));
            int y = e.Item.Height / 2;
            g.DrawLine(pen, 4, y, e.Item.Width - 4, y);
        }
    }

    public class CpColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder => Color.FromArgb(0, 80, 65);
        public override Color MenuItemBorder => Color.FromArgb(0, 100, 80);
        public override Color MenuItemSelected => Color.FromArgb(20, 30, 28);
        public override Color MenuStripGradientBegin => Color.FromArgb(15, 15, 20);
        public override Color MenuStripGradientEnd => Color.FromArgb(15, 15, 20);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(20, 30, 28);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(20, 30, 28);
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(0, 40, 35);
        public override Color MenuItemPressedGradientEnd => Color.FromArgb(0, 40, 35);
        public override Color ImageMarginGradientBegin => Color.FromArgb(15, 15, 20);
        public override Color ImageMarginGradientMiddle => Color.FromArgb(15, 15, 20);
        public override Color ImageMarginGradientEnd => Color.FromArgb(15, 15, 20);
        public override Color SeparatorDark => Color.FromArgb(40, 0, 255, 200);
        public override Color SeparatorLight => Color.Transparent;
        public override Color ToolStripDropDownBackground => Color.FromArgb(15, 15, 20);
    }
}
