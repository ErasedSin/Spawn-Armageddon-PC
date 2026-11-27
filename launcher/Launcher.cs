using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SpawnNative
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LauncherForm(args));
        }
    }

    static class Native
    {
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int key);
    }

    class LauncherForm : Form
    {
        readonly string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        readonly string gameExe;
        readonly string gameDir;
        readonly IniFile ini;
        readonly string langFile;

        readonly Panel header = new Panel();
        readonly Panel side = new Panel();
        readonly Panel content = new Panel();
        readonly Panel footerBar = new Panel();
        readonly Label status = new Label();
        readonly FlatButton save = new FlatButton();
        readonly FlatButton play = new FlatButton();
        readonly FlatButton langPt = new FlatButton();
        readonly FlatButton langEn = new FlatButton();
        readonly List<FlatButton> tabs = new List<FlatButton>();
        readonly List<Panel> pages = new List<Panel>();
        readonly Timer padTimer = new Timer();
        int page;

        Process game;
        DateTime gameStart;
        string logPath;
        StreamWriter log;

        public LauncherForm(string[] args)
        {
            string exeArg = null, shotDir = null;
            bool playNow = false;
            foreach (string a in args)
            {
                if (a.StartsWith("--game-exe=", StringComparison.OrdinalIgnoreCase)) exeArg = a.Substring(11).Trim('"');
                if (a.Equals("--play", StringComparison.OrdinalIgnoreCase)) playNow = true;
                // --screenshots=<folder>: saves every page as a PNG and quits
                // (for checking the layout without a person).
                if (a.StartsWith("--screenshots=", StringComparison.OrdinalIgnoreCase)) shotDir = a.Substring(14).Trim('"');
            }
            if (shotDir != null)
            {
                Shown += delegate
                {
                    Directory.CreateDirectory(shotDir);
                    for (int i = 0; i < pages.Count; i++)
                    {
                        ShowPage(i);
                        Refresh();
                        using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height))
                        {
                            DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
                            bmp.Save(Path.Combine(shotDir, "page" + i + ".png"));
                        }
                    }
                    Close();
                };
            }
            gameExe = exeArg ?? FindGameExe();
            gameDir = GameFolder(gameExe);
            ini = new IniFile(Path.Combine(gameDir, "spawn.ini"));
            ini.Load("");
            langFile = Path.Combine(baseDir, "launcher_language.txt");
            try { if (File.Exists(langFile)) Strings.Lang = File.ReadAllText(langFile).Trim() == "en" ? "en" : "pt"; } catch { }

            Text = "Spawn: Armageddon";
            art = LoadArt();
            int headH = 112;
            if (art != null)
            {
                // Smaller on short screens (1366x768) so the window still fits.
                int room = Screen.PrimaryScreen.WorkingArea.Height - 568 - 40;
                headH = Math.Max(112, Math.Min(212, room));
            }
            ClientSize = new Size(1060, headH + 568);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = Theme.Font(10f);
            DoubleBuffered = true;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            header.SetBounds(0, 0, 1060, headH);
            header.Paint += PaintHeader;
            Buffer(header);
            Controls.Add(header);
            langPt.SetBounds(950, 18, 42, 28);
            langEn.SetBounds(998, 18, 42, 28);
            langPt.Text = "PT";
            langEn.Text = "EN";
            langPt.Click += delegate { SetLanguage("pt"); };
            langEn.Click += delegate { SetLanguage("en"); };
            header.Controls.Add(langPt);
            header.Controls.Add(langEn);

            side.SetBounds(0, headH, 200, 498);
            side.BackColor = Theme.Side;
            side.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height);
            };
            Controls.Add(side);

            content.SetBounds(200, headH, 860, 498);
            content.BackColor = Theme.Back;
            Controls.Add(content);

            footerBar.SetBounds(0, headH + 498, 1060, 70);
            footerBar.BackColor = Theme.Side;
            footerBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 0, 0, footerBar.Width, 0);
            };
            Controls.Add(footerBar);
            status.SetBounds(24, 10, 640, 52);
            status.ForeColor = Theme.Dim;
            status.Font = Theme.Font(8.5f);
            footerBar.Controls.Add(status);
            save.SetBounds(700, 14, 140, 42);
            save.Click += delegate { SaveAll(); SetStatus(Strings.T("saved"), Theme.Green); };
            footerBar.Controls.Add(save);
            play.Primary = true;
            play.Font = Theme.Heavy(16f);
            play.SetBounds(852, 10, 184, 50);
            play.Click += delegate { Play(); };
            footerBar.Controls.Add(play);

            BuildPages();
            ApplyTexts();
            ShowPage(0);

            padTimer.Interval = 16;
            padTimer.Tick += PadTick;
            padTimer.Start();
            KeyDown += FormKeyDown;
            FormClosing += delegate { padTimer.Stop(); StopRumbleTest(); };
            Shown += delegate { if (playNow) Play(); };
        }

        static void Buffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(c, true, null);
        }

        string FindGameExe()
        {
            string dir = Path.Combine(baseDir, "game");
            string named = Path.Combine(dir, "Spawn Armageddon.exe");
            if (File.Exists(named)) return named;
            if (Directory.Exists(dir))
            {
                foreach (string f in Directory.GetFiles(dir, "*.exe")) return f;
            }
            return named;
        }

        // The folder the game uses for spawn.ini, as its main.cpp picks it:
        // its own, or the one above when main.dol or spawn.ini is there.
        static string GameFolder(string exe)
        {
            string own = Path.GetDirectoryName(Path.GetFullPath(exe));
            string dir = own;
            for (int up = 0; up < 2 && !string.IsNullOrEmpty(dir); up++)
            {
                if (File.Exists(Path.Combine(dir, "main.dol")) || File.Exists(Path.Combine(dir, "spawn.ini"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return own;
        }

        // The header art (art/header.jpg, already cropped to 5:1) is built
        // into the exe as a resource; without it the header is drawn.
        Image art;

        static Image LoadArt()
        {
            try
            {
                var s = typeof(LauncherForm).Assembly.GetManifestResourceStream("header.jpg");
                return s != null ? Image.FromStream(s) : null;
            }
            catch { return null; }
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            Rectangle r = header.ClientRectangle;
            if (art != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (var bg = new LinearGradientBrush(r, Color.FromArgb(7, 20, 11), Theme.Back, LinearGradientMode.Vertical))
                    g.FillRectangle(bg, r);
                // The art sits on the right at full height and fades into the
                // background on its left edge and at the bottom.
                int aw = art.Width * r.Height / art.Height;
                var ar = new Rectangle(r.Width - aw, 0, aw, r.Height);
                g.DrawImage(art, ar);
                var left = new Rectangle(ar.X - 1, 0, 220, r.Height);
                using (var b = new LinearGradientBrush(left, Theme.Back, Color.FromArgb(0, Theme.Back), LinearGradientMode.Horizontal))
                    g.FillRectangle(b, left);
                var fade = new Rectangle(0, r.Height - 40, r.Width, 40);
                using (var b = new LinearGradientBrush(fade, Color.FromArgb(0, Theme.Back), Color.FromArgb(200, Theme.Back), LinearGradientMode.Vertical))
                    g.FillRectangle(b, fade.X, fade.Y + 1, fade.Width, fade.Height);
                using (var glow = new GraphicsPath())
                {
                    glow.AddEllipse(-200, -120, 760, 420);
                    using (var pb = new PathGradientBrush(glow))
                    {
                        pb.CenterColor = Color.FromArgb(60, 40, 210, 90);
                        pb.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                        g.FillPath(pb, glow);
                    }
                }
                using (var big = Theme.Heavy(30f))
                using (var shadow = new SolidBrush(Color.FromArgb(110, 40, 220, 100)))
                {
                    for (int i = 1; i <= 3; i++) g.DrawString(Strings.T("subtitle"), big, shadow, 30 - i, r.Height / 2 - 36 - i);
                    g.DrawString(Strings.T("subtitle"), big, Brushes.White, 30, r.Height / 2 - 36);
                }
                using (var small = Theme.Font(10.5f, FontStyle.Bold))
                using (var green = new SolidBrush(Theme.Green))
                    g.DrawString(Strings.T("header_line"), small, green, 34, r.Height / 2 + 14);
                using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, r.Height - 1, r.Width, r.Height - 1);
                using (var p = new Pen(Theme.Green, 2)) g.DrawLine(p, 0, r.Height - 1, 200, r.Height - 1);
                return;
            }
            using (var bg = new LinearGradientBrush(r, Color.FromArgb(7, 20, 11), Theme.Back, LinearGradientMode.Vertical))
                g.FillRectangle(bg, r);
            using (var glow = new GraphicsPath())
            {
                glow.AddEllipse(-160, -200, 700, 360);
                using (var pb = new PathGradientBrush(glow))
                {
                    pb.CenterColor = Color.FromArgb(80, 40, 210, 90);
                    pb.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                    g.FillPath(pb, glow);
                }
            }
            using (var title = Theme.Heavy(40f))
            using (var shadow = new SolidBrush(Color.FromArgb(110, 40, 220, 100)))
            {
                for (int i = 1; i <= 3; i++) g.DrawString("SPAWN", title, shadow, 26 - i, 6 - i);
                g.DrawString("SPAWN", title, Brushes.White, 26, 6);
            }
            using (var sub = Theme.Heavy(16f))
            using (var red = new SolidBrush(Theme.Red))
                g.DrawString("ARMAGEDDON", sub, red, 32, 72);
            using (var small = Theme.Font(10f, FontStyle.Bold))
            using (var green = new SolidBrush(Theme.Green))
                g.DrawString(Strings.T("subtitle"), small, green, 206, 78);
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, 0, r.Height - 1, r.Width, r.Height - 1);
            using (var p = new Pen(Theme.Green, 2)) g.DrawLine(p, 0, r.Height - 1, 200, r.Height - 1);
        }

        Panel NewPage()
        {
            var p = new Panel();
            p.SetBounds(0, 0, content.Width, content.Height);
            p.BackColor = Theme.Back;
            p.Visible = false;
            Buffer(p);
            content.Controls.Add(p);
            pages.Add(p);
            var tab = new FlatButton();
            tab.SetBounds(16, 18 + 52 * tabs.Count, 168, 42);
            tab.Font = Theme.Heavy(11f);
            int index = tabs.Count;
            tab.Click += delegate { ShowPage(index); };
            side.Controls.Add(tab);
            tabs.Add(tab);
            return p;
        }

        void ShowPage(int i)
        {
            page = i;
            for (int k = 0; k < pages.Count; k++)
            {
                pages[k].Visible = k == i;
                tabs[k].Selected = k == i;
                tabs[k].Invalidate();
            }
        }

        static Label AddLabel(Panel p, string text, int x, int y, int w, int h, Color color, Font font)
        {
            var l = new Label();
            l.SetBounds(x, y, w, h);
            l.ForeColor = color;
            l.Font = font;
            l.Text = text;
            l.BackColor = Color.Transparent;
            p.Controls.Add(l);
            return l;
        }

        readonly List<Action> texts = new List<Action>();

        Label Title(Panel p, string key, int x, int y, int w)
        {
            var l = AddLabel(p, "", x, y, w, 26, Theme.Green, Theme.Heavy(11f));
            texts.Add(delegate { l.Text = Strings.T(key); });
            return l;
        }

        Label Help(Panel p, string key, int x, int y, int w, int h)
        {
            var l = AddLabel(p, "", x, y, w, h, Theme.Dim, Theme.Font(8.5f));
            texts.Add(delegate { l.Text = Strings.T(key); });
            return l;
        }

        Toggle AddToggle(Panel p, string key, int x, int y, int w)
        {
            var t = new Toggle();
            t.SetBounds(x, y, w, 28);
            texts.Add(delegate { t.Text = Strings.T(key); t.Invalidate(); });
            p.Controls.Add(t);
            return t;
        }

        Slider AddSlider(Panel p, string key, int x, int y, int w, double min, double max, double step)
        {
            var s = new Slider();
            s.SetBounds(x, y, w, 44);
            s.Min = min;
            s.Max = max;
            s.Step = step;
            texts.Add(delegate { s.Text = Strings.T(key); s.Invalidate(); });
            p.Controls.Add(s);
            return s;
        }

        TextBox discPath;
        Label discStatus;
        Toggle gpuPref;
        Choice resolution;
        Choice aniso;
        Toggle widescreen, fullscreen, vsync, interp, background;
        Slider volume;
        Slider audioBuffer;
        static readonly string[] ResValues = { "native", "720", "1080", "1440", "2160" };
        static readonly string[] AnisoValues = { "0", "2", "4", "8", "16" };

        void BuildPages()
        {
            Panel g = NewPage();
            Title(g, "disc", 32, 24, 400);
            discPath = new TextBox();
            discPath.SetBounds(32, 58, 620, 28);
            discPath.BackColor = Theme.Panel;
            discPath.ForeColor = Theme.Text;
            discPath.BorderStyle = BorderStyle.FixedSingle;
            discPath.Font = Theme.Font(10.5f);
            discPath.TextChanged += delegate { UpdateDisc(); };
            g.Controls.Add(discPath);
            var browse = new FlatButton();
            browse.SetBounds(664, 56, 160, 32);
            texts.Add(delegate { browse.Text = Strings.T("browse"); });
            browse.Click += BrowseDisc;
            g.Controls.Add(browse);
            discStatus = AddLabel(g, "", 32, 94, 790, 22, Theme.Dim, Theme.Font(9.5f, FontStyle.Bold));
            Help(g, "disc_help", 32, 120, 790, 40);

            gpuPref = AddToggle(g, "gpu", 32, 186, 420);
            Help(g, "gpu_help", 32, 216, 790, 36);

            var folder = new FlatButton();
            folder.SetBounds(32, 282, 240, 34);
            texts.Add(delegate { folder.Text = Strings.T("folder"); });
            folder.Click += delegate
            {
                try { Directory.CreateDirectory(gameDir); Process.Start("explorer.exe", "\"" + gameDir + "\""); } catch { }
            };
            g.Controls.Add(folder);
            Help(g, "folder_help", 32, 322, 790, 36);

            Panel v = NewPage();
            Title(v, "resolution", 32, 24, 400);
            resolution = new Choice();
            resolution.SetBounds(32, 56, 220, 28);
            v.Controls.Add(resolution);
            Help(v, "res_help", 270, 60, 560, 22);
            widescreen = AddToggle(v, "widescreen", 32, 112, 420);
            Help(v, "widescreen_help", 32, 140, 790, 20);
            fullscreen = AddToggle(v, "fullscreen", 32, 180, 420);
            Help(v, "fullscreen_help", 32, 208, 790, 20);
            vsync = AddToggle(v, "vsync", 32, 248, 420);
            Help(v, "vsync_help", 32, 276, 790, 20);
            interp = AddToggle(v, "interp", 32, 316, 420);
            Help(v, "interp_help", 32, 344, 790, 40);
            Title(v, "aniso", 32, 400, 400);
            aniso = new Choice();
            aniso.SetBounds(32, 430, 220, 28);
            v.Controls.Add(aniso);
            Help(v, "aniso_help", 270, 434, 560, 40);

            Panel a = NewPage();
            volume = AddSlider(a, "volume", 32, 24, 460, 0, 100, 5);
            volume.Display = x => ((int)x).ToString() + "%";
            background = AddToggle(a, "background", 32, 96, 460);
            Help(a, "background_help", 32, 126, 790, 20);
            audioBuffer = AddSlider(a, "audio_buffer", 32, 176, 460, 20, 180, 10);
            audioBuffer.Display = x => ((int)x).ToString() + " ms";
            Help(a, "audio_buffer_help", 32, 226, 790, 40);

            BuildPadPage(NewPage());
            BuildKeyPage(NewPage());

            texts.Add(delegate
            {
                tabs[0].Text = Strings.T("tab_game");
                tabs[1].Text = Strings.T("tab_video");
                tabs[2].Text = Strings.T("tab_audio");
                tabs[3].Text = Strings.T("tab_pad");
                tabs[4].Text = Strings.T("tab_keys");
                int sel = resolution.SelectedIndex;
                resolution.Items.Clear();
                resolution.Items.AddRange(new object[] { Strings.T("res_native"), "720p", "1080p (Full HD)", "1440p (2K)", "2160p (4K)" });
                resolution.SelectedIndex = sel < 0 ? 2 : sel;
                int asel = aniso.SelectedIndex;
                aniso.Items.Clear();
                aniso.Items.AddRange(new object[] { Strings.T("aniso_off"), "2x", "4x", "8x", "16x" });
                aniso.SelectedIndex = asel < 0 ? 0 : asel;
            });

            LoadValues();
        }

        void LoadValues()
        {
            discPath.Text = ini.Get("game", "iso", "");
            if (discPath.Text.Length == 0)
            {
                string found = FindDisc();
                if (found != null) discPath.Text = found;
            }
            gpuPref.Checked = GpuPreferenceSet();
            ApplyTextsOnly();
            int ri = Array.IndexOf(ResValues, ini.Get("video", "resolution", "1080").ToLowerInvariant());
            resolution.SelectedIndex = ri < 0 ? 2 : ri;
            int ai = Array.IndexOf(AnisoValues, ini.Get("video", "anisotropy", "4").Trim());
            aniso.SelectedIndex = ai < 0 ? 2 : ai;
            widescreen.Checked = ini.GetBool("video", "widescreen", true);
            fullscreen.Checked = ini.GetBool("video", "fullscreen", false);
            vsync.Checked = ini.GetBool("video", "vsync", false);
            interp.Checked = ini.GetBool("video", "frame_interpolation", false);
            volume.Value = ini.GetNumber("audio", "volume", 100);
            audioBuffer.Value = ini.GetNumber("audio", "buffer_ms", 60);
            background.Checked = ini.GetBool("audio", "background_audio", true);
            LoadPadValues();
            LoadKeyValues();
        }

        void SaveAll()
        {
            ini.Set("game", "iso", discPath.Text.Trim());
            ini.Set("video", "resolution", ResValues[Math.Max(0, resolution.SelectedIndex)]);
            ini.Set("video", "anisotropy", AnisoValues[Math.Max(0, aniso.SelectedIndex)]);
            ini.SetBool("video", "widescreen", widescreen.Checked);
            ini.SetBool("video", "fullscreen", fullscreen.Checked);
            ini.SetBool("video", "vsync", vsync.Checked);
            ini.SetBool("video", "frame_interpolation", interp.Checked);
            ini.SetNumber("audio", "volume", volume.Value);
            ini.SetNumber("audio", "buffer_ms", audioBuffer.Value);
            ini.SetBool("audio", "background_audio", background.Checked);
            SavePadValues();
            SaveKeyValues();
            try { ini.Save(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            SetGpuPreference(gpuPref.Checked);
        }

        void ApplyTextsOnly()
        {
            foreach (Action t in texts) t();
        }

        void ApplyTexts()
        {
            ApplyTextsOnly();
            save.Text = Strings.T("save");
            play.Text = Strings.T("play");
            langPt.Selected = Strings.Lang == "pt";
            langEn.Selected = Strings.Lang == "en";
            langPt.Invalidate();
            langEn.Invalidate();
            header.Invalidate();
            UpdateDisc();
            if (game == null) SetStatus(Strings.T("footer"), Theme.Dim);
        }

        void SetLanguage(string lang)
        {
            Strings.Lang = lang;
            try { File.WriteAllText(langFile, lang); } catch { }
            ApplyTexts();
        }

        void SetStatus(string text, Color color)
        {
            status.Text = text;
            status.ForeColor = color;
        }

        static readonly string[] DiscExtensions = { ".iso", ".gcm" };

        string FindDisc()
        {
            var dirs = new List<string> { gameDir, Path.Combine(baseDir, "jogo"), Path.Combine(baseDir, "disc"), baseDir };
            foreach (string dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (string f in Directory.GetFiles(dir))
                {
                    if (!DiscExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())) continue;
                    if (CheckDisc(f) == "ok") return f;
                }
            }
            return null;
        }

        // "ok", "missing", "rvz", "bad" or "other:<ID>".
        static string CheckDisc(string file)
        {
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return "missing";
            try
            {
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var h = new byte[0x20];
                    if (fs.Read(h, 0, h.Length) != h.Length) return "bad";
                    string id = Encoding.ASCII.GetString(h, 0, 6);
                    if (id.StartsWith("RVZ") || id.StartsWith("WIA")) return "rvz";
                    uint magic = (uint)(h[0x1C] << 24 | h[0x1D] << 16 | h[0x1E] << 8 | h[0x1F]);
                    if (magic != 0xC2339F3D) return "bad";
                    if (id != "GPWEAF") return "other:" + id;
                    return "ok";
                }
            }
            catch { return "bad"; }
        }

        bool UpdateDisc()
        {
            string r = CheckDisc(discPath.Text.Trim());
            if (r == "ok") { discStatus.ForeColor = Theme.Green; discStatus.Text = Strings.T("disc_ok"); return true; }
            discStatus.ForeColor = r == "missing" ? Theme.Dim : Theme.Red;
            if (r == "missing") discStatus.Text = Strings.T("disc_missing");
            else if (r == "rvz") discStatus.Text = Strings.T("disc_rvz");
            else if (r.StartsWith("other:")) discStatus.Text = string.Format(Strings.T("disc_other"), r.Substring(6));
            else discStatus.Text = Strings.T("disc_bad");
            return false;
        }

        void BrowseDisc(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "GameCube (*.iso;*.gcm;*.rvz)|*.iso;*.gcm;*.rvz|*.*|*.*";
                string cur = discPath.Text.Trim();
                if (File.Exists(cur)) dlg.InitialDirectory = Path.GetDirectoryName(cur);
                if (dlg.ShowDialog(this) == DialogResult.OK) discPath.Text = dlg.FileName;
            }
        }

        const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        bool GpuPreferenceSet()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(GpuKey))
                {
                    if (k == null) return false;
                    string v = k.GetValue(Path.GetFullPath(gameExe)) as string;
                    return v != null && v.Contains("GpuPreference=2");
                }
            }
            catch { return false; }
        }

        void SetGpuPreference(bool on)
        {
            if (on == GpuPreferenceSet()) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(GpuKey))
                {
                    string name = Path.GetFullPath(gameExe);
                    if (on) k.SetValue(name, "GpuPreference=2;");
                    else k.DeleteValue(name, false);
                }
            }
            catch { }
        }

        // Controller page.

        static readonly string[] PadTargets = { "a", "b", "x", "y", "z", "l", "r", "start", "dpad_up", "dpad_down", "dpad_left", "dpad_right" };
        static readonly string[] PadDefaults = { "A", "B", "X", "Y", "RB", "LT", "RT", "Start", "DUp", "DDown", "DLeft", "DRight" };
        readonly Dictionary<string, string> padMap = new Dictionary<string, string>();
        readonly Dictionary<string, FlatButton> padButtons = new Dictionary<string, FlatButton>();
        string capturingPad;
        XInputGamepad lastPad;
        int padSlot = -1;
        DateTime nextScan = DateTime.MinValue;
        DateTime rumbleUntil = DateTime.MinValue;

        Choice mainUse, cUse, slotChoice;
        Slider mainDead, mainSens, mainCurve, cDead, cSens, cCurve, trigger, rumbleStrength;
        Toggle mainInvX, mainInvY, cInvX, cInvY, rumble;
        Label padState;
        TestView test;

        void BuildPadPage(Panel p)
        {
            Title(p, "buttons", 24, 14, 250);
            for (int i = 0; i < PadTargets.Length; i++)
            {
                string t = PadTargets[i];
                int y = 46 + i * 34;
                var l = AddLabel(p, "", 24, y + 4, 120, 24, Theme.Text, Theme.Font(9.5f));
                texts.Add(delegate { l.Text = Strings.T("gc_" + t); });
                var b = new FlatButton();
                b.SetBounds(146, y, 120, 28);
                b.MouseUp += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Right) { padMap[t] = ""; capturingPad = null; RefreshPadButtons(); }
                };
                b.Click += delegate { capturingPad = t; RefreshPadButtons(); };
                p.Controls.Add(b);
                padButtons[t] = b;
            }
            Help(p, "capture_help", 24, 456, 250, 40);

            Title(p, "sticks", 296, 14, 260);
            int x = 296, w = 260;
            var ml = AddLabel(p, "", x, 44, 150, 24, Theme.Text, Theme.Font(10f, FontStyle.Bold));
            texts.Add(delegate { ml.Text = Strings.T("main_stick"); });
            mainUse = new Choice();
            mainUse.SetBounds(x + 160, 42, 100, 26);
            mainUse.Items.AddRange(new object[] { "LStick", "RStick" });
            p.Controls.Add(mainUse);
            mainDead = AddSlider(p, "deadzone", x, 70, w, 0, 0.5, 0.01);
            mainSens = AddSlider(p, "sensitivity", x, 112, w, 0.3, 2.0, 0.05);
            mainCurve = AddSlider(p, "curve", x, 154, w, 0.5, 2.5, 0.05);
            mainInvX = AddToggle(p, "invert_x", x, 200, 124);
            mainInvY = AddToggle(p, "invert_y", x + 136, 200, 124);

            var cl = AddLabel(p, "", x, 248, 150, 24, Theme.Text, Theme.Font(10f, FontStyle.Bold));
            texts.Add(delegate { cl.Text = Strings.T("c_stick"); });
            cUse = new Choice();
            cUse.SetBounds(x + 160, 246, 100, 26);
            cUse.Items.AddRange(new object[] { "RStick", "LStick" });
            p.Controls.Add(cUse);
            cDead = AddSlider(p, "deadzone", x, 274, w, 0, 0.5, 0.01);
            cSens = AddSlider(p, "sensitivity", x, 316, w, 0.3, 2.0, 0.05);
            cCurve = AddSlider(p, "curve", x, 358, w, 0.5, 2.5, 0.05);
            cInvX = AddToggle(p, "invert_x", x, 404, 124);
            cInvY = AddToggle(p, "invert_y", x + 136, 404, 124);
            var reset = new FlatButton();
            reset.SetBounds(x, 450, 170, 30);
            texts.Add(delegate { reset.Text = Strings.T("defaults"); });
            reset.Click += delegate { PadDefaultsApply(); };
            p.Controls.Add(reset);

            int tx = 584, tw = 256;
            Title(p, "test", tx, 14, tw);
            test = new TestView();
            test.SetBounds(tx, 44, tw, 166);
            p.Controls.Add(test);
            padState = AddLabel(p, "", tx, 212, tw, 20, Theme.Dim, Theme.Font(9f, FontStyle.Bold));
            Help(p, "test_help", tx, 230, tw, 50);
            trigger = AddSlider(p, "trigger", tx, 282, tw, 0.1, 1.0, 0.05);
            trigger.Display = v => ((int)Math.Round(v * 100)).ToString() + "%";
            rumble = AddToggle(p, "rumble", tx, 328, tw);
            rumbleStrength = AddSlider(p, "rumble_strength", tx, 356, tw, 0, 1, 0.05);
            rumbleStrength.Display = v => ((int)Math.Round(v * 100)).ToString() + "%";
            var rtest = new FlatButton();
            rtest.SetBounds(tx, 404, 130, 30);
            texts.Add(delegate { rtest.Text = Strings.T("rumble_test"); });
            rtest.Click += delegate
            {
                if (padSlot < 0) return;
                double s = rumbleStrength.Value;
                Pad.Rumble(padSlot, s, s * 0.6);
                rumbleUntil = DateTime.Now.AddMilliseconds(600);
            };
            p.Controls.Add(rtest);
            var sl = AddLabel(p, "", tx, 448, 90, 24, Theme.Text, Theme.Font(9.5f));
            texts.Add(delegate { sl.Text = Strings.T("slot"); });
            slotChoice = new Choice();
            slotChoice.SetBounds(tx + 96, 446, 160, 26);
            p.Controls.Add(slotChoice);
            texts.Add(delegate
            {
                int sel = slotChoice.SelectedIndex;
                slotChoice.Items.Clear();
                slotChoice.Items.AddRange(new object[] { Strings.T("slot_auto"), "1", "2", "3", "4" });
                slotChoice.SelectedIndex = sel < 0 ? 0 : sel;
            });
        }

        void LoadPadValues()
        {
            for (int i = 0; i < PadTargets.Length; i++) padMap[PadTargets[i]] = ini.Get("controller", PadTargets[i], PadDefaults[i]);
            mainUse.SelectedIndex = ini.Get("controller", "main_stick", "LStick").ToLowerInvariant() == "rstick" ? 1 : 0;
            cUse.SelectedIndex = ini.Get("controller", "c_stick", "RStick").ToLowerInvariant() == "lstick" ? 1 : 0;
            mainDead.Value = ini.GetNumber("controller", "deadzone", 0.12);
            mainSens.Value = ini.GetNumber("controller", "sensitivity", 1);
            mainCurve.Value = ini.GetNumber("controller", "curve", 1);
            mainInvX.Checked = ini.GetBool("controller", "invert_x", false);
            mainInvY.Checked = ini.GetBool("controller", "invert_y", false);
            cDead.Value = ini.GetNumber("controller", "c_deadzone", mainDead.Value);
            cSens.Value = ini.GetNumber("controller", "c_sensitivity", 1);
            cCurve.Value = ini.GetNumber("controller", "c_curve", 1);
            cInvX.Checked = ini.GetBool("controller", "c_invert_x", false);
            cInvY.Checked = ini.GetBool("controller", "c_invert_y", false);
            trigger.Value = ini.GetNumber("controller", "trigger_threshold", 0.85);
            rumble.Checked = ini.GetBool("controller", "rumble", true);
            rumbleStrength.Value = ini.GetNumber("controller", "rumble_strength", 0.7);
            string slot = ini.Get("controller", "slot", "auto");
            int si = "1234".IndexOf(slot.Length == 1 ? slot[0] : 'x');
            slotChoice.SelectedIndex = si < 0 ? 0 : si + 1;
            RefreshPadButtons();
        }

        void PadDefaultsApply()
        {
            for (int i = 0; i < PadTargets.Length; i++) padMap[PadTargets[i]] = PadDefaults[i];
            mainUse.SelectedIndex = 0;
            cUse.SelectedIndex = 0;
            mainDead.Value = cDead.Value = 0.12;
            mainSens.Value = cSens.Value = 1;
            mainCurve.Value = cCurve.Value = 1;
            mainInvX.Checked = mainInvY.Checked = cInvX.Checked = cInvY.Checked = false;
            trigger.Value = 0.85;
            rumble.Checked = true;
            rumbleStrength.Value = 0.7;
            slotChoice.SelectedIndex = 0;
            RefreshPadButtons();
        }

        void SavePadValues()
        {
            foreach (string t in PadTargets) ini.Set("controller", t, padMap[t]);
            ini.Set("controller", "main_stick", mainUse.SelectedIndex == 1 ? "RStick" : "LStick");
            ini.Set("controller", "c_stick", cUse.SelectedIndex == 1 ? "LStick" : "RStick");
            ini.SetNumber("controller", "deadzone", mainDead.Value);
            ini.SetNumber("controller", "sensitivity", mainSens.Value);
            ini.SetNumber("controller", "curve", mainCurve.Value);
            ini.SetBool("controller", "invert_x", mainInvX.Checked);
            ini.SetBool("controller", "invert_y", mainInvY.Checked);
            ini.SetNumber("controller", "c_deadzone", cDead.Value);
            ini.SetNumber("controller", "c_sensitivity", cSens.Value);
            ini.SetNumber("controller", "c_curve", cCurve.Value);
            ini.SetBool("controller", "c_invert_x", cInvX.Checked);
            ini.SetBool("controller", "c_invert_y", cInvY.Checked);
            ini.SetNumber("controller", "trigger_threshold", trigger.Value);
            ini.SetBool("controller", "rumble", rumble.Checked);
            ini.SetNumber("controller", "rumble_strength", rumbleStrength.Value);
            ini.Set("controller", "slot", slotChoice.SelectedIndex <= 0 ? "auto" : slotChoice.SelectedIndex.ToString());
        }

        void RefreshPadButtons()
        {
            foreach (var kv in padButtons)
            {
                string v;
                padMap.TryGetValue(kv.Key, out v);
                kv.Value.Selected = capturingPad == kv.Key;
                kv.Value.Text = capturingPad == kv.Key ? Strings.T("press_pad") : (string.IsNullOrEmpty(v) ? Strings.T("none") : v);
                kv.Value.Invalidate();
            }
        }

        bool PadHeld(XInputGamepad gp, string target)
        {
            string v;
            if (!padMap.TryGetValue(target, out v) || string.IsNullOrEmpty(v)) return false;
            foreach (string part in v.Split('|'))
                if (Pad.Held(gp, part.Trim(), trigger.Value)) return true;
            return false;
        }

        void PadTick(object sender, EventArgs e)
        {
            XInputGamepad gp = new XInputGamepad();
            bool connected = false;
            int wanted = slotChoice == null ? 0 : slotChoice.SelectedIndex - 1;
            if (padSlot >= 0 && (wanted < 0 || wanted == padSlot)) connected = Pad.Read(padSlot, out gp);
            if (!connected)
            {
                padSlot = -1;
                if (DateTime.Now >= nextScan)
                {
                    nextScan = DateTime.Now.AddSeconds(1);
                    for (int i = 0; i < 4; i++)
                    {
                        if (wanted >= 0 && i != wanted) continue;
                        if (Pad.Read(i, out gp)) { padSlot = i; connected = true; break; }
                    }
                }
            }
            if (rumbleUntil != DateTime.MinValue && DateTime.Now >= rumbleUntil) StopRumbleTest();

            if (connected && capturingPad != null && game == null && ContainsFocus)
            {
                string pressed = Pad.NewPress(lastPad, gp);
                if (pressed != null)
                {
                    padMap[capturingPad] = pressed;
                    capturingPad = null;
                    RefreshPadButtons();
                }
            }
            lastPad = gp;

            if (page != 3 || test == null) return;
            padState.Text = connected ? string.Format(Strings.T("pad_on"), padSlot + 1) : Strings.T("pad_none");
            padState.ForeColor = connected ? Theme.Green : Theme.Dim;
            short mx = 0, my = 0, cx = 0, cy = 0;
            if (connected)
            {
                bool mainRight = mainUse.SelectedIndex == 1, cLeft = cUse.SelectedIndex == 1;
                mx = mainRight ? gp.ThumbRX : gp.ThumbLX;
                my = mainRight ? gp.ThumbRY : gp.ThumbLY;
                cx = cLeft ? gp.ThumbLX : gp.ThumbRX;
                cy = cLeft ? gp.ThumbLY : gp.ThumbRY;
            }
            test.MainRawX = mx / 32767.0;
            test.MainRawY = my / 32767.0;
            test.CRawX = cx / 32767.0;
            test.CRawY = cy / 32767.0;
            double ox, oy;
            Pad.Stick(mx, my, mainDead.Value, mainSens.Value, mainCurve.Value, Pad.MainGate, mainInvX.Checked, mainInvY.Checked, out ox, out oy);
            test.MainX = ox;
            test.MainY = oy;
            Pad.Stick(cx, cy, cDead.Value, cSens.Value, cCurve.Value, Pad.CGate, cInvX.Checked, cInvY.Checked, out ox, out oy);
            test.CX = ox;
            test.CY = oy;
            test.MainDead = mainDead.Value;
            test.CDead = cDead.Value;
            test.MainSens = mainSens.Value;
            test.CSens = cSens.Value;
            test.L = 0;
            test.R = 0;
            if (connected)
            {
                foreach (string part in (padMap["l"] ?? "").Split('|'))
                {
                    if (part.Trim() == "LT") test.L = Math.Max(test.L, gp.LeftTrigger / 255.0);
                    if (part.Trim() == "RT") test.L = Math.Max(test.L, gp.RightTrigger / 255.0);
                }
                foreach (string part in (padMap["r"] ?? "").Split('|'))
                {
                    if (part.Trim() == "LT") test.R = Math.Max(test.R, gp.LeftTrigger / 255.0);
                    if (part.Trim() == "RT") test.R = Math.Max(test.R, gp.RightTrigger / 255.0);
                }
            }
            test.Threshold = trigger.Value;
            test.Held.Clear();
            if (connected)
                foreach (string t in PadTargets)
                    if (PadHeld(gp, t)) test.Held.Add(t);
            if (test.Held.Contains("l")) test.L = 1;
            if (test.Held.Contains("r")) test.R = 1;
            test.Invalidate();
        }

        void StopRumbleTest()
        {
            if (rumbleUntil == DateTime.MinValue) return;
            rumbleUntil = DateTime.MinValue;
            if (padSlot >= 0) Pad.Rumble(padSlot, 0, 0);
        }

        // Keyboard page.

        static readonly string[] KeyTargets =
        {
            "a", "b", "x", "y", "z", "l", "r", "start", "dpad_up", "dpad_down", "dpad_left", "dpad_right",
            "stick_up", "stick_down", "stick_left", "stick_right", "c_up", "c_down", "c_left", "c_right",
        };
        static readonly string[] KeyDefaults =
        {
            "Space", "LShift", "E", "Q", "R", "F", "Tab", "Enter", "1", "2", "3", "4",
            "W", "S", "A", "D", "Up", "Down", "Left", "Right",
        };
        readonly Dictionary<string, string> keyMap = new Dictionary<string, string>();
        readonly Dictionary<string, FlatButton> keyButtons = new Dictionary<string, FlatButton>();
        string capturingKey;
        Slider keyStrength;

        void BuildKeyPage(Panel p)
        {
            for (int i = 0; i < KeyTargets.Length; i++)
            {
                string t = KeyTargets[i];
                int col = i < 10 ? 0 : 1;
                int row = i % 10;
                int x = 24 + col * 300, y = 18 + row * 36;
                var l = AddLabel(p, "", x, y + 4, 130, 24, Theme.Text, Theme.Font(9.5f));
                texts.Add(delegate { l.Text = Strings.T("gc_" + t); });
                var b = new FlatButton();
                b.SetBounds(x + 132, y, 140, 28);
                b.MouseUp += delegate(object s, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Right) { keyMap[t] = ""; capturingKey = null; RefreshKeyButtons(); }
                };
                b.Click += delegate { capturingKey = t; RefreshKeyButtons(); };
                p.Controls.Add(b);
                keyButtons[t] = b;
            }
            Help(p, "capture_help_keys", 24, 386, 560, 20);
            keyStrength = AddSlider(p, "key_strength", 24, 414, 300, 0.1, 1, 0.05);
            keyStrength.Display = v => ((int)Math.Round(v * 100)).ToString() + "%";
            var reset = new FlatButton();
            reset.SetBounds(624, 18, 180, 30);
            texts.Add(delegate { reset.Text = Strings.T("defaults"); });
            reset.Click += delegate
            {
                for (int i = 0; i < KeyTargets.Length; i++) keyMap[KeyTargets[i]] = KeyDefaults[i];
                keyStrength.Value = 1;
                capturingKey = null;
                RefreshKeyButtons();
            };
            p.Controls.Add(reset);
        }

        void LoadKeyValues()
        {
            for (int i = 0; i < KeyTargets.Length; i++) keyMap[KeyTargets[i]] = ini.Get("keyboard", KeyTargets[i], KeyDefaults[i]);
            keyStrength.Value = ini.GetNumber("keyboard", "stick_strength", 1);
            RefreshKeyButtons();
        }

        void SaveKeyValues()
        {
            foreach (string t in KeyTargets) ini.Set("keyboard", t, keyMap[t]);
            ini.SetNumber("keyboard", "stick_strength", keyStrength.Value);
        }

        void RefreshKeyButtons()
        {
            foreach (var kv in keyButtons)
            {
                string v;
                keyMap.TryGetValue(kv.Key, out v);
                kv.Value.Selected = capturingKey == kv.Key;
                kv.Value.Text = capturingKey == kv.Key ? Strings.T("press_key") : (string.IsNullOrEmpty(v) ? Strings.T("none") : v);
                kv.Value.Invalidate();
            }
        }

        // The keys the game knows by name (gcrecomp's key_code), as virtual
        // key codes; the left/right variants are told apart.
        static readonly KeyValuePair<int, string>[] KeyNames = BuildKeyNames();

        static KeyValuePair<int, string>[] BuildKeyNames()
        {
            var list = new List<KeyValuePair<int, string>>();
            Action<int, string> add = (vk, n) => list.Add(new KeyValuePair<int, string>(vk, n));
            add(0x20, "Space"); add(0x0D, "Enter"); add(0x09, "Tab"); add(0x08, "Backspace");
            add(0xA0, "LShift"); add(0xA1, "RShift"); add(0xA2, "LCtrl"); add(0xA3, "RCtrl"); add(0xA4, "LAlt"); add(0xA5, "RAlt");
            add(0x26, "Up"); add(0x28, "Down"); add(0x25, "Left"); add(0x27, "Right");
            add(0x2D, "Insert"); add(0x2E, "Delete"); add(0x24, "Home"); add(0x23, "End"); add(0x21, "PgUp"); add(0x22, "PgDn"); add(0x14, "CapsLock");
            for (int i = 0; i < 26; i++) add(0x41 + i, ((char)('A' + i)).ToString());
            for (int i = 0; i < 10; i++) add(0x30 + i, i.ToString());
            for (int i = 0; i < 12; i++) add(0x70 + i, "F" + (i + 1));
            for (int i = 0; i < 10; i++) add(0x60 + i, "Num" + i);
            add(0xBC, ","); add(0xBE, "."); add(0xBD, "-"); add(0xBB, "="); add(0xBF, "/"); add(0xDE, "'"); add(0xDB, "["); add(0xDD, "]");
            return list.ToArray();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (capturingKey != null || capturingPad != null)
            {
                Keys k = keyData & Keys.KeyCode;
                if (k == Keys.Escape)
                {
                    capturingKey = null;
                    capturingPad = null;
                    RefreshKeyButtons();
                    RefreshPadButtons();
                    return true;
                }
                if (capturingKey != null)
                {
                    foreach (var kn in KeyNames)
                    {
                        if ((Native.GetAsyncKeyState(kn.Key) & 0x8000) == 0) continue;
                        keyMap[capturingKey] = kn.Value;
                        capturingKey = null;
                        RefreshKeyButtons();
                        return true;
                    }
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void FormKeyDown(object sender, KeyEventArgs e)
        {
            if (capturingKey == null && capturingPad == null && e.KeyCode == Keys.Enter && !(ActiveControl is TextBox)) Play();
        }

        // Running the game.

        void Play()
        {
            if (game != null) return;
            capturingKey = capturingPad = null;
            if (!File.Exists(gameExe))
            {
                MessageBox.Show(this, string.Format(Strings.T("no_game_exe"), gameExe), Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!UpdateDisc())
            {
                ShowPage(0);
                MessageBox.Show(this, Strings.T("fix_disc"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SaveAll();
            StopRumbleTest();
            string logs = Path.Combine(gameDir, "logs");
            try
            {
                Directory.CreateDirectory(logs);
                logPath = Path.Combine(logs, "spawn.log");
                string old = Path.Combine(logs, "spawn-anterior.log");
                if (File.Exists(logPath)) { if (File.Exists(old)) File.Delete(old); File.Move(logPath, old); }
                log = new StreamWriter(logPath, false, new UTF8Encoding(false));
                log.AutoFlush = true;
            }
            catch { log = null; }

            var psi = new ProcessStartInfo(gameExe);
            psi.WorkingDirectory = Path.GetDirectoryName(gameExe);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            try
            {
                game = Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            DataReceivedEventHandler write = delegate(object s, DataReceivedEventArgs ev)
            {
                if (ev.Data == null) return;
                StreamWriter w = log;
                if (w == null) return;
                lock (w) { try { w.WriteLine(ev.Data); } catch { } }
            };
            game.OutputDataReceived += write;
            game.ErrorDataReceived += write;
            game.BeginOutputReadLine();
            game.BeginErrorReadLine();
            game.EnableRaisingEvents = true;
            game.Exited += delegate { BeginInvoke(new Action(GameExited)); };
            gameStart = DateTime.Now;
            play.Enabled = false;
            SetStatus(Strings.T("playing"), Theme.Green);
            Hide();
        }

        void GameExited()
        {
            int code = 0;
            try { game.WaitForExit(); code = game.ExitCode; } catch { }
            game.Dispose();
            game = null;
            StreamWriter w = log;
            log = null;
            if (w != null) lock (w) { try { w.Dispose(); } catch { } }
            play.Enabled = true;
            SetStatus(Strings.T("footer"), Theme.Dim);
            Show();
            Activate();
            if (code != 0 && code != 1)
            {
                string tail = "";
                try { tail = string.Join("\n", File.ReadAllLines(logPath).Reverse().Take(8).Reverse().ToArray()); } catch { }
                MessageBox.Show(this, string.Format(Strings.T("crashed"), code, tail, logPath), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    // The live test: both sticks against their gates, the triggers and the
    // buttons the game would see.
    class TestView : Control
    {
        public double MainRawX, MainRawY, CRawX, CRawY;
        public double MainX, MainY, CX, CY;
        public double MainDead, CDead, MainSens = 1, CSens = 1;
        public double L, R, Threshold = 0.85;
        public readonly HashSet<string> Held = new HashSet<string>();

        public TestView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        void DrawStick(Graphics g, int cx, int cy, int radius, double gate, double sens, double dead, double rawX, double rawY,
                       double outX, double outY, string label)
        {
            using (var b = new SolidBrush(Theme.Panel)) g.FillEllipse(b, cx - radius, cy - radius, radius * 2, radius * 2);
            using (var p = new Pen(Theme.Line)) g.DrawEllipse(p, cx - radius, cy - radius, radius * 2, radius * 2);
            double dr = dead * radius;
            if (dr > 1)
                using (var p = new Pen(Color.FromArgb(90, Theme.Red))) g.DrawEllipse(p, (float)(cx - dr), (float)(cy - dr), (float)(dr * 2), (float)(dr * 2));
            double gr = Math.Min(127, gate * 127 * Math.Max(1, sens)) / 127.0 * radius;
            var pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                pts[i] = new PointF((float)(cx + Math.Cos(a) * gr), (float)(cy - Math.Sin(a) * gr));
            }
            using (var p = new Pen(Theme.GreenDark)) g.DrawPolygon(p, pts);
            using (var b = new SolidBrush(Theme.Dim))
                g.FillEllipse(b, (float)(cx + rawX * radius - 4), (float)(cy - rawY * radius - 4), 8, 8);
            float ox = (float)(cx + outX / 127.0 * radius), oy = (float)(cy - outY / 127.0 * radius);
            using (var p = new Pen(Theme.Green, 2)) g.DrawLine(p, cx, cy, ox, oy);
            using (var b = new SolidBrush(Theme.Green)) g.FillEllipse(b, ox - 6, oy - 6, 12, 12);
            using (var f = Theme.Font(8f))
                TextRenderer.DrawText(g, label + string.Format("  {0:0},{1:0}", outX, outY), f, new Rectangle(cx - radius - 10, cy + radius + 2, radius * 2 + 20, 16), Theme.Dim, TextFormatFlags.HorizontalCenter);
        }

        void DrawTrigger(Graphics g, int x, int y, int h, double v, double threshold, string label)
        {
            using (var b = new SolidBrush(Theme.Panel)) g.FillRectangle(b, x, y, 14, h);
            int fill = (int)(v * h);
            using (var b = new SolidBrush(v >= threshold ? Theme.Green : Theme.GreenDark)) g.FillRectangle(b, x, y + h - fill, 14, fill);
            int ty = y + h - (int)(threshold * h);
            using (var p = new Pen(Theme.Red)) g.DrawLine(p, x - 2, ty, x + 16, ty);
            using (var f = Theme.Font(8f, FontStyle.Bold))
                TextRenderer.DrawText(g, label, f, new Rectangle(x - 4, y + h + 2, 22, 14), Theme.Dim, TextFormatFlags.HorizontalCenter);
        }

        void DrawButton(Graphics g, int x, int y, int w, string target, string label)
        {
            bool on = Held.Contains(target);
            using (var b = new SolidBrush(on ? Theme.Green : Theme.Panel)) g.FillRectangle(b, x, y, w, 18);
            using (var p = new Pen(on ? Theme.Green : Theme.Line)) g.DrawRectangle(p, x, y, w - 1, 17);
            using (var f = Theme.Font(7.5f, FontStyle.Bold))
                TextRenderer.DrawText(g, label, f, new Rectangle(x, y, w, 18), on ? Color.Black : Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Back);
            DrawTrigger(g, 4, 10, 100, L, Threshold, "L");
            DrawStick(g, 72, 58, 46, Pad.MainGate, MainSens, MainDead, MainRawX, MainRawY, MainX, MainY, "");
            DrawStick(g, 176, 58, 46, Pad.CGate, CSens, CDead, CRawX, CRawY, CX, CY, "C");
            DrawTrigger(g, Width - 18, 10, 100, R, Threshold, "R");
            string[] t = { "a", "b", "x", "y", "z", "start" };
            string[] n = { "A", "B", "X", "Y", "Z", "START" };
            int bw = (Width - 8) / 6;
            for (int i = 0; i < t.Length; i++) DrawButton(g, 4 + i * bw, 124, bw - 4, t[i], n[i]);
            string[] d = { "dpad_up", "dpad_down", "dpad_left", "dpad_right" };
            string[] dn = { "↑", "↓", "←", "→" };
            for (int i = 0; i < d.Length; i++) DrawButton(g, 4 + i * bw, 146, bw - 4, d[i], dn[i]);
        }
    }
}
