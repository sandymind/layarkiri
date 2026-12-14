// LayarKiri - menutup bagian layar laptop yang rusak/bergaris di sisi mana pun (kiri, kanan, atas, bawah).
// Tiap sisi didaftarkan sebagai "AppBar" (seperti taskbar), sehingga Windows menyusutkan area kerja:
// jendela yang di-maximize, Snap, dan ikon desktop tidak lagi memakai bagian yang rusak.
// EXE ini sekaligus installer: dijalankan dari luar folder instalasi, ia menawarkan untuk memasang dirinya
// (per-user, tanpa admin) ke %LOCALAPPDATA%\Programs\LayarKiri.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("LayarKiri")]
[assembly: AssemblyDescription("Cover the damaged part of a laptop screen")]
[assembly: AssemblyCompany("Sandy Mind")]
[assembly: AssemblyProduct("LayarKiri")]
[assembly: AssemblyCopyright("© 2026 Sandy Mind")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]

static class Info
{
    public const string App = "LayarKiri";
    public const string Version = "1.3.0";
    public const string Repo = "https://github.com/sandymind/layarkiri/";
    public const string ReleasesApi = "https://api.github.com/repos/sandymind/layarkiri/releases/latest";
    public const string Website = "http://sandymind.my.id/";
    public const string Donate = "https://saweria.co/sandymind";
}

static class T
{
    public static readonly bool Id = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id";
    public static string S(string en, string id) { return Id ? id : en; }
}

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public int uCallbackMessage; public int uEdge; public RECT rc; public IntPtr lParam; }
    [DllImport("shell32.dll")] public static extern IntPtr SHAppBarMessage(int msg, ref APPBARDATA d);
    [DllImport("user32.dll")] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
    public const int ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3, ABN_POSCHANGED = 1;
    public const int LEFT = 0, TOP = 1, RIGHT = 2, BOTTOM = 3;
    public static readonly int ShowSettingsMsg = RegisterWindowMessage("LayarKiriShowSettings");
    public static readonly int QuitMsg = RegisterWindowMessage("LayarKiriQuit");
    public const string MsgWindowTitle = "LayarKiriMsg";
}

static class Res
{
    static Icon icon;
    public static Icon AppIcon
    {
        get
        {
            if (icon == null)
            {
                try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                if (icon == null) icon = SystemIcons.Shield;
            }
            return icon;
        }
    }
    public static Image Logo()
    {
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("sandymind-logo.png");
        if (s == null) return null;
        // logo aslinya hitam: warnai putih (alpha tetap) supaya terlihat di latar gelap
        var src = Image.FromStream(s);
        var bmp = new Bitmap(src.Width, src.Height);
        var cm = new System.Drawing.Imaging.ColorMatrix(new float[][] {
            new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 }, new float[] { 0, 0, 0, 0, 0 },
            new float[] { 0, 0, 0, 1, 0 }, new float[] { 0.95f, 0.95f, 0.95f, 0, 1 } });
        using (var g = Graphics.FromImage(bmp))
        using (var ia = new System.Drawing.Imaging.ImageAttributes())
        {
            ia.SetColorMatrix(cm);
            g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
        }
        return bmp;
    }
    public static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}

