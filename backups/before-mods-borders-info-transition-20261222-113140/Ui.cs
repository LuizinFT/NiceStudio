using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace StudioChroma
{
    /// <summary>Static visual helpers: palette of NiceStudio itself, fonts (DPI-scaled) and drawing utilities.</summary>
    public static class Ui
    {
        public static float Scale = 1f;

        public static readonly Color Window = Hex("#0E1016");
        public static readonly Color Panel = Hex("#141821");
        public static readonly Color PanelAlt = Hex("#191E2A");
        public static readonly Color Card = Hex("#1E2332");
        public static readonly Color CardHover = Hex("#262C3F");
        public static readonly Color Border = Hex("#2A3145");
        public static readonly Color BorderStrong = Hex("#3C4660");
        public static readonly Color Text = Hex("#E9ECF4");
        public static readonly Color TextMuted = Hex("#8E97AD");
        public static readonly Color TextDim = Hex("#626B82");
        public static readonly Color Accent = Hex("#2563EB");
        public static readonly Color AccentHover = Hex("#3B82F6");
        public static readonly Color AccentDown = Hex("#1D4ED8");
        public static readonly Color AccentSoft = Hex("#93C5FD");
        public static readonly Color Cyan = Hex("#22D3EE");
        public static readonly Color Green = Hex("#34D399");
        public static readonly Color Amber = Hex("#FBBF24");
        public static readonly Color Red = Hex("#F87171");
        public static readonly Color InputBg = Hex("#11151E");

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

        public static int S(float v) { return (int)Math.Round(v * Scale); }
        public static float Sf(float v) { return v * Scale; }

        /// <summary>Ganho de leitura: letras pequenas (≤ ~11 px) crescem ~3–3,5 px; títulos grandes quase não mudam.</summary>
        public static float ReadableSize(float px)
        {
            float extra = (34f - px) / 8f;
            if (extra < 0f) extra = 0f;
            else if (extra > 3.5f) extra = 3.5f;
            return px + extra;
        }

        public static Font F(float px, FontStyle style = FontStyle.Regular, string family = "Segoe UI")
        {
            return RawF(ReadableSize(px), style, family);
        }

        /// <summary>Fonte no tamanho informado, sem o ganho de leitura (prévias e listas com escala própria).</summary>
        public static Font RawF(float px, FontStyle style = FontStyle.Regular, string family = "Segoe UI")
        {
            string key = family + "|" + px.ToString("0.##", CultureInfo.InvariantCulture) + "|" + (int)style;
            Font f;
            if (FontCache.TryGetValue(key, out f)) return f;
            f = new Font(family, px * 0.75f * Scale, style, GraphicsUnit.Point);
            FontCache[key] = f;
            return f;
        }

        public static Color Hex(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.Magenta;
            string h = hex.TrimStart('#');
            try
            {
                if (h.Length == 6)
                {
                    uint v = uint.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return Color.FromArgb(255, (int)((v >> 16) & 0xFF), (int)((v >> 8) & 0xFF), (int)(v & 0xFF));
                }
                if (h.Length == 8)
                {
                    uint v = uint.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    return Color.FromArgb((int)((v >> 24) & 0xFF), (int)((v >> 16) & 0xFF), (int)((v >> 8) & 0xFF), (int)(v & 0xFF));
                }
            }
            catch { }
            return Color.Magenta;
        }

        public static Color WithAlpha(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        public static Color Mix(Color a, Color b, double t)
        {
            if (t < 0) t = 0; else if (t > 1) t = 1;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color color, Rectangle r, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = RoundRect(r, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Color color, Rectangle r, int radius, float width)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = RoundRect(r, radius))
            using (Pen pen = new Pen(color, width))
            {
                pen.Alignment = PenAlignment.Center;
                g.DrawPath(pen, p);
            }
        }

        /// <summary>Fills a rectangle with a checkerboard, then the color on top (so alpha is visible).</summary>
        public static void FillSwatch(Graphics g, Rectangle r, Color color, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = RoundRect(r, radius))
            {
                GraphicsState st = g.Save();
                g.SetClip(p, CombineMode.Intersect);
                using (SolidBrush b1 = new SolidBrush(Color.FromArgb(255, 62, 68, 86))) g.FillRectangle(b1, r);
                int cell = Math.Max(4, S(6));
                using (SolidBrush b2 = new SolidBrush(Color.FromArgb(255, 44, 49, 63)))
                {
                    for (int y = 0; y < r.Height; y += cell)
                    {
                        for (int x = ((y / cell) % 2 == 0) ? 0 : cell; x < r.Width; x += cell)
                        {
                            g.FillRectangle(b2, r.X + x, r.Y + y, cell, cell);
                        }
                    }
                }
                using (SolidBrush fb = new SolidBrush(color)) g.FillRectangle(fb, r);
                g.Restore(st);
            }
            DrawRound(g, Color.FromArgb(90, 255, 255, 255), r, radius, 1f);
        }

        public static void Txt(Graphics g, string text, Font font, Rectangle rect, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text ?? "", font, rect, color, flags | TextFormatFlags.NoPrefix);
        }

        public const TextFormatFlags LeftMid = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags CenterMid = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        public const TextFormatFlags RightMid = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
    }

    public enum ButtonKind { Primary, Secondary, Ghost, Danger, Link, Success }

    public sealed class FlatButton : Control
    {
        public ButtonKind Kind;
        private bool _down, _hoverTarget;
        private float _hoverProgress;
        private Timer _hoverTimer;
        private Timer _colorTweenTimer;
        private bool _hasAnimatedFill;
        private Color _animatedFillColor, _colorTweenFrom, _colorTweenTo;
        private DateTime _colorTweenStartedUtc;
        private int _colorTweenDurationMs;
        private Action _colorTweenCompleted;

        public FlatButton(string text, ButtonKind kind)
        {
            // O controle pinta toda a própria superfície em buffer duplo; evita o apagamento
            // de fundo separado que pode aparecer como piscada durante a transição.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            Text = text;
            Kind = kind;
            Cursor = Cursors.Hand;
            TabStop = false;
            Font = Ui.F(9.5f, FontStyle.Bold);
            BackColor = Ui.Panel;
            Height = Ui.S(36);
            _hoverTimer = new Timer();
            _hoverTimer.Interval = 16;
            _hoverTimer.Tick += delegate
            {
                float target = _hoverTarget ? 1f : 0f;
                if (Math.Abs(_hoverProgress - target) < 0.012f)
                {
                    _hoverProgress = target;
                    _hoverTimer.Stop();
                }
                else _hoverProgress += (target - _hoverProgress) * 0.24f;
                Invalidate(new Rectangle(0, 0, Width, Height), false);
            };
            // Reusable 15 ms timer: the tween is painted in this control's double buffer.
            _colorTweenTimer = new Timer();
            _colorTweenTimer.Interval = 15;
            _colorTweenTimer.Tick += delegate
            {
                double progress = (DateTime.UtcNow - _colorTweenStartedUtc).TotalMilliseconds / Math.Max(1, _colorTweenDurationMs);
                if (progress >= 1.0)
                {
                    _animatedFillColor = _colorTweenTo;
                    _colorTweenTimer.Stop();
                    Action completed = _colorTweenCompleted;
                    _colorTweenCompleted = null;
                    Invalidate(new Rectangle(0, 0, Width, Height), false);
                    if (completed != null && !IsDisposed) completed();
                    return;
                }
                double eased = progress * progress * (3.0 - 2.0 * progress);
                _animatedFillColor = BlendColor(_colorTweenFrom, _colorTweenTo, eased);
                Invalidate(new Rectangle(0, 0, Width, Height), false);
            };

        }

        public void SetAnimatedFillColor(Color color)
        {
            if (_colorTweenTimer != null) _colorTweenTimer.Stop();
            _colorTweenCompleted = null;
            _hasAnimatedFill = true;
            _animatedFillColor = color;
            _colorTweenFrom = color;
            _colorTweenTo = color;
            Invalidate(new Rectangle(0, 0, Width, Height), false);
        }

        public void TweenAnimatedFillColor(Color target, int durationMs, Action completed)
        {
            _hasAnimatedFill = true;
            _colorTweenFrom = _animatedFillColor;
            _colorTweenTo = target;
            _colorTweenDurationMs = Math.Max(1, durationMs);
            _colorTweenStartedUtc = DateTime.UtcNow;
            _colorTweenCompleted = completed;
            if (_colorTweenTimer == null)
            {
                _animatedFillColor = target;
                Action finish = _colorTweenCompleted;
                _colorTweenCompleted = null;
                Invalidate();
                if (finish != null && !IsDisposed) finish();
                return;
            }
            _colorTweenTimer.Start();
        }

        private static Color BlendColor(Color from, Color to, double amount)
        {
            amount = Math.Max(0.0, Math.Min(1.0, amount));
            int a = (int)Math.Round(from.A + (to.A - from.A) * amount);
            int r = (int)Math.Round(from.R + (to.R - from.R) * amount);
            int g = (int)Math.Round(from.G + (to.G - from.G) * amount);
            int b = (int)Math.Round(from.B + (to.B - from.B) * amount);
            return Color.FromArgb(a, r, g, b);
        }
        protected override void OnMouseEnter(EventArgs e)
        {
            _hoverTarget = true; _hoverTimer.Start();
            base.OnMouseEnter(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverTarget = false; _down = false; _hoverTimer.Start();
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) { _hoverTarget = false; _down = false; if (_hoverTimer != null) _hoverTimer.Start(); }
            Invalidate(); base.OnEnabledChanged(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _hoverTimer != null) { _hoverTimer.Stop(); _hoverTimer.Dispose(); _hoverTimer = null; }
            if (disposing && _colorTweenTimer != null) { _colorTweenTimer.Stop(); _colorTweenTimer.Dispose(); _colorTweenTimer = null; _colorTweenCompleted = null; }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Mantém a geometria fixa para evitar saltos de um ou dois pixels no hover.
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Ui.S(Kind == ButtonKind.Link ? 4 : 8);
            Color fg = Ui.Text;
            bool enabled = Enabled;

            if (!enabled)
            {
                if (Kind == ButtonKind.Primary || Kind == ButtonKind.Secondary || Kind == ButtonKind.Success)
                {
                    Ui.FillRound(g, Ui.Card, r, rad);
                    Ui.DrawRound(g, Ui.Border, r, rad, 1f);
                }
                fg = Ui.TextDim;
            }
            else if (_hasAnimatedFill)
            {
                Color fill = _down
                    ? Ui.Mix(_animatedFillColor, Color.Black, 0.16)
                    : Ui.Mix(_animatedFillColor, Color.White, 0.07 * _hoverProgress);
                Ui.FillRound(g, fill, r, rad);
                fg = Color.White;
            }
            else
            {
                switch (Kind)
                {
                    case ButtonKind.Primary:
                        Ui.FillRound(g, _down ? Ui.AccentDown : Ui.Mix(Ui.Accent, Ui.AccentHover, _hoverProgress), r, rad);
                        fg = Color.White;
                        break;
                    case ButtonKind.Success:
                        Ui.FillRound(g, _down ? Ui.Mix(Ui.Green, Color.Black, 0.2) : Ui.Mix(Ui.Green, Color.White, 0.12 * _hoverProgress), r, rad);
                        fg = Ui.Hex("#06251A");
                        break;
                    case ButtonKind.Secondary:
                        Ui.FillRound(g, _down ? Ui.PanelAlt : Ui.Mix(Ui.Card, Ui.CardHover, _hoverProgress), r, rad);
                        Ui.DrawRound(g, Ui.Mix(Ui.Border, Ui.BorderStrong, _hoverProgress), r, rad, 1f);
                        fg = Ui.Text;
                        break;
                    case ButtonKind.Danger:
                        Ui.FillRound(g, _down ? Ui.Hex("#3A1B22") : Ui.Mix(BackColor, Ui.Hex("#2E181D"), _hoverProgress), r, rad);
                        Ui.DrawRound(g, Ui.Mix(Ui.Hex("#5A2C36"), Ui.Red, _hoverProgress), r, rad, 1f);
                        fg = Ui.Mix(Ui.Red, Color.White, _hoverProgress);
                        break;
                    case ButtonKind.Ghost:
                        if (_hoverProgress > 0f || _down) Ui.FillRound(g, _down ? Ui.CardHover : Ui.Mix(BackColor, Ui.CardHover, _hoverProgress), r, rad);
                        fg = Ui.Mix(Ui.TextMuted, Ui.Text, _hoverProgress);
                        break;
                    case ButtonKind.Link:
                        fg = Ui.Mix(Ui.AccentSoft, Ui.AccentHover, _hoverProgress);
                        break;
                }
            }

            Rectangle tr = new Rectangle(Ui.S(6), 0, Width - Ui.S(12), Height);
            if (_hasAnimatedFill || Kind == ButtonKind.Primary || Kind == ButtonKind.Success)
            {
                tr = new Rectangle(0, 0, Width, Height);
                Ui.Txt(g, Text, Font, tr, fg, Ui.CenterMid);
            }
            else
            {
                Ui.Txt(g, Text, Font, tr, fg, Kind == ButtonKind.Link ? Ui.LeftMid : Ui.CenterMid);
                if (Kind == ButtonKind.Link) { /* left aligned link */ }
            }
            if (Focused && ShowFocusCues && Kind != ButtonKind.Link)
            {
                Rectangle fr = new Rectangle(Ui.S(3), Ui.S(3), Width - Ui.S(7), Height - Ui.S(7));
                Ui.DrawRound(g, Ui.WithAlpha(Ui.AccentSoft, 150), fr, Math.Max(2, rad - Ui.S(2)), 1f);
            }
        }
    }

    public sealed class PageTabButton : Control
    {
        private bool _hoverTarget;
        private float _hoverProgress;
        private Timer _hoverTimer;
        public bool Selected { get; set; }

        public PageTabButton(string text)
        {
            // Pintura integral em buffer duplo, sem etapa separada de limpeza do fundo.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            Text = text;
            Font = Ui.F(18f, FontStyle.Regular);
            ForeColor = Ui.TextMuted;
            BackColor = Ui.PanelAlt;
            Cursor = Cursors.Hand;
            TabStop = false;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
            Height = Ui.S(38);
            _hoverTimer = new Timer(); _hoverTimer.Interval = 16;
            _hoverTimer.Tick += delegate
            {
                float target = _hoverTarget ? 1f : 0f;
                if (Math.Abs(_hoverProgress-target)<0.012f) { _hoverProgress=target; _hoverTimer.Stop(); }
                else _hoverProgress += (target-_hoverProgress)*0.24f;
                Invalidate(new Rectangle(0, 0, Width, Height), false);
            };
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hoverTarget=true; _hoverTimer.Start();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverTarget=false; _hoverTimer.Start();
            base.OnMouseLeave(e);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing && _hoverTimer!=null){_hoverTimer.Stop();_hoverTimer.Dispose();_hoverTimer=null;}
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // A aba fica ancorada; somente as cores mudam progressivamente.
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color selectedFill = Ui.Mix(Ui.CardHover, Ui.Accent, 0.16);
            Color fill = Selected
                ? Ui.Mix(selectedFill, Ui.AccentHover, 0.06 * _hoverProgress)
                : Ui.Mix(Ui.PanelAlt, Ui.CardHover, _hoverProgress);
            Ui.FillRound(g, fill, r, Ui.S(7));
            if (Selected)
            {
                Ui.DrawRound(g, Ui.BorderStrong, r, Ui.S(7), 1f);
                using (SolidBrush accent = new SolidBrush(Ui.Accent))
                    g.FillRectangle(accent, Ui.S(12), Height - Ui.S(3), Math.Max(Ui.S(20), Width - Ui.S(24)), Ui.S(2));
            }
            else if (_hoverProgress > 0.02f)
            {
                Ui.DrawRound(g, Ui.Mix(Ui.Border, Ui.BorderStrong, _hoverProgress), r, Ui.S(7), 1f);
            }
            Ui.Txt(g, Text, Font, new Rectangle(Ui.S(8), 0, Width - Ui.S(16), Height - Ui.S(2)),
                Selected ? Ui.Text : Ui.Mix(Ui.TextMuted, Ui.Text, _hoverProgress), Ui.CenterMid);
        }
    }

    public sealed class StatusPill : Control
    {
        public Color DotColor = Ui.TextDim;
        public Color FillColor = Ui.Card;
        public Color BorderColor = Ui.Border;
        public string PillText = "";

        public StatusPill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.F(8.75f, FontStyle.Bold);
            BackColor = Ui.Window;
        }

        public void Set(string text, Color dot, Color fill, Color border)
        {
            PillText = text; DotColor = dot; FillColor = fill; BorderColor = border;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, Ui.S(2), Width - 1, Height - Ui.S(5));
            Ui.FillRound(g, FillColor, r, r.Height / 2);
            Ui.DrawRound(g, BorderColor, r, r.Height / 2, 1f);
            int d = Ui.S(8);
            int dy = r.Y + (r.Height - d) / 2;
            using (SolidBrush b = new SolidBrush(DotColor)) g.FillEllipse(b, r.X + Ui.S(11), dy, d, d);
            Rectangle tr = new Rectangle(r.X + Ui.S(11) + d + Ui.S(7), r.Y, r.Width - Ui.S(11) - d - Ui.S(18), r.Height);
            Ui.Txt(g, PillText, Font, tr, Ui.Text, Ui.LeftMid);
        }
    }

    public sealed class ToggleCheck : Control
    {
        public bool Checked;
        private bool _hover;
        public event EventHandler CheckedChanged;

        public ToggleCheck(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = text;
            Font = Ui.F(9f);
            BackColor = Ui.Panel;
            Cursor = Cursors.Hand;
            Height = Ui.S(26);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int b = Ui.S(16);
            Rectangle box = new Rectangle(Ui.S(1), (Height - b) / 2, b, b);
            if (Checked) Ui.FillRound(g, Ui.Accent, box, Ui.S(5));
            else Ui.DrawRound(g, _hover ? Ui.BorderStrong : Ui.Border, box, Ui.S(5), Ui.S(1.4f));
            if (Checked)
            {
                using (Pen pen = new Pen(Color.White, Ui.S(2f)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box.X + box.Width * 0.24f, box.Y + box.Height * 0.52f),
                        new PointF(box.X + box.Width * 0.43f, box.Y + box.Height * 0.71f),
                        new PointF(box.X + box.Width * 0.77f, box.Y + box.Height * 0.32f)
                    });
                }
            }
            Rectangle tr = new Rectangle(box.Right + Ui.S(8), 0, Width - box.Right - Ui.S(10), Height);
            Ui.Txt(g, Text, Font, tr, _hover ? Ui.Text : Ui.TextMuted, Ui.LeftMid);
        }
    }

    /// <summary>Rounded text input hosting a native TextBox, with placeholder and focus ring.</summary>
    public sealed class DarkTextBox : Control
    {
        public readonly TextBox Inner = new TextBox();
        private readonly Label _ph = new Label();
        public string Placeholder
        {
            get { return _placeholder; }
            set { _placeholder = value ?? ""; _ph.Text = _placeholder; UpdatePlaceholder(); }
        }
        private string _placeholder = "";
        public bool Invalid;
        private bool _focused;

        public DarkTextBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Inner.BorderStyle = BorderStyle.None;
            Inner.BackColor = Ui.InputBg;
            Inner.ForeColor = Ui.Text;
            Inner.Font = Ui.F(10f);
            Inner.GotFocus += delegate { _focused = true; Invalidate(); UpdatePlaceholder(); };
            Inner.LostFocus += delegate { _focused = false; Invalidate(); UpdatePlaceholder(); };
            Inner.TextChanged += delegate
            {
                if (TextChanged2 != null) TextChanged2(this, EventArgs.Empty);
                Invalidate(); UpdatePlaceholder();
            };
            Inner.KeyDown += delegate(object s, KeyEventArgs k) { if (KeyDown2 != null) KeyDown2(this, k); };
            _ph.AutoSize = false;
            _ph.BackColor = Ui.InputBg;
            _ph.ForeColor = Ui.TextDim;
            _ph.Font = Inner.Font;
            _ph.TextAlign = ContentAlignment.MiddleLeft;
            _ph.UseMnemonic = false;
            _ph.AutoEllipsis = true;
            _ph.Cursor = Cursors.IBeam;
            _ph.MouseDown += delegate { Inner.Focus(); };
            Controls.Add(Inner);
            Controls.Add(_ph);
            _ph.BringToFront();
            Height = Ui.S(36);
        }

        private void UpdatePlaceholder()
        {
            _ph.Visible = Inner.TextLength == 0 && !string.IsNullOrEmpty(_placeholder);
        }

        public event EventHandler TextChanged2;
        public event KeyEventHandler KeyDown2;

        public override string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value ?? ""; }
        }

        public void SetInnerBackColor(Color c) { Inner.BackColor = c; _ph.BackColor = c; }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutInner();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutInner();
        }

        private void LayoutInner()
        {
            int ph = Inner.PreferredHeight;
            int top = Math.Max(0, (Height - ph) / 2);
            Inner.SetBounds(Ui.S(11), top, Math.Max(10, Width - Ui.S(22)), ph);
            _ph.Bounds = new Rectangle(Ui.S(12), 0, Math.Max(10, Width - Ui.S(24)), Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Ui.FillRound(g, Ui.InputBg, r, Ui.S(8));
            Color border = Invalid ? Ui.Red : (_focused ? Ui.Accent : Ui.Border);
            Ui.DrawRound(g, border, r, Ui.S(8), Invalid || _focused ? Ui.Sf(1.6f) : 1f);
        }
    }

    /// <summary>Accent picker swatch: painted rounded square showing the accent color.</summary>
    public sealed class AccentSwatch : Control
    {
        public string HexColor = "#335FFF";
        private bool _hover;

        public AccentSwatch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Cursor = Cursors.Hand;
            Font = Ui.F(8f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(Ui.S(4), Ui.S(4), Width - Ui.S(9), Height - Ui.S(9));
            Color c = Ui.Hex(HexColor);
            Ui.FillRound(g, c, r, Ui.S(9));
            if (_hover) Ui.DrawRound(g, Color.White, r, Ui.S(9), Ui.Sf(2f));
            else Ui.DrawRound(g, Ui.WithAlpha(Color.White, 60), r, Ui.S(9), 1f);
            // small pencil hint (diagonal line)
            using (Pen pen = new Pen(Ui.WithAlpha(c.GetBrightness() > 0.6 ? Color.Black : Color.White, 190), Ui.Sf(1.8f)))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                int cx = r.X + r.Width - Ui.S(13), cy = r.Y + r.Height - Ui.S(13);
                g.DrawLine(pen, cx, cy + Ui.S(6), cx + Ui.S(7), cy - Ui.S(1));
                g.DrawLine(pen, cx, cy + Ui.S(6), cx + Ui.S(2), cy + Ui.S(7));
            }
        }
    }

    public sealed class AlphaSlider : Control
    {
        public int Value = 255;
        private bool _drag, _hover;
        public event EventHandler ValueChanged;

        public AlphaSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Height = Ui.S(24);
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _drag = true; SetFromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _drag = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        private void SetFromX(int x)
        {
            int pad = Ui.S(9);
            int w = Math.Max(1, Width - pad * 2);
            double t = (x - pad) / (double)w;
            int nv = (int)Math.Round(Math.Max(0, Math.Min(1, t)) * 255);
            if (nv != Value)
            {
                Value = nv;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = Ui.S(9);
            int th = Ui.S(6);
            Rectangle track = new Rectangle(pad, (Height - th) / 2, Width - pad * 2, th);
            bool en = Enabled;
            Ui.FillRound(g, Ui.InputBg, track, th / 2);
            int fw = (int)Math.Round(track.Width * Value / 255.0);
            if (en && fw > 1) Ui.FillRound(g, Ui.Accent, new Rectangle(track.X, track.Y, Math.Max(th, fw), th), th / 2);
            Ui.DrawRound(g, Ui.Border, track, th / 2, 1f);
            int kx = track.X + fw;
            int kr = Ui.S(7);
            Rectangle knob = new Rectangle(kx - kr, Height / 2 - kr, kr * 2, kr * 2);
            using (SolidBrush b = new SolidBrush(en ? (_hover || _drag ? Color.White : Ui.Text) : Ui.TextDim)) g.FillEllipse(b, knob);
            using (Pen p = new Pen(en ? Ui.Accent : Ui.BorderStrong, Ui.Sf(2f))) g.DrawEllipse(p, knob);
        }
    }
}
