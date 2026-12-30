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
        private const string AllCategories = ScriptThemes.GroupAll;

        // ---- state ----
        private StudioInfo _studio;
        private StockThemes _stock;
        private string _stockLog = "";
        private List<TokenInfo> _tokensDark = new List<TokenInfo>();
        private List<TokenInfo> _tokensLight = new List<TokenInfo>();
        private Dictionary<string, TokenInfo> _byPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private Dictionary<string, TokenInfo> _byPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private List<TokenInfo> _layoutTokensDark = new List<TokenInfo>();
        private List<TokenInfo> _layoutTokensLight = new List<TokenInfo>();
        private Dictionary<string, TokenInfo> _layoutByPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private Dictionary<string, TokenInfo> _layoutByPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
        private Profile _profile = new Profile();
        private string _base = ThemeEngine.BaseDark;
        private JNode _builtDark, _builtLight;
        private Dictionary<string, string> _finalDark = new Dictionary<string, string>(StringComparer.Ordinal);
        private Dictionary<string, string> _finalLight = new Dictionary<string, string>(StringComparer.Ordinal);
        private PatchStatusInfo _status;
        private bool _busy;
        private bool _updatingUi;
        private bool _updatingFonts;
        private bool _updatingStudioLanguageCombo;
        private TokenInfo _selectedToken;
        private string _category = AllCategories;
        private bool _lastRunning;
        private bool _shownOnce;
        private List<string> _fontFamilies = new List<string>();

        // ---- controls ----
        private CardPanel _sidePanel, _centerPanel, _rightPanel;
        private Label _lblTitle, _lblSubtitle;
        private Label _lblColorControlsCaption, _lblLayoutPresetsCaption;
        private WelcomeBackgroundPanel _welcomePanel;
        private Panel _pageTabsPanel, _modsPanel, _fontsPanel, _languagesPanel;
        private CardPanel _languageUiCard, _languageStudioCard;
        private Label _lblLanguageUiTitle, _lblLanguageUiDescription, _lblLanguageStudioTitle, _lblLanguageStudioDescription;
        private ComboBox _cmbUiLanguage, _cmbStudioLanguage;
        private PageTabButton _tabLanguages;
        private Label _lblWelcomeTitle, _lblWelcomeDescription, _lblWelcomeOptions;
        private CardPanel _welcomeCard, _modsCard;
        private Label _lblModsTitle, _lblModsDescription, _lblModsEmptyTitle, _lblModsEmptyDescription, _lblModsDirectory;
        private FlatButton _btnWelcomePresets, _btnWelcomeLayout, _btnWelcomeMods, _btnWelcomeFonts, _btnRefreshMods;
        private FlowLayoutPanel _modsGrid;
        private PageTabButton _tabWelcome, _tabPresets, _tabLayout, _tabMods, _tabFonts;
        private PageTransitionOverlay _pageTransitionOverlay;
        private const int PageTransitionDurationMs = 280;
        private string _activePage = "welcome";
        private Timer _modsScanTimer;
        private string _modsSnapshot;
        // aba Fontes
        private Label _lblFontsTitle, _lblFontsDescription, _lblFontFamilyCaption, _lblFontStyleCaption, _lblFontSizeCaption, _lblFontSizeValue, _lblFontsStatus, _lblFontsApplied;
        private TrackBar _fontScale;
        private FontFamilyListBox _lstFonts;
        private DarkTextBox _txtFontSearch;
        private FontPreviewBox _fontPreview;
        private FlatButton _btnFontStyleRegular, _btnFontStyleBold, _btnFontStyleItalic, _btnFontStyleBoldItalic;
        private FlatButton _btnApplyFont, _btnRestoreFonts;
        private sealed class ModEntry
        {
            public string Folder, Id, Name, Description, Preview, PluginFile, InstallFile, Source;
            public string Type, RuntimeMode, AssetFile, AssetDirectory, LegacyPluginFile, PlaylistFolder;
            public bool Installed;
            public string TargetPath;
        }
        private Panel _pendingPanel;
        private CardPanel _pendingCard;
        private Label _lblPendingTitle, _lblPendingDescription, _lblPendingStatus, _lblPendingOptional;
        private ListBox _lstPendingRequirements;
        private ProgressBar _pendingProgress;
        private FlatButton _btnInstallRequirements, _btnLocateStudio, _btnOpenStudioPending, _btnRecheckRequirements;
        private bool _environmentReady, _installingRequirements;
        private Image _logoImage;
        private StatusPill _pillStudio, _pillTheme;
        private Label _lblBaseCaption, _lblPresetsCaption, _lblAccentCaption, _lblAccentHex, _lblAccentHint;
        private Label _lblModified;
        private Label _lblEditorTitle, _lblEditorPath, _lblAlphaCaption, _lblAlphaPct, _lblPreviewCaption, _lblPreviewNote, _lblBottomText;
        private FlatButton _btnBaseDark, _btnBaseLight, _btnAccentReset, _btnSave, _btnOpen, _btnExportVinegar;
        private FlatButton _btnCategory, _btnApplyHex, _btnEditColor, _btnResetColor;
        private FlatButton _btnOpenFolder, _btnRestore, _btnApply, _btnLaunch, _btnCheckEnvironment;
        private DarkTextBox _txtSearch, _txtHex, _txtPresetSearch, _txtScriptPresetSearch;
        private AccentSwatch _accentSwatch;
        private ToggleCheck _chkOnlyModified;
        private ScriptSchemeListBox _lstPresets;
        private PresetListBox _layoutPresetList;
        private ColorListBox _lstColors;
        private ColorPreview _preview;
        private StateChips _chips;
        private AlphaSlider _alpha;
        private ScriptCodePreview _mini;
        private MiniPreview _layoutMini;
        private Timer _timer;
        private LocalizedToolTip _tip;

        private int _headerH, _bottomH;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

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
            Text = "NiceStudio";
            BackColor = Ui.Window;
            ForeColor = Ui.Text;
            Font = Ui.F(9.5f);
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Ui.S(1260), Ui.S(820));
            MinimumSize = new Size(Ui.S(1100), Ui.S(720));
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            _logoImage = LoadBrandLogo();
            LogoVoadora.Initialize(_logoImage);
            Icon = MakeIcon(_logoImage);

            _profile = Profile.Load();
            Localization.SetLanguage(_profile.UiLanguage);
            _base = _profile.LastBase == ThemeEngine.BaseLight ? ThemeEngine.BaseLight : ThemeEngine.BaseDark;

            BuildControls();
            BuildWelcomeControls();
            BuildPageNavigation();
            BuildModsControls();
            BuildFontsControls();
            BuildLanguagesControls();
            BuildPendingControls();
            _pageTransitionOverlay = new PageTransitionOverlay();
            _pageTransitionOverlay.Completing += delegate
            {
                // O overlay ainda está opaco sobre a área: pinta a página real por baixo
                // antes de removê-lo, para não expor nenhum quadro vazio no fim da transição.
                if (!IsDisposed && IsHandleCreated) Refresh();
            };
            Controls.Add(_pageTransitionOverlay);
            WireEvents();
            DoLayout();
            ApplyInterfaceLanguage();
            UpdateBaseButtons();
            RefreshPresets();
            UpdateEditor();
            UpdatePillStudio();

            _timer = new Timer();
            _timer.Interval = 1800;
            _timer.Tick += Timer_Tick;
            _timer.Start();
            _modsScanTimer = new Timer();
            _modsScanTimer.Interval = 5000;
            _modsScanTimer.Tick += delegate { if (_shownOnce && _environmentReady) ScanModsFolderForChanges(); };
            _modsScanTimer.Start();

            // Garante o monitor de fundo (mods + limite de CPU de 20% do Roblox Studio).
            try { ModRuntime.EnsureWatcherRunning(); } catch { }

            Shown += async delegate { if (!_shownOnce) { _shownOnce = true; await CheckStartupRequirementsAsync(); } };
            FormClosing += delegate { CancelPageTransition(); if (_modsScanTimer != null) { _modsScanTimer.Stop(); _modsScanTimer.Dispose(); } if (_timer != null) { _timer.Stop(); _timer.Dispose(); } _profile.Save(); };
        }

        private static Icon MakeIcon(Image logo)
        {
            try
            {
                using (Bitmap bmp = new Bitmap(64, 64))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    if (logo != null) g.DrawImage(logo, new Rectangle(2, 2, 60, 60));
                    else
                    {
                        Rectangle r = new Rectangle(2, 2, 60, 60);
                        using (GraphicsPath p = Ui.RoundRect(r, 14))
                        using (LinearGradientBrush lb = new LinearGradientBrush(r, Ui.Accent, Ui.Cyan, 45f)) g.FillPath(lb, p);
                    }
                    return Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { return null; }
        }

        private static Image LoadBrandLogo()
        {
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("NiceStudio.Logo.png"))
                {
                    if (stream != null)
                    {
                        using (Image image = Image.FromStream(stream)) return new Bitmap(image);
                    }
                }
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NiceStudioLogo.png");
                if (File.Exists(path))
                {
                    using (Image image = Image.FromFile(path)) return new Bitmap(image);
                }
            }
            catch { }
            return null;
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
                Graphics g = e.Graphics; g.Clear(Ui.Window); g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                Ui.FillRound(g, BackColor, r, Ui.S(Radius));
                Ui.DrawRound(g, Ui.Border, r, Ui.S(Radius), 1f);
            }
        }

        /// <summary>Cartão de mod sem borda branca: apenas o preenchimento arredondado do tema.</summary>
        private sealed class ModCardPanel : Panel
        {
            public int Radius = 12;
            public ModCardPanel()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
                Ui.FillRound(g, Ui.Panel, r, Ui.S(Radius));
            }
        }

        private sealed class ModInfoDialog : Form
        {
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

            public ModInfoDialog(string modName, string description, List<KeyValuePair<string, string>> rows, string howToText = null, string howToTitle = null)
            {
                Text = "Informações do mod";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.CenterParent;
                BackColor = Ui.Panel;
                ForeColor = Ui.Text;
                Font = Ui.F(9.5f);
                AutoScaleMode = AutoScaleMode.None;
                DoubleBuffered = true;
                KeyPreview = true;

                int dialogW = Ui.S(570);
                int pad = Ui.S(22);
                int contentW = dialogW - pad * 2;
                int y = pad;

                Label title = MkLabel(modName, Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
                title.Bounds = new Rectangle(pad, y, contentW, Ui.S(32));
                title.AutoEllipsis = true;
                Controls.Add(title);
                y += Ui.S(38);

                Font bodyFont = Ui.F(9.5f);
                Size descSize = TextRenderer.MeasureText(description, bodyFont, new Size(contentW, Ui.S(600)), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int descH = Math.Max(Ui.S(22), descSize.Height + Ui.S(4));
                Label desc = MkLabel(description, bodyFont, Ui.TextMuted, Ui.Panel);
                desc.Bounds = new Rectangle(pad, y, contentW, descH);
                desc.TextAlign = ContentAlignment.TopLeft;
                desc.AutoEllipsis = true;
                Controls.Add(desc);
                y += descH + Ui.S(10);

                Panel separator = new Panel();
                separator.BackColor = Ui.Border;
                separator.Bounds = new Rectangle(pad, y, contentW, 1);
                Controls.Add(separator);
                y += Ui.S(14);

                LocalizedToolTip tip = new LocalizedToolTip();
                int keyW = Ui.S(112);
                int valX = pad + keyW + Ui.S(10);
                int valW = contentW - keyW - Ui.S(10);
                Font keyFont = Ui.F(8f, FontStyle.Bold);
                Font valFont = Ui.F(9f);
                foreach (KeyValuePair<string, string> row in rows)
                {
                    if (string.IsNullOrWhiteSpace(row.Value)) continue;
                    Size valSize = TextRenderer.MeasureText(row.Value, valFont, new Size(valW, Ui.S(400)), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                    int rowH = Math.Max(Ui.S(21), valSize.Height + Ui.S(3));
                    Label key = MkLabel(row.Key.ToUpperInvariant(), keyFont, Ui.TextMuted, Ui.Panel);
                    key.Bounds = new Rectangle(pad, y + Ui.S(1), keyW, Ui.S(20));
                    key.TextAlign = ContentAlignment.TopLeft;
                    Label val = MkLabel(row.Value, valFont, Ui.Text, Ui.Panel);
                    val.Bounds = new Rectangle(valX, y, valW, rowH);
                    val.TextAlign = ContentAlignment.TopLeft;
                    val.AutoEllipsis = true;
                    tip.SetToolTip(val, row.Value);
                    Controls.Add(key);
                    Controls.Add(val);
                    y += rowH + Ui.S(7);
                }

                y += Ui.S(4);
                int buttonW = Ui.S(122), buttonH = Ui.S(34);
                int buttonGap = Ui.S(10);
                if (!string.IsNullOrWhiteSpace(howToText))
                {
                    FlatButton howTo = new FlatButton("Como usar?", ButtonKind.Success);
                    howTo.Font = Ui.F(9f, FontStyle.Bold);
                    howTo.Bounds = new Rectangle(dialogW - pad - buttonW * 2 - buttonGap, y, buttonW, buttonH);
                    howTo.Click += delegate
                    {
                        string instructionsTitle = string.IsNullOrWhiteSpace(howToTitle)
                            ? "Como configurar um GIF personalizado" : howToTitle;
                        using (ModInfoDialog instructions = new ModInfoDialog(instructionsTitle, howToText, new List<KeyValuePair<string, string>>()))
                            instructions.ShowDialog(this);
                    };
                    Controls.Add(howTo);
                }

                FlatButton close = new FlatButton("Fechar", ButtonKind.Primary);
                close.Font = Ui.F(9f, FontStyle.Bold);
                close.Bounds = new Rectangle(dialogW - pad - buttonW, y, buttonW, buttonH);
                close.Click += delegate { Close(); };
                Controls.Add(close);
                y += buttonH + pad;

                ClientSize = new Size(dialogW, y);
                AcceptButton = null;
                KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter)
                    {
                        Close();
                        e.Handled = true;
                    }
                };
                FormClosed += delegate { tip.Dispose(); };
            }
        }

        private sealed class WelcomeBackgroundPanel : Panel
        {
            private readonly Timer _floatTimer; private double _phase;
            private Rectangle _ruleBounds;
            public void SetRuleBounds(Rectangle bounds) { _ruleBounds = bounds; if (IsHandleCreated) Invalidate(); }
            public WelcomeBackgroundPanel(Image mark)
            {
                BackColor = Ui.Window;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _floatTimer = new Timer(); _floatTimer.Interval = 45;
                _floatTimer.Tick += delegate { _phase += 0.032; if (_phase > Math.PI * 2) _phase -= Math.PI * 2; if (Visible) Invalidate(); };
                VisibleChanged += delegate { if (Visible && !_floatTimer.Enabled) _floatTimer.Start(); else if (!Visible) _floatTimer.Stop(); };
                _floatTimer.Start();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Ui.Window);
                if (_ruleBounds.Width > 0 && _ruleBounds.Height > 0) using (SolidBrush rule = new SolidBrush(Ui.Hex("#A7A8B0"))) g.FillRectangle(rule, _ruleBounds);
                LogoVoadora.DrawWelcomeBackground(g, ClientRectangle, _phase, 7, 1f);
            }
            protected override void Dispose(bool disposing) { if(disposing && _floatTimer!=null){_floatTimer.Stop();_floatTimer.Dispose();} base.Dispose(disposing); }
        }

        private sealed class FloatingPagePanel : Panel
        {
            private readonly bool _showCubes;
            public FloatingPagePanel(Image mark, bool showCubes)
            {
                _showCubes = showCubes;
                BackColor = Ui.Window;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Ui.Window);
                if (_showCubes) LogoVoadora.DrawModsBackground(g, ClientRectangle, 8, 0.96f);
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
                Label l = new LocalizedLabel();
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
            Label l = new LocalizedLabel();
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

            _lblTitle = MkLabel("NiceStudio", Ui.F(17f, FontStyle.Bold), Ui.Text, Ui.Window);
            _lblSubtitle = MkLabel("Cores dos scripts, temas e fontes do Roblox Studio, configurações adicionais ao roblox studio.", Ui.F(9f), Ui.TextMuted, Ui.Window);
            _lblColorControlsCaption = MkLabel("CORES DO EDITOR DE SCRIPTS", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            Controls.Add(_lblTitle); Controls.Add(_lblSubtitle);
            _pillStudio = new StatusPill(); _pillTheme = new StatusPill();
            Controls.Add(_pillStudio); Controls.Add(_pillTheme);

            // sidebar (cores individuais do editor de scripts)
            _lblBaseCaption = MkLabel("TEMA BASE", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _lblBaseCaption.Visible = false;
            _lblPresetsCaption = MkLabel("ESQUEMA DE CORES DOS SCRIPTS", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _btnBaseDark = new FlatButton("Escuro", ButtonKind.Secondary); _btnBaseDark.Font = Ui.F(9.5f, FontStyle.Bold);
            _btnBaseLight = new FlatButton("Claro", ButtonKind.Secondary); _btnBaseLight.Font = Ui.F(9.5f, FontStyle.Bold);
            _btnBaseDark.Visible = false; _btnBaseLight.Visible = false;
            _lstPresets = new ScriptSchemeListBox();
            _lstPresets.ApplyMetrics();
            _txtScriptPresetSearch = new DarkTextBox();
            _txtScriptPresetSearch.Placeholder = "Pesquisar esquema de script (ex.: Night Owl, Cobalt2, Tokyo Night)...";
            _txtScriptPresetSearch.SetInnerBackColor(Ui.InputBg);
            _lblAccentCaption = MkLabel("COR DE DESTAQUE", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _accentSwatch = new AccentSwatch();
            _lblAccentHex = MkLabel("#335FFF", Ui.F(11f, FontStyle.Bold, "Consolas"), Ui.Text, Ui.Panel);
            _lblAccentHint = MkLabel("usada em botões, links e seleção", Ui.F(7.75f), Ui.TextDim, Ui.Panel);
            _lblAccentHint.AutoEllipsis = true;
            _btnAccentReset = new FlatButton("↺  Usar padrão do preset", ButtonKind.Link); _btnAccentReset.Font = Ui.F(8.25f, FontStyle.Bold); _btnAccentReset.Visible = false;
            // A página de paletas virou o personalizador de cores do editor de scripts:
            // os controles de tema/accento ficam ocultos e o esquema de cores ocupa o painel central.
            _lblAccentCaption.Visible = false; _accentSwatch.Visible = false; _lblAccentHex.Visible = false;
            _lblAccentHint.Visible = false; _btnAccentReset.Visible = false;
            _btnSave = new FlatButton("Salvar tema…", ButtonKind.Ghost); _btnSave.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnOpen = new FlatButton("Abrir tema…", ButtonKind.Ghost); _btnOpen.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnExportVinegar = new FlatButton("Exportar para Linux / Vinegar", ButtonKind.Ghost); _btnExportVinegar.Font = Ui.F(8.5f, FontStyle.Bold);
            _centerPanel.Controls.AddRange(new Control[] { _lblBaseCaption, _btnBaseDark, _btnBaseLight, _lblPresetsCaption, _txtScriptPresetSearch, _lstPresets, _lblAccentCaption, _accentSwatch, _lblAccentHex, _lblAccentHint, _btnAccentReset, _btnSave, _btnOpen, _btnExportVinegar });

            // left: searchable per-color customization
            _txtSearch = new DarkTextBox(); _txtSearch.Placeholder = "Buscar cor do script (ex.: comentário, string, palavra-chave)…"; _txtSearch.SetInnerBackColor(Ui.InputBg);
            _btnCategory = new FlatButton(AllCategories + "  ▾", ButtonKind.Secondary); _btnCategory.Font = Ui.F(8.75f, FontStyle.Bold);
            _lblModified = MkLabel("", Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
            _chkOnlyModified = new ToggleCheck("Só modificadas");
            _lstColors = new ColorListBox();
            _lstColors.ApplyMetrics();
            _lblLayoutPresetsCaption = MkLabel("PRESETS DE INTERFACE DO STUDIOCHROMA", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _lblLayoutPresetsCaption.Visible = false;
            _txtPresetSearch = new DarkTextBox();
            _txtPresetSearch.Placeholder = "Pesquisar preset (ex.: Dracula, Nord, Gruvbox...)";
            _txtPresetSearch.SetInnerBackColor(Ui.InputBg);
            _txtPresetSearch.Visible = false;
            _layoutPresetList = new PresetListBox();
            _layoutPresetList.ApplyMetrics();
            _layoutPresetList.Visible = false;
            _sidePanel.Controls.AddRange(new Control[] { _lblColorControlsCaption, _txtSearch, _btnCategory, _lblModified, _chkOnlyModified, _lstColors, _lblLayoutPresetsCaption, _txtPresetSearch, _layoutPresetList });

            // right
            _lblEditorTitle = MkLabel("Selecione uma cor", Ui.F(11.5f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblEditorPath = MkLabel("", Ui.F(8f), Ui.TextDim, Ui.Panel);
            _preview = new ColorPreview();
            _chips = new StateChips();
            _chips.Visible = false;
            _txtHex = new DarkTextBox(); _txtHex.Placeholder = "#RRGGBB"; _txtHex.SetInnerBackColor(Ui.InputBg);
            _txtHex.Inner.Font = Ui.F(11f, FontStyle.Regular, "Consolas");
            _btnApplyHex = new FlatButton("Aplicar", ButtonKind.Primary); _btnApplyHex.Font = Ui.F(9f, FontStyle.Bold);
            _btnEditColor = new FlatButton("Escolher no seletor de cores…", ButtonKind.Secondary);
            _lblAlphaCaption = MkLabel("Opacidade", Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
            _lblAlphaPct = MkLabel("—", Ui.F(8.5f, FontStyle.Bold), Ui.TextMuted, Ui.Panel); _lblAlphaPct.TextAlign = ContentAlignment.MiddleRight;
            _alpha = new AlphaSlider();
            _lblAlphaCaption.Visible = false; _lblAlphaPct.Visible = false; _alpha.Visible = false;
            _btnResetColor = new FlatButton("Redefinir esta cor para o original", ButtonKind.Ghost);
            _lblPreviewCaption = MkLabel("PRÉVIA DO EDITOR DE SCRIPTS", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _mini = new ScriptCodePreview();
            _layoutMini = new MiniPreview();
            _layoutMini.Visible = false;
            _lblPreviewNote = MkLabel("Prévia ilustrativa do editor de scripts. As cores valem para os quatro presets internos do Foundation e são compartilhadas entre o tema escuro e o tema claro.", Ui.F(7.5f), Ui.TextDim, Ui.Panel);
            _lblPreviewNote.TextAlign = ContentAlignment.TopLeft;
            _rightPanel.Controls.AddRange(new Control[] { _lblEditorTitle, _lblEditorPath, _preview, _chips, _txtHex, _btnApplyHex, _btnEditColor, _lblAlphaCaption, _lblAlphaPct, _alpha, _btnResetColor, _lblPreviewCaption, _mini, _layoutMini, _lblPreviewNote });

            // bottom
            _lblBottomText = MkLabel("", Ui.F(8.5f), Ui.TextMuted, Ui.PanelAlt);
            _lblBottomText.AutoEllipsis = true;
            _btnOpenFolder = new FlatButton("Abrir pasta de temas", ButtonKind.Ghost); _btnOpenFolder.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnRestore = new FlatButton("Restaurar padrão do Script", ButtonKind.Danger); _btnRestore.Font = Ui.F(8.75f, FontStyle.Bold);
            _btnApply = new FlatButton("Aplicar tema", ButtonKind.Primary);
            _btnLaunch = new FlatButton("Abrir Studio", ButtonKind.Secondary);
            _btnCheckEnvironment = new FlatButton("Verificar ambiente", ButtonKind.Ghost);
            Controls.AddRange(new Control[] { _lblBottomText, _btnCheckEnvironment, _btnOpenFolder, _btnRestore, _btnApply, _btnLaunch });

            _tip = new LocalizedToolTip();
            _tip.AutoPopDelay = 15000; _tip.InitialDelay = 350; _tip.ReshowDelay = 100;
            _tip.SetToolTip(_lblBottomText, "");
            _tip.SetToolTip(_btnLaunch, "Abre o Roblox Studio desta versão");
            _tip.SetToolTip(_btnCheckEnvironment, "Verifica Visual Studio, compilador C# e .NET Framework");
            _tip.SetToolTip(_btnExportVinegar, "Gera um pacote com os temas escuro/claro e o utilitário Linux do Vinegar.");
        }

        private void BuildWelcomeControls()
        {
            _welcomePanel = new WelcomeBackgroundPanel(_logoImage);
            _welcomePanel.BackColor = Ui.Window;

            _lblWelcomeTitle = MkLabel("Bem-vindo", Ui.F(64f, FontStyle.Bold, "Consolas"), Ui.Hex("#A7A8B0"), Color.Transparent);
            _lblWelcomeTitle.TextAlign = ContentAlignment.MiddleCenter;


            _lblWelcomeDescription = MkLabel(
                "Esta é uma extensão do Roblox Studio que permite adicionar temas e personalizar o layout do aplicativo. Seu objetivo é oferecer opções de personalização visual, preservando a liberdade de escolha de cada usuário.",
                Ui.F(11.5f, FontStyle.Bold, "Consolas"), Ui.TextMuted, Color.Transparent);
            _lblWelcomeDescription.TextAlign = ContentAlignment.MiddleCenter;

            _lblWelcomeOptions = MkLabel("Opções", Ui.F(13f, FontStyle.Bold, "Consolas"), Ui.Text, Color.Transparent);
            _lblWelcomeOptions.TextAlign = ContentAlignment.MiddleCenter;

            _welcomeCard = new CardPanel();
            _welcomeCard.Radius = 14;
            _welcomeCard.BackColor = Ui.Hex("#151B29");
            _btnWelcomePresets = new FlatButton("Cores Script", ButtonKind.Primary);
            _btnWelcomePresets.Font = Ui.F(17f, FontStyle.Bold, "Segoe UI");
            _btnWelcomePresets.BackColor = _welcomeCard.BackColor;
            _btnWelcomePresets.HoverLiftEnabled = true;
            _btnWelcomeMods = new FlatButton("Mods", ButtonKind.Primary);
            _btnWelcomeMods.Font = Ui.F(17f, FontStyle.Bold, "Segoe UI");
            _btnWelcomeMods.BackColor = _welcomeCard.BackColor;
            _btnWelcomeMods.HoverLiftEnabled = true;
            _btnWelcomeFonts = new FlatButton("Fontes", ButtonKind.Primary);
            _btnWelcomeFonts.Font = Ui.F(17f, FontStyle.Bold, "Segoe UI");
            _btnWelcomeFonts.BackColor = _welcomeCard.BackColor;
            _btnWelcomeFonts.HoverLiftEnabled = true;
            _btnWelcomeLayout = new FlatButton("Cores Layout", ButtonKind.Primary);
            _btnWelcomeLayout.Font = Ui.F(17f, FontStyle.Bold, "Segoe UI");
            _btnWelcomeLayout.BackColor = _welcomeCard.BackColor;
            _btnWelcomeLayout.HoverLiftEnabled = true;
            _welcomeCard.Controls.AddRange(new Control[] { _btnWelcomePresets, _btnWelcomeLayout, _btnWelcomeMods, _btnWelcomeFonts });

            _welcomePanel.Controls.Add(_lblWelcomeTitle);
            _welcomePanel.Controls.Add(_lblWelcomeDescription);
            _welcomePanel.Controls.Add(_lblWelcomeOptions);
            _welcomePanel.Controls.Add(_welcomeCard);
            Controls.Add(_welcomePanel);
            _welcomePanel.Visible = false;

            _btnWelcomePresets.Click += delegate { SetActivePage("presets"); };
            _btnWelcomeLayout.Click += delegate { SetActivePage("layout"); };
            _btnWelcomeMods.Click += delegate { SetActivePage("mods"); };
            _btnWelcomeFonts.Click += delegate { SetActivePage("fonts"); };
        }

        private void BuildPageNavigation()
        {
            _pageTabsPanel = new Panel();
            _pageTabsPanel.BackColor = Ui.PanelAlt;
            _pageTabsPanel.Visible = false;

            _tabWelcome = new PageTabButton("Bem vindo");
            _tabPresets = new PageTabButton("Cores Script");
            _tabLayout = new PageTabButton("Cores Layout");
            _tabMods = new PageTabButton("Mods");
            _tabFonts = new PageTabButton("Fontes");
            _tabLanguages = new PageTabButton("Idiomas");
            _tabWelcome.Selected = true;
            _pageTabsPanel.Controls.AddRange(new Control[] { _tabWelcome, _tabPresets, _tabLayout, _tabMods, _tabFonts, _tabLanguages });
            Controls.Add(_pageTabsPanel);

            _tabWelcome.Click += delegate { SetActivePage("welcome"); };
            _tabPresets.Click += delegate { SetActivePage("presets"); };
            _tabLayout.Click += delegate { SetActivePage("layout"); };
            _tabMods.Click += delegate { SetActivePage("mods"); };
            _tabFonts.Click += delegate { SetActivePage("fonts"); };
            _tabLanguages.Click += delegate { SetActivePage("languages"); };
        }

        private void BuildFontsControls()
        {
            _fontsPanel = new FloatingPagePanel(_logoImage, false);
            _fontsPanel.BackColor = Ui.Window;
            _fontsPanel.Visible = false;

            _lblFontsTitle = MkLabel("Fontes do Roblox Studio", Ui.F(27f, FontStyle.Bold), Ui.Text, Ui.Window);
            _lblFontsDescription = MkLabel("Escolha a fonte e o estilo das letras das palavras do Roblox Studio. O NiceStudio guarda os arquivos originais e permite restaurar tudo depois.", Ui.F(10.5f), Ui.TextMuted, Ui.Window);
            _lblFontFamilyCaption = MkLabel("FONTES INSTALADAS NO SISTEMA", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Window);
            _lblFontStyleCaption = MkLabel("ESTILO DA LETRA", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Window);
            _lblFontSizeCaption = MkLabel("TAMANHO DA FONTE", Ui.F(8f, FontStyle.Bold), Ui.TextMuted, Ui.Window);
            _lblFontSizeValue = MkLabel(_profile.FontScalePercent + "%", Ui.F(9f, FontStyle.Bold), Ui.AccentSoft, Ui.Window);
            _fontScale = new TrackBar(); _fontScale.Minimum = 75; _fontScale.Maximum = 150; _fontScale.TickFrequency = 5; _fontScale.SmallChange = 1; _fontScale.LargeChange = 5; _fontScale.Value = Math.Max(75, Math.Min(150, _profile.FontScalePercent)); _fontScale.BackColor = Ui.Window;
            _lblFontsStatus = MkLabel("", Ui.F(9f), Ui.TextMuted, Ui.Window);
            _lblFontsStatus.TextAlign = ContentAlignment.TopLeft;
            _lblFontsApplied = MkLabel("", Ui.F(9f, FontStyle.Bold), Ui.AccentSoft, Ui.Window);

            _txtFontSearch = new DarkTextBox();
            _txtFontSearch.Placeholder = "Buscar fonte instalada (ex.: Times New Roman, Arial, Georgia)…";
            _txtFontSearch.SetInnerBackColor(Ui.InputBg);

            _lstFonts = new FontFamilyListBox();
            _lstFonts.ApplyMetrics();

            _fontPreview = new FontPreviewBox();
            _fontPreview.SetFont(_profile.FontFamily, _profile.FontStyle);

            _btnFontStyleRegular = new FlatButton(FontStyles.Regular, ButtonKind.Secondary); _btnFontStyleRegular.Font = Ui.F(9f, FontStyle.Bold);
            _btnFontStyleBold = new FlatButton(FontStyles.Bold, ButtonKind.Secondary); _btnFontStyleBold.Font = Ui.F(9f, FontStyle.Bold);
            _btnFontStyleItalic = new FlatButton(FontStyles.Italic, ButtonKind.Secondary); _btnFontStyleItalic.Font = Ui.F(9f, FontStyle.Bold);
            _btnFontStyleBoldItalic = new FlatButton(FontStyles.BoldItalic, ButtonKind.Secondary); _btnFontStyleBoldItalic.Font = Ui.F(9f, FontStyle.Bold);

            _btnApplyFont = new FlatButton("Aplicar fonte ao Studio", ButtonKind.Primary); _btnApplyFont.Font = Ui.F(9.5f, FontStyle.Bold);
            _btnRestoreFonts = new FlatButton("Restaurar fontes originais", ButtonKind.Secondary); _btnRestoreFonts.Font = Ui.F(9.5f, FontStyle.Bold);
            _tip.SetToolTip(_btnApplyFont, "Feche o Roblox Studio antes: substitui as fontes Builder/Fira do Studio pela fonte escolhida e atualiza as preferências de fonte.");
            _tip.SetToolTip(_btnRestoreFonts, "Recupera os arquivos de fonte originais guardados pelo NiceStudio.");
            _tip.SetToolTip(_fontScale, "Redimensiona as fontes das preferências do Roblox Studio entre 75% e 150%. A alteração é aplicada ao clicar em Aplicar fonte ao Studio.");

            _fontsPanel.Controls.AddRange(new Control[]
            {
                _lblFontsTitle, _lblFontsDescription, _lblFontFamilyCaption, _txtFontSearch, _lstFonts,
                _lblFontStyleCaption, _fontPreview, _lblFontSizeCaption, _lblFontSizeValue, _fontScale,
                _btnFontStyleRegular, _btnFontStyleBold, _btnFontStyleItalic, _btnFontStyleBoldItalic,
                _lblFontsStatus, _lblFontsApplied, _btnApplyFont, _btnRestoreFonts
            });
            Controls.Add(_fontsPanel);
        }

        private void BuildLanguagesControls()
        {
            _languagesPanel = new FloatingPagePanel(_logoImage, false);
            _languagesPanel.BackColor = Ui.Window;
            _languagesPanel.Visible = false;

            _languageUiCard = new CardPanel();
            _languageUiCard.BackColor = Ui.Panel;
            _languageStudioCard = new CardPanel();
            _languageStudioCard.BackColor = Ui.Panel;

            _lblLanguageUiTitle = MkLabel("Idioma do NiceStudio", Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblLanguageUiDescription = MkLabel("Selecione o idioma da interface do NiceStudio.", Ui.F(9.5f), Ui.TextMuted, Ui.Panel);
            _lblLanguageStudioTitle = MkLabel("Idioma do Roblox Studio", Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblLanguageStudioDescription = MkLabel("Altera a opção Display Language nas configurações do Roblox Studio. Reinicie o Studio para aplicar.", Ui.F(9.5f), Ui.TextMuted, Ui.Panel);

            _cmbUiLanguage = new ComboBox();
            _cmbUiLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbUiLanguage.Font = Ui.F(10f);
            _cmbUiLanguage.BackColor = Ui.InputBg;
            _cmbUiLanguage.ForeColor = Ui.Text;
            _cmbUiLanguage.Items.AddRange(new object[] { "Português (Brasil)", "English", "Español", "Français", "Deutsch", "Italiano", "日本語", "한국어", "简体中文", "繁體中文", "Polski", "Türkçe", "ไทย", "Bahasa Indonesia", "Tiếng Việt" });
            _cmbStudioLanguage = new ComboBox();
            _cmbStudioLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbStudioLanguage.Font = Ui.F(10f);
            _cmbStudioLanguage.BackColor = Ui.InputBg;
            _cmbStudioLanguage.ForeColor = Ui.Text;
            _cmbStudioLanguage.Items.AddRange(new object[] { "Padrão do sistema", "English", "Português (Brasil)", "Español", "日本語", "Deutsch", "Tiếng Việt", "Türkçe", "Polski", "ไทย", "Bahasa Indonesia" });
            _languageUiCard.Controls.AddRange(new Control[] { _lblLanguageUiTitle, _lblLanguageUiDescription, _cmbUiLanguage });
            _languageStudioCard.Controls.AddRange(new Control[] { _lblLanguageStudioTitle, _lblLanguageStudioDescription, _cmbStudioLanguage });
            _languagesPanel.Controls.AddRange(new Control[] { _languageUiCard, _languageStudioCard });
            Controls.Add(_languagesPanel);

            string ui = _profile.UiLanguage ?? "pt-BR";
            _cmbUiLanguage.SelectedIndex = UiLanguageIndex(ui);
            _cmbStudioLanguage.SelectedIndex = StudioLanguageIndex(_profile.StudioLanguage);
            _cmbUiLanguage.SelectedIndexChanged += delegate
            {
                _profile.UiLanguage = UiLanguageCode(_cmbUiLanguage.SelectedIndex);
                _profile.Save();
                ApplyInterfaceLanguage();
            };
            _cmbStudioLanguage.SelectedIndexChanged += delegate
            {
                if (_updatingStudioLanguageCombo) return;
                string code = StudioLanguageCode(_cmbStudioLanguage.SelectedIndex);
                try
                {
                    SetRobloxStudioLanguage(code);
                    _profile.StudioLanguage = code;
                    _profile.Save();
                    Info("Idioma do Roblox Studio atualizado. Feche e abra o Roblox Studio para aplicar a alteração.");
                }
                catch (Exception ex) { Warn("Não foi possível alterar o idioma do Roblox Studio: " + ex.Message); }
            };
        }

        private static int UiLanguageIndex(string code)
        {
            string[] codes = new string[] { "pt-br", "en-us", "es-es", "fr-fr", "de-de", "it-it", "ja-jp", "ko-kr", "zh-cn", "zh-tw", "pl-pl", "tr-tr", "th-th", "id-id", "vi-vn" };
            for (int i = 0; i < codes.Length; i++) if (string.Equals(codes[i], code ?? "pt-BR", StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        private static string UiLanguageCode(int index)
        {
            string[] codes = new string[] { "pt-BR", "en-US", "es-ES", "fr-FR", "de-DE", "it-IT", "ja-JP", "ko-KR", "zh-CN", "zh-TW", "pl-PL", "tr-TR", "th-TH", "id-ID", "vi-VN" };
            return index >= 0 && index < codes.Length ? codes[index] : "pt-BR";
        }

        private static int StudioLanguageIndex(string code)
        {
            string[] codes = new string[] { "", "en-us", "pt-br", "es-es", "ja-jp", "de-de", "vi-vn", "tr-tr", "pl-pl", "th-th", "id-id" };
            for (int i = 0; i < codes.Length; i++) if (string.Equals(codes[i], code ?? "", StringComparison.OrdinalIgnoreCase)) return i;
            return 0;
        }

        private static string StudioLanguageCode(int index)
        {
            string[] codes = new string[] { "", "en-us", "pt-br", "es-es", "ja-jp", "de-de", "vi-vn", "tr-tr", "pl-pl", "th-th", "id-id" };
            return index >= 0 && index < codes.Length ? codes[index] : "";
        }

        private static void SetRobloxStudioLanguage(string languageCode)
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string settings = Path.Combine(local, "Roblox", "GlobalSettings_13.xml");
            if (!File.Exists(settings))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string[] candidates = new string[] {
                    Path.Combine(home, ".local", "share", "Roblox", "GlobalSettings_13.xml"),
                    Path.Combine(home, ".config", "Roblox", "GlobalSettings_13.xml"),
                    Path.Combine(home, ".wine", "drive_c", "users", Environment.UserName, "AppData", "Local", "Roblox", "GlobalSettings_13.xml")
                };
                foreach (string candidate in candidates) if (File.Exists(candidate)) { settings = candidate; break; }
            }
            if (!File.Exists(settings)) throw new FileNotFoundException("O arquivo de configurações do Roblox Studio não foi encontrado. Abra o Roblox Studio pelo menos uma vez para que ele seja criado.", settings);
            System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(settings);
            System.Xml.XmlNode node = doc.SelectSingleNode("//string[@name='DisplayLanguage']");
            if (node == null)
            {
                System.Xml.XmlNode root = doc.DocumentElement;
                if (root == null) throw new InvalidDataException("O arquivo de configurações do Roblox Studio está inválido.");
                System.Xml.XmlElement element = doc.CreateElement("string");
                element.SetAttribute("name", "DisplayLanguage");
                root.AppendChild(element);
                node = element;
            }
            string backup = settings + ".backup-nicestudio-language-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            File.Copy(settings, backup, false);
            node.InnerText = languageCode ?? "";
            doc.Save(settings);
        }

        private void ApplyInterfaceLanguage()
        {
            Localization.SetLanguage(_profile != null ? _profile.UiLanguage : "pt-BR");
            Localization.RefreshControls(this);
            if (_cmbStudioLanguage != null && _cmbStudioLanguage.Items.Count > 0)
            {
                int selected = _cmbStudioLanguage.SelectedIndex;
                _updatingStudioLanguageCombo = true;
                _cmbStudioLanguage.Items[0] = Localization.Translate("Padrão do sistema");
                _cmbStudioLanguage.SelectedIndex = selected;
                _updatingStudioLanguageCombo = false;
            }
            Localization.RefreshAllToolTips();
            Invalidate(true);
        }

        private static string CreateModsSnapshot(List<ModEntry> mods)
        {
            StringBuilder signature = new StringBuilder();
            foreach (ModEntry mod in mods)
            {
                signature.Append(mod.Folder).Append('|');
                string manifest = Path.Combine(mod.Folder, "mod.ini");
                if (File.Exists(manifest)) signature.Append(File.GetLastWriteTimeUtc(manifest).Ticks);
                signature.Append(';');
            }
            return signature.ToString();
        }

        private void ScanModsFolderForChanges()
        {
            try
            {
                List<ModEntry> mods = DiscoverMods();
                string next = CreateModsSnapshot(mods);
                if (!string.Equals(next, _modsSnapshot, StringComparison.Ordinal))
                {
                    _modsSnapshot = next;
                    if (_activePage == "mods") RefreshModsList();
                }
            }
            catch { }
        }

        private void BuildModsControls()
        {
            _modsPanel = new FloatingPagePanel(_logoImage, true);
            _modsPanel.BackColor = Ui.Window;
            _modsPanel.Visible = false;

            _lblModsTitle = MkLabel("Mods", Ui.F(27f, FontStyle.Bold), Ui.Text, Ui.Window);
            _lblModsDescription = MkLabel("Instale aplicativos externos e plugins compatíveis com o Roblox Studio. Os aplicativos de sobreposição acompanham a sessão do Roblox Studio.", Ui.F(10.5f), Ui.TextMuted, Ui.Window);
            _lblModsDirectory = MkLabel("", Ui.F(8f), Ui.TextDim, Ui.Window);
            _btnRefreshMods = new FlatButton("Atualizar lista", ButtonKind.Secondary);
            _btnRefreshMods.Font = Ui.F(8.5f, FontStyle.Bold);
            _btnRefreshMods.Click += delegate { RefreshModsList(); };

            _modsCard = new CardPanel();
            _modsCard.Radius = 14;
            _modsCard.BackColor = Ui.Panel;
            _lblModsEmptyTitle = MkLabel("Nenhum mod encontrado", Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblModsEmptyTitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblModsEmptyDescription = MkLabel(
                "Coloque cada mod em uma pasta dentro de Downloads\\NiceStudio\\Mods, com mod.ini e os recursos necessários. O NiceStudio identifica se é um aplicativo externo ou um plugin compatível.",
                Ui.F(9.5f), Ui.TextMuted, Ui.Panel);
            _lblModsEmptyDescription.TextAlign = ContentAlignment.MiddleCenter;
            _modsCard.Controls.AddRange(new Control[] { _lblModsEmptyTitle, _lblModsEmptyDescription });

            _modsGrid = new FlowLayoutPanel();
            _modsGrid.AutoScroll = true;
            _modsGrid.WrapContents = true;
            _modsGrid.FlowDirection = FlowDirection.LeftToRight;
            _modsGrid.BackColor = Color.Transparent;
            _modsGrid.Padding = new Padding(Ui.S(2));
            _modsGrid.Margin = Padding.Empty;
            _modsGrid.Visible = false;

            _modsPanel.Controls.AddRange(new Control[] { _lblModsTitle, _lblModsDescription, _lblModsDirectory, _btnRefreshMods, _modsCard, _modsGrid });
            Controls.Add(_modsPanel);
        }

        private static string GetModsDirectory()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(profile, "Downloads", "NiceStudio", "Mods");
        }

        private static string GetLocalRobloxPluginsDirectory()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "Roblox", "Plugins");
        }

        private static Dictionary<string, string> ReadModManifest(string path)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                string trimmed = (line ?? "").Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal) || trimmed.StartsWith(";", StringComparison.Ordinal)) continue;
                int split = trimmed.IndexOf('=');
                if (split <= 0) continue;
                string key = trimmed.Substring(0, split).Trim();
                string value = trimmed.Substring(split + 1).Trim();
                if (key.Length > 0) values[key] = value;
            }
            return values;
        }

        private static bool IsGlassRuntime(string runtimeMode)
        {
            return string.Equals(runtimeMode, "vidro", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runtimeMode, "glass", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsGlassMod(ModEntry mod)
        {
            return mod != null &&
                string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase) &&
                IsGlassRuntime(mod.RuntimeMode);
        }

        private static bool IsMotionRuntime(string runtimeMode)
        {
            return string.Equals(runtimeMode, "animacoes", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runtimeMode, "motion", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsMotionMod(ModEntry mod)
        {
            return mod != null &&
                string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase) &&
                IsMotionRuntime(mod.RuntimeMode);
        }

        private List<ModEntry> DiscoverMods()
        {
            List<ModEntry> entries = new List<ModEntry>();
            string root = GetModsDirectory();
            Directory.CreateDirectory(root);
            foreach (string folder in Directory.GetDirectories(root))
            {
                string manifestPath = Path.Combine(folder, "mod.ini");
                if (!File.Exists(manifestPath)) continue;
                try
                {
                    Dictionary<string, string> data = ReadModManifest(manifestPath);
                    ModEntry mod = new ModEntry();
                    mod.Folder = folder;
                    mod.Id = Path.GetFileName(folder);
                    mod.Name = data.ContainsKey("Name") ? data["Name"] : mod.Id;
                    mod.Description = data.ContainsKey("Description") ? data["Description"] : "";
                    mod.Preview = data.ContainsKey("Preview") ? data["Preview"] : "";
                    mod.PluginFile = data.ContainsKey("PluginFile") ? data["PluginFile"] : "";
                    mod.InstallFile = data.ContainsKey("InstallFile") ? data["InstallFile"] : "";
                    mod.Source = data.ContainsKey("Source") ? data["Source"] : "";
                    mod.Type = data.ContainsKey("Type") ? data["Type"] : "Plugin";
                    mod.RuntimeMode = data.ContainsKey("RuntimeMode") ? data["RuntimeMode"].ToLowerInvariant() : "";
                    mod.AssetFile = data.ContainsKey("AssetFile") ? data["AssetFile"] : "";
                    mod.AssetDirectory = data.ContainsKey("AssetDirectory") ? data["AssetDirectory"] : "";
                    mod.LegacyPluginFile = data.ContainsKey("LegacyPluginFile") ? data["LegacyPluginFile"] : "";
                    mod.PlaylistFolder = data.ContainsKey("PlaylistFolder") ? data["PlaylistFolder"] : "";
                    if (string.IsNullOrWhiteSpace(mod.Name)) continue;

                    if (string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase))
                    {
                        string runtime;
                        if (mod.RuntimeMode == "gif" && !string.IsNullOrWhiteSpace(mod.AssetFile))
                            runtime = "Gif";
                        else if (mod.RuntimeMode == "oneko" &&
                            !string.IsNullOrWhiteSpace(mod.AssetDirectory) &&
                            Path.GetFileName(mod.AssetDirectory) == mod.AssetDirectory)
                            runtime = "Oneko";
                        else if (IsGlassRuntime(mod.RuntimeMode) &&
                            !string.IsNullOrWhiteSpace(mod.AssetFile) &&
                            Path.GetFileName(mod.AssetFile) == mod.AssetFile)
                            runtime = "Glass";
                        else if (IsMotionRuntime(mod.RuntimeMode) &&
                            !string.IsNullOrWhiteSpace(mod.AssetFile) &&
                            Path.GetFileName(mod.AssetFile) == mod.AssetFile)
                            runtime = "Motion";
                        else
                            continue;

                        mod.TargetPath = ModRuntime.GetRuntimeDirectory(runtime);
                        mod.Installed = ModRuntime.IsInstalled(runtime);
                        entries.Add(mod);
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(mod.PluginFile) || string.IsNullOrWhiteSpace(mod.InstallFile)) continue;
                    // Legacy Roblox plugin manifests remain supported alongside the external GIF player.
                    if (Path.GetFileName(mod.PluginFile) != mod.PluginFile || Path.GetFileName(mod.InstallFile) != mod.InstallFile) continue;
                    mod.TargetPath = Path.Combine(GetLocalRobloxPluginsDirectory(), mod.InstallFile);
                    mod.Installed = File.Exists(mod.TargetPath);
                    entries.Add(mod);
                }
                catch { }
            }
            entries.Sort(delegate(ModEntry a, ModEntry b) { return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); });
            return entries;
        }

        private void RefreshModsList()
        {
            if (_modsGrid == null) return;
            _modsGrid.SuspendLayout();
            try
            {
                List<Control> previousCards = new List<Control>();
                foreach (Control control in _modsGrid.Controls) previousCards.Add(control);
                foreach (Control control in previousCards)
                {
                    PictureBox picture = null;
                    foreach (Control child in control.Controls)
                    {
                        if (child is PictureBox) { picture = (PictureBox)child; break; }
                    }
                    if (picture != null && picture.Image != null) picture.Image.Dispose();
                    control.Dispose();
                }
                _modsGrid.Controls.Clear();

                string root = GetModsDirectory();
                _lblModsDirectory.Text = "Pasta monitorada: " + root;
                List<ModEntry> mods = DiscoverMods();
                _modsSnapshot = CreateModsSnapshot(mods);
                foreach (ModEntry mod in mods) _modsGrid.Controls.Add(CreateModCard(mod));

                bool hasMods = mods.Count > 0;
                _modsGrid.Visible = hasMods;
                _modsCard.Visible = !hasMods;
                _lblModsDescription.Text = hasMods
                    ? mods.Count + (mods.Count == 1 ? " mod encontrado" : " mods encontrados") + " · os mods externos iniciam junto com o Roblox Studio e fecham quando ele encerra."
                    : "Nenhum mod disponível. Adicione pastas com mod.ini à pasta monitorada.";
            }
            catch (Exception ex)
            {
                _modsGrid.Visible = false;
                _modsCard.Visible = true;
                _lblModsEmptyTitle.Text = "Não foi possível ler a pasta de Mods";
                _lblModsEmptyDescription.Text = ex.Message;
            }
            finally
            {
                _modsGrid.ResumeLayout(true);
                _modsGrid.PerformLayout();
            }
        }

        private Control CreateModCard(ModEntry mod)
        {
            bool isGifMod = string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(mod.RuntimeMode, "gif", StringComparison.OrdinalIgnoreCase);
            bool isOnekoMod = string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(mod.RuntimeMode, "oneko", StringComparison.OrdinalIgnoreCase);
            bool isGlassMod = IsGlassMod(mod);
            bool isMotionMod = IsMotionMod(mod);
            bool isToggleMod = isGifMod || isOnekoMod || isGlassMod || isMotionMod;
            int cardW = Ui.S(220), cardH = Ui.S(292);
            ModCardPanel card = new ModCardPanel();
            card.Width = cardW;
            card.Height = cardH;
            card.Margin = new Padding(Ui.S(6));
            card.Padding = Padding.Empty;
            card.BackColor = Color.Transparent;

            PictureBox picture = new PictureBox();
            picture.Bounds = new Rectangle(Ui.S(7), Ui.S(7), cardW - Ui.S(16), Ui.S(174));
            picture.BackColor = Ui.Card;
            picture.BorderStyle = BorderStyle.None;
            picture.SizeMode = PictureBoxSizeMode.Zoom;
            string previewPath = string.IsNullOrWhiteSpace(mod.Preview) ? "" : Path.Combine(mod.Folder, mod.Preview);
            if (Path.GetFileName(mod.Preview ?? "") == mod.Preview && File.Exists(previewPath))
            {
                try { picture.Image = Image.FromFile(previewPath); }
                catch { }
            }
            if (picture.Image == null)
            {
                Label placeholder = MkLabel("MOD", Ui.F(22f, FontStyle.Bold), Ui.TextMuted, Ui.Card);
                placeholder.TextAlign = ContentAlignment.MiddleCenter;
                placeholder.Bounds = new Rectangle(0, 0, picture.Width, picture.Height);
                picture.Controls.Add(placeholder);
            }
            _tip.SetToolTip(picture, Localization.Translate(mod.Name) + (mod.Description.Length > 0 ? Environment.NewLine + Localization.Translate(mod.Description) : ""));

            Label name = MkLabel(Localization.Translate(mod.Name), Ui.F(10f, FontStyle.Bold), Ui.Text, Ui.Panel);
            name.Bounds = new Rectangle(Ui.S(6), Ui.S(184), cardW - Ui.S(14), Ui.S(26));
            name.TextAlign = ContentAlignment.MiddleCenter;
            name.AutoEllipsis = true;
            _tip.SetToolTip(name, mod.Name);

            // GIFs e Oneko usam o mesmo botão animado de alternância entre instalar e remover.
            string installText = isToggleMod ? (mod.Installed ? "Remover Mod" : "Instalar Mod") : "Instalar Mod";
            ButtonKind installKind = isToggleMod ? ButtonKind.Primary : (mod.Installed ? ButtonKind.Secondary : ButtonKind.Primary);
            FlatButton install = new FlatButton(installText, installKind);
            if (isToggleMod) install.SetAnimatedFillColor(mod.Installed ? Ui.Red : Ui.Accent);
            install.Font = Ui.F(9f, FontStyle.Bold);
            install.Bounds = new Rectangle(Ui.S(7), Ui.S(214), cardW - Ui.S(16), Ui.S(30));
            install.Enabled = isToggleMod || !mod.Installed;
            _tip.SetToolTip(install, isGifMod
                ? (mod.Installed ? "O mod está instalado. Clique para removê-lo e desativar o player de GIFs." : "Instala o player de GIFs e ativa a sincronização automática dos links do documento.")
                : (isOnekoMod ? (mod.Installed ? "O Oneko está instalado. Clique para removê-lo e desativar o gato na tela." : "Instala o Oneko e ativa o gato na tela enquanto o Roblox Studio estiver aberto.")
                : (isGlassMod ? (mod.Installed ? "O Visual Vidro está instalado. Clique para removê-lo e restaurar o layout original do Roblox Studio." : "Instala o Visual Vidro e amplia o viewport 3D nativo por trás dos painéis translúcidos.")
                : (isMotionMod ? (mod.Installed ? "As Animações Fluidas estão instaladas. Clique para removê-las e desativar as animações dos painéis." : "Instala as Animações Fluidas e anima a abertura e o fechamento das abas e docks do Roblox Studio.")
                : (mod.Installed ? "Este mod já está instalado." : (mod.Type == "ExternalApp" ? "Instala o aplicativo externo e habilita sua execução automática com o Roblox Studio." : "Copia o plugin para a pasta local do Roblox Studio."))))));
            bool gifColorTweenInProgress = false;
            install.Click += delegate
            {
                if (isToggleMod)
                {
                    if (gifColorTweenInProgress) return;
                    gifColorTweenInProgress = true;
                    bool installAfterTween = !mod.Installed;
                    install.TweenAnimatedFillColor(installAfterTween ? Ui.Red : Ui.Accent, 320, delegate
                    {
                        if (install.IsDisposed) return;
                        install.Text = installAfterTween ? "Remover Mod" : "Instalar Mod";
                        if (installAfterTween) InstallMod(mod);
                        else UninstallMod(mod);
                        // If the operation failed and the card stayed alive, restore its real state.
                        if (!install.IsDisposed)
                        {
                            gifColorTweenInProgress = false;
                            install.Text = mod.Installed ? "Remover Mod" : "Instalar Mod";
                            install.SetAnimatedFillColor(mod.Installed ? Ui.Red : Ui.Accent);
                        }
                    });
                    return;
                }
                InstallMod(mod);
            };

            card.Controls.AddRange(new Control[] { picture, name, install });

            // Mods com alternância usam o próprio botão de instalação para remover o mod.
            if (!isToggleMod)
            {
                FlatButton uninstall = new FlatButton("Remover Mod", ButtonKind.Secondary);
                uninstall.Font = Ui.F(9f, FontStyle.Bold);
                uninstall.Bounds = new Rectangle(Ui.S(7), Ui.S(250), cardW - Ui.S(16), Ui.S(30));
                uninstall.Enabled = mod.Installed;
                _tip.SetToolTip(uninstall, mod.Type == "ExternalApp" ?
                    "Remove o aplicativo externo e desativa sua inicialização automática." :
                    "Remove somente o arquivo de plugin gerenciado por este mod.");
                uninstall.Click += delegate { UninstallMod(mod); };
                card.Controls.Add(uninstall);
            }

            if (isGlassMod)
            {
                FlatButton editGlass = new FlatButton(Localization.Translate("Configurar Mod"), ButtonKind.Secondary);
                editGlass.Font = Ui.F(9f, FontStyle.Bold);
                editGlass.Bounds = new Rectangle(Ui.S(7), Ui.S(250), cardW - Ui.S(16), Ui.S(30));
                _tip.SetToolTip(editGlass, Localization.Translate("Abre a configuração interna do Visual Vidro para ajustar opacidade e desfoque sem sair do NiceStudio."));
                editGlass.Click += delegate { ShowGlassConfigDialog(mod); };
                card.Controls.Add(editGlass);
            }

            if (isMotionMod)
            {
                FlatButton editMotion = new FlatButton(Localization.Translate("Configurar Mod"), ButtonKind.Secondary);
                editMotion.Font = Ui.F(9f, FontStyle.Bold);
                editMotion.Bounds = new Rectangle(Ui.S(7), Ui.S(250), cardW - Ui.S(16), Ui.S(30));
                _tip.SetToolTip(editMotion, Localization.Translate("Abre a configuração interna das Animações Fluidas sem sair do NiceStudio."));
                editMotion.Click += delegate { ShowMotionConfigDialog(mod); };
                card.Controls.Add(editMotion);
            }

            if (isGifMod)
            {
                FlatButton editGifList = new FlatButton("Editar GIFs", ButtonKind.Secondary);
                editGifList.Font = Ui.F(9f, FontStyle.Bold);
                editGifList.Bounds = new Rectangle(Ui.S(7), Ui.S(250), cardW - Ui.S(16), Ui.S(30));
                _tip.SetToolTip(editGifList, "Abre GIFs personalizados.txt para adicionar links diretos de GIF (Giphy, Tenor e outros). Páginas do KLIPY exigem integração oficial autorizada.");
                editGifList.Click += delegate
                {
                    string customList = Path.Combine(mod.Folder, "gifs", "GIFs personalizados.txt");
                    try
                    {
                        if (!File.Exists(customList))
                        {
                            Warn("O documento de GIFs personalizados não foi encontrado: " + customList);
                            return;
                        }

                        Process.Start(new ProcessStartInfo
                        {
                            FileName = customList,
                            UseShellExecute = true
                        });
                    }
                    catch (Exception ex)
                    {
                        Warn("Não foi possível abrir GIFs personalizados.txt: " + ex.Message);
                    }
                };
                card.Controls.Add(editGifList);
            }

            int infoSize = Ui.S(24);
            HelpCircleButton info = new HelpCircleButton();
            info.Bounds = new Rectangle(cardW - infoSize - Ui.S(9), Ui.S(9), infoSize, infoSize);
            _tip.SetToolTip(info, Localization.Translate("Mais informações sobre ") + Localization.Translate(mod.Name));
            info.Click += delegate { ShowModInfo(mod); };
            card.Controls.Add(info);
            info.BringToFront();

            return card;
        }

        private void ShowModInfo(ModEntry mod)
        {
            bool external = string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase);
            bool isGif = external && string.Equals(mod.RuntimeMode, "gif", StringComparison.OrdinalIgnoreCase);
            bool isOneko = external && string.Equals(mod.RuntimeMode, "oneko", StringComparison.OrdinalIgnoreCase);
            bool isGlass = IsGlassMod(mod);
            bool isMotion = IsMotionMod(mod);
            string typeText = isGif ? "Aplicativo externo (player de GIFs)"
                : (isOneko ? "Aplicativo externo (Oneko)"
                : (isGlass ? "Aplicativo externo (Visual Vidro)"
                : (isMotion ? "Aplicativo externo (Animações Fluidas)"
                : (external ? "Aplicativo externo" : "Plugin do Roblox Studio"))));

            List<KeyValuePair<string, string>> rows = new List<KeyValuePair<string, string>>();
            rows.Add(new KeyValuePair<string, string>("Tipo", typeText));
            rows.Add(new KeyValuePair<string, string>("Status", mod.Installed ? "Instalado" : "Não instalado"));
            if (!string.IsNullOrWhiteSpace(mod.Source))
                rows.Add(new KeyValuePair<string, string>("Fonte", mod.Source));

            if (isGif)
            {
                string playlistFolder = string.IsNullOrWhiteSpace(mod.PlaylistFolder) ? "gifs" : mod.PlaylistFolder;
                string playlistPath = Path.Combine(mod.Folder, playlistFolder);
                int gifCount = 0;
                try { if (Directory.Exists(playlistPath)) gifCount = Directory.GetFiles(playlistPath, "*.gif").Length; } catch { }
                rows.Add(new KeyValuePair<string, string>("Playlist", gifCount + (gifCount == 1 ? " GIF na pasta " : " GIFs na pasta ") + playlistPath));
                if (!string.IsNullOrWhiteSpace(mod.AssetFile))
                    rows.Add(new KeyValuePair<string, string>("GIF padrão", mod.AssetFile));
            }
            else if (isOneko)
            {
                string spritesPath = Path.Combine(mod.Folder, mod.AssetDirectory ?? "");
                int spriteCount = 0;
                try { if (Directory.Exists(spritesPath)) spriteCount = Directory.GetFiles(spritesPath).Length; } catch { }
                rows.Add(new KeyValuePair<string, string>("Sprites", spriteCount + (spriteCount == 1 ? " arquivo em " : " arquivos em ") + spritesPath));
            }
            else if (isGlass)
            {
                rows.Add(new KeyValuePair<string, string>("Configuração", Path.Combine(mod.Folder, mod.AssetFile)));
                rows.Add(new KeyValuePair<string, string>("Efeito", "Viewport 3D nativo ampliado por baixo dos painéis translúcidos; o mapa é renderizado em tempo real, sem captura espelhada."));
            }
            else if (isMotion)
            {
                rows.Add(new KeyValuePair<string, string>("Configuração", Path.Combine(mod.Folder, mod.AssetFile)));
                rows.Add(new KeyValuePair<string, string>("Efeito", "As abas e docks do Roblox Studio abrem e fecham com deslizamento e fade na direção da borda da tela; o layout é reorganizado por baixo da animação."));
            }
            else if (!string.IsNullOrWhiteSpace(mod.PluginFile))
            {
                rows.Add(new KeyValuePair<string, string>("Plugin", mod.PluginFile));
            }

            rows.Add(new KeyValuePair<string, string>("Pasta do mod", mod.Folder));
            if (!string.IsNullOrWhiteSpace(mod.TargetPath))
                rows.Add(new KeyValuePair<string, string>(mod.Installed ? "Instalado em" : "Destino", mod.TargetPath));

            string description = string.IsNullOrWhiteSpace(mod.Description)
                ? "Este mod não possui uma descrição no arquivo mod.ini."
                : mod.Description;
            string gifHowTo = isGif
                ? "1. Na aba Mods, localize o cartão GIFs Aleatórios e clique em Editar GIFs.\n\n" +
                  "2. O NiceStudio abrirá o arquivo GIFs personalizados.txt no Bloco de Notas.\n\n" +
                  "3. Preserve os links que já estão no documento. Cole o endereço do novo GIF em uma linha vazia, usando um link HTTP ou HTTPS por linha.\n\n" +
                  "4. São aceitos links diretos de arquivos GIF e páginas públicas que disponibilizem uma imagem GIF. Links de páginas do Tenor também podem ser resolvidos. Links do KLIPY não são importados no momento.\n\n" +
                  "5. Salve o arquivo com Ctrl+S. O NiceStudio detecta a alteração e sincroniza a playlist automaticamente.\n\n" +
                  "6. Com o Roblox Studio aberto, os GIFs importados entram na reprodução aleatória: outro GIF é escolhido quando a animação atual termina. Adicione mais endereços, um por linha, para ampliar a playlist.\n\n" +
                  "Dica: links diretos terminados em .gif costumam ser os mais confiáveis. Linhas vazias e linhas começando com #, ; ou // são ignoradas."
                : null;
            string glassHowTo = isGlass
                ? "1. Na aba Mods, localize o Visual Vidro e clique em Configurar Mod.\n\n" +
                  "2. Ajuste a opacidade dos painéis pelo controle deslizante (30 a 100). Valores menores deixam o mapa mais visível; 100 desativa a transparência.\n\n" +
                  "3. Ative Desfoque para aplicar vidro fosco à área dos painéis. O viewport central continua nítido.\n\n" +
                  "4. Clique em Salvar. A alteração é gravada no perfil do mod e aplicada automaticamente ao Roblox Studio aberto.\n\n" +
                  "5. O campo de visão é ampliado pelo viewport 3D nativo por trás dos painéis. Não há imagem duplicada, espelhada ou captura em baixa taxa de quadros.\n\n" +
                  "6. O viewport central e a interface normal do jogador permanecem sem a opacidade do vidro. Para restaurar o layout original, clique em Remover Mod."
                : null;
            string motionHowTo = isMotion
                ? "1. Na aba Mods, localize Animações Fluidas e clique em Instalar Mod.\n\n" +
                  "2. Abra ou feche abas e docks do Roblox Studio, como Workspace, Properties, Toolbox e Output. O painel afetado desliza e faz fade em direção à borda da tela: Workspace e painéis à direita deslizam para a direita, Toolbox desliza para a esquerda e Output desliza para baixo.\n\n" +
                  "3. Ao fechar Workspace com Properties aberto, o painel de Workspace desliza para a direita enquanto o painel conectado permanece visível; ao fechar o último painel da coluna direita, a coluna inteira desliza para fora.\n\n" +
                  "4. Clique em Configurar Mod para ajustar duração, distância, fade, deslizamento, abertura e fechamento dentro do NiceStudio.\n\n" +
                  "5. Clique em Salvar. O auxiliar aplica a alteração automaticamente, sem reiniciar o Roblox Studio.\n\n" +
                  "6. Para desativar, clique em Remover Mod. O layout e os estilos originais dos painéis são restaurados."
                : null;
            string howToText = gifHowTo ?? glassHowTo ?? motionHowTo;
            string howToTitle = isMotion ? "Como usar as Animações Fluidas" : null;
            using (ModInfoDialog dialog = new ModInfoDialog(mod.Name, description, rows, howToText, howToTitle))
                dialog.ShowDialog(this);
        }

        private void ShowGlassConfigDialog(ModEntry mod)
        {
            string configPath = string.IsNullOrWhiteSpace(mod.AssetFile) ? "" : Path.Combine(mod.Folder, mod.AssetFile);
            if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
            {
                Warn("O arquivo de configuração do Visual Vidro não foi encontrado: " + (configPath ?? ""));
                return;
            }

            int opacity = 88;
            bool blur = false;
            bool invert = false;
            try
            {
                foreach (string raw in File.ReadAllLines(configPath, Encoding.UTF8))
                {
                    string line = (raw ?? "").Trim();
                    int split = line.IndexOf('=');
                    if (split <= 0) continue;
                    string key = line.Substring(0, split).Trim();
                    string value = line.Substring(split + 1).Trim();
                    int number;
                    if (key.Equals("Opacidade", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                        opacity = Math.Max(30, Math.Min(100, number));
                    else if (key.Equals("InverterCores", StringComparison.OrdinalIgnoreCase))
                        invert = value == "1";
                    else if (key.Equals("Desfoque", StringComparison.OrdinalIgnoreCase))
                        blur = value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                            value.Equals("sim", StringComparison.OrdinalIgnoreCase) || value.Equals("on", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Warn("Não foi possível ler a configuração do Visual Vidro: " + ex.Message);
                return;
            }

            using (Form dialog = new Form())
            {
                dialog.Text = Localization.Translate("Configurar Visual Vidro");
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.BackColor = Ui.Panel;
                dialog.ForeColor = Ui.Text;
                dialog.Font = Ui.F(9.5f);
                dialog.AutoScaleMode = AutoScaleMode.None;
                dialog.ClientSize = new Size(Ui.S(500), Ui.S(336));
                dialog.KeyPreview = true;

                int pad = Ui.S(22);
                int contentW = dialog.ClientSize.Width - pad * 2;
                Label title = MkLabel(Localization.Translate("Visual Vidro"), Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
                title.Bounds = new Rectangle(pad, Ui.S(18), contentW, Ui.S(28));
                dialog.Controls.Add(title);

                Label description = MkLabel(Localization.Translate("Ajuste a transparência dos painéis e veja o mapa ampliado por trás deles. O viewport central continua sendo renderizado pelo Roblox Studio."), Ui.F(9.5f), Ui.TextMuted, Ui.Panel);
                description.Bounds = new Rectangle(pad, Ui.S(54), contentW, Ui.S(42));
                description.AutoEllipsis = true;
                dialog.Controls.Add(description);

                Label opacityLabel = MkLabel(Localization.Translate("Opacidade dos painéis"), Ui.F(9.5f, FontStyle.Bold), Ui.Text, Ui.Panel);
                opacityLabel.Bounds = new Rectangle(pad, Ui.S(111), Ui.S(280), Ui.S(22));
                dialog.Controls.Add(opacityLabel);

                Label valueLabel = MkLabel(opacity.ToString(CultureInfo.InvariantCulture) + "%", Ui.F(11f, FontStyle.Bold), Ui.Accent, Ui.Panel);
                valueLabel.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(68), Ui.S(108), Ui.S(68), Ui.S(26));
                valueLabel.TextAlign = ContentAlignment.MiddleRight;
                dialog.Controls.Add(valueLabel);

                TrackBar opacitySlider = new TrackBar();
                opacitySlider.Minimum = 30;
                opacitySlider.Maximum = 100;
                opacitySlider.Value = opacity;
                opacitySlider.TickFrequency = 10;
                opacitySlider.SmallChange = 1;
                opacitySlider.LargeChange = 5;
                opacitySlider.TickStyle = TickStyle.BottomRight;
                opacitySlider.BackColor = Ui.Panel;
                opacitySlider.Bounds = new Rectangle(pad - Ui.S(5), Ui.S(136), contentW - Ui.S(75), Ui.S(48));
                opacitySlider.ValueChanged += delegate
                {
                    valueLabel.Text = opacitySlider.Value.ToString(CultureInfo.InvariantCulture) + "%";
                };
                dialog.Controls.Add(opacitySlider);

                CheckBox blurCheck = new CheckBox();
                blurCheck.Text = Localization.Translate("Desfoque de vidro nos painéis");
                blurCheck.Checked = blur;
                blurCheck.AutoSize = true;
                blurCheck.FlatStyle = FlatStyle.Flat;
                blurCheck.BackColor = Ui.Panel;
                blurCheck.ForeColor = Ui.Text;
                blurCheck.Font = Ui.F(9.5f);
                blurCheck.Location = new Point(pad, Ui.S(202));
                dialog.Controls.Add(blurCheck);

                CheckBox invertCheck = new CheckBox();
                invertCheck.Text = Localization.Translate("Inverter cores do reflexo");
                invertCheck.Checked = invert;
                invertCheck.AutoSize = true;
                invertCheck.FlatStyle = FlatStyle.Flat;
                invertCheck.BackColor = Ui.Panel;
                invertCheck.ForeColor = Ui.Text;
                invertCheck.Font = Ui.F(9.5f);
                invertCheck.Location = new Point(pad, Ui.S(228));
                dialog.Controls.Add(invertCheck);

                Label note = MkLabel(Localization.Translate("As alterações são aplicadas automaticamente ao Roblox Studio aberto. O mapa usa o renderizador nativo, sem uma captura espelhada."), Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
                note.Bounds = new Rectangle(pad, Ui.S(258), contentW, Ui.S(30));
                note.AutoEllipsis = true;
                dialog.Controls.Add(note);

                FlatButton save = new FlatButton(Localization.Translate("Salvar"), ButtonKind.Primary);
                save.Font = Ui.F(9f, FontStyle.Bold);
                save.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(112) * 2 - Ui.S(10), Ui.S(291), Ui.S(112), Ui.S(32));
                FlatButton cancel = new FlatButton(Localization.Translate("Cancelar"), ButtonKind.Secondary);
                cancel.Font = Ui.F(9f, FontStyle.Bold);
                cancel.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(112), Ui.S(291), Ui.S(112), Ui.S(32));

                save.Click += delegate
                {
                    try
                    {
                        List<string> lines = new List<string>(File.ReadAllLines(configPath, Encoding.UTF8));
                        bool hasOpacity = false, hasBlur = false;
                        for (int i = 0; i < lines.Count; i++)
                        {
                            string trimmed = (lines[i] ?? "").Trim();
                            if (trimmed.StartsWith("Opacidade=", StringComparison.OrdinalIgnoreCase) ||
                                trimmed.StartsWith("Opacity=", StringComparison.OrdinalIgnoreCase))
                            {
                                lines[i] = "Opacidade=" + opacitySlider.Value.ToString(CultureInfo.InvariantCulture);
                                hasOpacity = true;
                            }
                            else if (trimmed.StartsWith("Desfoque=", StringComparison.OrdinalIgnoreCase) ||
                                     trimmed.StartsWith("Blur=", StringComparison.OrdinalIgnoreCase))
                            {
                                lines[i] = "Desfoque=" + (blurCheck.Checked ? "1" : "0");
                                hasBlur = true;
                            }
                        }
                        if (!hasOpacity) lines.Add("Opacidade=" + opacitySlider.Value.ToString(CultureInfo.InvariantCulture));
                        if (!hasBlur) lines.Add("Desfoque=" + (blurCheck.Checked ? "1" : "0"));
                        lines.RemoveAll(delegate(string x) { return (x ?? "").Trim().StartsWith("InverterCores=", StringComparison.OrdinalIgnoreCase); });
                        lines.Add("InverterCores=" + (invertCheck.Checked ? "1" : "0"));
                        File.WriteAllLines(configPath, lines.ToArray(), new UTF8Encoding(false));

                        string runtimeConfig = ModRuntime.GetGlassConfigPath();
                        if (!string.IsNullOrWhiteSpace(runtimeConfig) &&
                            !string.Equals(Path.GetFullPath(runtimeConfig), Path.GetFullPath(configPath), StringComparison.OrdinalIgnoreCase))
                            File.Copy(configPath, runtimeConfig, true);

                        dialog.DialogResult = DialogResult.OK;
                        dialog.Close();
                    }
                    catch (Exception ex)
                    {
                        Warn("Não foi possível salvar a configuração do Visual Vidro: " + ex.Message);
                    }
                };
                cancel.Click += delegate { dialog.Close(); };
                dialog.Controls.Add(save);
                dialog.Controls.Add(cancel);
                dialog.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape) { dialog.Close(); e.Handled = true; }
                };
                dialog.ShowDialog(this);
            }
        }

        private void ShowMotionConfigDialog(ModEntry mod)
        {
            string configPath = string.IsNullOrWhiteSpace(mod.AssetFile) ? "" : Path.Combine(mod.Folder, mod.AssetFile);
            if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
            {
                Warn(Localization.Translate("Não foi possível abrir a configuração das Animações Fluidas: ") + configPath);
                return;
            }
            MotionRuntime.MotionConfig config = MotionRuntime.ReadConfig(configPath);

            using (Form dialog = new Form())
            {
                dialog.Text = Localization.Translate("Configurar Animações Fluidas");
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.BackColor = Ui.Panel;
                dialog.ForeColor = Ui.Text;
                dialog.Font = Ui.F(9.5f);
                dialog.AutoScaleMode = AutoScaleMode.None;
                dialog.ClientSize = new Size(Ui.S(520), Ui.S(528));
                dialog.KeyPreview = true;

                int pad = Ui.S(22);
                int contentW = dialog.ClientSize.Width - pad * 2;
                Label title = MkLabel(Localization.Translate("Animações Fluidas"), Ui.F(15f, FontStyle.Bold), Ui.Text, Ui.Panel);
                title.Bounds = new Rectangle(pad, Ui.S(18), contentW, Ui.S(30));
                dialog.Controls.Add(title);
                Label description = MkLabel(Localization.Translate("Ajuste como as abas e docks do Roblox Studio abrem e fecham."), Ui.F(9.5f), Ui.TextMuted, Ui.Panel);
                description.Bounds = new Rectangle(pad, Ui.S(52), contentW, Ui.S(40));
                dialog.Controls.Add(description);

                Func<string, int, int, int, int, string, TrackBar> addSlider = delegate(string text, int y, int min, int max, int value, string unit)
                {
                    Label name = MkLabel(Localization.Translate(text), Ui.F(9.5f, FontStyle.Bold), Ui.Text, Ui.Panel);
                    name.Bounds = new Rectangle(pad, y, contentW - Ui.S(100), Ui.S(24));
                    dialog.Controls.Add(name);
                    Label shown = MkLabel(value + unit, Ui.F(11f, FontStyle.Bold), Ui.Accent, Ui.Panel);
                    shown.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(96), y, Ui.S(96), Ui.S(24));
                    shown.TextAlign = ContentAlignment.MiddleRight;
                    dialog.Controls.Add(shown);
                    TrackBar bar = new TrackBar();
                    bar.Minimum = min;
                    bar.Maximum = max;
                    bar.Value = value;
                    bar.TickFrequency = (max - min) / 10;
                    bar.SmallChange = unit == "%" ? 5 : 10;
                    bar.LargeChange = unit == "%" ? 10 : 100;
                    bar.BackColor = Ui.Panel;
                    bar.Bounds = new Rectangle(pad - Ui.S(5), y + Ui.S(26), contentW + Ui.S(10), Ui.S(45));
                    bar.ValueChanged += delegate { shown.Text = bar.Value + unit; };
                    dialog.Controls.Add(bar);
                    return bar;
                };
                TrackBar duration = addSlider("Duração da animação", Ui.S(98), 60, 1500, config.DurationMs, " ms");
                TrackBar distance = addSlider("Distância do deslizamento", Ui.S(176), 0, 150, config.DistancePercent, "%");

                Func<string, int, bool, CheckBox> addCheck = delegate(string text, int y, bool value)
                {
                    CheckBox box = new CheckBox();
                    box.Text = Localization.Translate(text);
                    box.Checked = value;
                    box.FlatStyle = FlatStyle.Flat;
                    box.BackColor = Ui.Panel;
                    box.ForeColor = Ui.Text;
                    box.Font = Ui.F(9.5f);
                    box.Bounds = new Rectangle(pad, y, contentW, Ui.S(26));
                    dialog.Controls.Add(box);
                    return box;
                };
                CheckBox fade = addCheck("Desvanecer (fade de opacidade)", Ui.S(258), config.Fade);
                CheckBox slide = addCheck("Deslizamento direcional", Ui.S(286), config.Slide);
                CheckBox open = addCheck("Animar abertura dos painéis", Ui.S(314), config.AnimateOpen);
                CheckBox close = addCheck("Animar fechamento dos painéis", Ui.S(342), config.AnimateClose);
                CheckBox tabs = addCheck("Animar a lista de scripts abertos", Ui.S(370), config.AnimateScriptTabs);
                distance.Enabled = slide.Checked;
                slide.CheckedChanged += delegate { distance.Enabled = slide.Checked; };

                Label note = MkLabel(Localization.Translate("As alterações são aplicadas ao Roblox Studio aberto assim que você salvar."), Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
                note.Bounds = new Rectangle(pad, Ui.S(406), contentW, Ui.S(46));
                dialog.Controls.Add(note);

                FlatButton reset = new FlatButton(Localization.Translate("Restaurar padrão"), ButtonKind.Secondary);
                reset.Font = Ui.F(9f, FontStyle.Bold);
                reset.Bounds = new Rectangle(pad, Ui.S(474), Ui.S(180), Ui.S(32));
                FlatButton save = new FlatButton(Localization.Translate("Salvar"), ButtonKind.Primary);
                save.Font = Ui.F(9f, FontStyle.Bold);
                save.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(234), Ui.S(474), Ui.S(112), Ui.S(32));
                FlatButton cancel = new FlatButton(Localization.Translate("Cancelar"), ButtonKind.Secondary);
                cancel.Font = Ui.F(9f, FontStyle.Bold);
                cancel.Bounds = new Rectangle(dialog.ClientSize.Width - pad - Ui.S(112), Ui.S(474), Ui.S(112), Ui.S(32));

                reset.Click += delegate
                {
                    MotionRuntime.MotionConfig defaults = new MotionRuntime.MotionConfig();
                    duration.Value = defaults.DurationMs;
                    distance.Value = defaults.DistancePercent;
                    fade.Checked = slide.Checked = open.Checked = close.Checked = true;
                    tabs.Checked = defaults.AnimateScriptTabs;
                };
                save.Click += delegate
                {
                    try
                    {
                        SaveMotionConfig(configPath, new string[,] {
                            { "DuracaoMs", "DurationMs", duration.Value.ToString(CultureInfo.InvariantCulture) },
                            { "DistanciaPercent", "DistancePercent", distance.Value.ToString(CultureInfo.InvariantCulture) },
                            { "Desvanecer", "Fade", fade.Checked ? "1" : "0" },
                            { "Deslizar", "Slide", slide.Checked ? "1" : "0" },
                            { "AnimarAbertura", "AnimateOpen", open.Checked ? "1" : "0" },
                            { "AnimarFechamento", "AnimateClose", close.Checked ? "1" : "0" },
                            { "AnimarAbasScripts", "AnimateScriptTabs", tabs.Checked ? "1" : "0" } });
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex)
                    {
                        Warn(Localization.Translate("Não foi possível salvar a configuração das Animações Fluidas: ") + ex.Message);
                    }
                };
                cancel.Click += delegate { dialog.Close(); };
                dialog.Controls.Add(reset);
                dialog.Controls.Add(save);
                dialog.Controls.Add(cancel);
                dialog.KeyDown += delegate(object sender, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape) { dialog.Close(); e.Handled = true; }
                };
                dialog.ShowDialog(this);
            }
        }

        // Atualiza as chaves no arquivo preservando os comentarios.
        private static void SaveMotionConfig(string configPath, string[,] values)
        {
            List<string> lines = new List<string>(File.ReadAllLines(configPath, Encoding.UTF8));
            for (int k = 0; k < values.GetLength(0); k++)
            {
                string entry = values[k, 0] + "=" + values[k, 2];
                bool written = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    int split = lines[i].IndexOf('=');
                    if (split <= 0) continue;
                    string key = lines[i].Substring(0, split).Trim();
                    if (!key.Equals(values[k, 0], StringComparison.OrdinalIgnoreCase) &&
                        !key.Equals(values[k, 1], StringComparison.OrdinalIgnoreCase)) continue;
                    lines[i] = entry;
                    written = true;
                }
                if (!written) lines.Add(entry);
            }
            File.WriteAllLines(configPath, lines.ToArray(), new UTF8Encoding(false));
            string installed = Path.Combine(ModRuntime.GetRuntimeDirectory("Motion"), "animacoes.ini");
            if (File.Exists(installed)) File.Copy(configPath, installed, true);
        }

        private void InstallMod(ModEntry mod)
        {
            try
            {
                if (string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase))
                {
                    if (mod.RuntimeMode == "oneko")
                    {
                        ModRuntime.InstallOneko(Path.Combine(mod.Folder, mod.AssetDirectory), mod.LegacyPluginFile);
                        RefreshModsList();
                        Info("Mod instalado: " + mod.Name + "\n\nO gato aparece assim que o Roblox Studio terminar de iniciar e criar sua janela principal. Ele acompanha o ponteiro pela área de trabalho, faz as animações originais de espera e sono, e fecha automaticamente quando o Studio for encerrado ou o mod for removido.");
                    }
                    else if (IsGlassMod(mod))
                    {
                        ModRuntime.InstallGlass(Path.Combine(mod.Folder, mod.AssetFile));
                        RefreshModsList();
                        Info("Mod instalado: " + mod.Name +
                            "\n\nA transparência será inicializada somente quando o Roblox Studio for aberto novamente. Se ele já estiver aberto, feche todas as janelas e inicie-o de novo para ativar o Visual Vidro." +
                            "\n\nO layout ficará transparente e revelará o conteúdo atrás dos painéis, sem redimensionar o viewport 3D." +
                            "\n\nClique em Configurar Mod para ajustar a opacidade e o desfoque dentro do NiceStudio.");
                    }
                    else if (IsMotionMod(mod))
                    {
                        try
                        {
                            ModRuntime.InstallMotion(Path.Combine(mod.Folder, mod.AssetFile));
                        }
                        catch (Exception ex)
                        {
                            Warn(Localization.Translate("Não foi possível instalar as Animações Fluidas: ") + ex.Message);
                            return;
                        }
                        RefreshModsList();
                        Info(Localization.Translate("Mod instalado: ") + Localization.Translate(mod.Name) +
                            "\n\n" + Localization.Translate("As Animações Fluidas são ativadas automaticamente para as janelas do Roblox Studio abertas e nas próximas sessões.") +
                            "\n\n" + Localization.Translate("Abra ou feche abas e docks como Workspace, Properties, Toolbox e Output para ver cada painel deslizar e aparecer ou desaparecer suavemente.") +
                            "\n\n" + Localization.Translate("Use Configurar Mod para ajustar duração, distância, fade e deslizamento dentro do NiceStudio."));
                    }
                    else
                    {
                        int customDownloaded = ModRuntime.InstallGif(Path.Combine(mod.Folder, mod.AssetFile), mod.LegacyPluginFile);
                        RefreshModsList();
                        Info((mod.Installed ? "Playlist atualizada: " : "Mod instalado: ") + mod.Name +
                            "\n\nO mod aparece dentro dos limites da janela do Roblox Studio sempre que o Studio estiver aberto na tela, maximizado ou não. Ao minimizar ou fechar o Studio, ele é encerrado; ao reabrir ou restaurar a janela, volta a aparecer.\n\nO player escolhe outro GIF aleatório quando a animação atual termina.\n\n" +
                            customDownloaded + " GIF(s) personalizado(s) novo(s) importado(s) nesta atualização. Depois de editar Mods\\GIF Aleatório\\gifs\\GIFs personalizados.txt, a lista é sincronizada automaticamente.");
                    }
                    return;
                }

                string source = Path.Combine(mod.Folder, mod.PluginFile);
                if (!File.Exists(source))
                {
                    Warn("O arquivo do plugin não foi encontrado: " + source);
                    return;
                }
                Directory.CreateDirectory(GetLocalRobloxPluginsDirectory());
                File.Copy(source, mod.TargetPath, true);
                RefreshModsList();
                Info("Mod instalado: " + mod.Name + "\n\nArquivo: " + mod.TargetPath +
                    (StudioLocator.IsRunning() ? "\n\nFeche e reabra o Roblox Studio para carregar o novo plugin." : "\n\nO plugin será carregado na próxima abertura do Roblox Studio."));
            }
            catch (Exception ex)
            {
                Warn("Não foi possível instalar o mod " + mod.Name + ": " + ex.Message);
            }
        }

        private void UninstallMod(ModEntry mod)
        {
            try
            {
                if (string.Equals(mod.Type, "ExternalApp", StringComparison.OrdinalIgnoreCase))
                {
                    string runtime = mod.RuntimeMode == "oneko"
                        ? "Oneko"
                        : (IsGlassRuntime(mod.RuntimeMode) ? "Glass" : (IsMotionRuntime(mod.RuntimeMode) ? "Motion" : "Gif"));
                    ModRuntime.Uninstall(runtime);
                    RefreshModsList();
                    if (IsMotionMod(mod))
                    {
                        Info(Localization.Translate("Mod removido: ") + Localization.Translate(mod.Name) +
                            "\n\n" + Localization.Translate("As animações foram desativadas e qualquer painel temporariamente ocultado foi restaurado. As Animações Fluidas não serão aplicadas nas próximas sessões."));

                    }
                    else
                    {
                        Info(IsGlassMod(mod)
                            ? "Mod removido: " + mod.Name + "\n\nO layout nativo do Roblox Studio e os estilos originais dos painéis foram restaurados. O Visual Vidro não será mais aplicado nas próximas sessões."
                            : "Mod removido: " + mod.Name + "\n\nO aplicativo externo será encerrado pelo monitor e não será iniciado nas próximas sessões.");
                    }
                    return;
                }

                if (File.Exists(mod.TargetPath)) File.Delete(mod.TargetPath);
                RefreshModsList();
                Info("Mod removido: " + mod.Name +
                    (StudioLocator.IsRunning() ? "\n\nO Roblox Studio pode continuar com o plugin carregado até ser reiniciado." : ""));
            }
            catch (Exception ex)
            {
                Warn("Não foi possível desinstalar o mod " + mod.Name + ": " + ex.Message);
            }
        }

        private void SetPresetPageVisibility(bool visible)
        {
            _sidePanel.Visible = visible;
            _centerPanel.Visible = visible;
            _rightPanel.Visible = visible;
            _lblBottomText.Visible = visible;
            _btnCheckEnvironment.Visible = visible;
            _btnOpenFolder.Visible = visible;
            _btnRestore.Visible = visible;
            _btnApply.Visible = visible;
            _btnLaunch.Visible = visible;
        }

        private void SetActivePage(string page)
        {
            if (!_environmentReady) return;
            if (page != "welcome" && page != "presets" && page != "layout" && page != "mods" && page != "fonts" && page != "languages") page = "welcome";

            bool pageChanged = page != _activePage;
            string previousPage = _activePage;
            Rectangle transitionBounds = ContentTransitionBounds();
            bool animate = pageChanged && _pageTransitionOverlay != null && IsHandleCreated && Visible &&
                WindowState != FormWindowState.Minimized &&
                transitionBounds.Width > 1 && transitionBounds.Height > 1;

            Bitmap oldFrame = null;
            if (animate)
            {
                // Se já há uma transição em andamento, parte do quadro composto atual;
                // caso contrário renderiza a página atual em memória (sem captura de tela).
                if (_pageTransitionOverlay.IsShowing) oldFrame = _pageTransitionOverlay.CaptureFrame();
                if (oldFrame == null) oldFrame = RenderContentFrame();
                if (oldFrame == null || oldFrame.Width != transitionBounds.Width || oldFrame.Height != transitionBounds.Height)
                {
                    if (oldFrame != null) { oldFrame.Dispose(); oldFrame = null; }
                    animate = false;
                }
            }

            if (animate && oldFrame != null)
            {
                // O quadro antigo cobre toda a área de conteúdo antes de qualquer
                // Visible/BringToFront/layout mudar, evitando piscadas intermediárias.
                // ShowHold substitui os quadros anteriores sem esconder o overlay.
                _pageTransitionOverlay.Bounds = transitionBounds;
                _pageTransitionOverlay.ShowHold(oldFrame);
                oldFrame = null;
                _pageTransitionOverlay.Update();
            }
            else
            {
                if (oldFrame != null) { oldFrame.Dispose(); oldFrame = null; }
                CancelPageTransition();
            }

            _activePage = page;
            if (page == "presets")
            {
                _btnRestore.Text = "Restaurar padrão do Script";
                _tip.SetToolTip(_btnRestore, "Restaura somente as cores do editor de scripts; as cores do Layout são preservadas.");
            }
            else if (page == "layout")
            {
                _btnRestore.Text = "Restaurar padrão do Layout";
                _tip.SetToolTip(_btnRestore, "Restaura somente as cores do Layout do Roblox Studio; o tema do Script é preservado.");
            }

            _tabWelcome.Selected = page == "welcome";
            _tabPresets.Selected = page == "presets";
            _tabLayout.Selected = page == "layout";
            _tabMods.Selected = page == "mods";
            _tabFonts.Selected = page == "fonts";
            _tabLanguages.Selected = page == "languages";
            _tabWelcome.Invalidate();
            _tabPresets.Invalidate();
            _tabLayout.Invalidate();
            _tabMods.Invalidate();
            _tabFonts.Invalidate();
            _tabLanguages.Invalidate();

            _pageTabsPanel.Visible = true;
            _welcomePanel.Visible = page == "welcome";
            _modsPanel.Visible = page == "mods";
            _fontsPanel.Visible = page == "fonts";
            _languagesPanel.Visible = page == "languages";
            SetPresetPageVisibility(page == "presets" || page == "layout");
            bool scriptColorsPage = page == "presets";
            bool layoutPresetsPage = page == "layout";
            _centerPanel.Visible = scriptColorsPage;
            _layoutMini.Visible = layoutPresetsPage;
            _mini.Visible = scriptColorsPage;

            _lblColorControlsCaption.Visible = scriptColorsPage;
            _txtSearch.Visible = scriptColorsPage;
            _btnCategory.Visible = scriptColorsPage;
            _lblModified.Visible = scriptColorsPage;
            _chkOnlyModified.Visible = scriptColorsPage;
            _lstColors.Visible = scriptColorsPage;
            _lblLayoutPresetsCaption.Visible = layoutPresetsPage;
            _txtPresetSearch.Visible = layoutPresetsPage;
            _layoutPresetList.Visible = layoutPresetsPage;

            _preview.Visible = scriptColorsPage;
            _chips.Visible = false;
            _txtHex.Visible = scriptColorsPage;
            _btnApplyHex.Visible = scriptColorsPage;
            _btnEditColor.Visible = scriptColorsPage;
            _btnResetColor.Visible = scriptColorsPage;
            _lblEditorTitle.Visible = scriptColorsPage || layoutPresetsPage;
            _lblEditorPath.Visible = scriptColorsPage || layoutPresetsPage;
            _lblPreviewCaption.Visible = scriptColorsPage || layoutPresetsPage;
            _lblPreviewNote.Visible = scriptColorsPage || layoutPresetsPage;
            if (scriptColorsPage || layoutPresetsPage)
            {
                _selectedToken = null;
                _category = AllCategories;
                _btnCategory.Text = AllCategories + "  ▾";
                _txtSearch.Text = "";
                _lblColorControlsCaption.Text = "CORES DO EDITOR DE SCRIPTS";
                _txtSearch.Placeholder = "Buscar cor do script (ex.: comentário, string, palavra-chave)…";
                if (scriptColorsPage)
                {
                    _lblPreviewCaption.Text = "PRÉVIA DO EDITOR DE SCRIPTS";
                    _lblPreviewNote.Text = "Prévia ilustrativa do editor de scripts. As cores valem para os quatro presets internos do Foundation e são compartilhadas entre o tema escuro e o tema claro.";
                    RefreshColorList(false);
                    UpdateEditor();
                    _mini.SetColors(CurFinal);
                }
                else
                {
                    _lblPreviewCaption.Text = "VISUALIZAÇÃO DO TEMA NO ROBLOX STUDIO";
                    RefreshLayoutPresets();
                    UpdateLayoutPresetInfo();
                }
                _layoutMini.SetColors(CurFinal);
                _mini.SetColors(CurFinal);
            }

            if (page == "presets")
            {
                _btnExportVinegar.Enabled = !_busy && _builtDark != null && _builtLight != null;
                _lstPresets.Focus();
                _sidePanel.BringToFront();
                _centerPanel.BringToFront();
                _rightPanel.BringToFront();
            }
            else if (page == "layout")
            {
                _sidePanel.BringToFront();
                _rightPanel.BringToFront();
            }
            else if (page == "mods")
            {
                RefreshModsList();
                _modsPanel.BringToFront();
            }
            else if (page == "fonts")
            {
                RefreshFontsList();
                UpdateFontStyleButtons();
                UpdateFontPreview();
                _fontsPanel.BringToFront();
            }
            else if (page == "languages")
            {
                ApplyInterfaceLanguage();
                _languagesPanel.BringToFront();
            }
            else if (page == "welcome")
            {
                _welcomePanel.BringToFront();
            }
            DoLayout();
            _pageTabsPanel.BringToFront();

            if (animate)
            {
                _pageTransitionOverlay.BringToFront();
                Bitmap newFrame = RenderContentFrame();
                if (newFrame != null && newFrame.Width == transitionBounds.Width && newFrame.Height == transitionBounds.Height)
                {
                    _pageTransitionOverlay.BeginAnimation(newFrame,
                        PageIndex(page) >= PageIndex(previousPage) ? 1 : -1, PageTransitionDurationMs);
                    newFrame = null;
                }
                else
                {
                    if (newFrame != null) newFrame.Dispose();
                    // Sem quadro novo: pinta a página real por baixo do overlay antes de removê-lo.
                    Refresh();
                    CancelPageTransition();
                }
            }
        }

        private static int PageIndex(string page)
        {
            switch (page)
            {
                case "welcome": return 0;
                case "presets": return 1;
                case "layout": return 2;
                case "mods": return 3;
                case "fonts": return 4;
                default: return 0;
            }
        }

        private Rectangle ContentTransitionBounds()
        {
            int top = _headerH + Ui.S(3) + Ui.S(40) + Ui.S(5);
            return new Rectangle(0, top, Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height - top));
        }

        private void CancelPageTransition()
        {
            if (_pageTransitionOverlay != null) _pageTransitionOverlay.Stop();
        }

        private Bitmap RenderContentFrame()
        {
            try
            {
                if (!IsHandleCreated || Width <= 0 || Height <= 0) return null;
                Rectangle content = ContentTransitionBounds();
                if (content.Width <= 1 || content.Height <= 1) return null;

                // Renderização em memória feita pelo próprio aplicativo: cada controle
                // visível é impresso pelo Windows (WM_PRINT) direto no bitmap, sem copiar
                // nada da tela. O overlay de transição é ignorado, então o quadro da
                // página nova é capturado mesmo com o overlay cobrindo a área.
                Bitmap frame = new Bitmap(content.Width, content.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                try
                {
                    using (Graphics g = Graphics.FromImage(frame))
                    {
                        g.Clear(BackColor);
                        // O formulário pinta o próprio fundo (ex.: barra inferior arredondada);
                        // reproduzimos essa pintura antes dos controles filhos.
                        g.TranslateTransform(-content.X, -content.Y);
                        PaintBackground(g, ClientSize.Width, ClientSize.Height, Ui.S(14));
                        g.ResetTransform();
                        // Controls[0] é o mais acima na ordem Z; pintamos de baixo para cima.
                        for (int i = Controls.Count - 1; i >= 0; i--)
                        {
                            Control c = Controls[i];
                            if (c == null || c == _pageTransitionOverlay || !c.Visible) continue;
                            Rectangle b = c.Bounds;
                            Rectangle vis = Rectangle.Intersect(b, content);
                            if (vis.Width <= 0 || vis.Height <= 0) continue;
                            if (b.Width <= 0 || b.Height <= 0) continue;

                            using (Bitmap part = RenderControlFrame(c))
                            {
                                if (part == null) continue;
                                g.DrawImageUnscaled(part, b.X - content.X, b.Y - content.Y);
                            }
                        }
                    }
                    return frame;
                }
                catch
                {
                    frame.Dispose();
                    throw;
                }
            }
            catch { return null; }
        }

        private static Bitmap RenderControlFrame(Control control)
        {
            if (control == null || control.Width <= 0 || control.Height <= 0) return null;
            int w = control.Width, h = control.Height;
            Bitmap part = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            bool printed = false;
            try
            {
                if (control.IsHandleCreated)
                {
                    using (Graphics g = Graphics.FromImage(part))
                    {
                        IntPtr hdc = g.GetHdc();
                        try { printed = PrintWindow(control.Handle, hdc, 0); }
                        finally { g.ReleaseHdc(hdc); }
                    }
                }
                if (!printed || IsFrameBlank(part))
                {
                    control.DrawToBitmap(part, new Rectangle(0, 0, w, h));
                }
                return part;
            }
            catch
            {
                part.Dispose();
                return null;
            }
        }

        private static bool IsFrameBlank(Bitmap bmp)
        {
            int stepX = Math.Max(1, bmp.Width / 8);
            int stepY = Math.Max(1, bmp.Height / 8);
            for (int y = 0; y < bmp.Height; y += stepY)
                for (int x = 0; x < bmp.Width; x += stepX)
                {
                    Color c = bmp.GetPixel(x, y);
                    if (c.R != 0 || c.G != 0 || c.B != 0) return false;
                }
            return true;
        }

        private void BuildPendingControls()
        {
            _pendingPanel = new Panel();
            _pendingPanel.BackColor = Ui.Window;
            _pendingPanel.Visible = true;

            _pendingCard = new CardPanel();
            _pendingCard.Radius = 16;
            _lblPendingTitle = MkLabel("Verificando requisitos...", Ui.F(22f, FontStyle.Bold), Ui.Text, Ui.Panel);
            _lblPendingTitle.TextAlign = ContentAlignment.MiddleCenter;
            _lblPendingDescription = MkLabel("Aguarde enquanto o NiceStudio verifica os arquivos e componentes necessários.", Ui.F(10f), Ui.TextMuted, Ui.Panel);
            _lblPendingDescription.TextAlign = ContentAlignment.MiddleCenter;
            _lstPendingRequirements = new ListBox();
            _lstPendingRequirements.BackColor = Ui.PanelAlt;
            _lstPendingRequirements.ForeColor = Ui.Text;
            _lstPendingRequirements.BorderStyle = BorderStyle.None;
            _lstPendingRequirements.Font = Ui.F(9.5f);
            _lstPendingRequirements.IntegralHeight = false;
            _lstPendingRequirements.SelectionMode = SelectionMode.None;
            _lblPendingOptional = MkLabel("Ferramentas opcionais", Ui.F(8.5f, FontStyle.Bold), Ui.TextMuted, Ui.Panel);
            _lblPendingOptional.TextAlign = ContentAlignment.MiddleLeft;
            _pendingProgress = new ProgressBar();
            _pendingProgress.Style = ProgressBarStyle.Marquee;
            _pendingProgress.MarqueeAnimationSpeed = 25;
            _pendingProgress.Visible = false;
            _lblPendingStatus = MkLabel("", Ui.F(8.5f), Ui.TextMuted, Ui.Panel);
            _btnInstallRequirements = new FlatButton("Instalar elementos automaticamente", ButtonKind.Primary);
            _btnInstallRequirements.Font = Ui.F(9f, FontStyle.Bold);
            _btnLocateStudio = new FlatButton("Localize o Roblox Studio", ButtonKind.Secondary);
            _btnLocateStudio.Font = Ui.F(9f, FontStyle.Bold);
            _tip.SetToolTip(_btnLocateStudio, "Selecione manualmente o arquivo RobloxStudioBeta.exe instalado no computador");
            _btnOpenStudioPending = new FlatButton("Abrir Roblox Studio", ButtonKind.Secondary);
            _btnOpenStudioPending.Font = Ui.F(9f, FontStyle.Bold);
            _btnOpenStudioPending.Enabled = false;
            _tip.SetToolTip(_btnOpenStudioPending, "Abre a instalação do Roblox Studio encontrada ou selecionada manualmente");
            _btnRecheckRequirements = new FlatButton("Verificar novamente", ButtonKind.Secondary);
            _btnInstallRequirements.Enabled = false;
            _btnLocateStudio.Enabled = false;
            _btnOpenStudioPending.Enabled = false;
            _btnRecheckRequirements.Enabled = false;
            _lstPendingRequirements.Items.Add("Verificando o Windows, .NET Framework e Roblox Studio...");
            _lblPendingStatus.Text = "Verificação inicial em andamento.";

            _pendingCard.Controls.AddRange(new Control[] { _lblPendingTitle, _lblPendingDescription, _lstPendingRequirements, _lblPendingOptional, _pendingProgress, _lblPendingStatus, _btnInstallRequirements, _btnLocateStudio, _btnOpenStudioPending, _btnRecheckRequirements });
            _pendingPanel.Controls.Add(_pendingCard);
            Controls.Add(_pendingPanel);
            _pendingPanel.BringToFront();
        }

        private void WireEvents()
        {
            Resize += delegate { CancelPageTransition(); DoLayout(); };
            _btnBaseDark.Click += delegate { SetBase(ThemeEngine.BaseDark); };
            _btnBaseLight.Click += delegate { SetBase(ThemeEngine.BaseLight); };
            _lstPresets.SelectedIndexChanged += Scheme_Selected;
            _txtScriptPresetSearch.TextChanged2 += delegate { RefreshPresets(); };
            // Fontes
            _txtFontSearch.TextChanged2 += delegate { if (!_updatingFonts) RefreshFontsList(); };
            _lstFonts.SelectedIndexChanged += delegate
            {
                if (_updatingFonts) return;
                string fam = SelectedFontFamily();
                if (string.IsNullOrEmpty(fam)) return;
                _profile.FontFamily = fam;
                _profile.Save();
                UpdateFontPreview();
            };
            _btnFontStyleRegular.Click += delegate { SetFontStyle(FontStyles.Regular); };
            _btnFontStyleBold.Click += delegate { SetFontStyle(FontStyles.Bold); };
            _btnFontStyleItalic.Click += delegate { SetFontStyle(FontStyles.Italic); };
            _btnFontStyleBoldItalic.Click += delegate { SetFontStyle(FontStyles.BoldItalic); };
            _fontScale.ValueChanged += delegate { _profile.FontScalePercent = _fontScale.Value; _lblFontSizeValue.Text = _fontScale.Value + "%"; _profile.Save(); UpdateFontPreview(); };
            _btnApplyFont.Click += async delegate { await DoApplyFontAsync(); };
            _btnRestoreFonts.Click += async delegate { await DoRestoreFontsAsync(); };
            _accentSwatch.Click += delegate { PickAccent(); };
            _btnAccentReset.Click += delegate
            {
                ThemeSettings s = CurSettings;
                if (s.Accent == null) return;
                s.Accent = null;
                RebuildThemes(); RefreshPresets(); RefreshColorList(true); UpdateAccentUi(); UpdateEditor(); _mini.SetColors(CurFinal);
            _layoutMini.SetColors(CurFinal); UpdateCounts();
                _profile.Save();
            };
            _txtSearch.TextChanged2 += delegate { RefreshColorList(true); };
            _btnCategory.Click += delegate { ShowCategoryMenu(); };
            _chkOnlyModified.CheckedChanged += delegate { RefreshColorList(true); };
            _lstColors.SelectedIndexChanged += ColorList_Selected;
            _layoutPresetList.SelectedIndexChanged += LayoutPreset_Selected;
            _txtPresetSearch.TextChanged2 += delegate { RefreshLayoutPresets(); };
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
            _btnExportVinegar.Click += delegate { ExportVinegarPackageDialog(); };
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
            _btnRestore.Click += async delegate { await DoRestoreActiveScopeAsync(); };
            _btnApply.Click += async delegate { await DoApplyAsync(); };
            _btnCheckEnvironment.Click += delegate { ShowEnvironmentReport(); };
            _btnInstallRequirements.Click += async delegate { await InstallMissingRequirementsAsync(); };
            _btnLocateStudio.Click += async delegate { await LocateStudioManuallyAsync(); };
            _btnOpenStudioPending.Click += delegate { OpenStudioFromPending(); };
            _btnRecheckRequirements.Click += async delegate { await CheckStartupRequirementsAsync(); };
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
            int tabsTop = _headerH + Ui.S(3);
            int tabsH = Ui.S(40);
            int top = tabsTop + tabsH + Ui.S(5);
            bool presetPage = _activePage == "presets" || _activePage == "layout";
            int reservedBottom = presetPage ? _bottomH : Ui.S(10);
            int contentH = Math.Max(Ui.S(300), H - top - reservedBottom - Ui.S(4));
            bool layoutPage = _activePage == "layout";
            int sideW = layoutPage ? (W - pad * 2 - gap) / 2 : Ui.S(348);
            int rightW = layoutPage ? sideW : Ui.S(304);
            int centerW = layoutPage ? 0 : Math.Max(Ui.S(320), W - pad * 2 - sideW - rightW - gap * 2);

            _pageTabsPanel.Bounds = new Rectangle(pad, tabsTop, W - pad * 2, tabsH);
            int tabW = Math.Min(Ui.S(190), Math.Max(Ui.S(90), (W - pad * 2 - Ui.S(25)) / 6));
            _tabWelcome.Bounds = new Rectangle(0, 0, tabW, tabsH);
            _tabPresets.Bounds = new Rectangle(tabW + Ui.S(5), 0, tabW, tabsH);
            _tabLayout.Bounds = new Rectangle((tabW + Ui.S(5)) * 2, 0, tabW, tabsH);
            _tabMods.Bounds = new Rectangle((tabW + Ui.S(5)) * 3, 0, tabW, tabsH);
            _tabFonts.Bounds = new Rectangle((tabW + Ui.S(5)) * 4, 0, tabW, tabsH);
            _tabLanguages.Bounds = new Rectangle((tabW + Ui.S(5)) * 5, 0, tabW, tabsH);

            _lblTitle.Bounds = new Rectangle(pad + Ui.S(46), Ui.S(11), Ui.S(260), Ui.S(26));
            _lblSubtitle.Bounds = new Rectangle(pad + Ui.S(47), Ui.S(37), Ui.S(460), Ui.S(18));

            int spW = PillWidth(_pillStudio.PillText), tpW = PillWidth(_pillTheme.PillText);
            int pillH = Ui.S(30);
            _pillTheme.Bounds = new Rectangle(W - pad - tpW, Ui.S(18), tpW, pillH);
            _pillStudio.Bounds = new Rectangle(_pillTheme.Left - Ui.S(8) - spW, Ui.S(18), spW, pillH);

            _sidePanel.Bounds = new Rectangle(pad, top, sideW, contentH);
            _centerPanel.Bounds = new Rectangle(pad + sideW + gap, top, Math.Max(0, centerW), contentH);
            _centerPanel.Visible = presetPage && !layoutPage;
            _rightPanel.Bounds = new Rectangle(W - pad - rightW, top, rightW, contentH);

            LayoutSidebar(sideW, contentH);
            if (!layoutPage) LayoutCenter(centerW, contentH);
            LayoutRight(rightW, contentH);
            LayoutBottom(W, H, pad);
            LayoutWelcome(W, H);
            LayoutMods(W, H);
            LayoutFonts(W, H);
            LayoutLanguages(W, H);
            LayoutPending(W, H);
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
            if (_activePage == "layout")
            {
                _lblLayoutPresetsCaption.Bounds = new Rectangle(p, Ui.S(12), sw, Ui.S(18));
                _txtPresetSearch.Bounds = new Rectangle(p, Ui.S(34), sw, Ui.S(34));
                _layoutPresetList.Bounds = new Rectangle(p - Ui.S(6), Ui.S(76), sw + Ui.S(12), Math.Max(Ui.S(100), sideH - Ui.S(90)));
                return;
            }
            _lblColorControlsCaption.Bounds = new Rectangle(p, Ui.S(12), sw, Ui.S(16));
            _txtSearch.Bounds = new Rectangle(p, Ui.S(34), sw, Ui.S(34));

            int rowY = Ui.S(76);
            int categoryW = Ui.S(132);
            _btnCategory.Bounds = new Rectangle(p, rowY, categoryW, Ui.S(30));
            _chkOnlyModified.Bounds = new Rectangle(p + categoryW + Ui.S(7), rowY + Ui.S(2), sw - categoryW - Ui.S(7), Ui.S(26));
            _chkOnlyModified.BackColor = Ui.Panel;
            _lblModified.Bounds = new Rectangle(p, Ui.S(110), sw, Ui.S(18));

            int listTop = Ui.S(134);
            _lstColors.Bounds = new Rectangle(p - Ui.S(6), listTop, sw + Ui.S(12), Math.Max(Ui.S(100), sideH - listTop - Ui.S(14)));
        }

        private void LayoutCenter(int cw, int ch)
        {
            int p = Ui.S(16), sw = cw - p * 2;
            int y = Ui.S(12);
            // O campo de busca fica acima da lista para facilitar a navegação por muitos esquemas.
            _lblPresetsCaption.Bounds = new Rectangle(p, y, sw, Ui.S(18));
            y += Ui.S(22);
            _txtScriptPresetSearch.Bounds = new Rectangle(p, y, sw, Ui.S(32));
            y += Ui.S(39);

            int filesH = Ui.S(72);
            int listH = Math.Max(Ui.S(110), ch - p - filesH - y - Ui.S(7));
            _lstPresets.Bounds = new Rectangle(p - Ui.S(3), y, sw + Ui.S(6), listH);

            int fy = ch - p - filesH;
            int fw = (sw - Ui.S(8)) / 2;
            _btnSave.Bounds = new Rectangle(p, fy, fw, Ui.S(32));
            _btnOpen.Bounds = new Rectangle(p + fw + Ui.S(8), fy, fw, Ui.S(32));
            _btnExportVinegar.Bounds = new Rectangle(p, fy + Ui.S(40), sw, Ui.S(32));
        }

        private void LayoutWelcome(int W, int H)
        {
            if (_welcomePanel == null) return;
            int top = _headerH + Ui.S(48);
            _welcomePanel.Bounds = new Rectangle(0, top, W, Math.Max(0, H - top - Ui.S(8)));

            int contentH = _welcomePanel.Height;
            int ruleW = Math.Min(Ui.S(700), Math.Max(Ui.S(360), W - Ui.S(180)));
            _lblWelcomeTitle.Bounds = new Rectangle(0, Ui.S(22), W, Ui.S(112));
            _welcomePanel.SetRuleBounds(new Rectangle((W - ruleW) / 2, Ui.S(146), ruleW, Ui.S(1)));
            int descW = Math.Min(Ui.S(1080), W - Ui.S(80));
            _lblWelcomeDescription.Bounds = new Rectangle((W - descW) / 2, Ui.S(157), descW, Ui.S(82));

            int cardW = Ui.S(270), cardH = Ui.S(260);
            int cardY = Math.Max(Ui.S(340), (contentH * 48) / 100);
            _lblWelcomeOptions.Bounds = new Rectangle(0, cardY - Ui.S(43), W, Ui.S(30));
            _welcomeCard.Bounds = new Rectangle((W - cardW) / 2, cardY, cardW, cardH);
            _btnWelcomePresets.Bounds = new Rectangle(Ui.S(14), Ui.S(12), cardW - Ui.S(28), Ui.S(42));
            _btnWelcomeLayout.Bounds = new Rectangle(Ui.S(14), Ui.S(65), cardW - Ui.S(28), Ui.S(42));
            _btnWelcomeMods.Bounds = new Rectangle(Ui.S(14), Ui.S(118), cardW - Ui.S(28), Ui.S(42));
            _btnWelcomeFonts.Bounds = new Rectangle(Ui.S(14), Ui.S(171), cardW - Ui.S(28), Ui.S(42));
        }

        private void LayoutMods(int W, int H)
        {
            if (_modsPanel == null) return;
            int top = _headerH + Ui.S(48);
            _modsPanel.Bounds = new Rectangle(0, top, W, Math.Max(0, H - top - Ui.S(10)));
            int p = Ui.S(20);
            _lblModsTitle.Bounds = new Rectangle(p, Ui.S(16), W - p * 2, Ui.S(40));
            _lblModsDescription.Bounds = new Rectangle(p, Ui.S(56), W - p * 2 - Ui.S(150), Ui.S(22));
            _btnRefreshMods.Bounds = new Rectangle(W - p - Ui.S(138), Ui.S(54), Ui.S(138), Ui.S(30));
            _lblModsDirectory.Bounds = new Rectangle(p, Ui.S(82), W - p * 2, Ui.S(18));

            int gridTop = Ui.S(108);
            int gridHeight = Math.Max(Ui.S(170), _modsPanel.Height - gridTop - Ui.S(8));
            _modsGrid.Bounds = new Rectangle(p, gridTop, W - p * 2, gridHeight);

            int cardW = Math.Min(Ui.S(820), W - Ui.S(60));
            int cardH = Ui.S(210);
            int cardX = (W - cardW) / 2;
            int cardY = Math.Max(Ui.S(180), gridTop + (_modsPanel.Height - gridTop - cardH) / 2);
            _modsCard.Bounds = new Rectangle(cardX, cardY, cardW, cardH);
            _lblModsEmptyTitle.Bounds = new Rectangle(Ui.S(28), Ui.S(42), cardW - Ui.S(56), Ui.S(32));
            _lblModsEmptyDescription.Bounds = new Rectangle(Ui.S(44), Ui.S(82), cardW - Ui.S(88), Ui.S(76));
        }

        private void LayoutFonts(int W, int H)
        {
            if (_fontsPanel == null) return;
            int top = _headerH + Ui.S(48);
            _fontsPanel.Bounds = new Rectangle(0, top, W, Math.Max(0, H - top - Ui.S(10)));
            int p = Ui.S(22), pw = W - p * 2;
            int ph = _fontsPanel.Height;
            _lblFontsTitle.Bounds = new Rectangle(p, Ui.S(8), pw, Ui.S(40));
            _lblFontsDescription.Bounds = new Rectangle(p, Ui.S(46), pw, Ui.S(22));

            int gap = Ui.S(18);
            int contentTop = Ui.S(78);
            int leftW = Math.Max(Ui.S(250), Math.Min(Ui.S(400), (pw - gap) * 38 / 100));
            int rx = p + leftW + gap;
            int rightW = Math.Max(Ui.S(260), W - p - rx);
            int bottom = ph - Ui.S(18);

            _lblFontFamilyCaption.Bounds = new Rectangle(p, contentTop, leftW, Ui.S(16));
            _txtFontSearch.Bounds = new Rectangle(p, contentTop + Ui.S(20), leftW, Ui.S(32));
            int listTop = contentTop + Ui.S(58);
            _lstFonts.Bounds = new Rectangle(p - Ui.S(4), listTop, leftW + Ui.S(8), Math.Max(Ui.S(120), bottom - listTop));

            _fontPreview.Bounds = new Rectangle(rx, contentTop + Ui.S(20), rightW, Ui.S(276));
            int sy = contentTop + Ui.S(20) + Ui.S(276) + Ui.S(14);
            _lblFontStyleCaption.Bounds = new Rectangle(rx, sy, rightW, Ui.S(16));
            int by = sy + Ui.S(20);
            int halfW = (rightW - Ui.S(8)) / 2;
            int bh = Ui.S(36);
            _btnFontStyleRegular.Bounds = new Rectangle(rx, by, halfW, bh);
            _btnFontStyleBold.Bounds = new Rectangle(rx + halfW + Ui.S(8), by, halfW, bh);
            _btnFontStyleItalic.Bounds = new Rectangle(rx, by + bh + Ui.S(6), halfW, bh);
            _btnFontStyleBoldItalic.Bounds = new Rectangle(rx + halfW + Ui.S(8), by + bh + Ui.S(6), halfW, bh);
            int sizeY = by + bh * 2 + Ui.S(14);
            _lblFontSizeCaption.Bounds = new Rectangle(rx, sizeY, rightW - Ui.S(54), Ui.S(16));
            _lblFontSizeValue.Bounds = new Rectangle(rx + rightW - Ui.S(50), sizeY, Ui.S(50), Ui.S(16));
            _fontScale.Bounds = new Rectangle(rx, sizeY + Ui.S(16), rightW, Ui.S(34));
            int ty = sizeY + Ui.S(52);
            int actionsTop = bottom - bh - Ui.S(34);
            int noteSpace = Math.Max(0, actionsTop - Ui.S(8) - ty);
            int statusH = Math.Max(0, Math.Min(Ui.S(72), noteSpace - Ui.S(22)));
            _lblFontsStatus.Bounds = new Rectangle(rx, ty, rightW, statusH);
            int appliedY = ty + statusH + Ui.S(2);
            int appliedH = Math.Max(0, Math.Min(Ui.S(20), actionsTop - Ui.S(6) - appliedY));
            _lblFontsApplied.Bounds = new Rectangle(rx, appliedY, rightW, appliedH);

            int actionW = (rightW - Ui.S(8)) / 2;
            int applyW = Math.Max(Ui.S(170), actionW);
            _btnApplyFont.Bounds = new Rectangle(rx, actionsTop, actionW, Ui.S(36));
            _btnRestoreFonts.Bounds = new Rectangle(rx + actionW + Ui.S(8), actionsTop, rightW - actionW - Ui.S(8), Ui.S(36));
        }

        private void LayoutLanguages(int W, int H)
        {
            if (_languagesPanel == null) return;
            int top = _headerH + Ui.S(48);
            _languagesPanel.Bounds = new Rectangle(0, top, W, Math.Max(0, H - top - Ui.S(8)));
            int pad = Ui.S(28), gap = Ui.S(18);
            int cardW = Math.Max(Ui.S(280), (_languagesPanel.Width - pad * 2 - gap) / 2);
            int cardH = Ui.S(230);
            int y = Ui.S(110);
            int x1 = (_languagesPanel.Width - (cardW * 2 + gap)) / 2;
            _languageUiCard.Bounds = new Rectangle(x1, y, cardW, cardH);
            _languageStudioCard.Bounds = new Rectangle(x1 + cardW + gap, y, cardW, cardH);
            int inner = Ui.S(22);
            _lblLanguageUiTitle.Bounds = new Rectangle(inner, Ui.S(24), cardW - inner * 2, Ui.S(30));
            _lblLanguageUiDescription.Bounds = new Rectangle(inner, Ui.S(62), cardW - inner * 2, Ui.S(46));
            _cmbUiLanguage.Bounds = new Rectangle(inner, Ui.S(130), cardW - inner * 2, Ui.S(34));
            _lblLanguageStudioTitle.Bounds = new Rectangle(inner, Ui.S(24), cardW - inner * 2, Ui.S(30));
            _lblLanguageStudioDescription.Bounds = new Rectangle(inner, Ui.S(62), cardW - inner * 2, Ui.S(54));
            _cmbStudioLanguage.Bounds = new Rectangle(inner, Ui.S(130), cardW - inner * 2, Ui.S(34));
        }

        private void LayoutPending(int W, int H)
        {
            if (_pendingPanel == null) return;
            int top = _headerH + Ui.S(1);
            _pendingPanel.Bounds = new Rectangle(0, top, W, Math.Max(0, H - top));
            int innerW = Math.Max(Ui.S(420), Math.Min(Ui.S(860), W - Ui.S(48)));
            int innerH = Math.Max(Ui.S(430), Math.Min(Ui.S(590), _pendingPanel.Height - Ui.S(28)));
            int x = (W - innerW) / 2;
            int y = Math.Max(Ui.S(10), (_pendingPanel.Height - innerH) / 2);
            _pendingCard.Bounds = new Rectangle(x, y, innerW, innerH);
            int pad = Ui.S(26), contentW = innerW - pad * 2;
            _lblPendingTitle.Bounds = new Rectangle(pad, Ui.S(22), contentW, Ui.S(42));
            _lblPendingDescription.Bounds = new Rectangle(pad + Ui.S(10), Ui.S(68), contentW - Ui.S(20), Ui.S(50));
            int footerH = Ui.S(124);
            int listTop = Ui.S(130);
            int listH = Math.Max(Ui.S(100), innerH - listTop - footerH - Ui.S(20));
            _lstPendingRequirements.Bounds = new Rectangle(pad, listTop, contentW, listH);
            _lblPendingOptional.Bounds = new Rectangle(pad, listTop + listH + Ui.S(8), contentW, Ui.S(28));
            int statusY = innerH - Ui.S(108);
            _pendingProgress.Bounds = new Rectangle(pad, statusY, contentW, Ui.S(10));
            _lblPendingStatus.Bounds = new Rectangle(pad, statusY + Ui.S(12), contentW, Ui.S(26));
            int buttonY = innerH - Ui.S(58);
            int gap = Ui.S(8);
            int installW = (contentW - gap * 3) * 31 / 100;
            int locateW = (contentW - gap * 3) * 24 / 100;
            int openW = (contentW - gap * 3) * 20 / 100;
            int recheckW = contentW - installW - locateW - openW - gap * 3;
            _btnInstallRequirements.Bounds = new Rectangle(pad, buttonY, installW, Ui.S(38));
            _btnLocateStudio.Bounds = new Rectangle(pad + installW + gap, buttonY, locateW, Ui.S(38));
            _btnOpenStudioPending.Bounds = new Rectangle(pad + installW + locateW + gap * 2, buttonY, openW, Ui.S(38));
            _btnRecheckRequirements.Bounds = new Rectangle(pad + installW + locateW + openW + gap * 3, buttonY, recheckW, Ui.S(38));
        }

        private void LayoutRight(int rw, int rh)
        {
            int p = Ui.S(16), w = rw - p * 2;
            if (_activePage == "layout")
            {
                int y0 = Ui.S(12);
                _lblEditorTitle.Bounds = new Rectangle(p, y0, w, Ui.S(24));
                y0 += Ui.S(27);
                _lblEditorPath.Bounds = new Rectangle(p, y0, w, Ui.S(38));
                y0 += Ui.S(42);
                _lblPreviewCaption.Bounds = new Rectangle(p, y0, w, Ui.S(18));
                y0 += Ui.S(23);
                int noteH0 = Ui.S(58);
                int previewH = Math.Max(Ui.S(140), rh - y0 - noteH0 - Ui.S(8) - p);
                _layoutMini.Bounds = new Rectangle(p, y0, w, previewH);
                _lblPreviewNote.Bounds = new Rectangle(p, y0 + previewH + Ui.S(7), w, noteH0);
                return;
            }
            int y = Ui.S(11);
            _lblEditorTitle.Bounds = new Rectangle(p, y, w, Ui.S(20)); y += Ui.S(21);
            _lblEditorPath.Bounds = new Rectangle(p, y, w, Ui.S(16)); y += Ui.S(19);
            _preview.Bounds = new Rectangle(p, y, w, Ui.S(84)); y += Ui.S(84) + Ui.S(10);
            // Chips de estado e opacidade não se aplicam às cores do editor de scripts.
            int applyW = Ui.S(82);
            _txtHex.Bounds = new Rectangle(p, y, w - applyW - Ui.S(8), Ui.S(36));
            _btnApplyHex.Bounds = new Rectangle(p + w - applyW, y, applyW, Ui.S(36));
            y += Ui.S(36) + Ui.S(8);
            _btnEditColor.Bounds = new Rectangle(p, y, w, Ui.S(34));
            y += Ui.S(34) + Ui.S(10);
            _btnResetColor.Bounds = new Rectangle(p, y, w, Ui.S(32));
            y += Ui.S(32) + Ui.S(12);
            _lblPreviewCaption.Bounds = new Rectangle(p, y, w, Ui.S(17));
            y += Ui.S(18);
            int noteH = Ui.S(64);
            int mh = Math.Max(Ui.S(110), rh - y - noteH - Ui.S(8) - p);
            _mini.Bounds = new Rectangle(p, y, w, mh);
            _layoutMini.Bounds = _mini.Bounds;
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
            x -= Ui.S(8) + Ui.S(150); _btnCheckEnvironment.Bounds = new Rectangle(x, by, Ui.S(150), bh);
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
            PaintBackground(g, ClientSize.Width, ClientSize.Height, Ui.S(14));
        }

        /// <summary>Fundo pintado pelo próprio formulário (cabeçalho e barra inferior arredondada).</summary>
        private void PaintBackground(Graphics g, int W, int H, int pad)
        {
            // header background + separator
            using (SolidBrush b = new SolidBrush(Ui.Window)) g.FillRectangle(b, 0, 0, W, _headerH);
            using (Pen p = new Pen(Ui.Border)) g.DrawLine(p, pad, _headerH, W - pad, _headerH);
            // NiceStudio brand mark supplied by the user.
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle logo = new Rectangle(pad + Ui.S(1), Ui.S(12), Ui.S(38), Ui.S(38));
            if (_logoImage != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_logoImage, logo);
            }
            else
            {
                using (GraphicsPath lp = Ui.RoundRect(logo, Ui.S(10)))
                using (LinearGradientBrush lb = new LinearGradientBrush(logo, Ui.Accent, Ui.Cyan, 45f))
                    g.FillPath(lb, lp);
            }
            // bottom bar
            if (_activePage == "presets" || _activePage == "layout") PaintBottomBar(g, W, H, pad);
        }

        // ------------------------------------------------------------------ helpers

        private ThemeSettings CurSettings { get { return _base == ThemeEngine.BaseLight ? _profile.Light : _profile.Dark; } }
        private List<TokenInfo> CurTokens { get { return _activePage == "layout" ? (_base == ThemeEngine.BaseLight ? _layoutTokensLight : _layoutTokensDark) : (_base == ThemeEngine.BaseLight ? _tokensLight : _tokensDark); } }
        private Dictionary<string, TokenInfo> CurByPath { get { return _activePage == "layout" ? (_base == ThemeEngine.BaseLight ? _layoutByPathLight : _layoutByPathDark) : (_base == ThemeEngine.BaseLight ? _byPathLight : _byPathDark); } }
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
            MessageBox.Show(this, Localization.Translate(message), "NiceStudio", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void Warn(string message)
        {
            MessageBox.Show(this, Localization.Translate(message), "NiceStudio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }


        private static int GetWindowsMajorVersion()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    object major = key == null ? null : key.GetValue("CurrentMajorVersionNumber");
                    if (major != null) return Convert.ToInt32(major, CultureInfo.InvariantCulture);
                    string current = key == null ? null : key.GetValue("CurrentVersion") as string;
                    Version version;
                    if (Version.TryParse(current, out version)) return version.Major;
                }
            }
            catch { }
            return Environment.OSVersion.Version.Major;
        }

        private static int GetDotNetFrameworkRelease()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    object value = key == null ? null : key.GetValue("Release");
                    return value == null ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
            }
            catch { return 0; }
        }

        private static string FindCSharpCompiler()
        {
            string[] candidates = new string[]
            {
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
            };
            foreach (string path in candidates) if (File.Exists(path)) return path;
            return null;
        }

        private List<string> GetMissingRequirements()
        {
            List<string> missing = new List<string>();
            if (GetWindowsMajorVersion() < 10)
                missing.Add("Windows 10 ou superior — sistema operacional necessário para o Roblox Studio.");
            if (!Environment.Is64BitOperatingSystem)
                missing.Add("Windows de 64 bits — necessário para o Roblox Studio e a biblioteca nativa do NiceStudio.");
            if (GetDotNetFrameworkRelease() < 528040)
                missing.Add("Microsoft .NET Framework 4.8 Runtime — necessário para executar o NiceStudio.");
            if (StudioLocator.Find() == null)
                missing.Add("Roblox Studio — não foi encontrada uma instalação válida com RobloxStudioBeta.exe.");
            using (System.IO.Stream zstd = typeof(MainForm).Assembly.GetManifestResourceStream(ZstdNative.ResourceName))
            using (System.IO.Stream dark = typeof(MainForm).Assembly.GetManifestResourceStream(QrcExtractor.ResourceDark))
            using (System.IO.Stream light = typeof(MainForm).Assembly.GetManifestResourceStream(QrcExtractor.ResourceLight))
            {
                if (zstd == null || dark == null || light == null)
                    missing.Add("Arquivos internos do NiceStudio — o executável está incompleto; baixe novamente o pacote oficial do aplicativo.");
            }
            return missing;
        }

        private void OpenStudioFromPending()
        {
            try
            {
                StudioInfo studio = StudioLocator.Find();
                if (studio == null)
                {
                    Info("Roblox Studio ainda não foi localizado. Use primeiro “Localize o Roblox Studio”.");
                    return;
                }
                if (StudioLocator.IsRunning())
                {
                    Info("O Roblox Studio já está aberto.");
                    return;
                }
                Patcher.LaunchStudio(studio);
            }
            catch (Exception ex)
            {
                Warn("Não foi possível abrir o Roblox Studio: " + ex.Message);
            }
        }

        private async Task LocateStudioManuallyAsync()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Localizar Roblox Studio";
                dialog.Filter = "Roblox Studio (RobloxStudioBeta.exe)|RobloxStudioBeta.exe|Executáveis (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                dialog.Multiselect = false;
                dialog.RestoreDirectory = true;

                string savedPath = StudioLocator.GetManualPath();
                string initialDirectory = !string.IsNullOrWhiteSpace(savedPath) && File.Exists(savedPath)
                    ? Path.GetDirectoryName(savedPath)
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions");
                if (Directory.Exists(initialDirectory)) dialog.InitialDirectory = initialDirectory;

                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    StudioLocator.SetManualPath(dialog.FileName);
                    _lblPendingStatus.Text = "Roblox Studio localizado. Verificando os demais requisitos...";
                    await CheckStartupRequirementsAsync();
                }
                catch (Exception ex)
                {
                    _btnLocateStudio.Enabled = true;
                    _lblPendingStatus.Text = "Não foi possível usar o arquivo selecionado.";
                    Warn("Não foi possível localizar o Roblox Studio: " + ex.Message);
                }
            }
        }

        private async Task CheckStartupRequirementsAsync()
        {
            try
            {
                _pageTabsPanel.Visible = false;
                _welcomePanel.Visible = false;
                _modsPanel.Visible = false;
                _fontsPanel.Visible = false;
                SetPresetPageVisibility(false);
                _pendingPanel.Visible = true;
                _pendingPanel.BringToFront();
                _btnLocateStudio.Enabled = false;
                _btnRecheckRequirements.Enabled = false;
                _lblPendingStatus.Text = "Verificando os requisitos instalados...";
                DoLayout();
                List<string> missing = await Task.Run(() => GetMissingRequirements());
                if (missing.Count > 0)
                {
                    _environmentReady = false;
                    _pageTabsPanel.Visible = false;
                    _welcomePanel.Visible = false;
                    _modsPanel.Visible = false;
                    _fontsPanel.Visible = false;
                    SetPresetPageVisibility(false);
                    _pendingPanel.Visible = true;
                    _pendingPanel.BringToFront();
                    _lblPendingTitle.Text = "Arquivos Necessários Pendentes";
                    _lblPendingDescription.Text = "O NiceStudio encontrou requisitos que precisam ser instalados ou corrigidos para editar o Roblox Studio.";
                    _lstPendingRequirements.BeginUpdate();
                    _lstPendingRequirements.Items.Clear();
                    foreach (string item in missing) _lstPendingRequirements.Items.Add("• " + item);
                    _lstPendingRequirements.EndUpdate();

                    string compiler = FindCSharpCompiler();
                    _lblPendingOptional.Text = compiler == null
                        ? "Opcional: Visual Studio Build Tools / compilador C# não encontrado. Não é necessário para abrir o NiceStudio."
                        : "Opcional: compilador C# encontrado. O Visual Studio não é necessário para usar o aplicativo.";
                    bool blockedByOs = missing.Exists(x => x.StartsWith("Windows ", StringComparison.Ordinal));
                    bool blockedByPackage = missing.Exists(x => x.StartsWith("Arquivos internos", StringComparison.Ordinal));
                    _btnInstallRequirements.Enabled = !blockedByOs && !blockedByPackage;
                    _btnInstallRequirements.Text = _btnInstallRequirements.Enabled ? "Instalar elementos automaticamente" : "Requisitos não instaláveis automaticamente";
                    _btnLocateStudio.Enabled = true;
                    _btnOpenStudioPending.Enabled = StudioLocator.Find() != null;
                    _lblPendingStatus.Text = "Itens pendentes: " + missing.Count + ". O aplicativo ficará nesta tela até que todos sejam encontrados.";
                    _btnRecheckRequirements.Enabled = true;
                    DoLayout();
                    return;
                }

                bool loadStudio = !_environmentReady;
                _environmentReady = true;
                _btnLocateStudio.Enabled = false;
                _pendingPanel.Visible = false;
                _pageTabsPanel.Visible = true;
                SetActivePage("welcome");
                if (loadStudio) await ReloadStudioAsync();
            }
            catch (Exception ex)
            {
                _pageTabsPanel.Visible = false;
                _welcomePanel.Visible = false;
                _modsPanel.Visible = false;
                _fontsPanel.Visible = false;
                SetPresetPageVisibility(false);
                _pendingPanel.Visible = true;
                _pendingPanel.BringToFront();
                _lblPendingTitle.Text = "Falha ao verificar requisitos";
                _lstPendingRequirements.Items.Clear();
                _lstPendingRequirements.Items.Add("Não foi possível verificar os requisitos: " + ex.Message);
                _btnInstallRequirements.Enabled = false;
                _btnLocateStudio.Enabled = true;
                _btnOpenStudioPending.Enabled = StudioLocator.Find() != null;
                _btnRecheckRequirements.Enabled = true;
                _lblPendingStatus.Text = "Verifique novamente depois de corrigir o problema.";
                DoLayout();
            }
        }

        private static async Task DownloadInstallerAsync(string url, string destination)
        {
            string directory = Path.GetDirectoryName(destination);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072;
            using (System.Net.WebClient client = new System.Net.WebClient())
            {
                await client.DownloadFileTaskAsync(new Uri(url), destination);
            }
            if (!File.Exists(destination) || new FileInfo(destination).Length < 1024)
                throw new InvalidOperationException("O instalador baixado está vazio ou incompleto: " + Path.GetFileName(destination));
            byte[] signature = new byte[2];
            using (FileStream stream = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read))
                if (stream.Read(signature, 0, signature.Length) != signature.Length || signature[0] != 0x4D || signature[1] != 0x5A)
                    throw new InvalidOperationException("O download não parece ser um executável válido: " + Path.GetFileName(destination));
        }

        private static async Task<int> RunElevatedInstallerAsync(string path, string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(path, arguments);
            info.UseShellExecute = true;
            info.Verb = "runas";
            info.WorkingDirectory = Path.GetDirectoryName(path);
            using (Process process = Process.Start(info))
            {
                if (process == null) throw new InvalidOperationException("O Windows não iniciou o instalador.");
                await Task.Run(() => process.WaitForExit());
                return process.ExitCode;
            }
        }

        private async Task InstallMissingRequirementsAsync()
        {
            if (_installingRequirements) return;
            List<string> missing = GetMissingRequirements();
            if (missing.Count == 0) { await CheckStartupRequirementsAsync(); return; }
            if (missing.Exists(x => x.StartsWith("Windows ", StringComparison.Ordinal)) ||
                missing.Exists(x => x.StartsWith("Arquivos internos", StringComparison.Ordinal)))
            {
                Info("Há um requisito que não pode ser instalado automaticamente. Consulte a lista de pendências.");
                return;
            }

            _installingRequirements = true;
            _btnInstallRequirements.Enabled = false;
            _btnLocateStudio.Enabled = false;
            _btnOpenStudioPending.Enabled = false;
            _btnRecheckRequirements.Enabled = false;
            _pendingProgress.Visible = true;
            string temp = Path.Combine(Path.GetTempPath(), "NiceStudio-Installers");
            try
            {
                if (GetDotNetFrameworkRelease() < 528040)
                {
                    _lblPendingStatus.Text = "Baixando o instalador oficial do Microsoft .NET Framework 4.8...";
                    DoLayout();
                    string dotnetInstaller = Path.Combine(temp, "ndp48-web.exe");
                    await DownloadInstallerAsync("https://go.microsoft.com/fwlink/?LinkId=2085155", dotnetInstaller);
                    _lblPendingStatus.Text = "Iniciando a instalação do .NET Framework 4.8. O Windows poderá solicitar autorização.";
                    DoLayout();
                    int code = await RunElevatedInstallerAsync(dotnetInstaller, "/passive /norestart");
                    if (code == 3010 || code == 1641)
                    {
                        _lblPendingStatus.Text = "O .NET Framework foi instalado, mas o Windows solicitou reinicialização. Reinicie o computador e abra o NiceStudio novamente.";
                        return;
                    }
                    if (GetDotNetFrameworkRelease() < 528040)
                        throw new InvalidOperationException("O instalador do .NET Framework terminou com o código " + code + ", mas a versão 4.8 ainda não foi detectada.");
                }

                if (StudioLocator.Find() == null)
                {
                    _lblPendingStatus.Text = "Baixando o instalador oficial do Roblox Studio...";
                    DoLayout();
                    string robloxInstaller = Path.Combine(temp, "RobloxStudioInstaller.exe");
                    await DownloadInstallerAsync("https://setup.rbxcdn.com/RobloxStudioInstaller.exe", robloxInstaller);
                    _lblPendingStatus.Text = "Abrindo o instalador do Roblox Studio. Conclua as etapas exibidas pelo instalador.";
                    DoLayout();
                    ProcessStartInfo info = new ProcessStartInfo(robloxInstaller);
                    info.UseShellExecute = true;
                    info.WorkingDirectory = temp;
                    using (Process process = Process.Start(info))
                    {
                        if (process != null) await Task.Run(() => process.WaitForExit());
                    }
                    await Task.Delay(1500);
                    if (StudioLocator.Find() == null)
                    {
                        _lblPendingStatus.Text = "O instalador foi aberto. Conclua a instalação do Roblox Studio e clique em Verificar novamente.";
                        return;
                    }
                }

                _lblPendingStatus.Text = "Instalações concluídas. Verificando novamente os requisitos e preparando o Roblox Studio...";
                DoLayout();
                await CheckStartupRequirementsAsync();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                _lblPendingStatus.Text = ex.NativeErrorCode == 1223
                    ? "A solicitação de autorização foi cancelada. Clique em instalar novamente quando estiver pronto."
                    : "O Windows não conseguiu iniciar o instalador: " + ex.Message;
            }
            catch (Exception ex)
            {
                _lblPendingStatus.Text = "Não foi possível concluir a instalação automática: " + ex.Message;
            }
            finally
            {
                _installingRequirements = false;
                _pendingProgress.Visible = false;
                _btnRecheckRequirements.Enabled = true;
                if (!_environmentReady && _pendingPanel.Visible)
                {
                    _btnLocateStudio.Enabled = true;
                    _btnOpenStudioPending.Enabled = StudioLocator.Find() != null;
                    List<string> remaining = GetMissingRequirements();
                    bool blocked = remaining.Exists(x => x.StartsWith("Windows ", StringComparison.Ordinal)) || remaining.Exists(x => x.StartsWith("Arquivos internos", StringComparison.Ordinal));
                    _btnInstallRequirements.Enabled = remaining.Count > 0 && !blocked;
                    _btnInstallRequirements.Text = _btnInstallRequirements.Enabled ? "Instalar elementos automaticamente" : "Requisitos não instaláveis automaticamente";
                }
                DoLayout();
            }
        }

        private void ShowEnvironmentReport()
        {
            List<string> lines = new List<string>();
            int warnings = 0;
            string[] compilerCandidates = new string[]
            {
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files (x86)\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Program Files\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
                @"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
            };
            string compiler = null;
            foreach (string candidate in compilerCandidates)
                if (File.Exists(candidate)) { compiler = candidate; break; }

            if (compiler != null)
                lines.Add("[OK] Compilador C# encontrado: " + compiler);
            else
                lines.Add("[INFO] Compilador C# não encontrado. Opcional: só é necessário para recompilar o projeto.");

            int release = 0;
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                    if (key != null && key.GetValue("Release") != null)
                        release = Convert.ToInt32(key.GetValue("Release"), CultureInfo.InvariantCulture);
            }
            catch { }
            if (Environment.Is64BitOperatingSystem)
                lines.Add("[OK] Windows de 64 bits.");
            else
            {
                warnings++;
                lines.Add("[ERRO] O NiceStudio e o Roblox Studio precisam de Windows de 64 bits.");
            }
            if (release >= 528040)
                lines.Add("[OK] .NET Framework 4.8 ou superior está instalado.");
            else
            {
                warnings++;
                lines.Add("[AVISO] .NET Framework 4.8 não foi confirmado. O aplicativo pode não iniciar corretamente.");
            }

            StudioInfo found = StudioLocator.Find();
            if (found != null)
                lines.Add("[OK] Roblox Studio encontrado: " + found.ShortVersion + Environment.NewLine + "     " + found.ExePath);
            else
            {
                warnings++;
                lines.Add("[ERRO] Roblox Studio não encontrado. Instale/abra o Roblox Studio pelo site oficial e tente novamente.");
            }

            if (StudioLocator.IsRunning())
                lines.Add("[INFO] Roblox Studio está aberto. Feche-o antes de aplicar ou restaurar temas.");
            else if (found != null)
                lines.Add("[OK] Roblox Studio está fechado e pronto para receber alterações.");

            using (System.IO.Stream zstd = typeof(MainForm).Assembly.GetManifestResourceStream(ZstdNative.ResourceName))
            {
                if (zstd != null) lines.Add("[OK] Biblioteca nativa de compactação (libzstd) incorporada ao NiceStudio.");
                else { warnings++; lines.Add("[ERRO] Biblioteca libzstd não encontrada dentro do aplicativo."); }
            }
            using (System.IO.Stream dark = typeof(MainForm).Assembly.GetManifestResourceStream(QrcExtractor.ResourceDark))
            using (System.IO.Stream light = typeof(MainForm).Assembly.GetManifestResourceStream(QrcExtractor.ResourceLight))
            {
                if (dark != null && light != null) lines.Add("[OK] Temas originais de reserva (escuro/claro) incorporados.");
                else { warnings++; lines.Add("[AVISO] Um ou mais temas de reserva não foram encontrados."); }
            }

            lines.Insert(0, "VERIFICAÇÃO DO AMBIENTE DO NICESTUDIO");
            lines.Add("");
            lines.Add(compiler == null
                ? "O Visual Studio/compilador não é obrigatório para abrir o executável pronto."
                : "Visual Studio Build Tools está disponível para compilar o projeto.");
            lines.Add(warnings == 0 ? "Resultado: todos os requisitos foram encontrados." : "Resultado: " + warnings + " item(ns) precisam de atenção.");
            MessageBox.Show(this, string.Join(Environment.NewLine, lines.ToArray()), "NiceStudio - Verificar ambiente",
                MessageBoxButtons.OK, warnings == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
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
                    // A página de cores agora edita o editor de scripts (Presets do Foundation).
                    _tokensDark = BuildScriptTokens(_stock != null ? _stock.Dark : null);
                    _tokensLight = BuildScriptTokens(_stock != null ? _stock.Light : null);
                    _layoutTokensDark = ThemeEngine.Enumerate(_stock != null ? _stock.Dark : null);
                    _layoutTokensLight = ThemeEngine.Enumerate(_stock != null ? _stock.Light : null);
                    _byPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _tokensDark) _byPathDark[t.Path] = t;
                    _byPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _tokensLight) _byPathLight[t.Path] = t;
                    _layoutByPathDark = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _layoutTokensDark) _layoutByPathDark[t.Path] = t;
                    _layoutByPathLight = new Dictionary<string, TokenInfo>(StringComparer.Ordinal);
                    foreach (TokenInfo t in _layoutTokensLight) _layoutByPathLight[t.Path] = t;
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
            _layoutMini.SetColors(CurFinal);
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
            _btnExportVinegar.Enabled = !_busy && _builtDark != null && _builtLight != null;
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
            _layoutMini.SetColors(CurFinal);
            _profile.Save();
        }

        private void UpdateBaseButtons()
        {
            _btnBaseDark.Kind = _base == ThemeEngine.BaseDark ? ButtonKind.Primary : ButtonKind.Secondary;
            _btnBaseLight.Kind = _base == ThemeEngine.BaseLight ? ButtonKind.Primary : ButtonKind.Secondary;
            _btnBaseDark.Invalidate(); _btnBaseLight.Invalidate();
        }

        private static List<TokenInfo> BuildScriptTokens(JNode stock)
        {
            List<TokenInfo> list = new List<TokenInfo>();
            if (stock == null) return list;
            for (int i = 0; i < ScriptThemes.Tokens.Length; i++)
            {
                string token = ScriptThemes.Tokens[i];
                string path = ScriptThemes.TokenPrefix + token;
                JNode node = ThemePath.Resolve(stock, path);
                if (node == null || node.Kind != JKind.String || !ColorUtil.IsEditableHex(node.Str)) continue;
                ScriptColorInfo info = ScriptThemes.GetInfo(token);
                TokenInfo t = new TokenInfo();
                t.Path = path;
                t.StockHex = node.Str;
                t.HasAlpha = node.Str.Length == 9;
                t.Label = info != null ? info.Label : token;
                t.Group = info != null ? info.Group : "Editor";
                t.TokenName = token;
                t.StateName = "";
                t.IsCurated = true;
                t.DocOrder = i;
                string aliases = info != null && info.Aliases != null ? string.Join(" ", info.Aliases) : "";
                t.SearchText = (t.Label + " " + token + " " + t.Group + " " + aliases + " " + path).ToLowerInvariant();
                list.Add(t);
            }
            return list;
        }

        private void RefreshPresets()
        {
            _updatingUi = true;
            _lstPresets.BeginUpdate();
            _lstPresets.Items.Clear();
            string curId = _profile.Dark != null ? _profile.Dark.ScriptScheme : ScriptThemes.DefaultSchemeId;
            string query = _txtScriptPresetSearch != null ? (_txtScriptPresetSearch.Text ?? "").Trim() : "";
            int selected = -1;
            for (int i = 0; i < ScriptThemes.All.Length; i++)
            {
                ScriptScheme scheme = ScriptThemes.All[i];
                string searchable = (scheme.Name ?? "") + " " + (scheme.Id ?? "") + " " + (scheme.Desc ?? "");
                if (query.Length > 0 && searchable.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;
                int itemIndex = _lstPresets.Items.Add(scheme);
                if (string.Equals(scheme.Id, curId, StringComparison.OrdinalIgnoreCase)) selected = itemIndex;
            }
            if (selected >= 0) _lstPresets.SelectedIndex = selected;
            _lstPresets.EndUpdate();
            _lstPresets.Invalidate();
            _updatingUi = false;
        }

        private void RefreshLayoutPresets()
        {
            if (_layoutPresetList == null) return;
            _updatingUi = true;
            _layoutPresetList.BeginUpdate();
            _layoutPresetList.Items.Clear();

            bool forLight = _base == ThemeEngine.BaseLight;
            ThemeSettings settings = forLight ? _profile.Light : _profile.Dark;
            string query = _txtPresetSearch != null ? (_txtPresetSearch.Text ?? "").Trim() : "";
            int selected = -1;
            int matches = 0;

            for (int i = 0; i < Presets.All.Length; i++)
            {
                PalettePreset preset = Presets.All[i];
                string searchable = (preset.Name ?? "") + " " + (preset.Id ?? "") + " " + (preset.Desc ?? "");
                if (query.Length > 0 && searchable.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0)
                    continue;

                int itemIndex = _layoutPresetList.Items.Add(preset);
                matches++;
                if (preset.ForLight == forLight && settings != null &&
                    string.Equals(preset.Id, settings.Preset, StringComparison.OrdinalIgnoreCase))
                    selected = itemIndex;
            }

            if (selected >= 0) _layoutPresetList.SelectedIndex = selected;
            _lblLayoutPresetsCaption.Text = matches == 0
                ? "NENHUM PRESET ENCONTRADO"
                : "PRESETS DE INTERFACE · " + matches;
            _layoutPresetList.EndUpdate();
            _layoutPresetList.Invalidate();
            _updatingUi = false;
        }

        private void LayoutPreset_Selected(object sender, EventArgs e)
        {
            if (_updatingUi || _activePage != "layout") return;
            PalettePreset preset = _layoutPresetList.SelectedItem as PalettePreset;
            if (preset == null) return;

            string targetBase = preset.ForLight ? ThemeEngine.BaseLight : ThemeEngine.BaseDark;
            ThemeSettings settings = preset.ForLight ? _profile.Light : _profile.Dark;
            if (settings == null) return;
            if (string.Equals(settings.Preset, preset.Id, StringComparison.OrdinalIgnoreCase) && _base == targetBase)
            {
                UpdateLayoutPresetInfo();
                return;
            }

            settings.Preset = preset.Id;
            settings.Accent = null;
            _base = targetBase;
            _profile.LastBase = targetBase;
            _category = AllCategories;
            RebuildThemes();
            UpdateBaseButtons();
            RefreshPresets();
            UpdateAccentUi();
            UpdateLayoutPresetInfo();
            _layoutMini.SetColors(CurFinal);
            _profile.Save();
            SetBottomText("Preset \"" + preset.Name + "\" selecionado. Clique em Aplicar tema para gravar as cores no Roblox Studio.");
        }

        private void UpdateLayoutPresetInfo()
        {
            if (_layoutPresetList == null) return;
            PalettePreset preset = _layoutPresetList.SelectedItem as PalettePreset;
            if (preset == null) preset = Presets.Find(CurSettings.Preset, _base == ThemeEngine.BaseLight);
            if (preset == null) return;

            _lblEditorTitle.Text = preset.Name;
            _lblEditorPath.Text = (preset.ForLight ? "Tema claro" : "Tema escuro") + " · " + preset.Desc;
            _lblPreviewCaption.Text = "VISUALIZAÇÃO DO TEMA NO ROBLOX STUDIO";
            _lblPreviewNote.Text = "O preset selecionado transforma a paleta completa da interface. A prévia acompanha a seleção; clique em Aplicar tema para gravar o tema no Roblox Studio.";
            _layoutMini.SetColors(preset.ForLight ? _finalLight : _finalDark);
        }

        private void Scheme_Selected(object sender, EventArgs e)
        {
            if (_updatingUi) return;
            ScriptScheme sc = _lstPresets.SelectedItem as ScriptScheme;
            if (sc == null) return;
            ThemeSettings s = CurSettings;
            if (string.Equals(s.ScriptScheme, sc.Id, StringComparison.OrdinalIgnoreCase) && s.ScriptOverrides.Count == 0) return;
            s.ScriptScheme = sc.Id;
            s.ScriptOverrides.Clear();
            _profile.SyncScriptColors(s);
            RebuildThemes();
            RefreshColorList(true);
            UpdateEditor();
            _mini.SetColors(CurFinal);
            _layoutMini.SetColors(CurFinal);
            UpdateCounts();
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
            _layoutMini.SetColors(CurFinal);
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
            _lblEditorTitle.Text = t.Label;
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

            // Cores do editor de scripts não têm "estados irmãos": os chips ficam sempre vazios.
            _updatingUi = false;
            _chips.SetChips(null);
            DoLayout();
        }

        private void SetOverride(TokenInfo t, string hex)
        {
            if (t == null) return;
            ThemeSettings s = CurSettings;
            string norm = hex == null ? null : ThemeEngine.NormalizeOverrideHex(t.StockHex, hex);
            if (hex != null && norm == null) return;
            if (norm != null && string.Equals(norm, t.StockHex, StringComparison.OrdinalIgnoreCase)) norm = null;
            if (_activePage == "layout")
            {
                if (norm == null) s.Overrides.Remove(t.Path);
                else s.Overrides[t.Path] = norm;
            }
            else
            {
                string token = ScriptThemes.TokenFromPath(t.Path);
                if (token == null) return;
                if (norm == null) s.ScriptOverrides.Remove(token);
                else s.ScriptOverrides[token] = norm;
                _profile.SyncScriptColors(s);
            }
            RebuildThemes();
            UpdateRowFor(t);
            UpdateEditor();
            _mini.SetColors(CurFinal);
            _layoutMini.SetColors(CurFinal);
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
            foreach (string grp in ScriptThemes.Groups)
            {
                if (grp == ScriptThemes.GroupAll) continue;
                groups.Add(grp);
            }
            AddMenuChoice(menu, AllCategories);
            menu.Items.Add(new ToolStripSeparator());
            foreach (string grp in groups) AddMenuChoice(menu, grp);
            menu.Closed += delegate { BeginInvoke((Action)(() => menu.Dispose())); };
            menu.Show(_btnCategory, new Point(0, _btnCategory.Height + Ui.S(2)));
        }

        private void AddMenuChoice(ContextMenuStrip menu, string text)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(Localization.Translate(text));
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
            if (_busy || !_shownOnce || !_environmentReady) return;
            // Mantém o monitor de fundo ativo (mods + limite de CPU de 20% do Studio).
            try { ModRuntime.EnsureWatcherRunning(); } catch { }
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

        // ------------------------------------------------------------------ aba Fontes

        private string SelectedFontFamily()
        {
            FontFamilyItem it = _lstFonts.SelectedItem as FontFamilyItem;
            return it != null ? it.Family : null;
        }

        private void RefreshFontsList()
        {
            string keep = SelectedFontFamily() ?? _profile.FontFamily ?? "Times New Roman";
            if (_fontFamilies == null || _fontFamilies.Count == 0) _fontFamilies = FontManager.InstalledFamilies();
            string q = (_txtFontSearch.Text ?? "").Trim().ToLowerInvariant();
            _updatingFonts = true;
            _lstFonts.BeginUpdate();
            _lstFonts.Items.Clear();
            int sel = -1, first = -1;
            for (int i = 0; i < _fontFamilies.Count; i++)
            {
                string fam = _fontFamilies[i];
                if (q.Length > 0 && fam.ToLowerInvariant().IndexOf(q, StringComparison.Ordinal) < 0) continue;
                if (first < 0) first = _lstFonts.Items.Count;
                _lstFonts.Items.Add(new FontFamilyItem { Family = fam });
                if (string.Equals(fam, keep, StringComparison.OrdinalIgnoreCase)) sel = _lstFonts.Items.Count - 1;
            }
            if (sel < 0) sel = first;
            if (sel >= 0) _lstFonts.SelectedIndex = sel;
            _lstFonts.EndUpdate();
            _updatingFonts = false;
            UpdateFontPreview();
        }

        private void UpdateFontStyleButtons()
        {
            string st = FontStyles.IsValid(_profile.FontStyle) ? _profile.FontStyle : FontStyles.Regular;
            SetStyleButton(_btnFontStyleRegular, FontStyles.Regular, st);
            SetStyleButton(_btnFontStyleBold, FontStyles.Bold, st);
            SetStyleButton(_btnFontStyleItalic, FontStyles.Italic, st);
            SetStyleButton(_btnFontStyleBoldItalic, FontStyles.BoldItalic, st);
        }

        private static void SetStyleButton(FlatButton b, string style, string current)
        {
            if (b == null) return;
            b.Kind = style == current ? ButtonKind.Primary : ButtonKind.Secondary;
            b.Invalidate();
        }

        private void SetFontStyle(string style)
        {
            if (!FontStyles.IsValid(style)) return;
            _profile.FontStyle = style;
            _profile.Save();
            UpdateFontStyleButtons();
            UpdateFontPreview();
        }

        private void UpdateFontPreview()
        {
            string fam = SelectedFontFamily() ?? _profile.FontFamily ?? "Times New Roman";
            string st = FontStyles.IsValid(_profile.FontStyle) ? _profile.FontStyle : FontStyles.Regular;
            _fontPreview.SetFont(fam, st);
            _lblFontsStatus.Text = "Fonte: " + fam + " - " + st + Environment.NewLine + "Para aplicar, clique em Aplicar fonte ao Studio.";
            string applied = FontManager.DescribeApplied(_studio);
            _lblFontsApplied.Text = string.IsNullOrEmpty(applied)
                ? "Nenhuma fonte personalizada aplicada por este NiceStudio nesta versão do Studio."
                : applied + " — use \"Restaurar fontes originais\" para voltar ao padrão.";
        }

        private async Task DoApplyFontAsync()
        {
            if (_busy) return;
            StudioInfo latest = _studio;
            if (latest == null)
            {
                latest = StudioLocator.Find();
                _studio = latest;
            }
            if (latest == null)
            {
                Warn("Roblox Studio não foi encontrado em %LOCALAPPDATA%\\Roblox\\Versions.");
                return;
            }
            if (StudioLocator.IsRunning())
            {
                Info("O Roblox Studio está aberto.\n\nFeche o Studio (salvando seus projetos) e clique em \"Aplicar fonte ao Studio\" novamente.");
                return;
            }
            string family = SelectedFontFamily() ?? _profile.FontFamily ?? "Times New Roman";
            string style = FontStyles.IsValid(_profile.FontStyle) ? _profile.FontStyle : FontStyles.Regular;
            bool isDefault = FontManager.IsDefaultFamily(family);
            string preview = isDefault ? null : FontManager.ResolveFontFile(family, style);
            if (!isDefault && preview == null)
            {
                DialogResult installChoice = MessageBox.Show(this,
                    "A fonte selecionada não está presente no seu sistema operacional.\n\nInstale a fonte no seu sistema operacional e selecione-a para que o NiceStudio a utilize.",
                    "NiceStudio — Fonte não encontrada", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                if (installChoice != DialogResult.OK) return;
                using (OpenFileDialog fontDialog = new OpenFileDialog())
                {
                    fontDialog.Title = "Selecione o arquivo da fonte " + family;
                    fontDialog.Filter = "Arquivos de fonte (*.ttf;*.otf;*.ttc)|*.ttf;*.otf;*.ttc|Todos os arquivos (*.*)|*.*";
                    if (fontDialog.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        string installed = FontManager.InstallForCurrentUser(fontDialog.FileName);
                        FontManager.RefreshInstalledFamilies();
                        _fontFamilies = FontManager.InstalledFamilies();
                        _profile.FontFamily = family; _profile.Save();
                        Info("Fonte instalada para o usuário em: " + installed + "\n\nSelecione novamente a família e aplique a fonte.");
                        RefreshFontsList();
                    }
                    catch (Exception installError) { Warn("Não foi possível instalar a fonte: " + installError.Message); }
                }
                return;
            }
            DialogResult confirm;
            if (isDefault)
            {
                confirm = MessageBox.Show(this,
                    "Aplicar a fonte padrão do Roblox Studio?\n\n" +
                    "• Os arquivos originais de fonte (Builder/Fira) serão restaurados para o padrão do Roblox Studio.\n" +
                    "• As preferências de fonte (QFont) voltam para Fira Mono, como no Studio original.\n" +
                    "• Outras configurações do GlobalSettings_13.xml são preservadas.\n\nContinuar?",
                    "NiceStudio — Fontes", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            }
            else
            {
                confirm = MessageBox.Show(this,
                    "Aplicar a fonte \"" + family + "\" (" + style + ") ao Roblox Studio?\n\n" +
                    "• As fontes Builder/Fira do Studio (interface e editor de scripts) serão substituídas por essa fonte.\n" +
                    "• As preferências de fonte (QFont) do GlobalSettings_13.xml também serão atualizadas.\n" +
                    "• Os arquivos originais ficam guardados em %LOCALAPPDATA%\\StudioChroma\\fonts-backup e podem ser restaurados.\n\n" +
                    "Arquivo usado: " + Path.GetFileName(preview) + "\n\nContinuar?",
                    "NiceStudio — Fontes", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            }
            if (confirm != DialogResult.Yes) return;

            _profile.FontFamily = family;
            _profile.FontStyle = style;
            _profile.Save();
            FontApplyResult res = await RunBusy("Aplicando fonte ao Roblox Studio…", delegate
            {
                return FontManager.Apply(latest, family, style, _profile.FontScalePercent);
            });
            UpdateFontPreview();
            if (!res.Ok)
            {
                Warn(res.Message);
                return;
            }
            DialogResult dr = MessageBox.Show(this, res.Message + "\n\nDeseja abrir o Roblox Studio agora?",
                "NiceStudio — Fontes", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (dr == DialogResult.Yes)
            {
                try { Patcher.LaunchStudio(latest); }
                catch (Exception ex) { Warn("A fonte foi aplicada, mas não foi possível abrir o Studio: " + ex.Message); }
            }
        }

        private async Task DoRestoreFontsAsync()
        {
            if (_busy) return;
            StudioInfo latest = _studio ?? StudioLocator.Find();
            if (latest == null)
            {
                Warn("Roblox Studio não foi encontrado em %LOCALAPPDATA%\\Roblox\\Versions.");
                return;
            }
            if (StudioLocator.IsRunning())
            {
                Info("O Roblox Studio está aberto.\n\nFeche o Studio e clique em \"Restaurar fontes originais\" novamente.");
                return;
            }
            DialogResult confirm = MessageBox.Show(this,
                "Restaurar a fonte padrão do Roblox Studio?\n\nOs arquivos de fonte originais (Builder/Fira) e as preferências QFont voltam ao padrão do Roblox Studio (Fira Mono), mesmo depois de uma atualização do Studio. As demais configurações do GlobalSettings_13.xml e suas preferências na aba Fontes são mantidas.",
                "NiceStudio — Fontes", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;
            FontApplyResult res = await RunBusy("Restaurando fontes originais do Roblox Studio…", delegate
            {
                return FontManager.Restore(latest);
            });
            UpdateFontPreview();
            if (res.Ok) Info(res.Message); else Warn(res.Message);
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
                    return Patcher.Apply(latest, darkJson, lightJson, _profile.Dark, _profile.Light);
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

        private async Task DoRestoreActiveScopeAsync()
        {
            if (_busy) return;
            bool scriptOnly = _activePage == "presets";
            if (!scriptOnly && _activePage != "layout") return;

            if (StudioLocator.IsRunning())
            {
                Info("O Roblox Studio está aberto.\n\nFeche o Studio antes de restaurar as cores.");
                return;
            }

            string scopeName = scriptOnly ? "cores do editor de scripts" : "layout do Roblox Studio";
            string preserveName = scriptOnly ? "as cores do Layout" : "o tema do Script";
            string question = scriptOnly
                ? "Restaurar somente o padrão original das cores do Script?\n\n" +
                  "O esquema e as personalizações do editor de scripts serão redefinidos. " + preserveName +
                  " e todas as demais configurações de Layout serão preservadas.\n\n" +
                  "O Roblox Studio não será restaurado completamente."
                : "Restaurar somente o padrão original do Layout?\n\n" +
                  "O preset, o destaque e as personalizações visuais do Layout serão redefinidos. " + preserveName +
                  " e todas as demais configurações de Script serão preservadas.\n\n" +
                  "O Roblox Studio não será restaurado completamente.";
            DialogResult confirm = MessageBox.Show(this, question, "NiceStudio — Restaurar " + (scriptOnly ? "Script" : "Layout"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            ThemeSettings previousDark = null;
            ThemeSettings previousLight = null;
            StudioInfo latest = null;
            bool applyAttempted = false;
            try
            {
                SetBusyUi(true, "Verificando a versão do Roblox Studio…");
                StudioInfo previousStudio = _studio;
                latest = await Task.Run(() => StudioLocator.Find());
                if (latest == null)
                {
                    Info("Roblox Studio não foi encontrado em %LOCALAPPDATA%\\Roblox\\Versions.");
                    return;
                }

                if (previousStudio == null ||
                    !string.Equals(previousStudio.ExePath, latest.ExePath, StringComparison.OrdinalIgnoreCase) ||
                    _stock == null)
                {
                    await ReloadStudioAsync();
                }
                _studio = latest;
                if (!Ready)
                {
                    Warn("Não foi possível carregar os modelos de tema do Studio. Nenhuma configuração foi alterada.");
                    return;
                }

                // Guarda o tema combinado atual para que seja possível reverter caso a aplicação falhe.
                RebuildThemes();
                previousDark = _profile.Dark.Clone();
                previousLight = _profile.Light.Clone();
                string previousDarkJson = _builtDark.ToJson();
                string previousLightJson = _builtLight.ToJson();

                if (scriptOnly)
                {
                    // Cores do Script são compartilhadas entre Dark e Light.
                    // Nenhuma propriedade de Layout (Preset, Accent ou Overrides) é tocada.
                    _profile.Dark.ScriptScheme = ScriptThemes.DefaultSchemeId;
                    _profile.Dark.ScriptOverrides.Clear();
                    _profile.SyncScriptColors(_profile.Dark);
                }
                else
                {
                    // Restaura somente a paleta visual do Layout em cada base.
                    // ScriptScheme e ScriptOverrides permanecem exatamente como estavam.
                    _profile.Dark.Preset = Presets.DefaultIdFor(false);
                    _profile.Dark.Accent = null;
                    _profile.Dark.Overrides.Clear();

                    _profile.Light.Preset = Presets.DefaultIdFor(true);
                    _profile.Light.Accent = null;
                    _profile.Light.Overrides.Clear();
                }

                RebuildThemes();
                string darkJson = _builtDark.ToJson();
                string lightJson = _builtLight.ToJson();
                applyAttempted = true;
                ApplyOutcome outcome = await RunBusy(
                    scriptOnly ? "Restaurando somente as cores do Script…" : "Restaurando somente o Layout…",
                    delegate { return Patcher.Apply(latest, darkJson, lightJson, _profile.Dark, _profile.Light); });

                if (!outcome.Ok)
                {
                    // Restaura o perfil e tenta reaplicar o tema anterior para evitar alterações parciais.
                    _profile.Dark = previousDark;
                    _profile.Light = previousLight;
                    RebuildThemes();
                    ApplyOutcome rollback = await RunBusy("Reaplicando as configurações anteriores…", delegate
                    {
                        return Patcher.Apply(latest, previousDarkJson, previousLightJson, previousDark, previousLight);
                    });
                    _profile.Save();
                    SetActivePage(_activePage);
                    string failure = "Não foi possível restaurar " + scopeName + ":\n\n" + outcome.Message;
                    if (rollback.Ok)
                        failure += "\n\nAs configurações anteriores foram reaplicadas e preservadas.";
                    else
                        failure += "\n\nA tentativa de reaplicar o tema anterior também falhou: " + rollback.Message;
                    Warn(failure);
                    return;
                }

                _profile.Save();
                SetActivePage(_activePage);
                string success = scriptOnly
                    ? "As cores do editor de scripts voltaram ao padrão original do Roblox. O Layout foi preservado."
                    : "O Layout do Roblox Studio voltou ao padrão original. O tema e as cores do Script foram preservados.";
                if (!string.IsNullOrWhiteSpace(outcome.Message)) success += "\n\n" + outcome.Message;
                if (!string.IsNullOrWhiteSpace(outcome.Notes)) success += "\n\n" + outcome.Notes.Trim();
                Info(success);
            }
            catch (Exception ex)
            {
                if (previousDark != null && previousLight != null)
                {
                    _profile.Dark = previousDark;
                    _profile.Light = previousLight;
                    RebuildThemes();
                    _profile.Save();
                    if (applyAttempted && latest != null)
                    {
                        try
                        {
                            string oldDarkJson = _builtDark.ToJson();
                            string oldLightJson = _builtLight.ToJson();
                            ApplyOutcome rollback = await RunBusy("Restaurando o tema anterior…", delegate
                            {
                                return Patcher.Apply(latest, oldDarkJson, oldLightJson, previousDark, previousLight);
                            });
                            if (!rollback.Ok)
                                Warn("Ocorreu um erro ao restaurar: " + ex.Message + "\n\nTambém não foi possível confirmar a reaplicação do tema anterior: " + rollback.Message);
                            else
                                Warn("Ocorreu um erro ao restaurar: " + ex.Message + "\n\nAs configurações anteriores foram reaplicadas.");
                        }
                        catch (Exception rollbackError)
                        {
                            Warn("Ocorreu um erro ao restaurar: " + ex.Message + "\n\nFalha ao reaplicar o tema anterior: " + rollbackError.Message);
                        }
                    }
                    else
                    {
                        Warn("Erro inesperado ao restaurar " + scopeName + ": " + ex.Message);
                    }
                    SetActivePage(_activePage);
                }
                else
                {
                    Warn("Erro inesperado ao restaurar " + scopeName + ": " + ex.Message);
                }
            }
            finally
            {
                SetBusyUi(false, null);
                RefreshStatusFromDisk();
            }
        }

        // ------------------------------------------------------------------ export Linux / Vinegar package

        private static void WriteZipText(System.IO.Compression.ZipArchive archive, string name, string content)
        {
            System.IO.Compression.ZipArchiveEntry entry = archive.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using (Stream stream = entry.Open())
            using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                writer.Write(content ?? "");
        }

        private void ExportVinegarPackageDialog()
        {
            try
            {
                if (_builtDark == null || _builtLight == null)
                {
                    Warn("Os modelos de tema escuro e claro ainda não estão disponíveis. Verifique a instalação do Roblox Studio e tente novamente.");
                    return;
                }

                using (SaveFileDialog sf = new SaveFileDialog())
                {
                    sf.Title = "Exportar pacote de temas NiceStudio para Linux / Vinegar";
                    sf.Filter = "Pacote de temas NiceStudio (*.zip)|*.zip";
                    sf.FileName = "NiceStudio-Themes-" + DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture) + ".zip";
                    if (sf.ShowDialog(this) != DialogResult.OK) return;

                    JNode metadata = JNode.NewObject();
                    metadata.Set("Format", JNode.String("NiceStudioVinegarPackage/1"));
                    metadata.Set("CreatedUtc", JNode.String(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)));
                    metadata.Set("DarkPreset", JNode.String(_profile.Dark.Preset ?? ""));
                    metadata.Set("LightPreset", JNode.String(_profile.Light.Preset ?? ""));
                    metadata.Set("DarkAccent", string.IsNullOrEmpty(_profile.Dark.Accent) ? JNode.Null() : JNode.String(_profile.Dark.Accent));
                    metadata.Set("LightAccent", string.IsNullOrEmpty(_profile.Light.Accent) ? JNode.Null() : JNode.String(_profile.Light.Accent));
                    metadata.Set("ScriptScheme", JNode.String(_profile.Dark.ScriptScheme ?? ScriptThemes.DefaultSchemeId));
                    JNode scriptOv = JNode.NewObject();
                    if (_profile.Dark.ScriptOverrides != null)
                        foreach (KeyValuePair<string, string> kv in _profile.Dark.ScriptOverrides) scriptOv.Set(kv.Key, JNode.String(kv.Value));
                    metadata.Set("ScriptOverrides", scriptOv);
                    metadata.Set("FontFamily", JNode.String(_profile.FontFamily ?? ""));
                    metadata.Set("FontStyle", JNode.String(_profile.FontStyle ?? FontStyles.Regular));

                    using (FileStream fs = new FileStream(sf.FileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                    using (System.IO.Compression.ZipArchive archive = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
                    {
                        WriteZipText(archive, "metadata.json", metadata.ToJson());
                        WriteZipText(archive, "FoundationDarkTheme.json", _builtDark.ToJson());
                        WriteZipText(archive, "FoundationLightTheme.json", _builtLight.ToJson());
                        WriteZipText(archive, "LEIA-ME.txt",
                            "NiceStudio — pacote de temas para Linux / Vinegar\r\n\r\n" +
                            "Este ZIP contém somente os temas Foundation escuro/claro, metadados e cores do editor de scripts.\r\n" +
                            "Ele não é o aplicativo Linux. Baixe e extraia o pacote NiceStudio-Linux-x86_64 da página Releases do repositório oficial:\r\n" +
                            "https://github.com/LuizinFT/NiceStudio/releases\r\n\r\n" +
                            "No Linux, execute ./NiceStudio e selecione este pacote ZIP na aba Tema e cores dos scripts.\r\n" +
                            "O aplicativo Linux é compilado em Rust e não requer Python nem Tkinter.\r\n" +
                            "Feche o Roblox Studio antes de aplicar ou restaurar os temas. O NiceStudio verifica versão, marcadores e hashes do executável e mantém backups para restauração.\r\n\r\n" +
                            "A integração modifica somente os temas Foundation e as cores de script. Não altera módulos internos .rbxm nem desativa verificações de integridade.\r\n");
                    }

                    SetBottomText("Pacote de temas Linux / Vinegar exportado em " + sf.FileName);
                    Info("Pacote de temas criado com sucesso:\n\n" + sf.FileName +
                         "\n\nEle contém os temas escuro/claro e as cores do editor de scripts. Para aplicá-los no Linux, baixe o aplicativo NiceStudio-Linux-x86_64 na página Releases do GitHub, execute ./NiceStudio e selecione este ZIP.");
                }
            }
            catch (Exception ex)
            {
                Warn("Não foi possível exportar o pacote de temas Linux / Vinegar: " + ex.Message);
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
            root.Set("ScriptScheme", JNode.String(string.IsNullOrEmpty(s.ScriptScheme) ? ScriptThemes.DefaultSchemeId : s.ScriptScheme));
            JNode sov = JNode.NewObject();
            if (s.ScriptOverrides != null)
                foreach (KeyValuePair<string, string> kv in s.ScriptOverrides) sov.Set(kv.Key, JNode.String(kv.Value));
            root.Set("ScriptOverrides", sov);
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
                _profile.SyncScriptColors(s);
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
            _layoutMini.SetColors(CurFinal);
                _profile.Save();
                PalettePreset loadedPreset = Presets.Find(s.Preset, baseKind == ThemeEngine.BaseLight);
                SetBottomText("Tema carregado de " + path + " (" + s.Overrides.Count + " cores de interface, " + s.ScriptOverrides.Count + " cores de script personalizadas, preset \"" + (loadedPreset != null ? loadedPreset.Name : s.Preset) + "\"). Clique em Aplicar tema para usar no Studio.");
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
            _layoutMini.SetColors(CurFinal);
            _profile.Save();
            SetBottomText("Tema do Studio importado como " + diff.Count + " diferenças em relação ao padrão (" + (useLight ? "tema claro" : "tema escuro") + "). Clique em Aplicar tema para usar no Studio.");
        }
    }
}
