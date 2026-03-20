using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DSTCO
{
    // Cyberpunk-styled banner control
    public class CpBanner : Control
    {
        public CpBanner()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 50;
            Dock = DockStyle.Top;
            BackColor = Color.FromArgb(8, 8, 8);
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int w = Width;
            int h = Height;

            // Background gradient — dark with subtle cyan tint
            using var bgBrush = new LinearGradientBrush(
                new Point(0, 0), new Point(w, 0),
                Color.FromArgb(5, 15, 15), Color.FromArgb(15, 5, 10));
            g.FillRectangle(bgBrush, 0, 0, w, h);

            // Scan lines
            using var scanPen = new Pen(Color.FromArgb(15, 0, 255, 200), 1);
            for (int y = 0; y < h; y += 3)
                g.DrawLine(scanPen, 0, y, w, y);

            // Top border line — neon cyan
            using var topPen = new Pen(Color.FromArgb(0, 255, 200), 2);
            g.DrawLine(topPen, 0, 1, w, 1);

            // Bottom border — pink
            using var botPen = new Pen(Color.FromArgb(255, 0, 100), 1);
            g.DrawLine(botPen, 0, h - 1, w, h - 1);

            // Corner brackets
            using var cornerPen = new Pen(Color.FromArgb(255, 0, 100), 2);
            int c = 12;
            g.DrawLine(cornerPen, 4, 4, 4 + c, 4);
            g.DrawLine(cornerPen, 4, 4, 4, 4 + c);
            g.DrawLine(cornerPen, w - 5, 4, w - 5 - c, 4);
            g.DrawLine(cornerPen, w - 5, 4, w - 5, 4 + c);
            g.DrawLine(cornerPen, 4, h - 5, 4 + c, h - 5);
            g.DrawLine(cornerPen, 4, h - 5, 4, h - 5 - c);
            g.DrawLine(cornerPen, w - 5, h - 5, w - 5 - c, h - 5);
            g.DrawLine(cornerPen, w - 5, h - 5, w - 5, h - 5 - c);

            // Main title
            using var titleFont = new Font("Consolas", 18, FontStyle.Bold);
            using var titleBrush = new SolidBrush(Color.FromArgb(0, 255, 200));
            string title = "DTSCO_HANDLER";
            var titleSize = g.MeasureString(title, titleFont);
            float tx = w / 2f - titleSize.Width / 2f;
            float ty = h / 2f - titleSize.Height / 2f;

            // Glow behind text
            using var glowBrush = new SolidBrush(Color.FromArgb(25, 0, 255, 200));
            g.DrawString(title, titleFont, glowBrush, tx - 1, ty - 1);
            g.DrawString(title, titleFont, glowBrush, tx + 1, ty + 1);

            // Main text
            g.DrawString(title, titleFont, titleBrush, tx, ty);

            // Subtitle / tagline
            using var subFont = new Font("Consolas", 7);
            using var subBrush = new SolidBrush(Color.FromArgb(150, 255, 0, 100));
            string sub = "[ SYSTEM GUARDIAN // TELEMETRY TERMINATOR ]";
            var subSize = g.MeasureString(sub, subFont);
            g.DrawString(sub, subFont, subBrush, w / 2f - subSize.Width / 2f, ty + titleSize.Height - 4);

            // Decorative lines left/right of title
            using var decoPen = new Pen(Color.FromArgb(60, 0, 255, 200), 1);
            float lineY = h / 2f;
            g.DrawLine(decoPen, 25, lineY, tx - 10, lineY);
            g.DrawLine(decoPen, tx + titleSize.Width + 10, lineY, w - 25, lineY);

            // Hex dots
            using var dotBrush = new SolidBrush(Color.FromArgb(0, 255, 200));
            g.FillEllipse(dotBrush, 20, lineY - 2, 4, 4);
            g.FillEllipse(dotBrush, w - 24, lineY - 2, 4, 4);
        }
    }

    // Text-based status bar — cyberpunk style: LABEL [VALUE]
    public class CpStatusBar : Control
    {
        private float _value = 0;
        private float _maxValue = 100;
        private string _label = "CPU";
        private string _unit = "%";
        private bool _isToggle = false;
        private bool _toggleState = false;
        private Color _accentColor = Color.FromArgb(0, 255, 200);
        private int _barWidth = 120;

        public float Value { get => _value; set { _value = value; Invalidate(); } }
        public float MaxValue { get => _maxValue; set { _maxValue = value; Invalidate(); } }
        public new string Label { get => _label; set { _label = value; Invalidate(); } }
        public string Unit { get => _unit; set { _unit = value; Invalidate(); } }
        public bool IsToggle { get => _isToggle; set { _isToggle = value; Invalidate(); } }
        public bool ToggleState { get => _toggleState; set { _toggleState = value; Invalidate(); } }
        public Color AccentColor { get => _accentColor; set { _accentColor = value; Invalidate(); } }
        public int BarWidth { get => _barWidth; set { _barWidth = value; Invalidate(); } }

        public CpStatusBar()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(280, 22);
            BackColor = Color.FromArgb(18, 18, 18);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using var labelFont = new Font("Consolas", 9, FontStyle.Bold);
            using var valueFont = new Font("Consolas", 9);

            // Label
            using var labelBrush = new SolidBrush(Color.FromArgb(180, 180, 180));
            g.DrawString(_label, labelFont, labelBrush, 4, 2);

            var labelSize = g.MeasureString(_label, labelFont);
            int barX = (int)labelSize.Width + 10;

            if (_isToggle)
            {
                // Toggle display: LABEL [ON] or LABEL [OFF]
                string stateText = _toggleState ? " ON " : " OFF";
                Color stateColor = _toggleState ? Color.FromArgb(0, 255, 200) : Color.FromArgb(255, 50, 50);
                Color bgColor = _toggleState ? Color.FromArgb(0, 40, 35) : Color.FromArgb(40, 10, 10);

                using var bgBrush = new SolidBrush(bgColor);
                g.FillRectangle(bgBrush, barX, 2, 45, 17);

                using var borderPen = new Pen(stateColor, 1);
                g.DrawRectangle(borderPen, barX, 2, 45, 17);

                using var stateBrush = new SolidBrush(stateColor);
                g.DrawString(stateText, valueFont, stateBrush, barX + 2, 2);
            }
            else
            {
                // Bar display: LABEL [########----] 75%
                float pct = _maxValue > 0 ? Math.Clamp(_value / _maxValue, 0, 1) : 0;
                int filledWidth = (int)(_barWidth * pct);

                // Bar background
                using var bgBrush = new SolidBrush(Color.FromArgb(25, 25, 25));
                g.FillRectangle(bgBrush, barX, 3, _barWidth, 15);

                // Bar border
                using var borderPen = new Pen(Color.FromArgb(50, 50, 50), 1);
                g.DrawRectangle(borderPen, barX, 3, _barWidth, 15);

                // Filled portion — color shifts based on value
                Color fillColor;
                if (pct > 0.85f) fillColor = Color.FromArgb(255, 50, 50);
                else if (pct > 0.60f) fillColor = Color.FromArgb(255, 200, 0);
                else fillColor = _accentColor;

                if (filledWidth > 0)
                {
                    using var fillBrush = new SolidBrush(fillColor);
                    g.FillRectangle(fillBrush, barX + 1, 4, filledWidth - 1, 13);

                    // Pipe segments for texture ||||||||
                    using var pipePen = new Pen(Color.FromArgb(60, 0, 0, 0), 1);
                    for (int x = barX + 3; x < barX + filledWidth; x += 3)
                        g.DrawLine(pipePen, x, 4, x, 17);
                }

                // Value text after bar
                string valText = $"{_value:F0}{_unit}";
                using var valBrush = new SolidBrush(fillColor);
                g.DrawString(valText, valueFont, valBrush, barX + _barWidth + 5, 2);
            }
        }
    }
}
