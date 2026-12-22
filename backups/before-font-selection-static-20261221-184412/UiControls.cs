using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace StudioChroma
{
    internal static class LogoVoadora
    {
        private static Bitmap _strong;
        private static Bitmap _soft;
        public static void Initialize(Image source)
        {
            if (source == null || _strong != null) return;
            _strong = Tint(source, 0.76f); _soft = Tint(source, 0.34f);
        }
        private static Bitmap Tint(Image source, float opacity)
        {
            Bitmap result = new Bitmap(source.Width, source.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Bitmap input = new Bitmap(source))
            {
                for (int y=0;y<input.Height;y++) for (int x=0;x<input.Width;x++)
                {
                    Color p=input.GetPixel(x,y); int a=(int)Math.Round(p.A*opacity);
                    result.SetPixel(x,y,a<=0?Color.Transparent:Color.FromArgb(a,0x17,0x1A,0x24));
                }
            }
            return result;
        }
        public static void DrawBackground(Graphics g, Rectangle bounds, double phase, int count, float sizeFactor)
        {
            if (_strong==null || bounds.Width<70 || bounds.Height<70) return;
            float[,] spots={{0.09f,0.39f,0.78f,-10f},{0.91f,0.43f,0.92f,8f},{0.84f,0.66f,0.72f,10f},{0.38f,0.82f,0.86f,-8f},{0.13f,0.66f,0.62f,11f},{0.57f,0.48f,0.55f,-12f},{0.91f,0.40f,0.58f,7f},{0.28f,0.42f,0.48f,9f}};
            GraphicsState save=g.Save(); g.SetClip(bounds); g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            float scale=Math.Max(0.48f,Math.Min(1f,Math.Min(bounds.Width/1260f,bounds.Height/820f)));
            for(int i=0;i<count && i<spots.GetLength(0);i++)
            {
                float side=Ui.S(86f*spots[i,2])*scale*sizeFactor;
                side=Math.Min(side,Math.Min(bounds.Width*0.20f,bounds.Height*0.23f)); side=Math.Max(Ui.S(18),side);
                float margin=side*0.78f+Ui.S(3);
                float cx=bounds.Left+margin+(bounds.Width-margin*2f)*spots[i,0];
                float cy=bounds.Top+margin+(bounds.Height-margin*2f)*spots[i,1]+(float)Math.Sin(phase+i*1.21)*Math.Max(Ui.S(3),side*0.16f);
                float angle=spots[i,3]+(float)Math.Sin(phase*0.42+i)*2f;
                DrawOne(g,_strong,bounds,cx,cy,side,angle);
            }
            g.Restore(save);
        }
        public static void DrawWelcomeBackground(Graphics g, Rectangle bounds, double phase, int count, float sizeFactor)
        {
            if (_strong == null || bounds.Width < 70 || bounds.Height < 70) return;
            float[,] spots = {
                {0.30f,0.17f,0.72f,-10f}, {0.70f,0.17f,0.78f,8f},
                {0.07f,0.46f,0.70f,10f}, {0.93f,0.46f,0.74f,-8f},
                {0.07f,0.75f,0.66f,-11f}, {0.93f,0.75f,0.70f,9f},
                {0.25f,0.92f,0.62f,7f}
            };
            GraphicsState save = g.Save();
            g.SetClip(bounds);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Max(0.48f, Math.Min(1f, Math.Min(bounds.Width / 1260f, bounds.Height / 820f)));
            for (int i = 0; i < count && i < spots.GetLength(0); i++)
            {
                float side = Ui.S(86f * spots[i, 2]) * scale * sizeFactor;
                side = Math.Min(side, Math.Min(bounds.Width * 0.20f, bounds.Height * 0.23f));
                side = Math.Max(Ui.S(18), side);
                float margin = side * 0.78f + Ui.S(3);
                float cx = bounds.Left + margin + (bounds.Width - margin * 2f) * spots[i, 0];
                float cy = bounds.Top + margin + (bounds.Height - margin * 2f) * spots[i, 1]
                    + (float)Math.Sin(phase + i * 1.21) * Math.Max(Ui.S(3), side * 0.12f);
                float angle = spots[i, 3] + (float)Math.Sin(phase * 0.42 + i) * 2f;
                DrawOne(g, _strong, bounds, cx, cy, side, angle);
            }
            g.Restore(save);
        }
        public static void DrawModsBackground(Graphics g, Rectangle bounds, int count, float sizeFactor)
        {
            if (_strong == null || bounds.Width < 70 || bounds.Height < 70) return;
            float[,] spots = {
                {0.06f,0.20f,0.62f,-8f}, {0.94f,0.20f,0.62f,8f},
                {0.06f,0.50f,0.54f,10f},  {0.94f,0.50f,0.54f,-10f},
                {0.06f,0.80f,0.62f,-8f}, {0.94f,0.80f,0.62f,8f},
                {0.30f,0.94f,0.46f,7f},  {0.70f,0.94f,0.46f,-7f}
            };
            GraphicsState save = g.Save();
            g.SetClip(bounds);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Max(0.48f, Math.Min(1f, Math.Min(bounds.Width / 1260f, bounds.Height / 820f)));
            for (int i = 0; i < count && i < spots.GetLength(0); i++)
            {
                float side = Ui.S(86f * spots[i, 2]) * scale * sizeFactor;
                side = Math.Min(side, Math.Min(bounds.Width * 0.12f, bounds.Height * 0.18f));
                side = Math.Max(Ui.S(18), side);
                float margin = side * 0.84f + Ui.S(4);
                float cx = bounds.Left + margin + (bounds.Width - margin * 2f) * spots[i, 0];
                float cy = bounds.Top + margin + (bounds.Height - margin * 2f) * spots[i, 1];
                DrawOne(g, _strong, bounds, cx, cy, side, spots[i, 3]);
            }
            g.Restore(save);
        }
        public static void DrawRow(Graphics g, Rectangle bounds, int index, double phase)
        {
            if(_soft==null || bounds.Width<90 || bounds.Height<26 || index%3!=1) return;
            float side=Math.Min(Ui.S(31),bounds.Height*0.66f);
            float x=bounds.Left+bounds.Width*(0.60f+(index%2)*0.09f);
            float y=bounds.Top+bounds.Height*0.50f+(float)Math.Sin(phase+index*0.8)*Ui.S(2.6f);
            DrawOne(g,_soft,bounds,x,y,side,(index%2==0?-7f:8f));
        }
        private static void DrawOne(Graphics g, Image image, Rectangle clip, float cx, float cy, float side, float angle)
        {
            GraphicsState save=g.Save(); g.SetClip(clip); g.TranslateTransform(cx,cy); g.RotateTransform(angle);
            Rectangle dest=new Rectangle((int)Math.Round(-side/2f),(int)Math.Round(-side/2f),Math.Max(1,(int)Math.Ceiling(side)),Math.Max(1,(int)Math.Ceiling(side)));
            g.DrawImage(image,dest,0,0,image.Width,image.Height,GraphicsUnit.Pixel); g.Restore(save);
        }
    }
    internal sealed class AnimatedListBehavior : IDisposable
    {
        private readonly ListBox _owner;
        private readonly Timer _timer;
        public int HoverIndex { get; private set; } = -1;
        public float HoverProgress { get; private set; }

        public AnimatedListBehavior(ListBox owner)
        {
            _owner = owner;
            _timer = new Timer();
            _timer.Interval = 16;
            _timer.Tick += delegate
            {
                if (HoverIndex < 0)
                {
                    _timer.Stop();
                    return;
                }

                float target = 1f;
                if (Math.Abs(HoverProgress - target) < 0.045f)
                {
                    HoverProgress = target;
                    _timer.Stop();
                }
                else
                {
                    HoverProgress += (target - HoverProgress) * 0.30f;
                }

                // Redraw only the hovered item, never the entire list control.
                InvalidateItem(HoverIndex);
            };
            _owner.VisibleChanged += OwnerVisibleChanged;
        }

        public void SetHover(int index)
        {
            if (HoverIndex == index) return;

            int previous = HoverIndex;
            HoverIndex = index;
            HoverProgress = 0f;

            InvalidateItem(previous);
            InvalidateItem(index);

            if (index >= 0 && _owner.Visible)
            {
                if (!_timer.Enabled) _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        }

        private void InvalidateItem(int index)
        {
            if (!_owner.IsHandleCreated || index < 0 || index >= _owner.Items.Count) return;
            Rectangle item = _owner.GetItemRectangle(index);
            if (item.Height <= 0) return;
            _owner.Invalidate(new Rectangle(0, item.Y, _owner.ClientSize.Width, item.Height));
        }

        private void OwnerVisibleChanged(object sender, EventArgs e)
        {
            if (!_owner.Visible) _timer.Stop();
            else if (HoverIndex >= 0 && HoverProgress < 1f && !_timer.Enabled) _timer.Start();
        }

        public void Dispose()
        {
            _owner.VisibleChanged -= OwnerVisibleChanged;
            _timer.Stop();
            _timer.Dispose();
        }
    }
    public sealed class TokenRow
    {
        public TokenInfo T;
        public string CurrentHex;
        public bool Modified;
    }

    public sealed class ColorListBox : ListBox
    {
        private int _hover = -1;
        private AnimatedListBehavior _animation;

        public ColorListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Ui.Panel;
            ForeColor = Ui.Text;
            Font = Ui.F(9.5f);
            IntegralHeight = false;
            DoubleBuffered = true;
            TabStop = false;
            _animation = new AnimatedListBehavior(this);

        }

        public void ApplyMetrics() { ItemHeight = Ui.S(46); }

        protected override void Dispose(bool disposing) { if (disposing && _animation != null) { _animation.Dispose(); _animation = null; } base.Dispose(disposing); }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexFromPoint(e.Location);
            if (idx != _hover)
            {
                int old = _hover;
                _hover = idx; _animation.SetHover(idx);
                InvalidateRow(old);
                InvalidateRow(_hover);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; _animation.SetHover(-1); InvalidateRow(old);
            base.OnMouseLeave(e);
        }

        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= Items.Count) return;
            Rectangle r = GetItemRectangle(idx);
            if (r.Height > 0) Invalidate(new Rectangle(0, r.Y, ClientSize.Width, r.Height));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            if (e.Index < 0 || e.Index >= Items.Count) { using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, e.Bounds); return; }
            TokenRow row = Items[e.Index] as TokenRow;
            if (row == null) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hover = e.Index == _hover;
            Rectangle b0 = e.Bounds;
            float hp = hover && _animation != null ? _animation.HoverProgress : 0f;
            Rectangle rowCard = new Rectangle(b0.X + Ui.S(2), b0.Y + Ui.S(2) - Ui.S(1.6f * hp), b0.Width - Ui.S(4), b0.Height - Ui.S(4) + Ui.S(1.6f * hp));
            using (SolidBrush bg = new SolidBrush(BackColor)) g.FillRectangle(bg, b0);
            Ui.FillRound(g, sel ? Ui.CardHover : Ui.Mix(Ui.Panel, Ui.CardHover, hp * 0.62), rowCard, Ui.S(7));
            if (sel)
            {
                using (SolidBrush ab = new SolidBrush(Ui.Accent)) g.FillRectangle(ab, b0.X, b0.Y + Ui.S(7), Ui.S(3), b0.Height - Ui.S(14));
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int sw = Ui.S(34), sh = Ui.S(20);
            Rectangle swR = new Rectangle(b0.X + Ui.S(14), b0.Y + (b0.Height - sh) / 2, sw, sh);
            Ui.FillSwatch(g, swR, Ui.Hex(row.CurrentHex), Ui.S(5));

            int tx = swR.Right + Ui.S(12);
            int rightLimit = b0.Right - Ui.S(84);
            int tw = Math.Max(20, rightLimit - tx);
            Rectangle nameR = new Rectangle(tx, b0.Y + Ui.S(5), tw, Ui.S(18));
            Color nameColor = sel ? Color.White : (row.Modified ? Ui.AccentSoft : Ui.Text);
            Ui.Txt(g, row.T.Label, row.T.IsCurated ? Ui.F(9.5f, FontStyle.Bold) : Ui.F(9.5f), nameR, nameColor, Ui.LeftMid);
            Rectangle subR = new Rectangle(tx, b0.Y + Ui.S(23), tw, Ui.S(16));
            Ui.Txt(g, row.T.Path, Ui.F(8f), subR, row.T.IsCurated ? Ui.TextMuted : Ui.TextDim, Ui.LeftMid);

            Rectangle hexR = new Rectangle(b0.Right - Ui.S(80), b0.Y, Ui.S(58), b0.Height);
            Ui.Txt(g, row.CurrentHex ?? "", Ui.F(8.75f, FontStyle.Regular, "Consolas"), hexR, row.Modified ? Ui.AccentSoft : Ui.TextMuted, Ui.RightMid);
            if (row.Modified)
            {
                int d = Ui.S(6);
                using (SolidBrush db = new SolidBrush(Ui.AccentSoft)) g.FillEllipse(db, b0.Right - Ui.S(15), b0.Y + (b0.Height - d) / 2, d, d);
            }
        }
    }

    public sealed class PresetListBox : ListBox
    {
        private int _hover = -1;
        private AnimatedListBehavior _animation;

        public PresetListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Ui.Panel;
            ForeColor = Ui.Text;
            IntegralHeight = false;
            DoubleBuffered = true;
            TabStop = false;
            _animation = new AnimatedListBehavior(this);

        }

        public void ApplyMetrics() { ItemHeight = Ui.S(54); }

        protected override void Dispose(bool disposing) { if (disposing && _animation != null) { _animation.Dispose(); _animation = null; } base.Dispose(disposing); }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexFromPoint(e.Location);
            if (idx != _hover)
            {
                int old = _hover; _hover = idx; _animation.SetHover(idx);
                InvalidateRow(old); InvalidateRow(_hover);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; _animation.SetHover(-1); InvalidateRow(old);
            base.OnMouseLeave(e);
        }

        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= Items.Count) return;
            Rectangle r = GetItemRectangle(idx);
            if (r.Height > 0) Invalidate(new Rectangle(0, r.Y, ClientSize.Width, r.Height));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            if (e.Index < 0 || e.Index >= Items.Count) { using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, e.Bounds); return; }
            PalettePreset p = Items[e.Index] as PalettePreset;
            if (p == null) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hover = e.Index == _hover;
            Rectangle b0 = e.Bounds;
            using (SolidBrush bg = new SolidBrush(BackColor)) g.FillRectangle(bg, b0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float hp = hover && _animation != null ? _animation.HoverProgress : 0f;
            Rectangle r = new Rectangle(b0.X + Ui.S(1), b0.Y + Ui.S(3) - Ui.S(1.5f * hp), b0.Width - Ui.S(3), b0.Height - Ui.S(7) + Ui.S(1.5f * hp));
            Ui.FillRound(g, sel ? Ui.CardHover : Ui.Mix(Ui.PanelAlt, Ui.CardHover, hp * 0.48), r, Ui.S(9));
            if (sel) Ui.DrawRound(g, Ui.Accent, r, Ui.S(9), Ui.Sf(1.6f));
            else Ui.DrawRound(g, hover ? Ui.BorderStrong : Ui.Border, r, Ui.S(9), 1f);

            string[] chips = p.SwatchHexes();
            int cw = Ui.S(12), cgap = Ui.S(3);
            int chipsW = chips.Length * cw + (chips.Length - 1) * cgap;
            int cx = r.Right - Ui.S(11) - chipsW;
            int cy = r.Y + Ui.S(9);
            for (int i = 0; i < chips.Length; i++)
            {
                Rectangle cr = new Rectangle(cx + i * (cw + cgap), cy, cw, cw);
                Ui.FillRound(g, Ui.Hex(chips[i]), cr, Ui.S(3));
                Ui.DrawRound(g, Color.FromArgb(60, 255, 255, 255), cr, Ui.S(3), 1f);
            }
            int textW = Math.Max(30, cx - (r.X + Ui.S(12)) - Ui.S(6));
            Rectangle nameR = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(6), textW, Ui.S(19));
            Ui.Txt(g, p.Name, Ui.F(10f, FontStyle.Bold), nameR, sel ? Color.White : Ui.Text, Ui.LeftMid);
            Rectangle descR = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(26), r.Width - Ui.S(24), Ui.S(17));
            string modeDesc = (p.ForLight ? "Tema claro" : "Tema escuro") + " · " + (p.Desc ?? "");
            Ui.Txt(g, modeDesc, Ui.F(8.25f), descR, Ui.TextMuted, Ui.LeftMid);
        }
    }

    public sealed class StateChip
    {
        public string Path;
        public string Label;
        public string Hex;
        public bool Selected;
    }

    public sealed class StateChips : Control
    {
        private List<StateChip> _chips = new List<StateChip>();
        private List<Rectangle> _rects = new List<Rectangle>();
        private int _hover = -1;
        private float _hoverProgress;
        private Timer _hoverTimer;
        public event Action<string> ChipClicked;

        public StateChips()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Font = Ui.F(8.5f, FontStyle.Bold);
            _hoverTimer = new Timer(); _hoverTimer.Interval = 16;
            _hoverTimer.Tick += delegate { float target = _hover >= 0 ? 1f : 0f; if (Math.Abs(_hoverProgress-target) < 0.05f) { _hoverProgress=target; _hoverTimer.Stop(); } else _hoverProgress += (target-_hoverProgress)*0.28f; Invalidate(); };
        }

        protected override void Dispose(bool disposing) { if(disposing && _hoverTimer!=null){_hoverTimer.Stop();_hoverTimer.Dispose();_hoverTimer=null;} base.Dispose(disposing); }

        public void SetChips(List<StateChip> chips)
        {
            _chips = chips ?? new List<StateChip>();
            LayoutChips();
            Invalidate();
        }

        private void LayoutChips()
        {
            _rects.Clear();
            int x = 0, y = 0;
            int h = Ui.S(24), gap = Ui.S(6);
            int maxW = Math.Max(Ui.S(60), Width);
            for (int i = 0; i < _chips.Count; i++)
            {
                Size ts = TextRenderer.MeasureText(_chips[i].Label, Font, new Size(1000, 100), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                int w = Ui.S(8) + Ui.S(10) + Ui.S(5) + ts.Width + Ui.S(9);
                if (x > 0 && x + w > maxW) { x = 0; y += h + gap; }
                _rects.Add(new Rectangle(x, y, w, h));
                x += w + gap;
            }
            int rows = _chips.Count == 0 ? 0 : (y / (h + gap)) + 1;
            int newH = rows == 0 ? 0 : rows * h + (rows - 1) * gap;
            if (Height != newH) Height = newH;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); LayoutChips(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hit = HitTest(e.Location);
            if (hit != _hover) { _hover = hit; _hoverProgress = 0f; _hoverTimer.Start(); Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; _hoverTimer.Start(); Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int hit = HitTest(e.Location);
            if (hit >= 0 && e.Button == MouseButtons.Left && ChipClicked != null) ChipClicked(_chips[hit].Path);
            base.OnMouseClick(e);
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < _rects.Count; i++) if (_rects[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < _chips.Count && i < _rects.Count; i++)
            {
                StateChip c = _chips[i];
                Rectangle r = _rects[i];
                bool sel = c.Selected;
                bool hover = i == _hover;
                float hp = hover ? _hoverProgress : 0f;
                r.Y -= Ui.S(1.5f * hp); r.Height += Ui.S(1.5f * hp);
                Ui.FillRound(g, sel ? Ui.Mix(Ui.Accent, Ui.Card, 0.45) : Ui.Mix(Ui.Card, Ui.CardHover, hp), r, Ui.S(7));
                Ui.DrawRound(g, sel ? Ui.Accent : Ui.Mix(Ui.Border, Ui.BorderStrong, hp), r, Ui.S(7), sel ? Ui.Sf(1.4f) : 1f);
                Rectangle sw = new Rectangle(r.X + Ui.S(8), r.Y + (r.Height - Ui.S(10)) / 2, Ui.S(10), Ui.S(10));
                Ui.FillRound(g, Ui.Hex(c.Hex), sw, Ui.S(3));
                Ui.DrawRound(g, Color.FromArgb(70, 255, 255, 255), sw, Ui.S(3), 1f);
                Rectangle tr = new Rectangle(sw.Right + Ui.S(5), r.Y, r.Right - sw.Right - Ui.S(9), r.Height);
                Ui.Txt(g, c.Label, Font, tr, sel ? Color.White : Ui.TextMuted, Ui.LeftMid);
            }
        }
    }

    public sealed class ColorPreview : Control
    {
        public string CurrentHex;
        public string OriginalHex;
        public bool HasToken;
        public bool Modified;

        public ColorPreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
        }

        public void Set(string currentHex, string originalHex, bool hasToken, bool modified)
        {
            CurrentHex = currentHex; OriginalHex = originalHex; HasToken = hasToken; Modified = modified;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int colW = Ui.S(104);
            Rectangle big = new Rectangle(0, Ui.S(2), Width - colW - Ui.S(14), Height - Ui.S(4));
            Rectangle col = new Rectangle(Width - colW, 0, colW, Height);
            if (!HasToken)
            {
                using (GraphicsPath p = Ui.RoundRect(big, Ui.S(10)))
                using (Pen pen = new Pen(Ui.Border, Ui.Sf(1.4f))) { pen.DashStyle = DashStyle.Dash; g.DrawPath(pen, p); }
                Ui.Txt(g, "Selecione uma cor na lista para editar", Ui.F(9f), big, Ui.TextDim, Ui.CenterMid);
                return;
            }
            Ui.FillSwatch(g, big, Ui.Hex(CurrentHex), Ui.S(10));
            Ui.Txt(g, "Original", Ui.F(8f, FontStyle.Bold), new Rectangle(col.X, col.Y, col.Width, Ui.S(17)), Ui.TextMuted, Ui.LeftMid);
            Rectangle small = new Rectangle(col.X, col.Y + Ui.S(18), col.Width, Ui.S(24));
            Ui.FillSwatch(g, small, Ui.Hex(OriginalHex), Ui.S(6));
            Rectangle hexR = new Rectangle(col.X, small.Bottom + Ui.S(3), col.Width, Ui.S(16));
            Ui.Txt(g, OriginalHex, Ui.F(8.5f, FontStyle.Regular, "Consolas"), hexR, Ui.TextMuted, Ui.LeftMid);
            Rectangle stR = new Rectangle(col.X, hexR.Bottom + Ui.S(2), col.Width, Ui.S(16));
            Ui.Txt(g, Modified ? "● modificada" : "sem alteração", Ui.F(8f, FontStyle.Bold), stR, Modified ? Ui.AccentSoft : Ui.TextDim, Ui.LeftMid);
        }
    }

    /// <summary>Mini mock-up of the Studio chrome drawn with the colors of the theme being edited.</summary>
    public sealed class MiniPreview : Control
    {
        private Dictionary<string, string> _final;

        public MiniPreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
        }

        public void SetColors(Dictionary<string, string> final) { _final = final; Invalidate(); }

        private Color C(string path, string fallback)
        {
            string h;
            if (_final != null && _final.TryGetValue(path, out h))
            {
                Color c = Ui.Hex(h);
                if (c.A < 255) return Ui.Mix(Ui.Hex(fallback), Color.FromArgb(255, c), c.A / 255.0);
                return c;
            }
            return Ui.Hex(fallback);
        }

        private void Bar(Graphics g, Color c, int x, int y, int w, int h) { using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int W = Width - 1, H = Height - 1;
            if (W < 80 || H < 60) return;
            Rectangle full = new Rectangle(0, 0, W, H);
            using (GraphicsPath clip = Ui.RoundRect(full, Ui.S(10)))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                Color bgMain = C("Colors/MainBackground/Default", "#191A1F");
                Color titleBg = C("Colors/Titlebar/Default", "#202227");
                Color ribBg = C("Ribbon/background", "#191A1F");
                Color ribTab = C("Ribbon/tab", "#202227");
                Color ribTabSel = C("Ribbon/tab-selected", "#191A1F");
                Color ribTopBar = C("Ribbon/tab-topbar", "#528BFF");
                Color ribTabText = C("Ribbon/tabText", "#BCBEC8");
                Color ribTabTextSel = C("Ribbon/tabText-selected", "#E6E7EA");
                Color ribBtn = C("Colors/RibbonButton/Default", "#191A1F");
                Color ribBtnHover = C("Colors/RibbonButton/Hover", "#202227");
                Color ribBtnSel = C("Colors/RibbonButton/Selected", "#2E2E38");
                Color btn = C("Colors/Button/Default", "#353741");
                Color mainBtn = C("Colors/MainButton/Default", "#335FFF");
                Color btnText = C("Colors/ButtonText/Default", "#BCBEC8");
                Color textMain = C("Colors/MainText/Default", "#BCBEC8");
                Color textSel = C("Colors/MainText/Selected", "#FFFFFF");
                Color textDim = C("Colors/DimmedText/Default", "#6A6F81");
                Color tabBar = C("Colors/TabBar/Default", "#191A1F");
                Color tabDef = C("Colors/Tab/Default", "#202227");
                Color tabSel = C("Colors/Tab/Selected", "#202227");
                Color itemBg = C("Colors/Item/Default", "#191A1F");
                Color itemSel = C("Colors/Item/Selected", "#13235D");
                Color headerBg = C("Colors/HeaderSection/Default", "#202227");
                Color inputBg = C("Colors/InputFieldBackground/Default", "#282931");
                Color inputBorder = C("Colors/InputFieldBorder/Default", "#282931");
                Color checkInd = C("Colors/CheckedFieldIndicator/Default", "#528BFF");
                Color viewBg = C("Colors/ViewPortBackground/Default", "#202227");
                Color statusBg = C("Colors/StatusBar/Default", "#191A1F");
                Color accentLine = C("Colors/RibbonTabTopBar/Default", "#528BFF");
                Color linkCol = C("Colors/LinkText/Default", "#528BFF");

                g.Clear(bgMain);
                int titleH = Ui.S(20);
                Bar(g, titleBg, 0, 0, W, titleH);
                Color[] dots = { Color.FromArgb(235, 95, 86), Color.FromArgb(244, 191, 79), Color.FromArgb(97, 197, 84) };
                for (int i = 0; i < 3; i++) { using (SolidBrush b = new SolidBrush(dots[i])) g.FillEllipse(b, Ui.S(8 + i * 10), Ui.S(6), Ui.S(7), Ui.S(7)); }
                Rectangle titleR = new Rectangle(Ui.S(44), 0, W - Ui.S(52), titleH);
                Ui.Txt(g, "Roblox Studio — prévia do tema", Ui.F(7.5f, FontStyle.Bold), titleR, C("Colors/TitlebarText/Default", "#BCBEC8"), Ui.LeftMid);

                int y = titleH;
                int tabRowH = Ui.S(22);
                // ribbon background
                int ribbonBodyH = Ui.S(46);
                Bar(g, ribBg, 0, y, W, tabRowH + ribbonBodyH);
                // tabs
                string[] tabs = { "Início", "Modelo", "Testar", "Exibir", "Plugins" };
                int tx = Ui.S(8);
                Font tabFont = Ui.F(7.5f, FontStyle.Bold);
                for (int i = 0; i < tabs.Length; i++)
                {
                    Size ts = TextRenderer.MeasureText(tabs[i], tabFont, new Size(200, 50), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    int tw = ts.Width + Ui.S(18);
                    bool sel = i == 0;
                    Color tbg = sel ? ribTabSel : (i == 2 ? C("Colors/RibbonTab/Hover", "#191A1F") : ribTab);
                    Ui.FillRound(g, tbg, new Rectangle(tx, y + (sel ? Ui.S(3) : Ui.S(4)), tw, tabRowH - (sel ? Ui.S(3) : Ui.S(4)) + Ui.S(4)), Ui.S(5));
                    if (sel) Bar(g, ribTopBar, tx + Ui.S(6), y, tw - Ui.S(12), Ui.S(2));
                    Ui.Txt(g, tabs[i], tabFont, new Rectangle(tx, y + Ui.S(3), tw, tabRowH - Ui.S(2)), sel ? ribTabTextSel : ribTabText, Ui.CenterMid);
                    tx += tw + Ui.S(2);
                }
                Bar(g, C("Colors/Separator/Default", "#202227"), 0, y + tabRowH, W, 1);

                // ribbon buttons
                int by = y + tabRowH + Ui.S(5);
                int bh = ribbonBodyH - Ui.S(9);
                int bw = Ui.S(46);
                int bx = Ui.S(8);
                for (int i = 0; i < 8 && bx + bw < W - 4; i++)
                {
                    if (i == 3) { bx += Ui.S(8); Bar(g, C("Colors/Separator/Default", "#202227"), bx - Ui.S(4), by, 1, bh); continue; }
                    Color bb = i == 1 ? ribBtnSel : (i == 2 ? ribBtnHover : ribBtn);
                    Ui.FillRound(g, bb, new Rectangle(bx, by, bw, bh), Ui.S(5));
                    // icon block
                    Color icon = i == 1 ? C("Colors/MainButton/Default", "#335FFF") : C("Colors/DimmedText/Default", "#6A6F81");
                    Ui.FillRound(g, Ui.WithAlpha(icon, 200), new Rectangle(bx + bw / 2 - Ui.S(6), by + Ui.S(4), Ui.S(12), Ui.S(12)), Ui.S(3));
                    Bar(g, Ui.WithAlpha(textMain, 150), bx + Ui.S(8), by + bh - Ui.S(8), bw - Ui.S(16), Ui.S(2));
                    bx += bw + Ui.S(3);
                }
                // a main button on the right side of the ribbon body
                int mbW = Ui.S(44), mbH = Ui.S(16);
                int mbX = W - mbW - Ui.S(8), mbY = y + tabRowH + (ribbonBodyH - mbH) / 2;
                Ui.FillRound(g, mainBtn, new Rectangle(mbX, mbY, mbW, mbH), Ui.S(4));
                Bar(g, Ui.WithAlpha(Color.White, 220), mbX + Ui.S(10), mbY + mbH / 2 - Ui.S(3), mbW - Ui.S(20), Ui.S(6));

                // document tab bar
                int docY = y + tabRowH + ribbonBodyH;
                int docH = Ui.S(20);
                Bar(g, tabBar, 0, docY, W, docH);
                int dx = Ui.S(6);
                for (int i = 0; i < 3; i++)
                {
                    int dw = Ui.S(i == 2 ? 62 : 48);
                    Color dbg = i == 0 ? tabSel : tabDef;
                    Ui.FillRound(g, dbg, new Rectangle(dx, docY + Ui.S(3), dw, docH - Ui.S(2)), Ui.S(4));
                    Bar(g, i == 0 ? textMain : textDim, dx + Ui.S(8), docY + Ui.S(10), dw - Ui.S(22), Ui.S(3));
                    dx += dw + Ui.S(2);
                }
                Bar(g, accentLine, dx + Ui.S(6), docY + docH - Ui.S(2), Ui.S(22), Ui.S(2));

                // body
                int bodyY = docY + docH;
                int statusH = Ui.S(15);
                int bodyH = H - bodyY - statusH;
                if (bodyH < Ui.S(20)) bodyH = Ui.S(20);
                int leftW = (int)(W * 0.30);
                int rightW = (int)(W * 0.27);
                int centerX = leftW;
                int centerW = W - leftW - rightW;

                // left panel (Explorer-like list)
                Bar(g, itemBg, 0, bodyY, leftW, bodyH);
                Bar(g, headerBg, 0, bodyY, leftW, Ui.S(16));
                Ui.Txt(g, "Explorer", Ui.F(7.25f, FontStyle.Bold), new Rectangle(Ui.S(7), bodyY, leftW, Ui.S(16)), textMain, Ui.LeftMid);
                int rowH = Ui.S(15);
                for (int i = 0; i < 7; i++)
                {
                    int ry = bodyY + Ui.S(18) + i * rowH;
                    if (ry + rowH > bodyY + bodyH) break;
                    if (i == 1) Ui.FillRound(g, itemSel, new Rectangle(Ui.S(3), ry, leftW - Ui.S(6), rowH - Ui.S(1)), Ui.S(3));
                    else if (i == 3) Ui.FillRound(g, C("Colors/Item/Hover", "#353741"), new Rectangle(Ui.S(3), ry, leftW - Ui.S(6), rowH - Ui.S(1)), Ui.S(3));
                    int indent = Ui.S(8 + (i == 2 || i == 3 || i == 4 ? 10 : 0));
                    Ui.FillRound(g, Ui.WithAlpha(i == 1 ? textSel : textMain, i == 1 ? (byte)220 : (byte)140), new Rectangle(indent, ry + rowH / 2 - Ui.S(4), Ui.S(8), Ui.S(8)), Ui.S(2));
                    Bar(g, Ui.WithAlpha(i == 1 ? textSel : textMain, i == 1 ? (byte)235 : (byte)(i == 6 ? 90 : 150)), indent + Ui.S(12), ry + rowH / 2 - Ui.S(2), Ui.S((int)(leftW * (0.30 + (i % 3) * 0.10))), Ui.S(4));
                }

                // center viewport
                Bar(g, viewBg, centerX, bodyY, centerW, bodyH);
                if (centerW > Ui.S(30) && bodyH > Ui.S(20))
                {
                    Rectangle vp = new Rectangle(centerX + Ui.S(8), bodyY + Ui.S(8), centerW - Ui.S(16), bodyH - Ui.S(16));
                    using (LinearGradientBrush lg = new LinearGradientBrush(vp, Ui.Mix(viewBg, Color.White, 0.10), Ui.Mix(viewBg, Color.Black, 0.25), 90f))
                        g.FillRectangle(lg, vp);
                    Ui.Txt(g, "Viewport 3D", Ui.F(7.5f, FontStyle.Bold), vp, Ui.Mix(textMain, viewBg, 0.35), Ui.CenterMid);
                }

                // right panel (Properties)
                int rx = W - rightW;
                Bar(g, itemBg, rx, bodyY, rightW, bodyH);
                Bar(g, headerBg, rx, bodyY, rightW, Ui.S(16));
                Ui.Txt(g, "Propriedades", Ui.F(7.25f, FontStyle.Bold), new Rectangle(rx + Ui.S(7), bodyY, rightW, Ui.S(16)), textMain, Ui.LeftMid);
                int fy = bodyY + Ui.S(21);
                for (int i = 0; i < 4; i++)
                {
                    if (fy + Ui.S(13) > bodyY + bodyH - 2) break;
                    Bar(g, Ui.WithAlpha(textMain, 140), rx + Ui.S(7), fy + Ui.S(4), Ui.S(26), Ui.S(4));
                    Rectangle fld = new Rectangle(rx + Ui.S(40), fy, Math.Max(Ui.S(10), rightW - Ui.S(47)), Ui.S(13));
                    Ui.FillRound(g, inputBg, fld, Ui.S(3));
                    Ui.DrawRound(g, i == 0 ? C("Colors/InputFieldBorder/Selected", "#528BFF") : inputBorder, fld, Ui.S(3), 1f);
                    if (i == 2)
                    {
                        Rectangle cb = new Rectangle(fld.X + Ui.S(4), fld.Y + Ui.S(2), Ui.S(9), Ui.S(9));
                        Ui.FillRound(g, checkInd, cb, Ui.S(2));
                    }
                    else Bar(g, Ui.WithAlpha(C("Colors/MainText/Default", "#BCBEC8"), 150), fld.X + Ui.S(6), fld.Y + Ui.S(5), Math.Max(Ui.S(6), (int)(fld.Width * (i == 0 ? 0.5 : 0.32))), Ui.S(3));
                    fy += Ui.S(18);
                }
                // link-ish small button
                int lx = rx + Ui.S(40), ly = fy + Ui.S(1);
                if (ly + Ui.S(14) < bodyY + bodyH)
                {
                    Ui.FillRound(g, btn, new Rectangle(lx, ly, Ui.S(40), Ui.S(14)), Ui.S(3));
                    Bar(g, Ui.WithAlpha(btnText, 200), lx + Ui.S(8), ly + Ui.S(6), Ui.S(24), Ui.S(3));
                    using (Pen lp = new Pen(linkCol, 1f)) g.DrawLine(lp, lx + Ui.S(46), ly + Ui.S(9), lx + Ui.S(70), ly + Ui.S(9));
                }

                // status bar
                int sy = H - statusH;
                Bar(g, statusBg, 0, sy, W, statusH);
                Ui.Txt(g, "Pronto", Ui.F(7f), new Rectangle(Ui.S(7), sy, Ui.S(80), statusH), textDim, Ui.LeftMid);
                using (SolidBrush b = new SolidBrush(C("Colors/Success/Main", "#1DB16A"))) g.FillEllipse(b, W - Ui.S(13), sy + (statusH - Ui.S(6)) / 2, Ui.S(6), Ui.S(6));

                g.Restore(st);
            }
            Ui.DrawRound(g, Ui.Border, full, Ui.S(10), 1f);
        }
    }

    public sealed class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Ui.Card; } }
        public override Color MenuBorder { get { return Ui.BorderStrong; } }
        public override Color MenuItemBorder { get { return Ui.Accent; } }
        public override Color MenuItemSelected { get { return Ui.CardHover; } }
        public override Color ImageMarginGradientBegin { get { return Ui.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Ui.Card; } }
        public override Color ImageMarginGradientEnd { get { return Ui.Card; } }
        public override Color MenuItemSelectedGradientBegin { get { return Ui.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Ui.CardHover; } }
        public override Color MenuItemPressedGradientBegin { get { return Ui.CardHover; } }
        public override Color MenuItemPressedGradientEnd { get { return Ui.CardHover; } }
        public override Color SeparatorDark { get { return Ui.Border; } }
        public override Color SeparatorLight { get { return Ui.Border; } }
    }

    public sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Ui.Text : Ui.TextDim;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Ui.Card)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen p = new Pen(Ui.BorderStrong)) e.Graphics.DrawRectangle(p, r);
        }
    }

    // ====================================================================== editor de scripts (esquemas)

    /// <summary>Lista de esquemas de cores do editor de scripts (mesmo desenho do antigo PresetListBox).</summary>
    public sealed class ScriptSchemeListBox : ListBox
    {
        private int _hover = -1;
        private AnimatedListBehavior _animation;

        public ScriptSchemeListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Ui.Panel;
            ForeColor = Ui.Text;
            IntegralHeight = false;
            DoubleBuffered = true;
            TabStop = false;
            _animation = new AnimatedListBehavior(this);

        }

        public void ApplyMetrics() { ItemHeight = Ui.S(54); }

        protected override void Dispose(bool disposing) { if (disposing && _animation != null) { _animation.Dispose(); _animation = null; } base.Dispose(disposing); }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexFromPoint(e.Location);
            if (idx != _hover)
            {
                int old = _hover; _hover = idx; _animation.SetHover(idx);
                InvalidateRow(old); InvalidateRow(_hover);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; _animation.SetHover(-1); InvalidateRow(old);
            base.OnMouseLeave(e);
        }

        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= Items.Count) return;
            Rectangle r = GetItemRectangle(idx);
            if (r.Height > 0) Invalidate(new Rectangle(0, r.Y, ClientSize.Width, r.Height));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            if (e.Index < 0 || e.Index >= Items.Count) { using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, e.Bounds); return; }
            ScriptScheme sc = Items[e.Index] as ScriptScheme;
            if (sc == null) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hover = e.Index == _hover;
            Rectangle b0 = e.Bounds;
            using (SolidBrush bg = new SolidBrush(BackColor)) g.FillRectangle(bg, b0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float hp = hover && _animation != null ? _animation.HoverProgress : 0f;
            Rectangle r = new Rectangle(b0.X + Ui.S(1), b0.Y + Ui.S(3) - Ui.S(1.5f * hp), b0.Width - Ui.S(3), b0.Height - Ui.S(7) + Ui.S(1.5f * hp));
            Ui.FillRound(g, sel ? Ui.CardHover : Ui.Mix(Ui.PanelAlt, Ui.CardHover, hp * 0.48), r, Ui.S(9));
            if (sel) Ui.DrawRound(g, Ui.Accent, r, Ui.S(9), Ui.Sf(1.6f));
            else Ui.DrawRound(g, hover ? Ui.BorderStrong : Ui.Border, r, Ui.S(9), 1f);

            string[] chips = sc.SwatchHexes();
            int cw = Ui.S(12), cgap = Ui.S(3);
            int chipsW = chips.Length * cw + (chips.Length - 1) * cgap;
            int cx = r.Right - Ui.S(11) - chipsW;
            int cy = r.Y + Ui.S(9);
            for (int i = 0; i < chips.Length; i++)
            {
                Rectangle cr = new Rectangle(cx + i * (cw + cgap), cy, cw, cw);
                Ui.FillRound(g, Ui.Hex(chips[i]), cr, Ui.S(3));
                Ui.DrawRound(g, Color.FromArgb(60, 255, 255, 255), cr, Ui.S(3), 1f);
            }
            int textW = Math.Max(30, cx - (r.X + Ui.S(12)) - Ui.S(6));
            Rectangle nameR = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(6), textW, Ui.S(19));
            Ui.Txt(g, sc.Name, Ui.F(10f, FontStyle.Bold), nameR, sel ? Color.White : Ui.Text, Ui.LeftMid);
            Rectangle descR = new Rectangle(r.X + Ui.S(12), r.Y + Ui.S(26), r.Width - Ui.S(24), Ui.S(17));
            Ui.Txt(g, sc.Desc, Ui.F(8.25f), descR, Ui.TextMuted, Ui.LeftMid);
        }
    }

    /// <summary>Prévia de código Luau desenhada com as cores finais do editor de scripts
    /// (chaves "Presets/RobloxDefault/&lt;Token&gt;" do mapa final do tema).</summary>
    public sealed class ScriptCodePreview : Control
    {
        private Dictionary<string, string> _final;
        private static readonly string[] DefaultHex = BuildDefaultHex();

        private sealed class Seg
        {
            public string Text;
            public string Token;
            public Seg(string text, string token) { Text = text; Token = token; }
        }

        private static readonly Seg[][] Lines =
        {
            new[] { new Seg("-- NiceStudio · prévia do editor de scripts", "Comment") },
            new[] { new Seg("local ", "Local"), new Seg("Players", "Default"), new Seg(" = ", "Operator"), new Seg("game", "Default"), new Seg(":", "Operator"), new Seg("GetService", "Method"), new Seg("(", "Bracket"), new Seg("\"Players\"", "String"), new Seg(")", "Bracket") },
            new Seg[0],
            new[] { new Seg("local ", "Local"), new Seg("function ", "Function"), new Seg("saudacao", "FunctionName"), new Seg("(", "Bracket"), new Seg("nome", "Default"), new Seg(": ", "Operator"), new Seg("string", "Type"), new Seg(")", "Bracket"), new Seg(": ", "Operator"), new Seg("string", "Type") },
            new[] { new Seg("    local ", "Local"), new Seg("total", "Default"), new Seg(" = ", "Operator"), new Seg("2", "Number"), new Seg(" + ", "Operator"), new Seg("3", "Number"), new Seg(" * ", "Operator"), new Seg("10", "Number") },
            new[] { new Seg("    if ", "Keyword"), new Seg("nome", "Default"), new Seg(" ~= ", "Operator"), new Seg("nil", "Nil"), new Seg(" then", "Keyword") },
            new[] { new Seg("        print", "Builtin"), new Seg("(", "Bracket"), new Seg("\"Olá, \"", "String"), new Seg(" .. ", "Operator"), new Seg("nome", "Default"), new Seg(", ", "Operator"), new Seg("true", "Bool"), new Seg(")", "Bracket") },
            new[] { new Seg("        return ", "Keyword"), new Seg("\"Total: \"", "String"), new Seg(" .. ", "Operator"), new Seg("total", "Default") },
            new[] { new Seg("    end", "Keyword") },
            new[] { new Seg("    return ", "Keyword"), new Seg("nil", "Nil") },
            new[] { new Seg("end", "Keyword") },
            new Seg[0],
            new[] { new Seg("-- ", "Comment"), new Seg("TODO", "TODO"), new Seg(": experimente outro esquema de cores", "Comment") },
            new[] { new Seg("Players", "Default"), new Seg(".", "Operator"), new Seg("PlayerAdded", "Property"), new Seg(":", "Operator"), new Seg("Connect", "Method"), new Seg("(", "Bracket"), new Seg("function ", "Function"), new Seg("(", "Bracket"), new Seg("jogador", "Default"), new Seg(")", "Bracket") },
            new[] { new Seg("    jogador", "Default"), new Seg(".", "Operator"), new Seg("CharacterAdded", "Property"), new Seg(":", "Operator"), new Seg("Connect", "Method"), new Seg("(", "Bracket"), new Seg("function ", "Function"), new Seg("(", "Bracket"), new Seg("personagem", "Default"), new Seg(")", "Bracket") }
        };

        public ScriptCodePreview()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
        }

        public void SetColors(Dictionary<string, string> final) { _final = final; Invalidate(); }

        private static string[] BuildDefaultHex()
        {
            string[] names = ScriptThemes.Tokens;
            string[] vals = new string[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string key = ScriptThemes.TokenPrefix + names[i];
                string hex = null;
                try
                {
                    JNode f = null;
                    // fallback estático mínimo (Roblox Padrão); valores indisponíveis usam #BCBEC8/#202227.
                    if (key.EndsWith("/Background", StringComparison.Ordinal)) hex = "#202227";
                    else if (key.EndsWith("/Comment", StringComparison.Ordinal) || key.EndsWith("/TODO", StringComparison.Ordinal)) hex = "#6A6F81";
                    else if (key.EndsWith("/Keyword", StringComparison.Ordinal) || key.EndsWith("/Function", StringComparison.Ordinal) || key.EndsWith("/Local", StringComparison.Ordinal)) hex = "#EB7973";
                    else if (key.EndsWith("/String", StringComparison.Ordinal)) hex = "#8EE9B6";
                    else if (key.EndsWith("/Number", StringComparison.Ordinal) || key.EndsWith("/Nil", StringComparison.Ordinal) || key.EndsWith("/Bool", StringComparison.Ordinal)) hex = "#F2BA2A";
                    else if (key.EndsWith("/Builtin", StringComparison.Ordinal)) hex = "#8FB4FF";
                    else if (key.EndsWith("/Method", StringComparison.Ordinal) || key.EndsWith("/FunctionName", StringComparison.Ordinal)) hex = "#FAE4AA";
                    else if (key.EndsWith("/Property", StringComparison.Ordinal)) hex = "#70A0FF";
                    else if (key.EndsWith("/Type", StringComparison.Ordinal)) hex = "#528BFF";
                    else if (key.EndsWith("/Operator", StringComparison.Ordinal)) hex = "#BCBEC8";
                    if (f != null) hex = f.Str;
                }
                catch { }
                vals[i] = hex ?? "#BCBEC8";
            }
            return vals;
        }

        private Color Tok(string token, string fallbackHex)
        {
            string key = ScriptThemes.TokenPrefix + token;
            string hex;
            if (_final != null && _final.TryGetValue(key, out hex) && ColorUtil.IsEditableHex(hex)) return Ui.Hex(hex);
            for (int i = 0; i < ScriptThemes.Tokens.Length; i++)
                if (ScriptThemes.Tokens[i] == token && i < DefaultHex.Length) return Ui.Hex(DefaultHex[i]);
            return Ui.Hex(fallbackHex);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (Width < 40 || Height < 30) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle full = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = Tok("Background", "#202227");
            Color active = Tok("ActiveLine", "#353741");
            using (GraphicsPath clip = Ui.RoundRect(full, Ui.S(10)))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                using (SolidBrush b = new SolidBrush(bg)) g.FillRectangle(b, full);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                int padX = Ui.S(8), padY = Ui.S(8);
                int gutterW = Ui.S(26);
                int lineH = Math.Max(Ui.S(14), Ui.S(17));
                int firstLine = Math.Max(1, Ui.S(4)); // linha "ativa" ilustrativa
                Font codeFont = Ui.F(8.25f, FontStyle.Regular, "Consolas");
                Font numFont = Ui.F(7.5f, FontStyle.Regular, "Consolas");
                TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoClipping;
                int top = padY - Ui.S(2);
                int maxLines = Math.Min(Lines.Length, Math.Max(0, (Height - padY * 2 + Ui.S(2)) / lineH));
                for (int i = 0; i < maxLines; i++)
                {
                    int y = top + i * lineH;
                    if (i + 1 == firstLine)
                    {
                        using (SolidBrush ab = new SolidBrush(active)) g.FillRectangle(ab, 0, y, Width, lineH);
                        using (SolidBrush cb = new SolidBrush(Tok("Ruler", "#6A6F81"))) g.FillRectangle(cb, 0, y, Ui.S(2), lineH);
                    }
                    string num = (i + 1).ToString();
                    TextRenderer.DrawText(g, num, numFont,
                        new Rectangle(padX, y, gutterW - Ui.S(4), lineH),
                        Ui.Mix(Tok("Ruler", "#6A6F81"), bg, 0.25), TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    int x = padX + gutterW;
                    foreach (Seg seg in Lines[i])
                    {
                        Color c = Tok(seg.Token, "#BCBEC8");
                        // texto selecionado na linha ativa? mantém a cor do token para prever o realce.
                        Size sz = TextRenderer.MeasureText(g, seg.Text, codeFont, new Size(4000, lineH), flags);
                        if (x + sz.Width > Width - Ui.S(4)) break;
                        TextRenderer.DrawText(g, seg.Text, codeFont, new Point(x, y + (lineH - sz.Height) / 2), c, flags);
                        x += sz.Width;
                    }
                }
                g.Restore(st);
            }
            Ui.DrawRound(g, Color.FromArgb(140, Ui.BorderStrong), full, Ui.S(10), 1f);
        }
    }

    // ====================================================================== aba Fontes

    /// <summary>Lista de famílias de fontes instaladas; cada nome é desenhado com a própria fonte.</summary>
    public sealed class FontFamilyListBox : ListBox
    {
        private int _hover = -1;
        private AnimatedListBehavior _animation;

        public FontFamilyListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Ui.Panel;
            ForeColor = Ui.Text;
            IntegralHeight = false;
            DoubleBuffered = true;
            TabStop = false;
            _animation = new AnimatedListBehavior(this);

        }

        public void ApplyMetrics() { ItemHeight = Ui.S(48); }

        protected override void Dispose(bool disposing) { if (disposing && _animation != null) { _animation.Dispose(); _animation = null; } base.Dispose(disposing); }

        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string subApp, string subIdList);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { SetWindowTheme(Handle, "DarkMode_Explorer", null); } catch { }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexFromPoint(e.Location);
            if (idx != _hover) { int old = _hover; _hover = idx; _animation.SetHover(idx); InvalidateRow(old); InvalidateRow(_hover); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; _animation.SetHover(-1); InvalidateRow(old);
            base.OnMouseLeave(e);
        }

        private void InvalidateRow(int idx)
        {
            if (idx < 0 || idx >= Items.Count) return;
            Rectangle r = GetItemRectangle(idx);
            if (r.Height > 0) Invalidate(new Rectangle(0, r.Y, ClientSize.Width, r.Height));
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            Graphics g = e.Graphics;
            if (e.Index < 0 || e.Index >= Items.Count) { using (SolidBrush b = new SolidBrush(BackColor)) g.FillRectangle(b, e.Bounds); return; }
            string family = ItemText(e.Index);
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool hover = e.Index == _hover;
            Rectangle b0 = e.Bounds;
            using (SolidBrush bg = new SolidBrush(BackColor)) g.FillRectangle(bg, b0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float hp = hover && _animation != null ? _animation.HoverProgress : 0f;
            Rectangle r = new Rectangle(b0.X + Ui.S(1), b0.Y + Ui.S(2) - Ui.S(1.3f * hp), b0.Width - Ui.S(3), b0.Height - Ui.S(4) + Ui.S(1.3f * hp));
            Ui.FillRound(g, sel ? Ui.Mix(Ui.Accent, Ui.Card, 0.55) : Ui.Mix(Ui.PanelAlt, Ui.CardHover, hp * 0.50), r, Ui.S(6));
            if (sel) Ui.DrawRound(g, Ui.Accent, r, Ui.S(6), Ui.Sf(1.4f));
            Font f;
            try { f = Ui.RawF(14f, FontStyle.Regular, family); }
            catch { f = Ui.RawF(14f, FontStyle.Regular); }
            Rectangle tr = new Rectangle(r.X + Ui.S(10), r.Y, r.Width - Ui.S(16), r.Height);
            Ui.Txt(g, family, f, tr, sel ? Color.White : Ui.Text, Ui.LeftMid);
        }

        private string ItemText(int index)
        {
            object item = Items[index];
            if (item is FontFamilyItem) return ((FontFamilyItem)item).Family;
            return item == null ? "" : item.ToString();
        }
    }

    /// <summary>Item da lista de fontes (permite manter o nome amigável separado do valor).</summary>
    public sealed class FontFamilyItem
    {
        public string Family;
        public override string ToString() { return Family ?? ""; }
    }

    /// <summary>Prévia tipográfica da fonte/estilo escolhidos na aba Fontes.</summary>
    public sealed class FontPreviewBox : Control
    {
        public string Family = "Times New Roman";
        public string Style = FontStyles.Regular;

        public FontPreviewBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
        }

        public void SetFont(string family, string style)
        {
            Family = string.IsNullOrWhiteSpace(family) ? "Times New Roman" : family;
            Style = FontStyles.IsValid(style) ? style : FontStyles.Regular;
            Invalidate();
        }

        private Font Make(float px, FontStyle extra)
        {
            FontStyle fs = FontStyles.ToFontStyle(Style) | extra;
            try { return Ui.RawF(px, fs, Family); }
            catch { return Ui.RawF(px, fs); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (Width < 60 || Height < 50) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle full = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath clip = Ui.RoundRect(full, Ui.S(12)))
            {
                GraphicsState st = g.Save();
                g.SetClip(clip);
                using (SolidBrush b = new SolidBrush(Ui.PanelAlt)) g.FillRectangle(b, full);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                int x = Ui.S(22), w = Width - Ui.S(44);
                int y = Ui.S(14);
                Color lab = Ui.TextMuted, txt = Ui.Text, soft = Ui.AccentSoft, dim = Ui.TextDim;

                Font eyebrow = Ui.RawF(9f, FontStyle.Bold);
                Ui.Txt(g, "PRÉVIA DA FONTE", eyebrow, new Rectangle(x, y, w, eyebrow.Height + Ui.S(4)), lab, Ui.LeftMid);
                y += eyebrow.Height + Ui.S(8);

                Font big = Make(25f, FontStyle.Regular);
                Ui.Txt(g, "NiceStudio · Roblox Studio", big, new Rectangle(x, y, w, big.Height + Ui.S(6)), txt, Ui.LeftMid);
                y += big.Height + Ui.S(8);

                Font mid = Make(14f, FontStyle.Regular);
                Ui.Txt(g, "As palavras do Roblox Studio ficam assim:", mid, new Rectangle(x, y, w, mid.Height + Ui.S(4)), txt, Ui.LeftMid);
                y += mid.Height + Ui.S(2);
                Ui.Txt(g, "ABCDEFGHIJKLM abcdefghijklm 0123456789", mid, new Rectangle(x, y, w, mid.Height + Ui.S(4)), txt, Ui.LeftMid);
                y += mid.Height + Ui.S(8);

                Font code = Make(13f, FontStyle.Regular);
                Ui.Txt(g, "local Players = game:GetService(\"Players\")  -- exemplo de código", code, new Rectangle(x, y, w, code.Height + Ui.S(4)), soft, Ui.LeftMid);
                y += code.Height + Ui.S(8);

                Font small = Make(11.5f, FontStyle.Regular);
                Ui.Txt(g, "ABCDEFGHIJKLMNOPQRSTUVWXYZ  abcdefghijklmnopqrstuvwxyz", small, new Rectangle(x, y, w, small.Height + Ui.S(4)), dim, Ui.LeftMid);
                y += small.Height + Ui.S(2);
                Ui.Txt(g, "0123456789  {} [] () <> @#$%&*+-/=?;:,._!  ÀÁÂÃÇÉÊÍÓÔÕÚ", small, new Rectangle(x, y, w, small.Height + Ui.S(4)), dim, Ui.LeftMid);
                y += small.Height + Ui.S(10);

                string info = (Family ?? "") + "  ·  " + (Style ?? FontStyles.Regular) + "  ·  " + FontStyles.Hint(Style);
                Font infoFont = Ui.RawF(10f, FontStyle.Bold);
                int infoY = Math.Max(y, Height - infoFont.Height - Ui.S(22));
                Ui.Txt(g, info, infoFont, new Rectangle(x, infoY, w, infoFont.Height + Ui.S(4)), soft, Ui.LeftMid);
                g.Restore(st);
            }
            Ui.DrawRound(g, Ui.Border, full, Ui.S(12), 1f);
        }
    }
}
