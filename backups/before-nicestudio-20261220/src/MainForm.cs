using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace StudioChroma
{
    public sealed class MainForm : Form
    {
        private const string AllCategories = "Todas as categorias";

        // ---- state ----
        private StudioInfo _studio;
        private StockThemes _stock;
        private string _stockLog = "";
        private List<TokenInfo> _tokensDark = new List<TokenInfo>();
        private List<TokenInfo> _tokensLight = new List<TokenInfo>();
        private Dictionary<string, TokenInfo> _byPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private Dictionary<string, TokenInfo> _byPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private Profile _profile = new Profile();
        private string _base = ThemeEngine.BaseDark;
        private JNode _builtDark, _builtLight;
        private Dictionary<string, string> _finalDark = new Dictionary<string, string>(StringComparer.Ordinal);
        private Dictionary<string, string> _finalLight = new Dictionary<string, string>(StringComparer.Ordinal);
        private PatchStatusInfo _status;
        private bool _busy;
        private bool _updatingUi;
        private TokenInfo _selectedToken;
        private string _category = AllCategories;
        private bool _lastRunning;
        private bool _shownOnce;

        // ---- controls ----
        private CardPanel _sidePanel, _centerPanel, _rightPanel;
        private Label _lblTitle, _lblSubtitle;
        private StatusPill _pillStudio, _pillTheme;
        private Label _lblBaseCaption, _lblPresetsCaption, _lblAccentCaption, _lblAccentHex, _lblAccentHint;
        private Label _lblModified;
        private Label _lblEditorTitle, _lblEditorPath, _lblAlphaCaption, _lblAlphaPct, _lblPreviewCaption, _lblPreviewNote, _lblBottomText;
        private FlatButton _btnBaseDark, _btnBaseLight, _btnAccentReset, _btnSave, _btnOpen;
        private FlatButton _btnCategory, _btnApplyHex, _btnEditColor, _btnResetColor;
        private FlatButton _btnOpenFolder, _btnRestore, _btnApply, _btnLaunch;
        private DarkTextBox _txtSearch, _txtHex;
        private AccentSwatch _accentSwatch;
        private ToggleCheck _chkOnlyModified;
        private PresetListBox _lstPresets;
        private ColorListBox _lstColors;
        private ColorPreview _preview;
        private StateChips _chips;
        private AlphaSlider _alpha;
        private MiniPreview _mini;
        private Timer _timer;
        private ToolTip _tip;

        private int _headerH, _bottomH;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int on = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref on, sizeof(int));
            }
            catch { }
        }

        public MainForm()
        {
            Text = "StudioChroma";
            BackColor = Ui.Window;
            ForeColor = Ui.Text;
            Font = Ui.F(9.5f);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Ui.S(1260), Ui.S(820));
            MinimumSize = new Size(Ui.S(1100), Ui.S(720));
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Icon = MakeIcon();

            _profile = Profile.Load();
            _base = _profile.LastBase == ThemeEngine.BaseLight ? ThemeEngine.BaseLight : ThemeEngine.BaseDark;

            BuildControls();
            WireEvents();
            DoLayout();
            UpdateBaseButtons();
            UpdateEditor();
            UpdatePillStudio();

            _timer = new Timer();
            _timer.Interval = 1800;
            _timer.Tick += Timer_Tick;
            _timer.Start();

            Shown += async delegate { if (!_shownOnce) { _shownOnce = true; await ReloadStudioAsync(); } };
            FormClosing += delegate { _profile.Save(); };
        }

        private static Icon MakeIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(64, 64))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    Rectangle r = new Rectangle(2, 2, 60, 60);
                    using (GraphicsPath p = Ui.RoundRect(r, 14))
                    using (LinearGradientBrush lb = new LinearGradientBrush(r, Ui.Accent, Ui.Cyan, 45f)) g.FillPath(lb, p);
                    using (SolidBrush w = new SolidBrush(Color.White)) g.FillEllipse(w, 14, 18, 22, 22);
                    using (SolidBrush w2 = new SolidBrush(Color.FromArgb(230, 255, 255, 255))) g.FillEllipse(w2, 30, 30, 22, 22);
                    using (SolidBrush b = new SolidBrush(Ui.Accent)) g.FillEllipse(b, 22, 26, 12, 12);
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { return null; }
        }

        private sealed class CardPanel : Panel
        {
            public int Radius = 14;
            public CardPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = Ui.Panel;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Ui.Window);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                Ui.FillRound(g, BackColor, r, Ui.S(Radius));
                Ui.DrawRound(g, Ui.Border, r, Ui.S(Radius), 1f);
            }
        }

        private sealed class BusyForm : Form
        {
            public BusyForm(string message)
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                BackColor = Ui.Card;
                ClientSize = new Size(Ui.S(380), Ui.S(96));
                DoubleBuffered = true;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Label l = new Label();
                l.Text = message;
                l.Font = Ui.F(10f, FontStyle.Bold);
                l.ForeColor = Ui.Text;
                l.BackColor = Ui.Card;
                l.AutoSize = false;
                l.Bounds = new Rectangle(Ui.S(22), Ui.S(16), ClientSize.Width - Ui.S(44), Ui.S(24));
                Controls.Add(l);
                ProgressBar pb = new ProgressBar();
                pb.Style = ProgressBarStyle.Marquee;
                pb.MarqueeAnimationSpeed = 28;
                pb.Bounds = new Rectangle(Ui.S(22), Ui.S(54), ClientSize.Width - Ui.S(44), Ui.S(14));
                Controls.Add(pb);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (Pen p = new Pen(Ui.Accent, Ui.Sf(1.5f))) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            }
            public void CenterOn(Form owner)
            {
                if (owner == null) return;
                Point p = owner.PointToScreen(new Point((owner.Width - Width) / 2, (owner.Height - Height) / 2));
                Location = p;
            }
            protected override void OnShown(EventArgs e) { base.OnShown(e); CenterOn(Owner); }
        }

        // ------------------------------------------------------------------ construction

        private static Label MkLabel(string text, Font font, Color fore, Color back)
        {
            Label l = new Label();
            l.Text = text;
            l.Font = font;
            l.ForeColor = fore;
            l.BackColor = back;
            l.AutoSize = false;
            l.UseMnemonic = false;
            l.TextAlign = ContentAlignment.MiddleLeft;
            return l;
        }

        private void BuildControls()
        {
            _sidePanel = new CardPanel(); _centerPanel = new CardPanel(); _rightPanel = new CardPanel();
            Controls.Add(_sidePanel); Controls.Add(_centerPanel); Controls.Add(_rightPanel);

            _lblTitle = MkLabel("StudioChroma", Ui.F(17f, FontStyle.Bold), Ui.Text, Ui.Window);
            _lblSubtitle = MkLabel("Personalize as cores da interface do Roblox Studio", Ui.F(9f), Ui.TextMuted, Ui.Window);
            Controls.Add(_lblTitle); Controls.Add(_lblSubtitle);
            _pillStudio = new StatusPill(); _pillTheme = new StatusPill();
            Controls.Add(_pillStudio); Controls.Add(_pillTheme);

            // sidebar
            _lblBaseCaption = MkLabel("TEMA BASE", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _lblPresetsCaption = MkLabel("PRESETS", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _btnBaseDark = new FlatButton("Escuro", ButtonKind.Secondary); _btnBaseDark.Font = Ui.F(9.5f, FontStyle.Bold);
            _btnBaseLight = new FlatButton("Claro", ButtonKind.Secondary); _btnBaseLight.Font = Ui.F(9.5f, FontStyle.Bold);
            _lstPresets = new PresetListBox();
            _lstPresets.ApplyMetrics();
            _lblAccentCaption = MkLabel("COR DE DESTAQUE", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _accentSwatch = new AccentSwatch();
            _lblAccentHex = MkLabel("#335FFF", Ui.F(11f, FontStyle.Bold, "Consolas"), Ui.Text, Ui.Panel);
            _lblAccentHint = MkLabel("usada em botões, links e seleção", Ui.F(7.75f), Ui.TextDim, Ui.Panel);
            _lblAccentHint.AutoEllipsis = true;
            _btnAccentReset = new FlatButton("↺  Usar padrão do preset", ButtonKind.Link); _btnAccentReset.Font = Ui.F(8.25f, FontStyle.Bold); _btnAccentReset.Visible = false;
            _btnSave = new FlatButton("Salvar tema…", ButtonKind.Ghost); _btnSave.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnOpen = new FlatButton("Abrir tema…", ButtonKind.Ghost); _btnOpen.Font = Ui.F(8.75f, FontStyle.Bold);
            _sidePanel.Controls.AddRange(new Control[] { _lblBaseCaption, _btnBaseDark, _btnBaseLight, _lblPresetsCaption, _lstPresets, _lblAccentCaption, _accentSwatch, _lblAccentHex, _lblAccentHint, _btnAccentReset, _btnSave, _btnOpen });

            // center
            _txtSearch = new DarkTextBox(); _txtSearch.Placeholder = "Buscar cor por nome ou token (ex.: ribbon, texto, botão)…"; _txtSearch.SetInnerBackColor(Ui.InputBg);
            _btnCategory = new FlatButton(AllCategories + "  ▾", ButtonKind.Secondary); _btnCategory.Font = Ui.F(8.75f, FontStyle.Bold);
            _lblModified = MkLabel("", Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
            _chkOnlyModified = new ToggleCheck("Mostrar só cores modificadas");
            _lstColors = new ColorListBox();
            _lstColors.ApplyMetrics();
            _centerPanel.Controls.AddRange(new Control[] { _txtSearch, _btnCategory, _lblModified, _chkOnlyModified, _lstColors });

            // right
            _lblEditorTitle = MkLabel("Selecione uma cor", Ui.F(11.5f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblEditorPath = MkLabel("", Ui.F(8f), Ui.TextDim, Ui.Panel);
            _preview = new ColorPreview();
            _chips = new StateChips();
            _txtHex = new DarkTextBox(); _txtHex.Placeholder = "#RRGGBB"; _txtHex.SetInnerBackColor(Ui.InputBg);
            _txtHex.Inner.Font = Ui.F(11f, FontStyle.Regular, "Consolas");
            _btnApplyHex = new FlatButton("Aplicar", ButtonKind.Primary); _btnApplyHex.Font = Ui.F(9f, FontStyle.Bold);
            _btnEditColor = new FlatButton("Escolher no seletor de cores…", ButtonKind.Secondary);
            _lblAlphaCaption = MkLabel("Opacidade", Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
            _lblAlphaPct = MkLabel("—", Ui.F(8.5f, FontStyle.Bold), Ui.TextMuted, Ui.Panel); _lblAlphaPct.TextAlign = ContentAlignment.MiddleRight;
            _alpha = new AlphaSlider();
            _btnResetColor = new FlatButton("Redefinir esta cor para o original", ButtonKind.Ghost);
            _lblPreviewCaption = MkLabel("PRÉVIA ILUSTRATIVA", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _mini = new MiniPreview();
            _lblPreviewNote = MkLabel("Prévia só para visualizar a paleta. Ao aplicar, o ribbon/barras do topo e o Explorer seguem o preset escolhido (base escura), junto com os painéis, abas de documento e diálogos.", Ui.F(7.5f), Ui.TextDim, Ui.Panel);
            _lblPreviewNote.TextAlign = ContentAlignment.TopLeft;
            _rightPanel.Controls.AddRange(new Control[] { _lblEditorTitle, _lblEditorPath, _preview, _chips, _txtHex, _btnApplyHex, _btnEditColor, _lblAlphaCaption, _lblAlphaPct, _alpha, _btnResetColor, _lblPreviewCaption, _mini, _lblPreviewNote });

            // bottom
            _lblBottomText = MkLabel("", Ui.F(8.5f), Ui.TextMuted, Ui.PanelAlt);
            _lblBottomText.AutoEllipsis = true;
            _btnOpenFolder = new FlatButton("Abrir pasta de temas", ButtonKind.Ghost); _btnOpenFolder.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnRestore = new FlatButton("Restaurar padrão do Studio", ButtonKind.Danger); _btnRestore.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnApply = new FlatButton("Aplicar tema", ButtonKind.Primary);
            _btnLaunch = new FlatButton("Abrir Studio", ButtonKind.Secondary);
            Controls.AddRange(new Control[] { _lblBottomText, _btnOpenFolder, _btnRestore, _btnApply, _btnLaunch });

            _tip = new ToolTip();
            _tip.AutoPopDelay = 15000; _tip.InitialDelay = 350; _tip.ReshowDelay = 100;
            _tip.SetToolTip(_lblBottomText, "");
            _tip.SetToolTip(_btnLaunch, "Abre o Roblox Studio desta versão");
        }

        private void WireEvents()
        {
            Resize += delegate { DoLayout(); };
            _btnBaseDark.Click += delegate { SetBase(ThemeEngine.BaseDark); };
            _btnBaseLight.Click += delegate { SetBase(ThemeEngine.BaseLight); };
            _lstPresets.SelectedIndexChanged += Preset_Selected;
            _accentSwatch.Click += delegate { PickAccent(); };
            _btnAccentReset.Click += delegate
            {
                ThemeSettings s = CurSettings;
                if (s.Accent == null) return;
                s.Accent = null;
                RebuildThemes(); RefreshPresets(); RefreshColorList(true); UpdateAccentUi(); UpdateEditor(); _mini.SetColors(CurFinal); UpdateCounts();
                _profile.Save();
            };
            _txtSearch.TextChanged2 += delegate { RefreshColorList(true); };
            _btnCategory.Click += delegate { ShowCategoryMenu(); };
            _chkOnlyModified.CheckedChanged += delegate { RefreshColorList(true); };
            _lstColors.SelectedIndexChanged += ColorList_Selected;
            _txtHex.TextChanged2 += delegate
            {
                if (_updatingUi || _selectedToken == null) return;
                bool ok = ThemeEngine.NormalizeOverrideHex(_selectedToken.StockHex, _txtHex.Text) != null;
                if (_txtHex.Invalid == ok) { _txtHex.Invalid = !ok; _txtHex.Invalidate(); }
            };
            _txtHex.KeyDown2 += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ApplyHexFromBox(); }
                else if (e.KeyCode == Keys.Escape) { UpdateEditor(); }
            };
            _btnApplyHex.Click += delegate { ApplyHexFromBox(); };
            _btnEditColor.Click += delegate { PickTokenColor(); };
            _btnResetColor.Click += delegate
            {
                if (_selectedToken == null) return;
                SetOverride(_selectedToken, null);
            };
            _alpha.ValueChanged += delegate(object sender, EventArgs args)
            {
                if (_updatingUi || _selectedToken == null || !_selectedToken.HasAlpha) return;
                int av = ((AlphaSlider)sender).Value;
                string cur = CurrentHex(_selectedToken);
                if (!ColorUtil.IsEditableHex(cur)) return;
                string rgb = cur.Length == 9 ? cur.Substring(3) : cur.Substring(1);
                string hex = "#" + av.ToString("X2", CultureInfo.InvariantCulture) + rgb;
                SetOverride(_selectedToken, hex);
            };
            _chips.ChipClicked += delegate(string path)
            {
                Dictionary<string, TokenInfo> map = CurByPath;
                TokenInfo t;
                if (path != null && map.TryGetValue(path, out t)) SelectTokenInList(t);
            };
            _btnSave.Click += delegate { SaveThemeDialog(); };
            _btnOpen.Click += delegate { OpenThemeDialog(); };
            _btnOpenFolder.Click += delegate
            {
                try
                {
                    string dir = Directory.Exists(AppPaths.TargetThemesDir) ? AppPaths.TargetThemesDir : AppPaths.LocalDir;
                    AppPaths.EnsureDir(dir);
                    Process.Start("explorer.exe", "\"" + dir + "\"");
                }
                catch (Exception ex) { Info("Não foi possível abrir a pasta: " + ex.Message); }
            };
            _btnRestore.Click += async delegate { await DoRestoreAsync(); };
            _btnApply.Click += async delegate { await DoApplyAsync(); };
            _btnLaunch.Click += delegate
            {
                if (_studio == null) { Info("Roblox Studio não foi encontrado neste computador."); return; }
                if (StudioLocator.IsRunning()) { Info("O Roblox Studio já está aberto."); return; }
                try { Patcher.LaunchStudio(_studio); }
                catch (Exception ex) { Info("Não foi possível abrir o Roblox Studio: " + ex.Message); }
            };
        }

        // ------------------------------------------------------------------ layout

        private void DoLayout()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int pad = Ui.S(14);
            _headerH = Ui.S(64);
            _bottomH = Ui.S(72);
            int gap = Ui.S(12);
            int top = _headerH + Ui.S(6);
            int contentH = Math.Max(Ui.S(300), H - top - _bottomH - Ui.S(4));
            int sideW = Ui.S(276);
            int rightW = Ui.S(304);
            int centerW = Math.Max(Ui.S(320), W - pad * 2 - sideW - rightW - gap * 2);

            _lblTitle.Bounds = new Rectangle(pad + Ui.S(46), Ui.S(11), Ui.S(260), Ui.S(26));
            _lblSubtitle.Bounds = new Rectangle(pad + Ui.S(47), Ui.S(37), Ui.S(460), Ui.S(18));

            int spW = PillWidth(_pillStudio.PillText), tpW = PillWidth(_pillTheme.PillText);
            int pillH = Ui.S(30);
            _pillTheme.Bounds = new Rectangle(W - pad - tpW, Ui.S(18), tpW, pillH);
            _pillStudio.Bounds = new Rectangle(_pillTheme.Left - Ui.S(8) - spW, Ui.S(18), spW, pillH);

            _sidePanel.Bounds = new Rectangle(pad, top, sideW, contentH);
            _centerPanel.Bounds = new Rectangle(pad + sideW + gap, top, centerW, contentH);
            _rightPanel.Bounds = new Rectangle(W - pad - rightW, top, rightW, contentH);

            LayoutSidebar(sideW, contentH);
            LayoutCenter(centerW, contentH);
            LayoutRight(rightW, contentH);
            LayoutBottom(W, H, pad);
            Invalidate();
        }

        private static int PillWidth(string text)
        {
            Size ts = TextRenderer.MeasureText(text ?? "", Ui.F(8.75f, FontStyle.Bold), new Size(2000, 100), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            return ts.Width + Ui.S(11 + 8 + 7 + 18);
        }

        private void LayoutSidebar(int sideW, int sideH)
        {
            int p = Ui.S(14), sw = sideW - p * 2;
            int y = Ui.S(12);
            _lblBaseCaption.Bounds = new Rectangle(p, y, sw, Ui.S(14)); y += Ui.S(18);
            int half = (sw - Ui.S(6)) / 2;
            _btnBaseDark.Bounds = new Rectangle(p, y, half, Ui.S(34));
            _btnBaseLight.Bounds = new Rectangle(p + half + Ui.S(6), y, half, Ui.S(34));
            y += Ui.S(34) + Ui.S(14);
            _lblPresetsCaption.Bounds = new Rectangle(p, y, sw, Ui.S(14)); y += Ui.S(18);

            int filesH = Ui.S(32) + Ui.S(8);
            int accentH = Ui.S(88);
            int listTop = y;
            int listH = Math.Max(Ui.S(120), sideH - listTop - accentH - filesH - Ui.S(16));
            _lstPresets.Bounds = new Rectangle(p - Ui.S(2), listTop, sw + Ui.S(4), listH);

            int ay = sideH - p - filesH - accentH;
            _lblAccentCaption.Bounds = new Rectangle(p, ay, sw, Ui.S(14));
            _accentSwatch.Bounds = new Rectangle(p, ay + Ui.S(18), Ui.S(48), Ui.S(40));
            _lblAccentHex.Bounds = new Rectangle(p + Ui.S(58), ay + Ui.S(19), Ui.S(110), Ui.S(20));
            _lblAccentHint.Bounds = new Rectangle(p + Ui.S(58), ay + Ui.S(39), sw - Ui.S(58), Ui.S(16));
            _btnAccentReset.Bounds = new Rectangle(p + Ui.S(58), ay + Ui.S(35), sw - Ui.S(58), Ui.S(24));

            int fy = sideH - p - Ui.S(32);
            int fw = (sw - Ui.S(8)) / 2;
            _btnSave.Bounds = new Rectangle(p, fy, fw, Ui.S(32));
            _btnOpen.Bounds = new Rectangle(p + fw + Ui.S(8), fy, fw, Ui.S(32));
        }

        private void LayoutCenter(int cw, int ch)
        {
            int p = Ui.S(14);
            int innerW = cw - p * 2;
            int catW = Ui.S(188);
            _txtSearch.Bounds = new Rectangle(p, Ui.S(12), innerW - catW - Ui.S(8), Ui.S(34));
            _btnCategory.Bounds = new Rectangle(p + innerW - catW, Ui.S(12), catW, Ui.S(34));
            _lblModified.Bounds = new Rectangle(p, Ui.S(54), Ui.S(300), Ui.S(24));
            _chkOnlyModified.Bounds = new Rectangle(p + innerW - Ui.S(228), Ui.S(53), Ui.S(230), Ui.S(26));
            _chkOnlyModified.BackColor = Ui.Panel;
            int listTop = Ui.S(86);
            _lstColors.Bounds = new Rectangle(p - Ui.S(6), listTop, innerW + Ui.S(12), Math.Max(Ui.S(100), ch - listTop - Ui.S(14)));
        }

        private void LayoutRight(int rw, int rh)
        {
            int p = Ui.S(16), w = rw - p * 2;
            int y = Ui.S(11);
            _lblEditorTitle.Bounds = new Rectangle(p, y, w, Ui.S(20)); y += Ui.S(21);
            _lblEditorPath.Bounds = new Rectangle(p, y, w, Ui.S(14)); y += Ui.S(19);
            _preview.Bounds = new Rectangle(p, y, w, Ui.S(84)); y += Ui.S(84) + Ui.S(10);
            _chips.Bounds = new Rectangle(p, y, w, _chips.Height);
            y += _chips.Height + Ui.S(10);
            int applyW = Ui.S(82);
            _txtHex.Bounds = new Rectangle(p, y, w - applyW - Ui.S(8), Ui.S(36));
            _btnApplyHex.Bounds = new Rectangle(p + w - applyW, y, applyW, Ui.S(36));
            y += Ui.S(36) + Ui.S(8);
            _btnEditColor.Bounds = new Rectangle(p, y, w, Ui.S(34));
            y += Ui.S(34) + Ui.S(10);
            _lblAlphaCaption.Bounds = new Rectangle(p, y, w / 2, Ui.S(16));
            _lblAlphaPct.Bounds = new Rectangle(p + w / 2, y, w / 2, Ui.S(16));
            y += Ui.S(17);
            _alpha.Bounds = new Rectangle(p, y, w, Ui.S(24));
            y += Ui.S(24) + Ui.S(8);
            _btnResetColor.Bounds = new Rectangle(p, y, w, Ui.S(32));
            y += Ui.S(32) + Ui.S(12);
            _lblPreviewCaption.Bounds = new Rectangle(p, y, w, Ui.S(14));
            y += Ui.S(18);
            int noteH = Ui.S(42);
            int mh = Math.Max(Ui.S(90), rh - y - noteH - Ui.S(8) - p);
            _mini.Bounds = new Rectangle(p, y, w, mh);
            _lblPreviewNote.Bounds = new Rectangle(p, y + mh + Ui.S(7), w, noteH);
        }

        private void LayoutBottom(int W, int H, int pad)
        {
            int barX = pad, barY = H - _bottomH + Ui.S(4), barW = W - pad * 2, barH = _bottomH - Ui.S(12);
            int bh = Ui.S(36), by = barY + (barH - bh) / 2;
            int x = barX + barW - Ui.S(12);
            _btnLaunch.Width = Ui.S(116);
            x -= _btnLaunch.Width; _btnLaunch.Bounds = new Rectangle(x, by, _btnLaunch.Width, bh);
            x -= Ui.S(8) + Ui.S(146); _btnApply.Bounds = new Rectangle(x, by, Ui.S(146), bh);
            x -= Ui.S(8) + Ui.S(178); _btnRestore.Bounds = new Rectangle(x, by, Ui.S(178), bh);
            x -= Ui.S(8) + Ui.S(140); _btnOpenFolder.Bounds = new Rectangle(x, by, Ui.S(140), bh);
            int textX = barX + Ui.S(16);
            _lblBottomText.Bounds = new Rectangle(textX, barY + Ui.S(6), Math.Max(20, x - textX - Ui.S(14)), barH - Ui.S(12));
        }

        /// <summary>Rounded bottom bar painted behind the bottom controls.</summary>
        private void PaintBottomBar(Graphics g, int W, int H, int pad)
        {
            int barX = pad, barY = H - _bottomH + Ui.S(4), barW = W - pad * 2, barH = _bottomH - Ui.S(12);
            Rectangle r = new Rectangle(barX, barY, barW, barH);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.FillRound(g, Ui.PanelAlt, r, Ui.S(12));
            Ui.DrawRound(g, Ui.Border, r, Ui.S(12), 1f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ui.Window);
            int W = ClientSize.Width, H = ClientSize.Height, pad = Ui.S(14);
            // header background + separator
            using (SolidBrush b = new SolidBrush(Ui.Window)) g.FillRectangle(b, 0, 0, W, _headerH);
            using (Pen p = new Pen(Ui.Border)) g.DrawLine(p, pad, _headerH, W - pad, _headerH);
            // logo mark
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle logo = new Rectangle(pad + Ui.S(2), Ui.S(14), Ui.S(34), Ui.S(34));
            using (GraphicsPath lp = Ui.RoundRect(logo, Ui.S(10)))
            using (LinearGradientBrush lb = new LinearGradientBrush(logo, Ui.Accent, Ui.Cyan, 45f))
            {
                g.FillPath(lb, lp);
                GraphicsState st = g.Save();
                g.SetClip(lp);
                using (SolidBrush w = new SolidBrush(Color.FromArgb(235, 255, 255, 255))) g.FillEllipse(w, logo.X + Ui.S(6), logo.Y + Ui.S(8), Ui.S(13), Ui.S(13));
                using (SolidBrush w2 = new SolidBrush(Color.FromArgb(200, 255, 255, 255))) g.FillEllipse(w2, logo.X + Ui.S(16), logo.Y + Ui.S(15), Ui.S(13), Ui.S(13));
                using (SolidBrush b2 = new SolidBrush(Ui.Accent)) g.FillEllipse(b2, logo.X + Ui.S(11), logo.Y + Ui.S(13), Ui.S(8), Ui.S(8));
                g.Restore(st);
            }
            // bottom bar
            PaintBottomBar(g, W, H, pad);
        }

        // ------------------------------------------------------------------ helpers

        private ThemeSettings CurSettings { get { return _base == ThemeEngine.BaseLight ? _profile.Light : _profile.Dark; } }
        private List<TokenInfo> CurTokens { get { return _base == ThemeEngine.BaseLight ? _tokensLight : _tokensDark; } }
        private Dictionary<string, TokenInfo> CurByPath { get { return _base == ThemeEngine.BaseLight ? _byPathLight : _byPathDark; } }
        private Dictionary<string, string> CurFinal { get { return _base == ThemeEngine.BaseLight ? _finalLight : _finalDark; } }
        private JNode CurStock { get { return _stock == null ? null : (_base == ThemeEngine.BaseLight ? _stock.Light : _stock.Dark); } }

        private bool Ready { get { return CurStock != null && CurTokens.Count > 0; } }

        private string CurrentHex(TokenInfo t)
        {
            string cur;
            if (CurFinal.TryGetValue(t.Path, out cur)) return cur;
            return t.StockHex;
        }

        private void Info(string message)
        {
            MessageBox.Show(this, message, "StudioChroma", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Warn(string message)
        {
            MessageBox.Show(this, message, "StudioChroma", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void SetBottomText(string text)
        {
            _lblBottomText.Text = text ?? "";
            _tip.SetToolTip(_lblBottomText, text ?? "");
        }

        // ------------------------------------------------------------------ loading / reloading

        private sealed class LoadResult
        {
            public StudioInfo Studio;
            public StockThemes Stock;
            public string Log;
            public PatchStatusInfo Status;
            public bool StockChanged;
        }

        private async Task ReloadStudioAsync()
        {
            SetBusyUi(true, "Analisando Roblox Studio…");
            try
            {
                StudioInfo prevStudio = _studio;
                StockThemes prevStock = _stock;
                string prevLog = _stockLog;
                LoadResult r = await Task.Run(delegate
                {
                    LoadResult lr = new LoadResult();
                    lr.Studio = StudioLocator.Find();
                    bool needStock = prevStock == null || prevStudio == null || lr.Studio == null || !string.Equals(prevStudio.ExePath, lr.Studio.ExePath, StringComparison.OrdinalIgnoreCase);
                    if (needStock)
                    {
                        string log;
                        lr.Stock = StockLoader.Load(lr.Studio, out log);
                        lr.Log = log;
                        lr.StockChanged = true;
                    }
                    else
                    {
                        lr.Stock = prevStock;
                        lr.Log = prevLog;
                        lr.StockChanged = false;
                    }
                    lr.Status = Patcher.GetStatus(lr.Studio);
                    return lr;
                });
                _studio = r.Studio;
                _stockLog = r.Log;
                if (r.StockChanged)
                {
                    _stock = r.Stock;
                    _tokensDark = ThemeEngine.Enumerate(_stock != null ? _stock.Dark : null);
                    _tokensLight = ThemeEngine.Enumerate(_stock != null ? _stock.Light : null);
                    _byPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _tokensDark) _byPathDark[t.Path] = t;
                    _byPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _tokensLight) _byPathLight[t.Path] = t;
                    if (_selectedToken != null)
                    {
                        TokenInfo again;
                        if (CurByPath.TryGetValue(_selectedToken.Path, out again)) _selectedToken = again; else _selectedToken = null;
                    }
                    if (_category != AllCategories)
                    {
                        bool exists = false;
                        foreach (TokenInfo t in CurTokens) if (t.Group == _category) { exists = true; break; }
                        if (!exists) _category = AllCategories;
                    }
                    RebuildThemes();
                    RefreshPresets();
                    RefreshColorList(true);
                    UpdateAccentUi();
                    UpdateEditor();
                    _mini.SetColors(CurFinal);
                }
                _status = r.Status;
                UpdateStatusUi();
            }
            catch (Exception ex)
            {
                SetBottomText("Erro ao analisar o Studio: " + ex.Message);
            }
            finally
            {
                SetBusyUi(false, null);
            }
        }

        private void EnableActionButtons()
        {
            _btnApply.Enabled = !_busy && _studio != null;
            _btnRestore.Enabled = !_busy;
            _btnLaunch.Enabled = !_busy && _studio != null;
            _btnOpen.Enabled = !_busy;
            _btnSave.Enabled = !_busy;
        }

        private void SetBusyUi(bool busy, string message)
        {
            _busy = busy;
            UseWaitCursor = busy;
            if (busy) SetBottomText(message ?? "Trabalhando…");
            EnableActionButtons();
        }

        private async Task<T> RunBusy<T>(string message, Func<T> work)
        {
            _busy = true;
            EnableActionButtons();
            SetBottomText(message);
            BusyForm bf = new BusyForm(message);
            bf.Show(this);
            try
            {
                T result = await Task.Run(work);
                return result;
            }
            finally
            {
                bf.Close();
                bf.Dispose();
                _busy = false;
                EnableActionButtons();
            }
        }

        // ------------------------------------------------------------------ theme building / refreshing

        private void RebuildThemes()
        {
            if (_stock != null && _stock.Dark != null) _builtDark = ThemeEngine.Build(_stock.Dark, false, _profile.Dark, out _finalDark);
            else { _builtDark = null; _finalDark = new Dictionary<string, string>(StringComparer.Ordinal); }
            if (_stock != null && _stock.Light != null) _builtLight = ThemeEngine.Build(_stock.Light, true, _profile.Light, out _finalLight);
            else { _builtLight = null; _finalLight = new Dictionary<string, string>(StringComparer.Ordinal); }
        }

        private void SetBase(string b)
        {
            if (_base == b) return;
            _base = b;
            _profile.LastBase = b;
            if (_selectedToken != null)
            {
                TokenInfo again;
                if (CurByPath.TryGetValue(_selectedToken.Path, out again)) _selectedToken = again; else _selectedToken = null;
            }
            _category = AllCategories;
            UpdateBaseButtons();
            RefreshPresets();
            RefreshColorList(true);
            UpdateAccentUi();
            UpdateEditor();
            _mini.SetColors(CurFinal);
            _profile.Save();
        }

        private void UpdateBaseButtons()
        {
            _btnBaseDark.Kind = _base == ThemeEngine.BaseDark ? ButtonKind.Primary : ButtonKind.Secondary;
            _btnBaseLight.Kind = _base == ThemeEngine.BaseLight ? ButtonKind.Primary : ButtonKind.Secondary;
            _btnBaseDark.Invalidate(); _btnBaseLight.Invalidate();
        }

        private void RefreshPresets()
        {
            _updatingUi = true;
            _lstPresets.BeginUpdate();
            _lstPresets.Items.Clear();
            List<PalettePreset> list = Presets.ForBase(_base == ThemeEngine.BaseLight);
            int sel = 0;
            string curId = CurSettings.Preset;
            for (int i = 0; i < list.Count; i++)
            {
                _lstPresets.Items.Add(list[i]);
                if (list[i].Id == curId) sel = i;
            }
            if (_lstPresets.Items.Count > 0) _lstPresets.SelectedIndex = sel;
            _lstPresets.EndUpdate();
            _updatingUi = false;
        }

        private void Preset_Selected(object sender, EventArgs e)
        {
            if (_updatingUi) return;
            PalettePreset p = _lstPresets.SelectedItem as PalettePreset;
            if (p == null) return;
            ThemeSettings s = CurSettings;
            if (s.Preset == p.Id) return;
            s.Preset = p.Id;
            s.Accent = null; // preset brings its own accent
            RebuildThemes();
            RefreshColorList(true);
            UpdateAccentUi();
            UpdateEditor();
            _mini.SetColors(CurFinal);
            _profile.Save();
        }

        private void UpdateAccentUi()
        {
            PalettePreset p = Presets.Find(CurSettings.Preset, _base == ThemeEngine.BaseLight);
            string accent = !string.IsNullOrEmpty(CurSettings.Accent) ? CurSettings.Accent : (p != null ? p.Accent : "335FFF");
            _accentSwatch.HexColor = "#" + accent;
            _accentSwatch.Invalidate();
            _lblAccentHex.Text = "#" + accent;
            bool custom = !string.IsNullOrEmpty(CurSettings.Accent);
            _btnAccentReset.Visible = custom;
            _btnAccentReset.Enabled = custom;
            _lblAccentHint.Visible = !custom;
            _btnAccentReset.Invalidate();
        }

        private void PickAccent()
        {
            PalettePreset p = Presets.Find(CurSettings.Preset, _base == ThemeEngine.BaseLight);
            string cur = !string.IsNullOrEmpty(CurSettings.Accent) ? CurSettings.Accent : (p != null ? p.Accent : "335FFF");
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.AnyColor = true;
                cd.Color = Ui.Hex("#" + cur);
                if (cd.ShowDialog(this) != DialogResult.OK) return;
                string hex = cd.Color.R.ToString("X2", CultureInfo.InvariantCulture) + cd.Color.G.ToString("X2", CultureInfo.InvariantCulture) + cd.Color.B.ToString("X2", CultureInfo.InvariantCulture);
                CurSettings.Accent = hex;
                RebuildThemes();
                RefreshColorList(true);
                UpdateAccentUi();
                UpdateEditor();
                _mini.SetColors(CurFinal);
                _profile.Save();
            }
        }

        private void RefreshColorList(bool keepSelectionByPath)
        {
            _updatingUi = true;
            string prevPath = keepSelectionByPath && _selectedToken != null ? _selectedToken.Path : null;
            string q = (_txtSearch.Text ?? "").Trim().ToLowerInvariant();
            _lstColors.BeginUpdate();
            _lstColors.Items.Clear();
            int selIdx = -1;
            if (CurStock != null)
            {
                foreach (TokenInfo t in CurTokens)
                {
                    string cur = CurrentHex(t);
                    bool mod = !string.Equals(cur, t.StockHex, StringComparison.OrdinalIgnoreCase);
                    if (q.Length > 0 && t.SearchText.IndexOf(q, StringComparison.Ordinal) < 0) continue;
                    if (_category != AllCategories && t.Group != _category) continue;
                    if (_chkOnlyModified.Checked && !mod) continue;
                    if (prevPath != null && t.Path == prevPath) selIdx = _lstColors.Items.Count;
                    _lstColors.Items.Add(new TokenRow { T = t, CurrentHex = cur, Modified = mod });
                }
            }
            if (selIdx >= 0) _lstColors.SelectedIndex = selIdx;
            _lstColors.EndUpdate();
            _updatingUi = false;
            UpdateCounts();
        }

        private void UpdateCounts()
        {
            if (CurStock == null) { _lblModified.Text = "Modelos de tema indisponíveis"; return; }
            int total = CurTokens.Count, modified = 0, shown = _lstColors.Items.Count;
            foreach (TokenInfo t in CurTokens) if (!string.Equals(CurrentHex(t), t.StockHex, StringComparison.OrdinalIgnoreCase)) modified++;
            string text = modified + " de " + total + " cores modificadas";
            if (shown != total) text += "  ·  " + shown + " exibidas";
            _lblModified.Text = text;
            _lblModified.ForeColor = modified > 0 ? Ui.AccentSoft : Ui.TextMuted;
        }

        private int FindRowIndex(string path)
        {
            for (int i = 0; i < _lstColors.Items.Count; i++)
            {
                TokenRow r = _lstColors.Items[i] as TokenRow;
                if (r != null && r.T.Path == path) return i;
            }
            return -1;
        }

        private void ColorList_Selected(object sender, EventArgs e)
        {
            if (_updatingUi) return;
            int i = _lstColors.SelectedIndex;
            if (i < 0 || i >= _lstColors.Items.Count) return;
            TokenRow r = _lstColors.Items[i] as TokenRow;
            if (r == null) return;
            _selectedToken = r.T;
            UpdateEditor();
        }

        private void SelectTokenInList(TokenInfo t)
        {
            _selectedToken = t;
            int idx = FindRowIndex(t.Path);
            _updatingUi = true;
            _lstColors.SelectedIndex = idx;
            _updatingUi = false;
            UpdateEditor();
        }

        private void UpdateRowFor(TokenInfo t)
        {
            if (t == null) return;
            for (int i = 0; i < _lstColors.Items.Count; i++)
            {
                TokenRow r = _lstColors.Items[i] as TokenRow;
                if (r != null && r.T.Path == t.Path)
                {
                    r.CurrentHex = CurrentHex(t);
                    r.Modified = !string.Equals(r.CurrentHex, t.StockHex, StringComparison.OrdinalIgnoreCase);
                    Rectangle b = _lstColors.GetItemRectangle(i);
                    if (b.Height > 0) _lstColors.Invalidate(new Rectangle(0, b.Y, _lstColors.ClientSize.Width, b.Height));
                    break;
                }
            }
        }

        private void UpdateEditor()
        {
            TokenInfo t = _selectedToken;
            _updatingUi = true;
            if (t == null)
            {
                _lblEditorTitle.Text = "Selecione uma cor";
                _lblEditorPath.Text = "Escolha um item na lista à esquerda";
                _preview.Set(null, null, false, false);
                _txtHex.Text = "";
                _txtHex.Enabled = false;
                _btnApplyHex.Enabled = false; _btnEditColor.Enabled = false; _btnResetColor.Enabled = false;
                _alpha.Enabled = false; _alpha.Value = 0;
                _lblAlphaPct.Text = "—";
                _chips.SetChips(null);
                _updatingUi = false;
                DoLayout();
                return;
            }
            string cur = CurrentHex(t);
            bool mod = !string.Equals(cur, t.StockHex, StringComparison.OrdinalIgnoreCase);
            _lblEditorTitle.Text = t.IsCurated ? t.Label : (t.TokenName + " / " + t.StateName);
            _lblEditorPath.Text = t.Path;
            _preview.Set(cur, t.StockHex, true, mod);
            _txtHex.Enabled = true; _btnApplyHex.Enabled = true; _btnEditColor.Enabled = true; _btnResetColor.Enabled = mod;
            _txtHex.Invalid = false; _txtHex.Text = cur; _txtHex.Invalidate();
            _alpha.Enabled = t.HasAlpha;
            if (t.HasAlpha)
            {
                uint argb;
                int a = ColorUtil.TryParse(cur, out argb) ? ColorUtil.A(argb) : 255;
                _alpha.Value = a;
                _lblAlphaPct.Text = Math.Round(a / 255.0 * 100) + "%  (" + a + ")";
            }
            else
            {
                _alpha.Value = 255;
                _lblAlphaPct.Text = "cor sem canal alfa";
            }
            _alpha.Invalidate();

            // sibling state chips
            List<StateChip> chips = new List<StateChip>();
            int ls = t.Path.LastIndexOf('/');
            if (ls > 0)
            {
                string parent = t.Path.Substring(0, ls);
                foreach (TokenInfo o in CurTokens)
                {
                    if (o.Path.Length <= parent.Length + 1) continue;
                    if (!o.Path.StartsWith(parent, StringComparison.Ordinal) || o.Path[parent.Length] != '/') continue;
                    string rest = o.Path.Substring(parent.Length + 1);
                    if (rest.IndexOf('/') >= 0) continue;
                    chips.Add(new StateChip { Path = o.Path, Label = rest, Hex = CurrentHex(o), Selected = o.Path == t.Path });
                }
            }
            // only show chips when there is more than one variation
            if (chips.Count <= 1) chips.Clear();
            foreach (StateChip c in chips) c.Hex = CurrentHex(CurByPath.ContainsKey(c.Path) ? CurByPath[c.Path] : t);
            _updatingUi = false;
            _chips.SetChips(chips);
            DoLayout();
        }

        private void SetOverride(TokenInfo t, string hex)
        {
            if (t == null) return;
            ThemeSettings s = CurSettings;
            string norm = hex == null ? null : ThemeEngine.NormalizeOverrideHex(t.StockHex, hex);
            if (hex != null && norm == null) return;
            if (norm != null && string.Equals(norm, t.StockHex, StringComparison.OrdinalIgnoreCase)) norm = null;
            if (norm == null) s.Overrides.Remove(t.Path);
            else s.Overrides[t.Path] = norm;
            RebuildThemes();
            UpdateRowFor(t);
            UpdateEditor();
            _mini.SetColors(CurFinal);
            UpdateCounts();
            _profile.Save();
        }

        private void ApplyHexFromBox()
        {
            if (_selectedToken == null) return;
            string norm = ThemeEngine.NormalizeOverrideHex(_selectedToken.StockHex, _txtHex.Text);
            if (norm == null)
            {
                _txtHex.Invalid = true; _txtHex.Invalidate();
                SetBottomText("Valor hexadecimal inválido. Use #RRGGBB" + (_selectedToken.HasAlpha ? " ou #AARRGGBB (alfa primeiro)." : "."));
                return;
            }
            SetOverride(_selectedToken, norm);
            SetBottomText("");
        }

        private void PickTokenColor()
        {
            if (_selectedToken == null) return;
            string cur = CurrentHex(_selectedToken);
            uint argb;
            Color initial = ColorUtil.TryParse(cur, out argb) ? Color.FromArgb(255, ColorUtil.R(argb), ColorUtil.G(argb), ColorUtil.B(argb)) : Color.White;
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true; cd.AnyColor = true; cd.Color = initial;
                if (cd.ShowDialog(this) != DialogResult.OK) return;
                string rgb = cd.Color.R.ToString("X2", CultureInfo.InvariantCulture) + cd.Color.G.ToString("X2", CultureInfo.InvariantCulture) + cd.Color.B.ToString("X2", CultureInfo.InvariantCulture);
                string hex = _selectedToken.HasAlpha ? "#" + ColorUtil.A(argb).ToString("X2", CultureInfo.InvariantCulture) + rgb : "#" + rgb;
                if (_selectedToken.HasAlpha && cur.Length != 9) hex = "#FF" + rgb;
                SetOverride(_selectedToken, hex);
            }
        }

        private void ShowCategoryMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = Ui.Card; menu.ForeColor = Ui.Text;
            menu.Font = Ui.F(9.25f);
            menu.ShowCheckMargin = true; menu.ShowImageMargin = false;
            menu.Padding = new Padding(0, Ui.S(4), 0, Ui.S(4));
            List<string> groups = new List<string>();
            foreach (string grp in ThemeEngine.GroupOrder)
            {
                foreach (TokenInfo t in CurTokens) if (t.Group == grp) { groups.Add(grp); break; }
            }
            AddMenuChoice(menu, AllCategories);
            menu.Items.Add(new ToolStripSeparator());
            foreach (string grp in groups) AddMenuChoice(menu, grp);
            menu.Closed += delegate { BeginInvoke((Action)(() => menu.Dispose())); };
            menu.Show(_btnCategory, new Point(0, _btnCategory.Height + Ui.S(2)));
        }

        private void AddMenuChoice(ContextMenuStrip menu, string text)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            it.Checked = _category == text;
            it.ForeColor = Ui.Text;
            it.BackColor = Ui.Card;
            it.Padding = new Padding(Ui.S(4), Ui.S(3), Ui.S(10), Ui.S(3));
            it.Click += delegate
            {
                _category = text;
                _btnCategory.Text = text + "  ▾";
                RefreshColorList(true);
            };
            menu.Items.Add(it);
        }

        // ------------------------------------------------------------------ status / pills

        private void RefreshStatusFromDisk()
        {
            if (_studio == null) return;
            try { _status = Patcher.GetStatus(_studio); } catch { }
            UpdateStatusUi();
        }

        private void UpdatePillStudio()
        {
            bool running = StudioLocator.IsRunning();
            if (_studio == null)
            {
                _pillStudio.Set("Studio não encontrado", Ui.TextDim, Ui.Card, Ui.Border);
            }
            else if (running)
            {
                _pillStudio.Set("Studio " + _studio.ShortVersion + " · aberto", Ui.Amber, Ui.Mix(Ui.Amber, Ui.Card, 0.86), Ui.Mix(Ui.Amber, Ui.Card, 0.6));
            }
            else
            {
                _pillStudio.Set("Studio " + _studio.ShortVersion + " · fechado", Ui.Green, Ui.Mix(Ui.Green, Ui.Card, 0.88), Ui.Mix(Ui.Green, Ui.Card, 0.62));
            }
            DoLayout();
        }

        private void UpdateStatusUi()
        {
            if (_status == null)
            {
                _pillTheme.Set("Verificando…", Ui.TextDim, Ui.Card, Ui.Border);
            }
            else
            {
                Color dot, fill, border;
                PillColors(_status.Status, out dot, out fill, out border);
                _pillTheme.Set(_status.Headline, dot, fill, border);
            }
            UpdatePillStudio();
            string src = "";
            if (_stock != null)
                src = "  ·  Modelos: escuro " + StockLoader.SourceLabel(_stock.SourceDark) + ", claro " + StockLoader.SourceLabel(_stock.SourceLight) + ".";
            string detail = _status != null ? _status.Headline + " — " + _status.Detail : "";
            SetBottomText(detail + src);
            _tip.SetToolTip(_lblBottomText, detail + src);
            _btnApply.Text = _status != null && _status.Status == PatchStatus.StudioUpdated ? "Reaplicar tema" : "Aplicar tema";
            RefreshCategoryButton();
        }

        private void RefreshCategoryButton()
        {
            _btnCategory.Text = _category + "  ▾";
        }

        private static void PillColors(PatchStatus st, out Color dot, out Color fill, out Color border)
        {
            switch (st)
            {
                case PatchStatus.Applied:
                    dot = Ui.Green; fill = Ui.Mix(Ui.Green, Ui.Card, 0.88); border = Ui.Mix(Ui.Green, Ui.Card, 0.62); break;
                case PatchStatus.StudioUpdated:
                case PatchStatus.PatchedUnknown:
                    dot = Ui.Amber; fill = Ui.Mix(Ui.Amber, Ui.Card, 0.86); border = Ui.Mix(Ui.Amber, Ui.Card, 0.6); break;
                case PatchStatus.Inconsistent:
                    dot = Ui.Red; fill = Ui.Mix(Ui.Red, Ui.Card, 0.86); border = Ui.Mix(Ui.Red, Ui.Card, 0.6); break;
                default:
                    dot = Ui.TextMuted; fill = Ui.Card; border = Ui.Border; break;
            }
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (_busy || !_shownOnce) return;
            bool running = StudioLocator.IsRunning();
            if (running != _lastRunning)
            {
                _lastRunning = running;
                UpdatePillStudio();
                if (!running)
                {
                    // Studio closed: it may have updated itself or the user may have restored it. Refresh in background.
                    _ = RefreshStudioLightAsync();
                }
            }
        }

        private async Task RefreshStudioLightAsync()
        {
            if (_busy) return;
            try
            {
                StudioInfo latest = await Task.Run(() => StudioLocator.Find());
                if (latest == null) { _studio = null; await ReloadStudioAsync(); return; }
                if (_studio == null || !string.Equals(latest.ExePath, _studio.ExePath, StringComparison.OrdinalIgnoreCase))
                {
                    await ReloadStudioAsync();
                    return;
                }
                PatchStatusInfo st = await Task.Run(() => Patcher.GetStatus(latest));
                _status = st;
                UpdateStatusUi();
            }
            catch { }
        }

        // ------------------------------------------------------------------ apply / restore / launch

        private async Task DoApplyAsync()
        {
            if (_busy) return;
            if (StudioLocator.IsRunning())
            {
                Info("O Roblox Studio está aberto.\n\nFeche o Studio (salvando seus projetos) e clique em \"Aplicar tema\" novamente.\n\nO StudioChroma não fecha o Studio sozinho para não arriscar alterações não salvas.");
                return;
            }
            SetBusyUi(true, "Verificando versão do Roblox Studio…");
            StudioInfo latest = null;
            try
            {
                StudioInfo prev = _studio;
                latest = await Task.Run(() => StudioLocator.Find());
                if (latest == null) { SetBusyUi(false, null); Info("Roblox Studio não foi encontrado em %LOCALAPPDATA%\\Roblox\\Versions."); return; }
                if (prev == null || !string.Equals(prev.ExePath, latest.ExePath, StringComparison.OrdinalIgnoreCase) || _stock == null)
                {
                    // Studio changed/updated since last load: reload stock themes for the new version
                    await ReloadStudioAsync();
                }
                _studio = latest;
                if (!Ready)
                {
                    Warn("Não foi possível carregar os modelos de tema do Studio. Nada foi aplicado.");
                    return;
                }
                RebuildThemes();
                string darkJson = _builtDark.ToJson();
                string lightJson = _builtLight.ToJson();
                _profile.Save();
                ApplyOutcome outcome = await RunBusy("Aplicando tema ao Roblox Studio…", delegate
                {
                    return Patcher.Apply(latest, darkJson, lightJson, _profile.Dark);
                });
                if (!outcome.Ok)
                {
                    Warn("Não foi possível aplicar o tema:\n\n" + outcome.Message);
                    return;
                }
                string text = outcome.Message;
                if (!string.IsNullOrEmpty(outcome.Notes)) text += "\n\n" + outcome.Notes.Trim();
                text += "\n\nDeseja abrir o Roblox Studio agora?";
                DialogResult dr = MessageBox.Show(this, text, "StudioChroma", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (dr == DialogResult.Yes)
                {
                    try { Patcher.LaunchStudio(latest); }
                    catch (Exception ex) { Warn("O tema foi aplicado, mas não foi possível abrir o Studio: " + ex.Message); }
                }
            }
            catch (Exception ex)
            {
                Warn("Erro inesperado ao aplicar o tema: " + ex.Message);
            }
            finally
            {
                SetBusyUi(false, null);
                RefreshStatusFromDisk();
            }
        }

        private async Task DoRestoreAsync()
        {
            if (_busy) return;
            if (StudioLocator.IsRunning())
            {
                Info("O Roblox Studio está aberto.\n\nFeche o Studio para restaurar o padrão.");
                return;
            }
            DialogResult dr = MessageBox.Show(this,
                "Restaurar o Roblox Studio ao padrão?\n\n• O executável modificado volta a carregar os temas originais da Roblox (bytes originais restaurados e SHA-256 conferido).\n• Os plugins do Ribbon e do Explorer voltam às cores originais (SHA-256 conferido).\n• Os arquivos em C:\\Platfor\\Base\\QtUI\\themes são removidos.\n• O seu perfil de cores no StudioChroma é mantido.\n\nContinuar?",
                "StudioChroma", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;
            try
            {
                ApplyOutcome outcome = await RunBusy("Restaurando o Roblox Studio…", delegate { return Patcher.Restore(); });
                SetBusyUi(false, null);
                RefreshStatusFromDisk();
                if (outcome.Ok) Info(outcome.Message);
                else Warn(outcome.Message);
            }
            catch (Exception ex)
            {
                SetBusyUi(false, null);
                RefreshStatusFromDisk();
                Warn("Erro inesperado ao restaurar: " + ex.Message);
            }
        }

        // ------------------------------------------------------------------ save / open theme files

        private static string FileNodeText(ThemeSettings s, string baseKind)
        {
            JNode root = JNode.NewObject();
            root.Set("Format", JNode.String("StudioChromaTheme/1"));
            root.Set("Base", JNode.String(baseKind));
            root.Set("Preset", JNode.String(s.Preset ?? ""));
            root.Set("Accent", string.IsNullOrEmpty(s.Accent) ? JNode.Null() : JNode.String(s.Accent));
            JNode ov = JNode.NewObject();
            foreach (KeyValuePair<string, string> kv in s.Overrides) ov.Set(kv.Key, JNode.String(kv.Value));
            root.Set("Overrides", ov);
            return root.ToJson();
        }

        private void SaveThemeDialog()
        {
            try
            {
                AppPaths.EnsureDir(AppPaths.ThemesDir);
                using (SaveFileDialog sf = new SaveFileDialog())
                {
                    sf.Title = "Salvar tema";
                    sf.Filter = "Tema do StudioChroma (*.chroma.json)|*.chroma.json|Qualquer JSON (*.json)|*.json";
                    sf.InitialDirectory = AppPaths.ThemesDir;
                    sf.FileName = "meu-tema-" + (_base == ThemeEngine.BaseLight ? "claro" : "escuro") + ".chroma.json";
                    if (sf.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllText(sf.FileName, FileNodeText(CurSettings, _base), new UTF8Encoding(false));
                    SetBottomText("Tema salvo em " + sf.FileName);
                }
            }
            catch (Exception ex) { Warn("Não foi possível salvar o tema: " + ex.Message); }
        }

        private void OpenThemeDialog()
        {
            try
            {
                AppPaths.EnsureDir(AppPaths.ThemesDir);
                using (OpenFileDialog of = new OpenFileDialog())
                {
                    of.Title = "Abrir tema";
                    of.Filter = "Temas (*.chroma.json;*.json)|*.chroma.json;*.json|Todos os arquivos (*.*)|*.*";
                    of.InitialDirectory = AppPaths.ThemesDir;
                    if (of.ShowDialog(this) != DialogResult.OK) return;
                    LoadThemeFile(of.FileName);
                }
            }
            catch (Exception ex) { Warn("Não foi possível abrir o tema: " + ex.Message); }
        }

        private void LoadThemeFile(string path)
        {
            if (_stock == null) { Warn("Os modelos de tema ainda não foram carregados."); return; }
            string text = File.ReadAllText(path, Encoding.UTF8);
            JNode n = JNode.Parse(text);
            if (n == null || n.Kind != JKind.Object) throw new FormatException("O arquivo não contém um objeto JSON.");
            JNode fmt = n.Get("Format");
            if (fmt != null && fmt.Kind == JKind.String && fmt.Str != null && fmt.Str.StartsWith("StudioChromaTheme", StringComparison.Ordinal))
            {
                JNode b = n.Get("Base");
                string baseKind = (b != null && b.Kind == JKind.String && b.Str == ThemeEngine.BaseLight) ? ThemeEngine.BaseLight : ThemeEngine.BaseDark;
                ThemeSettings s = Profile.ParseSettings(n, baseKind == ThemeEngine.BaseLight);
                if (baseKind == ThemeEngine.BaseLight) _profile.Light = s; else _profile.Dark = s;
                _base = baseKind; _profile.LastBase = baseKind;
                if (_selectedToken != null)
                {
                    TokenInfo again;
                    if (CurByPath.TryGetValue(_selectedToken.Path, out again)) _selectedToken = again; else _selectedToken = null;
                }
                _category = AllCategories;
                UpdateBaseButtons();
                RefreshPresets();
                RefreshColorList(true);
                UpdateAccentUi();
                UpdateEditor();
                _mini.SetColors(CurFinal);
                _profile.Save();
                SetBottomText("Tema carregado de " + path + " (" + s.Overrides.Count + " cores personalizadas, preset \"" + Presets.Find(s.Preset, baseKind == ThemeEngine.BaseLight).Name + "\"). Clique em Aplicar tema para usar no Studio.");
                return;
            }
            // try Roblox theme JSON (e.g. hand-edited FoundationDarkTheme.json)
            Dictionary<string, string> diffDark = ThemeEngine.DiffImportedTheme(_stock.Dark, n);
            Dictionary<string, string> diffLight = ThemeEngine.DiffImportedTheme(_stock.Light, n);
            if (diffDark == null && diffLight == null) throw new FormatException("O arquivo não é um tema do StudioChroma nem um FoundationTheme.json da Roblox.");
            bool useLight = diffLight != null && (diffDark == null || diffLight.Count < diffDark.Count);
            Dictionary<string, string> diff = useLight ? diffLight : diffDark;
            string bk = useLight ? ThemeEngine.BaseLight : ThemeEngine.BaseDark;
            ThemeSettings ns = new ThemeSettings();
            ns.Preset = Presets.DefaultIdFor(useLight);
            ns.Accent = null;
            foreach (KeyValuePair<string, string> kv in diff) ns.Overrides[kv.Key] = kv.Value;
            if (useLight) _profile.Light = ns; else _profile.Dark = ns;
            _base = bk; _profile.LastBase = bk;
            if (_selectedToken != null)
            {
                TokenInfo again;
                if (CurByPath.TryGetValue(_selectedToken.Path, out again)) _selectedToken = again; else _selectedToken = null;
            }
            _category = AllCategories;
            UpdateBaseButtons();
            RefreshPresets();
            RefreshColorList(true);
            UpdateAccentUi();
            UpdateEditor();
            _mini.SetColors(CurFinal);
            _profile.Save();
            SetBottomText("Tema do Studio importado como " + diff.Count + " diferenças em relação ao padrão (" + (useLight ? "tema claro" : "tema escuro") + "). Clique em Aplicar tema para usar no Studio.");
        }
    }
}