// ---------------------------------------------------------------- pemasangan
static class Setup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LayarKiri";

    public static string InstallDir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Info.App); }
    }
    public static string InstalledExe { get { return Path.Combine(InstallDir, Info.App + ".exe"); } }
    public static bool IsInstalledCopy
    {
        get { return string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase); }
    }

    public static bool GetAutoStart()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Info.App) != null;
    }
    public static void SetAutoStart(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue(Info.App, "\"" + Application.ExecutablePath + "\" --background");
            else k.DeleteValue(Info.App, false);
        }
    }

    static IntPtr RunningWindow() { return Native.FindWindow(null, Native.MsgWindowTitle); }

    public static void QuitRunningInstance()
    {
        IntPtr h = RunningWindow();
        if (h == IntPtr.Zero) return;
        Native.PostMessage(h, Native.QuitMsg, IntPtr.Zero, IntPtr.Zero);
        for (int i = 0; i < 40 && RunningWindow() != IntPtr.Zero; i++) Thread.Sleep(250);
        Thread.Sleep(500); // beri waktu exe melepas file lock
    }

    static string[] ShortcutDirs()
    {
        return new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
    }

    public static bool Install(bool silent)
    {
        QuitRunningInstance();
        Directory.CreateDirectory(InstallDir);
        string oldCfg = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "LayarKiri.txt");
        string newCfg = Path.Combine(InstallDir, "LayarKiri.txt");
        bool ok = false;
        for (int i = 0; i < 10 && !ok; i++)
        {
            try { File.Copy(Application.ExecutablePath, InstalledExe, true); ok = true; }
            catch { Thread.Sleep(500); }
        }
        if (!ok)
        {
            if (!silent) MessageBox.Show(T.S("Could not copy LayarKiri. Close the running LayarKiri and try again.",
                "Gagal menyalin LayarKiri. Tutup LayarKiri yang sedang berjalan lalu coba lagi."), Info.App, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        // bawa pengaturan dari versi portable kalau di folder instalasi belum ada
        try { if (File.Exists(oldCfg) && !File.Exists(newCfg)) File.Copy(oldCfg, newCfg); } catch { }

        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            dynamic sh = Activator.CreateInstance(shellType);
            foreach (var dir in ShortcutDirs())
            {
                dynamic lnk = sh.CreateShortcut(Path.Combine(dir, Info.App + ".lnk"));
                lnk.TargetPath = InstalledExe;
                lnk.WorkingDirectory = InstallDir;
                lnk.IconLocation = InstalledExe + ",0";
                lnk.Description = T.S("Cover the damaged part of the screen", "Tutup bagian layar yang rusak");
                lnk.Save();
            }
        }
        catch { }

        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", Info.App);
            k.SetValue("DisplayVersion", Info.Version);
            k.SetValue("Publisher", "Sandy Mind");
            k.SetValue("DisplayIcon", InstalledExe);
            k.SetValue("InstallLocation", InstallDir);
            k.SetValue("URLInfoAbout", Info.Repo);
            k.SetValue("UninstallString", "\"" + InstalledExe + "\" --uninstall");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        }
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            k.SetValue(Info.App, "\"" + InstalledExe + "\" --background");

        Process.Start(new ProcessStartInfo(InstalledExe, "--first-run") { UseShellExecute = false, WorkingDirectory = InstallDir });
        return true;
    }

    public static void Uninstall()
    {
        if (MessageBox.Show(T.S("Remove LayarKiri from this computer?", "Hapus LayarKiri dari komputer ini?"), Info.App,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        QuitRunningInstance();
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null) k.DeleteValue(Info.App, false);
        foreach (var dir in ShortcutDirs())
            try { File.Delete(Path.Combine(dir, Info.App + ".lnk")); } catch { }
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + InstallDir + "\"")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        MessageBox.Show(T.S("LayarKiri has been removed.", "LayarKiri sudah dihapus."), Info.App, MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}

// ---------------------------------------------------------------- cek versi terbaru
class UpdateInfo
{
    public bool Ok, Newer;
    public string Latest = "?", Download = Info.Repo + "releases/latest";
}

static class Updater
{
    static int[] Parse(string s)
    {
        var parts = new List<int>();
        foreach (Match m in Regex.Matches(s ?? "", @"\d+")) { parts.Add(int.Parse(m.Value)); if (parts.Count == 3) break; }
        while (parts.Count < 3) parts.Add(0);
        return parts.ToArray();
    }
    static bool Greater(string a, string b)
    {
        int[] x = Parse(a), y = Parse(b);
        for (int i = 0; i < 3; i++) if (x[i] != y[i]) return x[i] > y[i];
        return false;
    }

    public static UpdateInfo Check()
    {
        var r = new UpdateInfo();
        try
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create(Info.ReleasesApi);
            req.UserAgent = Info.App + "/" + Info.Version;
            req.Accept = "application/vnd.github+json";
            req.Timeout = 8000;
            string body;
            using (var resp = req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream())) body = sr.ReadToEnd();
            var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(body);
            string tag = d.ContainsKey("tag_name") ? (d["tag_name"] as string ?? "") : "";
            r.Latest = tag.TrimStart('v', 'V');
            if (r.Latest == "") r.Latest = "?";
            r.Newer = Greater(tag, Info.Version);
            var assets = d.ContainsKey("assets") ? d["assets"] as System.Collections.ArrayList : null;
            if (assets != null)
                foreach (Dictionary<string, object> a in assets)
                {
                    string name = (a["name"] as string ?? "").ToLowerInvariant();
                    string url = a["browser_download_url"] as string ?? "";
                    if (name.EndsWith(".exe") && url.StartsWith(Info.Repo)) { r.Download = url; break; }
                }
            r.Ok = true;
        }
        catch { r.Ok = false; }
        return r;
    }
}

// ---------------------------------------------------------------- About
class AboutForm : Form
{
    static readonly Color Bg = Color.FromArgb(32, 34, 38), Card = Color.FromArgb(24, 26, 29), Border = Color.FromArgb(52, 55, 61);
    static readonly Color Muted = Color.FromArgb(160, 165, 172), Green = Color.FromArgb(63, 185, 80), Blue = Color.FromArgb(88, 166, 255);
    static readonly Color Amber = Color.FromArgb(247, 169, 38);

    readonly Label status;
    readonly LinkLabel action;
    UpdateInfo info;

    public AboutForm()
    {
        Text = T.S("About LayarKiri", "Tentang LayarKiri");
        Icon = Res.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true; TopMost = true;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg; ForeColor = Color.White;
        Font = new Font("Segoe UI", 10f);
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;

        float sc = DeviceScale();
        int W = (int)(360 * sc);

        var col = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding((int)(20 * sc)), BackColor = Bg };

        var logo = Res.Logo();
        if (logo != null)
        {
            int lw = (int)(230 * sc);
            col.Controls.Add(Center(new PictureBox { Image = logo, SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(lw, lw * logo.Height / logo.Width), Margin = new Padding(0, 0, 0, (int)(8 * sc)) }, W));
        }

