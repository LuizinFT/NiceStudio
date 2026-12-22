using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace StudioChroma
{
    public sealed class TokenRow
    {
        public TokenInfo T;
        public string CurrentHex;
        public bool Modified;
    }

    public sealed class ColorListBox : ListBox
    {
        private int _hover = -1;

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
        }

        public void ApplyMetrics() { ItemHeight = Ui.S(46); }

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
                _hover = idx;
                InvalidateRow(old);
                InvalidateRow(_hover);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; InvalidateRow(old);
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
            using (SolidBrush bg = new SolidBrush(sel ? Ui.CardHover : (hover ? Ui.Card : BackColor))) g.FillRectangle(bg, b0);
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

        public PresetListBox()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            BackColor = Ui.Panel;
            ForeColor = Ui.Text;
            IntegralHeight = false;
            DoubleBuffered = true;
            TabStop = false;
        }

        public void ApplyMetrics() { ItemHeight = Ui.S(60); }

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
                int old = _hover; _hover = idx;
                InvalidateRow(old); InvalidateRow(_hover);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            int old = _hover; _hover = -1; InvalidateRow(old);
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
            Rectangle r = new Rectangle(b0.X + Ui.S(1), b0.Y + Ui.S(3), b0.Width - Ui.S(3), b0.Height - Ui.S(7));
            Ui.FillRound(g, sel ? Ui.CardHover : (hover ? Ui.Card : Ui.Card), r, Ui.S(9));
            // subtle fill: unselected cards are slightly darker
            if (!sel && !hover) Ui.FillRound(g, Ui.PanelAlt, r, Ui.S(9));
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
            Ui.Txt(g, p.Desc, Ui.F(8.25f), descR, Ui.TextMuted, Ui.LeftMid);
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
        public event Action<string> ChipClicked;

        public StateChips()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Panel;
            Font = Ui.F(8.5f, FontStyle.Bold);
        }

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
            if (hit != _hover) { _hover = hit; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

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
                Ui.FillRound(g, sel ? Ui.Mix(Ui.Accent, Ui.Card, 0.45) : (hover ? Ui.CardHover : Ui.Card), r, Ui.S(7));
                Ui.DrawRound(g, sel ? Ui.Accent : (hover ? Ui.BorderStrong : Ui.Border), r, Ui.S(7), sel ? Ui.Sf(1.4f) : 1f);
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
            Ui.Txt(g, "Original", Ui.F(8f, FontStyle.Bold), new Rectangle(col.X, col.Y, col.Width, Ui.S(15)), Ui.TextMuted, Ui.LeftMid);
            Rectangle small = new Rectangle(col.X, col.Y + Ui.S(17), col.Width, Ui.S(24));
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
}
