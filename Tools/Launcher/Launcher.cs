using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly:AssemblyTitle("草坪碎片启动器")]
[assembly:AssemblyProduct("基因齿轮 · 草坪碎片")]

sealed class Launcher : Form
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int command);
    readonly Image cover;
    readonly float zoom;
    readonly Button play;
    int brightness = DisplayBrightness.Read();
    bool saved = true;
    Point dragOrigin;
    static bool checking;

    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string mode = args.Length == 0 ? "" : args[0];
        checking = mode == "--check" || mode == "--check-enter" ||
            (mode == "--play" && Array.IndexOf(args,"--check")>=0);
        if (mode == "--play") return StartGame() ? 0 : 1;
        using (var window = new Launcher(mode == "--preview"))
        {
            if (mode == "--preview")
            {
                window.Opacity=0;
                window.ShowInTaskbar=false;
                window.Show();
                window.PerformLayout();
                using (var bmp = new Bitmap(window.Width, window.Height))
                {
                    window.DrawToBitmap(bmp,window.ClientRectangle);
                    bmp.Save("LauncherPreview.png",ImageFormat.Png);
                }
                return 0;
            }
            if (checking)
            {
                window.Opacity = 0;
                window.ShowInTaskbar = false;
                window.Shown += delegate {
                    if (mode == "--check-enter")
                    {
                        if (!window.ProcessDialogKey(Keys.Enter))
                        {
                            Environment.ExitCode=2;
                            window.Close();
                        }
                    }
                    else window.play.PerformClick();
                };
            }
            Application.Run(window);
            return Environment.ExitCode;
        }
    }

    static bool StartGame()
    {
        string game = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Game", "LawnFragments.exe");
        try
        {
            if (!File.Exists(game) || !File.Exists(Path.Combine(Path.GetDirectoryName(game),"LawnFragments_Data","level0")))
                throw new FileNotFoundException("请将启动器和完整的 Game 文件夹放在同一目录。");
            using (var gate = new Mutex(false, @"Local\GeneGear.LawnFragments.Start"))
            {
                try { if (!gate.WaitOne(0)) return true; }
                catch (AbandonedMutexException) { }
                try
                {
                    foreach (var p in Process.GetProcessesByName("LawnFragments"))
                    using (p)
                    {
                        try
                        {
                            if (!String.Equals(p.MainModule.FileName,game,StringComparison.OrdinalIgnoreCase)) continue;
                            var h = p.MainWindowHandle;
                            if (IsIconic(h)) ShowWindow(h,9);
                            if (h != IntPtr.Zero) SetForegroundWindow(h);
                            return true;
                        }
                        catch (InvalidOperationException) { }
                        catch (System.ComponentModel.Win32Exception) { }
                    }
                    var info = new ProcessStartInfo(game) { WorkingDirectory = Path.GetDirectoryName(game), UseShellExecute = false };
                    if (checking)
                    {
                        info.Arguments = "-gglf-check -logFile \"" + Path.Combine(Environment.CurrentDirectory,"Verify.log") + "\"";
                        info.WindowStyle = ProcessWindowStyle.Hidden;
                    }
                    using (var p = Process.Start(info))
                    {
                        if (checking && (!p.WaitForExit(40000) || p.ExitCode != 0)) return false;
                    }
                    return true;
                }
                finally { gate.ReleaseMutex(); }
            }
        }
        catch (Exception ex)
        {
            if (!checking) MessageBox.Show(ex.Message, "无法启动草坪碎片", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    Launcher(bool preview)
    {
        Text = "基因齿轮 · 草坪碎片";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        using (var graphics = Graphics.FromHwnd(IntPtr.Zero))
            zoom = preview ? 1f : Math.Min(graphics.DpiX / 96f, Math.Min(area.Width / 750f,area.Height / 440f));
        ClientSize = new Size(Px(720),Px(410));
        BackColor = Color.FromArgb(7,24,29);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        cover = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("Cover.png"));
        play = AddButton("开始游戏", 56, 245, 220, 58);
        var slider = new BrightnessBar(this) { Bounds = new Rectangle(Px(56), Px(343), Px(220), Px(27)) };
        Controls.Add(slider);
        var reset = AddButton("默认",222,313,55,29);
        reset.Click += delegate { slider.SetValue(DisplayBrightness.Default); };
        play.Click += delegate {
            play.Enabled=false;
            if (StartGame()) Close();
            else if (checking) { Environment.ExitCode=1; Close(); }
            else play.Enabled=true;
        };
        AcceptButton=play;
        var close = AddButton("关闭",670,8,42,42);
        close.Click += delegate { Close(); };
        CancelButton=close;
        MouseDown += delegate(object sender, MouseEventArgs e) { dragOrigin = e.Location; };
        MouseMove += delegate(object sender, MouseEventArgs e) {
            if (e.Button == MouseButtons.Left) Location = new Point(Left+e.X-dragOrigin.X,Top+e.Y-dragOrigin.Y);
        };
    }

    int Px(float n) { return (int)Math.Round(n*zoom); }
    Button AddButton(string text,int x,int y,int w,int h)
    {
        var b = new ActionButton(text,zoom) {Bounds = new Rectangle(Px(x),Px(y),Px(w),Px(h))};
        Controls.Add(b);
        return b;
    }

    static void Label(Graphics g, string text, float size, float x, float y, Color color, bool bold)
    {
        using(var font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using(var b = new SolidBrush(color)) g.DrawString(text,font,b,x,y,StringFormat.GenericTypographic);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        float gain = 1f + (brightness - 50) * .005f;
        using (var attr = new ImageAttributes())
        {
            attr.SetColorMatrix(new ColorMatrix { Matrix00=gain, Matrix11=gain, Matrix22=gain });
            g.DrawImage(cover,ClientRectangle,0,0,cover.Width,cover.Height,GraphicsUnit.Pixel,attr);
        }
        g.ScaleTransform(zoom,zoom);
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        var mint = Color.FromArgb(132,247,180);
        using(var veil=new LinearGradientBrush(new Point(0,0),new Point(430,0),
            Color.FromArgb(220,4,19,25),Color.FromArgb(0,4,19,25)))
            g.FillRectangle(veil,0,0,429,410);
        g.DrawIcon(Icon,new Rectangle(54,79,31,31));
        Label(g,"基 因 齿 轮",16,92,83,mint,true);
        Label(g,"画面亮度   " + brightness + (saved ? "" : "  保存失败"),14,57,318,Color.White,false);
        Label(g,"草坪碎片",59,52,117,Color.FromArgb(242,252,247),true);
        Label(g,"L A W N    F R A G M E N T S",14,58,202,Color.FromArgb(151,192,182),false);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && cover != null) cover.Dispose();
        base.Dispose(disposing);
    }

    sealed class BrightnessBar : Control
    {
        readonly Launcher host;
        public BrightnessBar(Launcher owner)
        {
            host = owner;
            AccessibleName = "画面亮度";
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            TabStop = true;
        }
        public void SetValue(int n)
        {
            host.brightness = Math.Max(0, Math.Min(100,n));
            host.saved = DisplayBrightness.Save(host.brightness);
            AccessibleDescription = n.ToString();
            host.Invalidate(true);
        }
        void Seek(int x) { SetValue((int)Math.Round((x / host.zoom - 8) * 100 / 204)); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) { Focus(); Capture = true; Seek(e.X); }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) Seek(e.X);
        }
        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                SetValue(host.brightness + (e.KeyCode == Keys.Left ? -1 : 1));
                e.Handled = true;
            }
            else base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.ScaleTransform(host.zoom,host.zoom);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = 8 + host.brightness * 2.04f;
            using (var baseLine = new Pen(Color.FromArgb(78,108,104),4))
            using (var progress = new Pen(Color.FromArgb(117,241,168),4))
            {
                g.DrawLine(baseLine,8,13,212,13);
                g.DrawLine(progress,8,13,x,13);
                g.FillEllipse(Brushes.White,x-6,7,12,12);
                if (Focused && ShowFocusCues) g.DrawEllipse(Pens.White,x-9,4,18,18);
            }
        }
    }

    sealed class ActionButton : Button
    {
        readonly float scale;
        bool hover, down;
        internal ActionButton(string name, float zoom)
        {
            scale=zoom;
            AccessibleName=name;
            Text=name;
            Cursor=Cursors.Hand;
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            BackColor=Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e);hover=true;Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e);hover=down=false;Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e);down=true;Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e);down=false;Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.ScaleTransform(scale,scale);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            if (Text == "默认")
            {
                Label(g,"默认",14,20,5,hover ? Color.White : Color.FromArgb(132,247,180),false);
            }
            else if (Width == Height)
            {
                using (var disk=new SolidBrush(hover ? Color.FromArgb(233,23,52,55) : Color.FromArgb(162,4,24,31)))
                    g.FillEllipse(disk,6,6,30,30);
                using (var pen=new Pen(hover ? Color.White : Color.FromArgb(214,243,233),1.6f))
                {
                    g.DrawLine(pen,15,15,27,27);g.DrawLine(pen,27,15,15,27);
                }
            }
            else
            {
                var fill = down ? Color.FromArgb(67,199,133) : hover ? Color.FromArgb(167,255,202) : Color.FromArgb(117,241,168);
                var dark=Color.FromArgb(7,44,33);
                using(var path=new GraphicsPath())
                using(var b=new SolidBrush(fill))
                {
                    path.AddArc(0,0,24,24,180,90);path.AddArc(195,0,24,24,270,90);
                    path.AddArc(195,33,24,24,0,90);path.AddArc(0,33,24,24,90,90);
                    path.CloseFigure();g.FillPath(b,path);
                }
                using(var b=new SolidBrush(dark)) g.FillPolygon(b,new[]{new Point(54,20),new Point(68,29),new Point(54,38)});
                Label(g,Text,21,82,14,dark,true);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,(int)(Width/scale)-10,(int)(Height/scale)-10));
        }
    }
}