        var title = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        title.Controls.Add(new PictureBox { Image = new Icon(Res.AppIcon, 32, 32).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size((int)(32 * sc), (int)(32 * sc)), Margin = new Padding(0, 2, 6, 0) });
        title.Controls.Add(new Label { Text = Info.App, AutoSize = true, Font = new Font("Segoe UI", 15f, FontStyle.Bold), Margin = new Padding(0) });
        col.Controls.Add(Center(title, W));
        col.Controls.Add(CenterLabel(T.S("Version ", "Versi ") + Info.Version, Muted, 9.5f, W));

        var upd = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, (int)(6 * sc), 0, (int)(10 * sc)) };
        status = new Label { AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0) };
        action = new LinkLabel { AutoSize = true, LinkColor = Blue, ActiveLinkColor = Blue, LinkBehavior = LinkBehavior.HoverUnderline, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(4, 0, 0, 0), Visible = false };
        action.LinkClicked += delegate { if (info != null && info.Ok && info.Newer) Res.Open(info.Download); else StartCheck(); };
        upd.Controls.Add(status); upd.Controls.Add(action);
        var updHost = Center(upd, W);
        col.Controls.Add(updHost);
        upd.SizeChanged += delegate { updHost.PerformLayout(); };

        col.Controls.Add(new Label
        {
            Text = T.S("Covers the damaged or striped part of your laptop screen with a black strip on any side: left, right, top or bottom. Windows treats it like the taskbar, so maximized windows and desktop icons stay inside the good part of the screen.",
                       "Menutup bagian layar laptop yang rusak atau bergaris dengan strip hitam di sisi mana pun: kiri, kanan, atas, atau bawah. Windows menganggapnya seperti taskbar, jadi jendela yang di-maximize dan ikon desktop tetap berada di bagian layar yang masih bagus."),
            AutoSize = false, Size = new Size(W, (int)(110 * sc)), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, 0, (int)(12 * sc))
        });

        var web = MakeButton(T.S("Sandy Mind Website", "Website Sandy Mind") + "   sandymind.my.id", Card, Color.White, W, sc);
        web.FlatAppearance.BorderColor = Border; web.FlatAppearance.BorderSize = 1;
        web.Click += delegate { Res.Open(Info.Website); };
        col.Controls.Add(web);

        var donate = MakeButton(T.S("Support via Saweria", "Dukung via Saweria"), Amber, Color.FromArgb(20, 20, 20), W, sc);
        donate.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        donate.Click += delegate { Res.Open(Info.Donate); };
        col.Controls.Add(donate);

        col.Controls.Add(CenterLabel("© 2026 Sandy Mind · " + T.S("Made in Palu", "Dibuat di Palu"), Muted, 9f, W));

        var close = MakeButton(T.S("Close", "Tutup"), Card, Color.White, (int)(80 * sc), sc);
        close.FlatAppearance.BorderColor = Border; close.FlatAppearance.BorderSize = 1;
        close.Click += delegate { Close(); };
        col.Controls.Add(Center(close, W));
        CancelButton = close;

        Controls.Add(col);
        Shown += delegate { StartCheck(); };
    }

    float DeviceScale() { using (var g = CreateGraphics()) return g.DpiX / 96f; }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int on = 1; // title bar gelap (Windows 10 20H1+ / 11)
        try { if (DwmSetWindowAttribute(Handle, 20, ref on, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref on, 4); } catch { }
    }

    static Control Center(Control c, int width)
    {
        var host = new TableLayoutPanel { ColumnCount = 1, RowCount = 1, Width = width, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
        host.MinimumSize = new Size(width, 0); host.MaximumSize = new Size(width, 0);
        host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        c.Anchor = AnchorStyles.None;
        host.Controls.Add(c, 0, 0);
        return host;
    }

    static Label CenterLabel(string text, Color color, float size, int width)
    {
        return new Label { Text = text, ForeColor = color, Font = new Font("Segoe UI", size), AutoSize = false, Width = width, Height = (int)(size * 2.6f), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 4, 0, 4) };
    }

    static Button MakeButton(string text, Color back, Color fore, int width, float sc)
    {
        var b = new Button { Text = text, BackColor = back, ForeColor = fore, FlatStyle = FlatStyle.Flat, Width = width, Height = (int)(42 * sc), Cursor = Cursors.Hand, Margin = new Padding(0, 0, 0, (int)(10 * sc)), UseVisualStyleBackColor = false };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    void StartCheck()
    {
        status.Text = T.S("Checking for updates…", "Mengecek versi terbaru…");
        status.ForeColor = Muted;
        action.Visible = false;
        ThreadPool.QueueUserWorkItem(delegate
        {
            var r = Updater.Check();
            try { BeginInvoke((MethodInvoker)delegate { ShowResult(r); }); } catch { }
        });
    }

    void ShowResult(UpdateInfo r)
    {
        info = r;
        if (!r.Ok)
        {
            status.Text = T.S("Couldn't check for updates.", "Gagal mengecek versi terbaru.");
            status.ForeColor = Muted;
            action.Text = T.S("Try again", "Coba lagi");
        }
        else if (r.Newer)
        {
            status.Text = T.S("Version " + r.Latest + " is available.", "Versi " + r.Latest + " sudah tersedia.");
            status.ForeColor = Amber;
            action.Text = T.S("Download", "Unduh");
        }
        else
        {
            status.Text = T.S("✓ You have the latest version", "✓ Ini versi terbaru");
            status.ForeColor = Green;
            action.Text = T.S("Check again", "Cek lagi");
        }
        action.Visible = true;
    }
}

