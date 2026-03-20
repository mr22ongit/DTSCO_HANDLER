using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DSTCO
{
    // Custom arc gauge control — racing dashboard style
    public class GaugeControl : Control
    {
        private float _value = 0;
        private float _minValue = 0;
        private float _maxValue = 100;
        private string _label = "";
        private string _unit = "%";
        private Color _gaugeColor = Color.FromArgb(0, 200, 0);
        private Color _warningColor = Color.FromArgb(255, 200, 0);
        private Color _dangerColor = Color.FromArgb(255, 50, 50);
        private float _warningThreshold = 60;
        private float _dangerThreshold = 85;

        public float Value
        {
            get => _value;
            set { _value = Math.Clamp(value, _minValue, _maxValue); Invalidate(); }
        }

        public float MinValue { get => _minValue; set { _minValue = value; Invalidate(); } }
        public float MaxValue { get => _maxValue; set { _maxValue = value; Invalidate(); } }
        public string Label { get => _label; set { _label = value; Invalidate(); } }
        public string Unit { get => _unit; set { _unit = value; Invalidate(); } }
        public Color GaugeColor { get => _gaugeColor; set { _gaugeColor = value; Invalidate(); } }
        public Color WarningColor { get => _warningColor; set { _warningColor = value; Invalidate(); } }
        public Color DangerColor { get => _dangerColor; set { _dangerColor = value; Invalidate(); } }
        public float WarningThreshold { get => _warningThreshold; set { _warningThreshold = value; Invalidate(); } }
        public float DangerThreshold { get => _dangerThreshold; set { _dangerThreshold = value; Invalidate(); } }

        public GaugeControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(140, 140);
            BackColor = Color.FromArgb(18, 18, 18);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int padding = 8;
            int size = Math.Min(Width, Height) - padding * 2;
            int cx = Width / 2;
            int cy = Height / 2;
            var rect = new Rectangle(cx - size / 2, cy - size / 2, size, size);

            // Arc parameters: 220 degrees sweep, starting at 160 degrees
            float startAngle = 150;
            float sweepAngle = 240;
            float pct = (_value - _minValue) / (_maxValue - _minValue);

            // Background arc (dark)
            using var bgPen = new Pen(Color.FromArgb(50, 50, 50), 8);
            bgPen.StartCap = LineCap.Round;
            bgPen.EndCap = LineCap.Round;
            g.DrawArc(bgPen, rect, startAngle, sweepAngle);

            // Tick marks
            for (int i = 0; i <= 10; i++)
            {
                float tickPct = i / 10f;
                float tickAngle = startAngle + sweepAngle * tickPct;
                float rad = tickAngle * (float)Math.PI / 180f;
                float outerR = size / 2f;
                float innerR = outerR - (i % 5 == 0 ? 14 : 8);

                float x1 = cx + (float)Math.Cos(rad) * innerR;
                float y1 = cy + (float)Math.Sin(rad) * innerR;
                float x2 = cx + (float)Math.Cos(rad) * outerR;
                float y2 = cy + (float)Math.Sin(rad) * outerR;

                using var tickPen = new Pen(Color.FromArgb(100, 100, 100), i % 5 == 0 ? 2 : 1);
                g.DrawLine(tickPen, x1, y1, x2, y2);
            }

            // Determine color based on thresholds
            Color arcColor;
            float pctOfRange = pct * 100;
            if (pctOfRange >= _dangerThreshold)
                arcColor = _dangerColor;
            else if (pctOfRange >= _warningThreshold)
                arcColor = _warningColor;
            else
                arcColor = _gaugeColor;

            // Value arc
            if (pct > 0.001f)
            {
                float valueSweep = sweepAngle * pct;
                using var valPen = new Pen(arcColor, 8);
                valPen.StartCap = LineCap.Round;
                valPen.EndCap = LineCap.Round;
                g.DrawArc(valPen, rect, startAngle, valueSweep);
            }

            // Needle
            float needleAngle = startAngle + sweepAngle * pct;
            float needleRad = needleAngle * (float)Math.PI / 180f;
            float needleLen = size / 2f - 20;
            float nx = cx + (float)Math.Cos(needleRad) * needleLen;
            float ny = cy + (float)Math.Sin(needleRad) * needleLen;

            using var needlePen = new Pen(Color.White, 2);
            g.DrawLine(needlePen, cx, cy, nx, ny);

            // Center dot
            using var centerBrush = new SolidBrush(arcColor);
            g.FillEllipse(centerBrush, cx - 5, cy - 5, 10, 10);

            // Value text
            string valText = _value.ToString(_value >= 100 ? "F0" : "F1");
            using var valFont = new Font("Consolas", 14, FontStyle.Bold);
            using var valBrush = new SolidBrush(arcColor);
            var valSize = g.MeasureString(valText, valFont);
            g.DrawString(valText, valFont, valBrush, cx - valSize.Width / 2, cy + 12);

            // Unit text
            using var unitFont = new Font("Consolas", 7);
            using var unitBrush = new SolidBrush(Color.FromArgb(150, 150, 150));
            var unitSize = g.MeasureString(_unit, unitFont);
            g.DrawString(_unit, unitFont, unitBrush, cx - unitSize.Width / 2, cy + 30);

            // Label text
            using var lblFont = new Font("Segoe UI", 8, FontStyle.Bold);
            using var lblBrush = new SolidBrush(Color.FromArgb(200, 200, 200));
            var lblSize = g.MeasureString(_label, lblFont);
            g.DrawString(_label, lblFont, lblBrush, cx - lblSize.Width / 2, cy - size / 2 + 2);
        }
    }

    // Status indicator — simple on/off LED style
    public class StatusIndicator : Control
    {
        private bool _active = false;
        private string _label = "";
        private Color _activeColor = Color.FromArgb(0, 200, 0);
        private Color _inactiveColor = Color.FromArgb(60, 60, 60);

        public bool Active { get => _active; set { _active = value; Invalidate(); } }
        public string Label { get => _label; set { _label = value; Invalidate(); } }
        public Color ActiveColor { get => _activeColor; set { _activeColor = value; Invalidate(); } }

        public StatusIndicator()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size = new Size(120, 30);
            BackColor = Color.FromArgb(18, 18, 18);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // LED circle
            var ledColor = _active ? _activeColor : _inactiveColor;
            using var brush = new SolidBrush(ledColor);
            g.FillEllipse(brush, 4, Height / 2 - 6, 12, 12);

            // Glow effect when active
            if (_active)
            {
                using var glowBrush = new SolidBrush(Color.FromArgb(40, ledColor));
                g.FillEllipse(glowBrush, 1, Height / 2 - 9, 18, 18);
            }

            // Label
            using var font = new Font("Segoe UI", 8);
            using var lblBrush = new SolidBrush(_active ? Color.White : Color.Gray);
            g.DrawString(_label, font, lblBrush, 22, Height / 2 - 8);
        }
    }
}
