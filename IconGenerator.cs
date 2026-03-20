using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DSTCO
{
    public static class IconGenerator
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        // Generate a cyberpunk-themed icon programmatically
        public static Icon CreateCyberpunkIcon(int size = 64)
        {
            using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Black background
            g.Clear(Color.FromArgb(10, 10, 10));

            int cx = size / 2;
            int cy = size / 2;
            int r = size / 2 - 4;

            // Outer ring — neon cyan
            using var ringPen = new Pen(Color.FromArgb(0, 255, 200), 2.5f);
            g.DrawEllipse(ringPen, cx - r, cy - r, r * 2, r * 2);

            // Inner hex shape — cyberpunk style
            var hexPoints = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = (float)(i * 60 - 90) * (float)Math.PI / 180f;
                hexPoints[i] = new PointF(
                    cx + (float)Math.Cos(angle) * (r * 0.6f),
                    cy + (float)Math.Sin(angle) * (r * 0.6f));
            }
            using var hexPen = new Pen(Color.FromArgb(255, 0, 100), 1.5f);
            g.DrawPolygon(hexPen, hexPoints);

            // Shield / skull cross — the "kill" symbol
            // Vertical line
            using var crossPen = new Pen(Color.FromArgb(0, 255, 200), 2f);
            g.DrawLine(crossPen, cx, cy - r * 0.35f, cx, cy + r * 0.35f);
            // Horizontal line
            g.DrawLine(crossPen, cx - r * 0.25f, cy - r * 0.1f, cx + r * 0.25f, cy - r * 0.1f);

            // "X" marks — kill indicators in corners
            using var xPen = new Pen(Color.FromArgb(255, 50, 50), 1.5f);
            float xOff = r * 0.7f;
            float xSize = r * 0.12f;
            // Top-right X
            g.DrawLine(xPen, cx + xOff - xSize, cy - xOff + xSize, cx + xOff + xSize, cy - xOff - xSize);
            g.DrawLine(xPen, cx + xOff + xSize, cy - xOff + xSize, cx + xOff - xSize, cy - xOff - xSize);

            // Scan lines effect
            using var scanPen = new Pen(Color.FromArgb(20, 0, 255, 200), 1f);
            for (int y = 4; y < size; y += 4)
            {
                g.DrawLine(scanPen, 0, y, size, y);
            }

            // "D" letter — stylized
            using var font = new Font("Consolas", size * 0.28f, FontStyle.Bold);
            using var brush = new SolidBrush(Color.FromArgb(0, 255, 200));
            var textSize = g.MeasureString("D", font);
            g.DrawString("D", font, brush, cx - textSize.Width / 2, cy - textSize.Height / 2 + r * 0.05f);

            // Corner accents — neon pink
            using var accentPen = new Pen(Color.FromArgb(255, 0, 100), 1.5f);
            int a = 6;
            // Top-left
            g.DrawLine(accentPen, 2, 2, 2 + a, 2);
            g.DrawLine(accentPen, 2, 2, 2, 2 + a);
            // Top-right
            g.DrawLine(accentPen, size - 3, 2, size - 3 - a, 2);
            g.DrawLine(accentPen, size - 3, 2, size - 3, 2 + a);
            // Bottom-left
            g.DrawLine(accentPen, 2, size - 3, 2 + a, size - 3);
            g.DrawLine(accentPen, 2, size - 3, 2, size - 3 - a);
            // Bottom-right
            g.DrawLine(accentPen, size - 3, size - 3, size - 3 - a, size - 3);
            g.DrawLine(accentPen, size - 3, size - 3, size - 3, size - 3 - a);

            // Glow effect on outer ring
            using var glowPen = new Pen(Color.FromArgb(30, 0, 255, 200), 5f);
            g.DrawEllipse(glowPen, cx - r, cy - r, r * 2, r * 2);

            IntPtr hIcon = bmp.GetHicon();
            var icon = (Icon)Icon.FromHandle(hIcon).Clone();
            DestroyIcon(hIcon);
            return icon;
        }

        // Create a small 16x16 tray icon
        public static Icon CreateTrayIcon()
        {
            return CreateCyberpunkIcon(16);
        }
    }
}