// ---------------------------------------------------------------- strip hitam
class Bar : Form
{
    readonly int edge;
    int size;
    bool registered;
    readonly int cbMsg = Native.RegisterWindowMessage("LayarKiriAppBarMsg");

    public Bar(int edge)
    {
        this.edge = edge;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        StartPosition = FormStartPosition.Manual;
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80 | 0x08000000; return cp; } // TOOLWINDOW | NOACTIVATE
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    Native.APPBARDATA Data()
    {
        var d = new Native.APPBARDATA();
        d.cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA));
        d.hWnd = Handle;
        d.uEdge = edge;
        return d;
    }

    public void SetSize(int s)
    {
        size = s;
        if (s <= 0) { Unregister(); Hide(); return; }
        if (!registered) { var d = Data(); d.uCallbackMessage = cbMsg; Native.SHAppBarMessage(Native.ABM_NEW, ref d); registered = true; }
        Place();
        if (!Visible) { Show(); Place(); }
    }

    public void Place()
    {
        if (!registered) return;
        var b = Screen.PrimaryScreen.Bounds;
        var d = Data();
        d.rc.left = b.Left; d.rc.top = b.Top; d.rc.right = b.Right; d.rc.bottom = b.Bottom;
        Clip(ref d.rc, b);
        Native.SHAppBarMessage(Native.ABM_QUERYPOS, ref d);
        Clip(ref d.rc, Rectangle.FromLTRB(d.rc.left, d.rc.top, d.rc.right, d.rc.bottom));
        Native.SHAppBarMessage(Native.ABM_SETPOS, ref d);
        var r = Rectangle.FromLTRB(d.rc.left, d.rc.top, d.rc.right, d.rc.bottom);
        // Strip kiri/kanan dibuat setinggi layar penuh: area kerja berhenti di atas taskbar, tapi bagian layar
        // yang rusak juga ada di pojok taskbar dan di bawah aplikasi fullscreen (misalnya tombol play YouTube).
        if (edge == Native.LEFT || edge == Native.RIGHT) r = Rectangle.FromLTRB(r.Left, b.Top, r.Right, b.Bottom);
        Bounds = r;
    }

    void Clip(ref Native.RECT r, Rectangle b)
    {
        switch (edge)
        {
            case Native.LEFT: r.right = b.Left + size; break;
            case Native.TOP: r.bottom = b.Top + size; break;
            case Native.RIGHT: r.left = b.Right - size; break;
            case Native.BOTTOM: r.top = b.Bottom - size; break;
        }
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    public void RaiseTopmost()
    {
        if (Visible) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // TOPMOST, NOSIZE|NOMOVE|NOACTIVATE
    }

    public void Unregister()
    {
        if (!registered) return;
        var d = Data();
        Native.SHAppBarMessage(Native.ABM_REMOVE, ref d);
        registered = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == cbMsg && (int)m.WParam == Native.ABN_POSCHANGED) Place();
        base.WndProc(ref m);
    }
}

