$ErrorActionPreference='Stop'
$root='C:\Users\LuizinFT\Downloads\NiceStudio'
$stamp=Get-Date -Format 'yyyyMMdd-HHmmss'
$backup=Join-Path $root ("backups\before-layout-hover-float-"+$stamp)
New-Item -ItemType Directory -Force -Path $backup | Out-Null
Copy-Item (Join-Path $root 'src\MainForm.cs') $backup
Copy-Item (Join-Path $root 'src\Ui.cs') $backup
Copy-Item (Join-Path $root 'src\PluginPatcher.cs') $backup
Copy-Item (Join-Path $root 'Windows\NiceStudio.exe') $backup

$mainPath=Join-Path $root 'src\MainForm.cs'
$main=[IO.File]::ReadAllText($mainPath)
$old="        private sealed class BusyForm : Form`n        {"
$new=@'
        private sealed class WelcomeBackgroundPanel : Panel
        {
            private readonly Image _mark;
            private readonly Timer _floatTimer;
            private double _phase;
            public WelcomeBackgroundPanel(Image mark)
            {
                _mark = mark; BackColor = Ui.Window;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                _floatTimer = new Timer(); _floatTimer.Interval = 40;
                _floatTimer.Tick += delegate { _phase += 0.035; if (_phase > Math.PI * 2) _phase -= Math.PI * 2; Invalidate(); };
                _floatTimer.Start();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Ui.Window);
                if (_mark==null || Width<=0 || Height<=0) return;
                float scale=Math.Max(0.72f,Math.Min(Width/1260f,Height/820f));
                float[][] matrix = {
                    new float[] {1f,0f,0f,0f,0f}, new float[] {1f,0f,0f,0f,0f},
                    new float[] {1f,0f,0f,0f,0f}, new float[] {0f,0f,0f,0.105f,0f},
                    new float[] {0f,0f,0f,0f,1f}
                };
                using (System.Drawing.Imaging.ImageAttributes attr=new System.Drawing.Imaging.ImageAttributes())
                using (System.Drawing.Imaging.ColorMatrix cm=new System.Drawing.Imaging.ColorMatrix(matrix))
                {
                    attr.SetColorMatrix(cm);
                    float[,] spots={{0.20f,0.25f,0.72f,-18f},{0.78f,0.20f,0.88f,14f},{0.84f,0.66f,0.62f,28f},{0.38f,0.82f,0.76f,-12f},{0.13f,0.68f,0.48f,20f},{0.58f,0.48f,0.42f,-24f},{0.94f,0.43f,0.50f,9f}};
                    for(int i=0;i<spots.GetLength(0);i++)
                    {
                        float size=Ui.S(76f*spots[i,2])*scale, x=Width*spots[i,0]-size/2f;
                        float y=Height*spots[i,1]-size/2f+(float)Math.Sin(_phase+i*1.17)*Ui.S(13f)*scale;
                        GraphicsState state=g.Save(); g.TranslateTransform(x+size/2f,y+size/2f);
                        g.RotateTransform(spots[i,3]); g.TranslateTransform(-size/2f,-size/2f);
                        g.DrawImage(_mark,new Rectangle(0,0,(int)size,(int)size),0,0,_mark.Width,_mark.Height,GraphicsUnit.Pixel,attr);
                        g.Restore(state);
                    }
                }
            }
            protected override void Dispose(bool disposing)
            {
                if(disposing && _floatTimer!=null){_floatTimer.Stop();_floatTimer.Dispose();}
                base.Dispose(disposing);
            }
        }

        private sealed class BusyForm : Form
        {
'@
if(-not $main.Contains($old)){throw 'Ponto de insercao do fundo nao encontrado'}
$main=$main.Replace($old,$new)
if(-not $main.Contains('_welcomePanel = new Panel();')){throw 'Construcao do painel de boas-vindas nao encontrada'}
$main=$main.Replace('_welcomePanel = new Panel();','_welcomePanel = new WelcomeBackgroundPanel(_logoImage);')
[IO.File]::WriteAllText($mainPath,$main,(New-Object Text.UTF8Encoding($false)))

$uiPath=Join-Path $root 'src\Ui.cs'
$ui=[IO.File]::ReadAllText($uiPath)
$old1="            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);`n            int rad = Ui.S(Kind == ButtonKind.Link ? 4 : 8);"
$new1="            Rectangle r = new Rectangle(0, -Ui.S(2f * _hoverProgress), Width - 1, Height - 1 + Ui.S(2f * _hoverProgress));`n            int rad = Ui.S(Kind == ButtonKind.Link ? 4 : 8);"
if(-not $ui.Contains($old1)){throw 'Retangulo do botao nao encontrado'}
$ui=$ui.Replace($old1,$new1)
$old2=@'
        private bool _hover;
        public bool Selected { get; set; }
'@
$new2=@'
        private bool _hover, _hoverTarget;
        private float _hoverProgress;
        private Timer _hoverTimer;
        public bool Selected { get; set; }
'@
if(-not $ui.Contains($old2)){throw 'Campos da aba nao encontrados'}
$ui=$ui.Replace($old2,$new2)
$old3=@'
            Height = Ui.S(38);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
'@
$new3=@'
            Height = Ui.S(38);
            _hoverTimer = new Timer(); _hoverTimer.Interval = 16;
            _hoverTimer.Tick += delegate
            {
                float target = _hoverTarget ? 1f : 0f;
                if (Math.Abs(_hoverProgress-target)<0.05f) { _hoverProgress=target; _hoverTimer.Stop(); }
                else _hoverProgress += (target-_hoverProgress)*0.28f;
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover=true; _hoverTarget=true; _hoverTimer.Start();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover=false; _hoverTarget=false; _hoverTimer.Start();
            base.OnMouseLeave(e);
        }

        protected override void Dispose(bool disposing)
        {
            if(disposing && _hoverTimer!=null){_hoverTimer.Stop();_hoverTimer.Dispose();_hoverTimer=null;}
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
'@
if(-not $ui.Contains($old3)){throw 'Eventos de hover das abas nao encontrados'}
$ui=$ui.Replace($old3,$new3)
$old4=@'
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = Selected
                ? Ui.Mix(Ui.CardHover, Ui.Accent, 0.16)
                : (_hover ? Ui.CardHover : Ui.PanelAlt);
'@
$new4=@'
            Rectangle r = new Rectangle(0, -Ui.S(2f * _hoverProgress), Width - 1, Height - 1 + Ui.S(2f * _hoverProgress));
            Color fill = Selected
                ? Ui.Mix(Ui.CardHover, Ui.Accent, 0.16)
                : Ui.Mix(Ui.PanelAlt, Ui.CardHover, _hoverProgress);
'@
if(-not $ui.Contains($old4)){throw 'Pintura da aba nao encontrada'}
$ui=$ui.Replace($old4,$new4)
$old5=@'
            else if (_hover)
            {
                Ui.DrawRound(g, Ui.Border, r, Ui.S(7), 1f);
            }
            Ui.Txt(g, Text, Font, new Rectangle(Ui.S(8), 0, Width - Ui.S(16), Height - Ui.S(2)),
'@
$new5=@'
            else if (_hoverProgress > 0.02f)
            {
                Ui.DrawRound(g, Ui.Mix(Ui.Border, Ui.BorderStrong, _hoverProgress), r, Ui.S(7), 1f);
            }
            Ui.Txt(g, Text, Font, new Rectangle(Ui.S(8), -Ui.S(2f * _hoverProgress), Width - Ui.S(16), Height - Ui.S(2)),
'@
if(-not $ui.Contains($old5)){throw 'Contorno e texto da aba nao encontrados'}
$ui=$ui.Replace($old5,$new5)
[IO.File]::WriteAllText($uiPath,$ui,(New-Object Text.UTF8Encoding($false)))
Write-Output "Backup: $backup"
Write-Output "Fundo animado e hover das abas/botoes atualizados."