// ---------------------------------------------------------------- isi taskbar ikut bergeser
// Explorer tidak mengizinkan Shell_TrayWnd dipersempit, tapi tombol di dalamnya (Start, search, task view,
// deretan ikon aplikasi, area jam/tray) bisa dipindah. Explorer kadang menyusun ulang tombol-tombol itu,
// jadi setiap kali posisinya berubah (WinEvent LOCATIONCHANGE) kita geser lagi. Hanya untuk taskbar
// horizontal ala Windows 10; taskbar Windows 11 tidak punya jendela anak ini, jadi dilewati.
class TaskbarShifter
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    const uint GW_CHILD = 5, GW_HWNDNEXT = 2, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;

    readonly Control invoker;
    readonly WinEventProc proc;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
    IntPtr hook, hookedTray;
    int L, R;
    bool active, pending;

    public TaskbarShifter(Control invoker)
    {
        this.invoker = invoker;
        proc = OnEvent;
        timer.Tick += delegate { Apply(); };
    }

    public void Update(int left, int right, bool on)
    {
        L = on ? Math.Max(0, left) : 0;
        R = on ? Math.Max(0, right) : 0;
        active = L > 0 || R > 0;
        Apply(); // dengan L=R=0 ini sekaligus mengembalikan susunan normal
        if (active) timer.Start(); else { timer.Stop(); Unhook(); }
    }

    void Unhook()
    {
        if (hook != IntPtr.Zero) { UnhookWinEvent(hook); hook = IntPtr.Zero; hookedTray = IntPtr.Zero; }
    }

    void OnEvent(IntPtr h, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != 0 || pending || hookedTray == IntPtr.Zero) return;
        if (hwnd != hookedTray && GetParent(hwnd) != hookedTray) return;
        pending = true;
        invoker.BeginInvoke((MethodInvoker)delegate { pending = false; Apply(); });
    }

    static string Cls(IntPtr h)
    {
        var sb = new System.Text.StringBuilder(64);
        GetClassName(h, sb, 64);
        return sb.ToString();
    }

    void Apply()
    {
        IntPtr tray = FindWindow("Shell_TrayWnd", null);
        if (tray == IntPtr.Zero) return;
        if (active && tray != hookedTray)
        {
            Unhook();
            uint pid;
            GetWindowThreadProcessId(tray, out pid);
            hook = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, proc, pid, 0, 0);
            hookedTray = tray;
        }
        RECT tr;
        GetWindowRect(tray, out tr);
        int W = tr.right - tr.left, H = tr.bottom - tr.top;
        if (W <= 0 || H >= W) return; // taskbar vertikal: tidak didukung

        IntPtr rebar = IntPtr.Zero, notify = IntPtr.Zero;
        var group = new List<KeyValuePair<IntPtr, RECT>>();
        for (IntPtr c = GetWindow(tray, GW_CHILD); c != IntPtr.Zero; c = GetWindow(c, GW_HWNDNEXT))
        {
            if (!IsWindowVisible(c)) continue;
            RECT r;
            GetWindowRect(c, out r);
            if (r.right - r.left <= 0) continue;
            string cls = Cls(c);
            if (cls == "ReBarWindow32") rebar = c;
            else if (cls == "TrayNotifyWnd") notify = c;
            else group.Add(new KeyValuePair<IntPtr, RECT>(c, r));
        }
        if (rebar == IntPtr.Zero || notify == IntPtr.Zero) return; // bukan taskbar Windows 10

        // urutan kiri→kanan: tombol Start selalu pertama, sisanya sesuai posisi sekarang
        group.Sort((a, b) =>
        {
            bool sa = Cls(a.Key) == "Start", sb = Cls(b.Key) == "Start";
            if (sa != sb) return sa ? -1 : 1;
            return a.Value.left.CompareTo(b.Value.left);
        });

        int x = L;
        foreach (var kv in group)
        {
            Move(kv.Key, tr, x, kv.Value);
            x += kv.Value.right - kv.Value.left;
        }
        RECT nr; GetWindowRect(notify, out nr);
        int nw = nr.right - nr.left;
        int nx = W - R - nw;
        RECT rr; GetWindowRect(rebar, out rr);
        rr.right = rr.left + Math.Max(0, nx - x);
        Move(rebar, tr, x, rr);
        Move(notify, tr, nx, nr);
    }

    // x relatif ke kiri taskbar; lebar diambil dari r, tinggi & y dipertahankan
    static void Move(IntPtr h, RECT tray, int x, RECT r)
    {
        int w = r.right - r.left;
        RECT now; GetWindowRect(h, out now);
        if (now.left - tray.left == x && now.right - now.left == w) return;
        SetWindowPos(h, IntPtr.Zero, x, r.top - tray.top, w, r.bottom - r.top, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }
}

// ---------------------------------------------------------------- aplikasi fullscreen
// Aplikasi fullscreen (video di browser, F11, VLC, slideshow, game borderless) mengabaikan area kerja dan
// menutup seluruh monitor. Jendela tanpa bingkai yang menutupi seluruh monitor utama dikecilkan ke area
// yang aman. Kalau aplikasinya terus memaksa balik (>5x dalam 3 detik), jendela itu dibiarkan.
// Game "exclusive fullscreen" tidak bisa diatur dari luar.
class FullscreenFixer
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
    delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    const uint EVENT_SYSTEM_FOREGROUND = 3, EVENT_OBJECT_LOCATIONCHANGE = 0x800B, WINEVENT_SKIPOWNPROCESS = 2, GA_ROOT = 2;
    const int GWL_STYLE = -16, WS_CAPTION = 0xC00000, WS_CHILD = 0x40000000;
    const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
    static readonly string[] Skip = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "ApplicationFrameInputSinkWindow" };

    readonly Control invoker;
    readonly WinEventProc proc;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 1000 };
    readonly Dictionary<IntPtr, List<DateTime>> tries = new Dictionary<IntPtr, List<DateTime>>();
    readonly HashSet<IntPtr> givenUp = new HashSet<IntPtr>();
    readonly HashSet<IntPtr> queued = new HashSet<IntPtr>();
    // Jendela yang sudah dikecilkan tidak lagi menutupi seluruh monitor, jadi Windows menampilkan taskbar
    // di atasnya. MarkFullscreenWindow membuat taskbar tetap turun ke belakang saat jendela itu aktif.
    readonly HashSet<IntPtr> managed = new HashSet<IntPtr>();
    // Semua jendela yang pernah ditandai fullscreen; ditanda-balik hanya saat jendela itu benar-benar keluar dari fullscreen.
    readonly HashSet<IntPtr> marked = new HashSet<IntPtr>();
    readonly Action raiseBars;
    IntPtr hookFg, hookLoc;
    Rectangle safe;
    bool active;

    public FullscreenFixer(Control invoker, Action raiseBars)
    {
        this.invoker = invoker;
        this.raiseBars = raiseBars;
        proc = OnEvent;
        timer.Tick += delegate
        {
            managed.RemoveWhere(h => !IsWindow(h));
            marked.RemoveWhere(h => !IsWindow(h));
            givenUp.RemoveWhere(h => !IsWindow(h));
            foreach (var h in new List<IntPtr>(tries.Keys)) if (!IsWindow(h)) tries.Remove(h);
            Check(GetForegroundWindow());
            raiseBars(); // taskbar juga topmost; jaga strip tetap di atasnya
        };
    }

    [ComImport, Guid("602D4995-B13A-429b-A66E-1935E44F4317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList2
    {
        void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h);
        void MarkFullscreenWindow(IntPtr h, [MarshalAs(UnmanagedType.Bool)] bool full);
    }
    ITaskbarList2 taskbarList;

    // Beri tahu taskbar bahwa jendela ini fullscreen, supaya taskbar turun ke belakang saat jendela itu aktif.
    void Mark(IntPtr h, bool full)
    {
        try
        {
            if (taskbarList == null)
            {
                taskbarList = (ITaskbarList2)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090")));
                taskbarList.HrInit();
            }
            if (!full && !IsWindow(h)) return;
            taskbarList.MarkFullscreenWindow(h, full);
        }
        catch { taskbarList = null; }
    }

    void Unmark(IntPtr h) { managed.Remove(h); if (marked.Remove(h)) Mark(h, false); }

    public void Update(int[] sizes, bool on)
    {
        var b = Screen.PrimaryScreen.Bounds;
        safe = Rectangle.FromLTRB(b.Left + sizes[Native.LEFT], b.Top + sizes[Native.TOP], b.Right - sizes[Native.RIGHT], b.Bottom - sizes[Native.BOTTOM]);
        bool want = on && safe != b && safe.Width > 0 && safe.Height > 0;
        if (want && !active)
        {
            hookFg = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, proc, 0, 0, WINEVENT_SKIPOWNPROCESS);
            hookLoc = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, proc, 0, 0, WINEVENT_SKIPOWNPROCESS);
            timer.Start();
        }
        else if (!want && active)
        {
            foreach (var h in new List<IntPtr>(marked)) Unmark(h);
            givenUp.Clear(); tries.Clear();
            UnhookWinEvent(hookFg); UnhookWinEvent(hookLoc);
            hookFg = hookLoc = IntPtr.Zero;
            timer.Stop();
        }
        active = want;
        if (active) Check(GetForegroundWindow());
    }

    void OnEvent(IntPtr h, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
        if (queued.Contains(hwnd)) return;
        queued.Add(hwnd);
        invoker.BeginInvoke((MethodInvoker)delegate
        {
            queued.Remove(hwnd);
            try { Check(hwnd); } catch { }
        });
    }

    void Check(IntPtr hwnd)
    {
        if (!active || hwnd == IntPtr.Zero || GetAncestor(hwnd, GA_ROOT) != hwnd) return;
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return;
        RECT r;
        if (!GetWindowRect(hwnd, out r)) return;
        var b = Screen.PrimaryScreen.Bounds;
        bool full = r.left <= b.Left && r.top <= b.Top && r.right >= b.Right && r.bottom >= b.Bottom;
        if (managed.Contains(hwnd))
        {
            if (r.left == safe.Left && r.top == safe.Top && r.right == safe.Right && r.bottom == safe.Bottom) return; // masih fullscreen versi kecil
            managed.Remove(hwnd);
            if (full)
            {
                // Aplikasi memaksa ukurannya kembali penuh (Chrome/Edge melakukannya). Jangan berebut, karena itu
                // membuat taskbar berkedip; biarkan jendela ini fullscreen dan tetap bertanda fullscreen.
                givenUp.Add(hwnd);
                return;
            }
        }
        if (!full) { if (marked.Contains(hwnd)) Unmark(hwnd); tries.Remove(hwnd); return; } // keluar dari fullscreen
        if (givenUp.Contains(hwnd)) return;
        int style = GetWindowLong(hwnd, GWL_STYLE);
        if ((style & WS_CAPTION) == WS_CAPTION || (style & WS_CHILD) != 0) return;
        var sb = new System.Text.StringBuilder(64);
        GetClassName(hwnd, sb, 64);
        if (Array.IndexOf(Skip, sb.ToString()) >= 0) return;

        List<DateTime> list;
        if (!tries.TryGetValue(hwnd, out list)) tries[hwnd] = list = new List<DateTime>();
        var now = DateTime.Now;
        list.RemoveAll(t => (now - t).TotalSeconds > 3);
        list.Add(now);
        if (list.Count > 5) { givenUp.Add(hwnd); return; } // aplikasi terus memaksa: jangan berebut
        SetWindowPos(hwnd, IntPtr.Zero, safe.Left, safe.Top, safe.Width, safe.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        managed.Add(hwnd);
        marked.Add(hwnd);
        Mark(hwnd, true);
        raiseBars(); // strip hitam tetap di atas jendela itu
    }
}

// ---------------------------------------------------------------- pengaturan
class Settings : Form
{
    readonly App owner;
    public Settings(App app)
    {
        owner = app;
        Text = T.S("LayarKiri - cover the damaged part of the screen", "LayarKiri - tutup bagian layar yang rusak");
        Icon = Res.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        TopMost = true;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterScreen;

        var t = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Padding = new Padding(12), Dock = DockStyle.Fill };
        var intro = new Label
        {
            Text = T.S("Slide until the damaged lines are covered (red = covered area, it turns black when this window closes). Set 0 to turn that side off.",
                       "Geser sampai garis rusak tertutup (merah = area yang ditutup, jadi hitam saat jendela ini ditutup). Isi 0 untuk mematikan sisi itu."),
            AutoSize = true, MaximumSize = new Size(460, 0), Margin = new Padding(3, 3, 3, 10)
        };
        t.Controls.Add(intro, 0, 0);
        t.SetColumnSpan(intro, 3);

        string[] names = { T.S("Left", "Kiri"), T.S("Top", "Atas"), T.S("Right", "Kanan"), T.S("Bottom", "Bawah") };
        int[] order = { Native.LEFT, Native.RIGHT, Native.TOP, Native.BOTTOM };
        var scr = Screen.PrimaryScreen.Bounds;
        int row = 1;
        foreach (int e in order)
        {
            int edge = e;
            int max = (edge == Native.LEFT || edge == Native.RIGHT ? scr.Width : scr.Height) / 2;
            var tb = new TrackBar { Minimum = 0, Maximum = max, TickStyle = TickStyle.None, Width = 300, SmallChange = 1, LargeChange = 10, Value = Math.Min(app.Sizes[edge], max) };
            var nu = new NumericUpDown { Minimum = 0, Maximum = max, Width = 70, Value = tb.Value, Anchor = AnchorStyles.Left };
            bool sync = false;
            tb.ValueChanged += delegate { if (sync) return; sync = true; nu.Value = tb.Value; sync = false; app.SetSize(edge, tb.Value); };
            nu.ValueChanged += delegate { if (sync) return; sync = true; tb.Value = (int)nu.Value; sync = false; app.SetSize(edge, (int)nu.Value); };
            t.Controls.Add(new Label { Text = names[edge] + " (px)", AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            t.Controls.Add(tb, 1, row);
            t.Controls.Add(nu, 2, row);
            row++;
        }

        var shift = new CheckBox { Text = T.S("Also shift the taskbar contents (Start, app icons, clock)", "Geser juga isi taskbar (Start, ikon aplikasi, jam)"), AutoSize = true, Checked = app.ShiftTaskbar, Margin = new Padding(3, 10, 3, 0) };
        shift.CheckedChanged += delegate { app.SetShiftTaskbar(shift.Checked); };
        t.Controls.Add(shift, 0, row); t.SetColumnSpan(shift, 3); row++;

        var fs = new CheckBox { Text = T.S("Also shrink fullscreen apps (video, browser F11, slideshows)", "Kecilkan juga aplikasi fullscreen (video, browser F11, slideshow)"), AutoSize = true, Checked = app.FixFullscreen, Margin = new Padding(3, 6, 3, 0) };
        fs.CheckedChanged += delegate { app.SetFixFullscreen(fs.Checked); };
        t.Controls.Add(fs, 0, row); t.SetColumnSpan(fs, 3); row++;

        var auto = new CheckBox { Text = T.S("Start with Windows", "Jalan otomatis saat Windows nyala"), AutoSize = true, Checked = Setup.GetAutoStart(), Margin = new Padding(3, 10, 3, 3) };
        auto.CheckedChanged += delegate { Setup.SetAutoStart(auto.Checked); };
        VisibleChanged += delegate { if (Visible) auto.Checked = Setup.GetAutoStart(); };
        t.Controls.Add(auto, 0, row); t.SetColumnSpan(auto, 3); row++;

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        var ok = new Button { Text = T.S("Done", "Selesai"), AutoSize = true };
        ok.Click += delegate { Hide(); };
        var quit = new Button { Text = T.S("Quit LayarKiri", "Keluar dari LayarKiri"), AutoSize = true };
        quit.Click += delegate { app.Quit(); };
        var about = new Button { Text = T.S("About", "Tentang"), AutoSize = true };
        about.Click += delegate { app.ShowAbout(); };
        buttons.Controls.Add(ok); buttons.Controls.Add(quit); buttons.Controls.Add(about);
        t.Controls.Add(buttons, 0, row); t.SetColumnSpan(buttons, 3);

        Controls.Add(t);
        AcceptButton = ok;
        VisibleChanged += delegate { app.SetColor(Visible ? Color.Red : Color.Black); };
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.None) { e.Cancel = true; Hide(); owner.SetColor(Color.Black); } // tombol X atau WM_CLOSE
        base.OnFormClosing(e);
    }
}

// ---------------------------------------------------------------- aplikasi
class App : ApplicationContext
{
    public readonly int[] Sizes = new int[4];
    public bool ShiftTaskbar = true, FixFullscreen = true;
    TaskbarShifter shifter;
    FullscreenFixer fixer;
    readonly Bar[] bars = new Bar[4];
    readonly NotifyIcon tray;
    readonly Settings settings;
    readonly MsgWindow msgWin;
    AboutForm about;
    readonly string cfgPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "LayarKiri.txt");

    class MsgWindow : NativeWindow
    {
        readonly App app;
        public MsgWindow(App a) { app = a; CreateHandle(new CreateParams { Caption = Native.MsgWindowTitle }); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.ShowSettingsMsg) app.ShowSettings();
            else if (m.Msg == Native.QuitMsg) app.Quit();
            base.WndProc(ref m);
        }
    }

    public App(bool showSettings)
    {
        bool firstRun = !File.Exists(cfgPath);
        Load();
        for (int e = 0; e < 4; e++) { bars[e] = new Bar(e); bars[e].SetSize(Sizes[e]); }
        var invoker = new Control();
        var forceHandle = invoker.Handle;
        shifter = new TaskbarShifter(invoker);
        fixer = new FullscreenFixer(invoker, delegate { foreach (var b in bars) b.RaiseTopmost(); });
        UpdateTaskbar();

        var menu = new ContextMenuStrip();
        menu.Items.Add(T.S("Settings...", "Pengaturan..."), null, delegate { ShowSettings(); });
        menu.Items.Add(T.S("About LayarKiri", "Tentang LayarKiri"), null, delegate { ShowAbout(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(T.S("Quit", "Keluar"), null, delegate { Quit(); });
        tray = new NotifyIcon { Icon = Res.AppIcon, Visible = true, ContextMenuStrip = menu, Text = Info.App };
        tray.DoubleClick += delegate { ShowSettings(); };

        settings = new Settings(this);
        msgWin = new MsgWindow(this);
        SystemEvents.DisplaySettingsChanged += delegate { foreach (var b in bars) b.Place(); UpdateTaskbar(); };
        if (firstRun) Save();
        if (firstRun || showSettings) ShowSettings();
    }

    public void ShowSettings() { settings.Show(); settings.Activate(); }

    public void ShowAbout()
    {
        if (about == null || about.IsDisposed) about = new AboutForm();
        about.Show(); about.Activate();
    }

    public void SetSize(int edge, int s)
    {
        Sizes[edge] = s;
        bars[edge].SetSize(s);
        Save();
        UpdateTaskbar();
    }

    public void SetShiftTaskbar(bool on) { ShiftTaskbar = on; Save(); UpdateTaskbar(); }
    public void SetFixFullscreen(bool on) { FixFullscreen = on; Save(); UpdateTaskbar(); }
    void UpdateTaskbar()
    {
        shifter.Update(Sizes[Native.LEFT], Sizes[Native.RIGHT], ShiftTaskbar);
        fixer.Update(Sizes, FixFullscreen);
    }

    public void SetColor(Color c) { foreach (var b in bars) b.BackColor = c; }

    public void Quit()
    {
        shifter.Update(0, 0, false); // kembalikan susunan taskbar
        fixer.Update(Sizes, false);
        foreach (var b in bars) { b.Unregister(); b.Close(); }
        tray.Visible = false;
        msgWin.DestroyHandle();
        ExitThread();
    }

    void Load()
    {
        Sizes[Native.LEFT] = 200;
        try
        {
            string[] lines = File.ReadAllLines(cfgPath);
            int single;
            if (lines.Length == 1 && int.TryParse(lines[0].Trim(), out single)) { Sizes[Native.LEFT] = single; return; } // format versi lama
            string[] keys = { "kiri", "atas", "kanan", "bawah" };
            foreach (var line in lines)
            {
                var p = line.Split('=');
                if (p.Length != 2) continue;
                if (p[0].Trim().ToLower() == "taskbar") { ShiftTaskbar = p[1].Trim() != "0"; continue; }
                if (p[0].Trim().ToLower() == "fullscreen") { FixFullscreen = p[1].Trim() != "0"; continue; }
                int i = Array.IndexOf(keys, p[0].Trim().ToLower()), v;
                if (i >= 0 && int.TryParse(p[1].Trim(), out v)) Sizes[i] = Math.Max(0, v);
            }
        }
        catch { }
    }

    void Save()
    {
        try
        {
            File.WriteAllText(cfgPath, "kiri=" + Sizes[Native.LEFT] + "\r\nkanan=" + Sizes[Native.RIGHT] +
                "\r\natas=" + Sizes[Native.TOP] + "\r\nbawah=" + Sizes[Native.BOTTOM] +
                "\r\ntaskbar=" + (ShiftTaskbar ? 1 : 0) + "\r\nfullscreen=" + (FixFullscreen ? 1 : 0) + "\r\n");
        }
        catch { }
    }

    [STAThread]
    static void Main(string[] args)
    {
        var a = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();

        if (a.Contains("--uninstall")) { Setup.Uninstall(); return; }
        if (a.Contains("--install")) { Setup.Install(true); return; }
        if (a.Contains("--about")) { Application.Run(new AboutForm()); return; }

        if (!Setup.IsInstalledCopy && !a.Contains("--portable"))
        {
            var ans = MessageBox.Show(
                T.S("Install LayarKiri " + Info.Version + " on this computer?\n\n• Shortcuts on Desktop & Start Menu\n• Starts automatically with Windows (can be turned off)\n\nChoose 'No' to run without installing.",
                    "Pasang LayarKiri " + Info.Version + " di komputer ini?\n\n• Shortcut di Desktop & Start Menu\n• Jalan otomatis saat Windows nyala (bisa dimatikan)\n\nPilih 'No' untuk menjalankan tanpa memasang."),
                Info.App, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (ans == DialogResult.Cancel) return;
            if (ans == DialogResult.Yes) { Setup.Install(false); return; }
        }

        bool fresh;
        using (new Mutex(true, "LayarKiriSingle", out fresh))
        {
            if (!fresh)
            {
                // Sudah jalan: minta instance yang ada membuka jendela pengaturan.
                Native.PostMessage(Native.FindWindow(null, Native.MsgWindowTitle), Native.ShowSettingsMsg, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            Application.ThreadException += delegate { }; // jangan sampai error kecil menutup LayarKiri
            Application.Run(new App(a.Contains("--first-run") || !a.Contains("--background")));
        }
    }
}
