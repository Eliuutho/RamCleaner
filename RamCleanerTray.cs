// RamCleanerTray — limpiador de RAM residente estilo Mem Reduct.
// Icono en bandeja con % de uso, limpieza manual/automática (umbral e intervalo),
// opciones de qué limpiar y arranque con Windows (tarea programada elevada).
// Compilar: csc /nologo /optimize /target:winexe /win32manifest:app.manifest /out:RamCleanerTray.exe RamCleanerTray.cs
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("RamCleaner")]
[assembly: AssemblyProduct("RamCleaner")]
[assembly: AssemblyDescription("Limpiador de RAM residente para Windows")]
[assembly: AssemblyCompany("Eliuutho")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Eliuutho - MIT License")]
[assembly: AssemblyVersion(AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(AppInfo.Version + ".0")]

static class AppInfo
{
    // Única fuente de la versión: installer\build.ps1 la lee de aquí para nombrar y versionar el Setup.
    public const string Version = "1.1.0";
    public const string Repo = "https://github.com/Eliuutho/RamCleaner";
}

class UpdateInfo
{
    public Version Version;
    public string DownloadUrl; // RamCleaner-Setup.exe del release; null si el release no lo trae
    public string PageUrl;
}

// Comprueba si hay una versión nueva en GitHub Releases (API pública, sin autenticación).
// Sin dependencias: el JSON se lee con regex. Solo se envía el User-Agent "RamCleaner/x.y.z".
static class Updater
{
    const string LatestApi = "https://api.github.com/repos/Eliuutho/RamCleaner/releases/latest";
    public const string SetupName = "RamCleaner-Setup.exe";
    public static readonly Version Current = Norm(new Version(AppInfo.Version));

    class TimeoutWebClient : WebClient
    {
        readonly int ms;
        public TimeoutWebClient(int ms) { this.ms = ms; }
        protected override WebRequest GetWebRequest(Uri address)
        {
            var r = base.GetWebRequest(address);
            if (r != null) r.Timeout = ms;
            return r;
        }
    }

    static WebClient Client(int timeoutMs)
    {
        // .NET 4.5 no negocia TLS 1.2 por defecto y GitHub lo exige
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        var wc = new TimeoutWebClient(timeoutMs);
        wc.Headers[HttpRequestHeader.UserAgent] = "RamCleaner/" + AppInfo.Version;
        wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
        wc.Encoding = Encoding.UTF8;
        return wc;
    }

    static Version Norm(Version v)
    {
        return new Version(v.Major, v.Minor, v.Build < 0 ? 0 : v.Build, v.Revision < 0 ? 0 : v.Revision);
    }

    public static string Pretty(Version v) { return v.ToString(3); }

    public static UpdateInfo FetchLatest()
    {
        string json;
        using (var wc = Client(15000)) json = wc.DownloadString(LatestApi);
        var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9]+(?:\\.[0-9]+){1,3})\"");
        if (!tag.Success) return null;
        var info = new UpdateInfo();
        info.Version = Norm(new Version(tag.Groups[1].Value));
        var url = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*/" + Regex.Escape(SetupName) + ")\"");
        info.DownloadUrl = url.Success ? url.Groups[1].Value : null;
        var page = Regex.Match(json, "\"html_url\"\\s*:\\s*\"([^\"]*/releases/tag/[^\"]*)\"");
        info.PageUrl = page.Success ? page.Groups[1].Value : AppInfo.Repo + "/releases/latest";
        return info;
    }

    // Descarga el Setup a %TEMP% y comprueba que sea un ejecutable completo
    public static string Download(string url)
    {
        string path = Path.Combine(Path.GetTempPath(), SetupName);
        try { File.Delete(path); } catch { }
        using (var wc = Client(180000)) wc.DownloadFile(url, path);
        var fi = new FileInfo(path);
        if (!fi.Exists || fi.Length < 200 * 1024) throw new IOException("descarga incompleta");
        using (var fs = fi.OpenRead())
        {
            if (fs.ReadByte() != 'M' || fs.ReadByte() != 'Z') throw new IOException("el archivo descargado no es un ejecutable");
        }
        return path;
    }
}

static class Native
{
    [DllImport("psapi.dll", SetLastError = true)]
    public static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessage(string message);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool ChangeWindowMessageFilter(uint message, uint flag);

    [DllImport("shell32.dll")]
    public static extern int SHQueryUserNotificationState(out int state);

    [DllImport("ntdll.dll")]
    public static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool SetSystemFileCacheSize(IntPtr min, IntPtr max, int flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool LookupPrivilegeValue(string system, string name, out long luid);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct TokPriv1Luid { public int Count; public long Luid; public int Attr; }

    [DllImport("advapi32.dll", SetLastError = true)]
    public static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokPriv1Luid newState, int len, IntPtr prev, IntPtr retLen);

    [StructLayout(LayoutKind.Sequential)]
    public class MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        public MEMORYSTATUSEX() { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX buffer);
}

class Config
{
    public int Threshold = 90;      // % de uso que dispara auto-limpieza (0 = desactivada)
    public int IntervalMin = 30;    // minutos entre limpiezas (0 = desactivado)
    public bool CleanWS = true;
    public bool CleanStandby = true;
    public bool CleanStandbyLow = true;
    public bool CleanModified = false;
    public bool CleanSysCache = false;
    public int Notif = 1; // 0=siempre, 1=no durante juegos, 2=solo manuales, 3=nunca
    public bool UpdateCheck = true; // avisar cuando haya una versión nueva (consulta GitHub al iniciar y cada 12 h)

    static string CfgPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini"); } }

    public static Config Load()
    {
        var c = new Config();
        try
        {
            if (File.Exists(CfgPath))
            {
                foreach (var line in File.ReadAllLines(CfgPath))
                {
                    var kv = line.Split(new char[] { '=' }, 2);
                    if (kv.Length != 2) continue;
                    string k = kv[0].Trim(), v = kv[1].Trim();
                    int n;
                    if (k == "umbral" && int.TryParse(v, out n)) c.Threshold = n;
                    else if (k == "intervalo" && int.TryParse(v, out n)) c.IntervalMin = n;
                    else if (k == "ws") c.CleanWS = v == "1";
                    else if (k == "standby") c.CleanStandby = v == "1";
                    else if (k == "standby_low") c.CleanStandbyLow = v == "1";
                    else if (k == "modified") c.CleanModified = v == "1";
                    else if (k == "syscache") c.CleanSysCache = v == "1";
                    else if (k == "notif" && int.TryParse(v, out n) && n >= 0 && n <= 3) c.Notif = n;
                    else if (k == "actualizaciones") c.UpdateCheck = v == "1";
                }
            }
        }
        catch { }
        return c;
    }

    public void Save()
    {
        try
        {
            File.WriteAllLines(CfgPath, new string[] {
                "umbral=" + Threshold,
                "intervalo=" + IntervalMin,
                "ws=" + (CleanWS ? 1 : 0),
                "standby=" + (CleanStandby ? 1 : 0),
                "standby_low=" + (CleanStandbyLow ? 1 : 0),
                "modified=" + (CleanModified ? 1 : 0),
                "syscache=" + (CleanSysCache ? 1 : 0),
                "notif=" + Notif,
                "actualizaciones=" + (UpdateCheck ? 1 : 0)
            });
        }
        catch { }
    }
}

class CleanResult
{
    public long FreedMB;
    public int PctBefore, PctAfter;
}

class TrayApp : ApplicationContext
{
    const string TaskName = "RamCleanerTray";

    NotifyIcon notify;
    System.Windows.Forms.Timer timer;
    Config cfg;
    SynchronizationContext ui;
    ToolStripMenuItem miUsage;
    ToolStripMenuItem miUpdate;
    UpdateInfo available;
    volatile bool checkingUpdate, updating;
    bool balloonIsUpdate;
    DateTime nextUpdateCheck = DateTime.UtcNow.AddSeconds(30); // no frenar el inicio de sesión
    IntPtr prevHIcon = IntPtr.Zero;
    Icon prevIcon;
    volatile bool cleaning;
    DateTime lastClean = DateTime.UtcNow;
    // Umbral: limpia en cuanto el uso lo supera. Se re-arma al bajar del umbral; si sigue
    // por encima tras limpiar, reintenta cada 5 min (limpiar en bucle trabaría el sistema).
    bool thresholdArmed = true;
    DateTime lastThresholdClean = DateTime.MinValue;
    bool keepMenuOpen; // lo activa un clic en una opción para que el menú no se cierre
    Font fontDigits;
    StringFormat sfCenter;
    int iconSize;

    public TrayApp()
    {
        cfg = Config.Load();
        ui = SynchronizationContext.Current;

        EnablePrivilege("SeProfileSingleProcessPrivilege"); // purga standby/modified
        EnablePrivilege("SeIncreaseQuotaPrivilege");        // caché del sistema
        EnablePrivilege("SeDebugPrivilege");                // abrir más procesos

        iconSize = SystemInformation.SmallIconSize.Width;
        if (iconSize < 16) iconSize = 16;
        sfCenter = new StringFormat();
        sfCenter.Alignment = StringAlignment.Center;
        sfCenter.LineAlignment = StringAlignment.Center;
        fontDigits = new Font("Segoe UI", iconSize * 0.72f, FontStyle.Bold, GraphicsUnit.Pixel);

        notify = new NotifyIcon();
        notify.ContextMenuStrip = BuildMenu();
        notify.BalloonTipIcon = ToolTipIcon.Info;
        notify.DoubleClick += delegate { StartClean("manual"); };
        notify.BalloonTipClicked += delegate { if (balloonIsUpdate) StartUpdate(); };
        notify.Visible = true;

        timer = new System.Windows.Forms.Timer();
        timer.Interval = 1200;
        timer.Tick += Tick;
        timer.Start();
        Tick(null, null);
    }

    ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        // Solo visible cuando hay una versión nueva
        miUpdate = new ToolStripMenuItem("Actualizar RamCleaner", null, delegate { StartUpdate(); });
        miUpdate.Font = new Font(miUpdate.Font, FontStyle.Bold);
        miUpdate.Visible = false;
        menu.Items.Add(miUpdate);

        miUsage = new ToolStripMenuItem("RAM: ...");
        miUsage.Enabled = false;
        menu.Items.Add(miUsage);
        menu.Items.Add(new ToolStripSeparator());

        var miClean = new ToolStripMenuItem("Limpiar memoria ahora", null, delegate { StartClean("manual"); });
        miClean.Font = new Font(miClean.Font, FontStyle.Bold);
        menu.Items.Add(miClean);
        menu.Items.Add(new ToolStripSeparator());

        var miWhat = new ToolStripMenuItem("Qué limpiar");
        miWhat.DropDownItems.Add(CheckItem("Working sets de procesos", cfg.CleanWS, delegate(bool v) { cfg.CleanWS = v; }));
        miWhat.DropDownItems.Add(CheckItem("Standby list", cfg.CleanStandby, delegate(bool v) { cfg.CleanStandby = v; }));
        miWhat.DropDownItems.Add(CheckItem("Standby list (baja prioridad)", cfg.CleanStandbyLow, delegate(bool v) { cfg.CleanStandbyLow = v; }));
        miWhat.DropDownItems.Add(CheckItem("Modified page list (escribe al pagefile)", cfg.CleanModified, delegate(bool v) { cfg.CleanModified = v; }));
        miWhat.DropDownItems.Add(CheckItem("Caché de archivos del sistema", cfg.CleanSysCache, delegate(bool v) { cfg.CleanSysCache = v; }));
        menu.Items.Add(miWhat);

        var miAuto = new ToolStripMenuItem("Limpieza automática");
        miAuto.DropDownItems.Add(RadioGroup("Al superar % de uso",
            new int[] { 0, 80, 85, 90, 95 },
            new string[] { "Desactivada", "80%", "85%", "90%", "95%" },
            cfg.Threshold, delegate(int v) { cfg.Threshold = v; }));
        miAuto.DropDownItems.Add(RadioGroup("Cada cierto tiempo",
            new int[] { 0, 15, 30, 60 },
            new string[] { "Desactivado", "Cada 15 min", "Cada 30 min", "Cada 60 min" },
            cfg.IntervalMin, delegate(int v) { cfg.IntervalMin = v; }));
        menu.Items.Add(miAuto);

        menu.Items.Add(RadioGroup("Notificaciones",
            new int[] { 0, 1, 2, 3 },
            new string[] { "Siempre", "No durante juegos", "Solo limpiezas manuales", "Nunca" },
            cfg.Notif, delegate(int v) { cfg.Notif = v; }));

        var miStart = new ToolStripMenuItem("Iniciar con Windows");
        miStart.Checked = TaskExists();
        miStart.Tag = OptionTag;
        miStart.Click += delegate
        {
            if (miStart.Checked)
            {
                RunSchtasks("/Delete /TN \"" + TaskName + "\" /F");
                miStart.Checked = TaskExists();
            }
            else
            {
                CreateStartupTask();
                miStart.Checked = TaskExists();
            }
        };
        menu.Items.Add(miStart);

        var miUpd = new ToolStripMenuItem("Actualizaciones");
        miUpd.DropDownItems.Add(new ToolStripMenuItem("Buscar actualizaciones ahora", null, delegate { CheckForUpdates(true); }));
        miUpd.DropDownItems.Add(CheckItem("Avisar cuando haya una versión nueva", cfg.UpdateCheck, delegate(bool v) { cfg.UpdateCheck = v; }));
        miUpd.DropDownItems.Add(new ToolStripSeparator());
        miUpd.DropDownItems.Add(new ToolStripMenuItem("Acerca de RamCleaner " + AppInfo.Version, null, delegate { ShowAbout(); }));
        menu.Items.Add(miUpd);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem("Abrir log", null, delegate
        {
            try
            {
                string log = LogPath();
                if (!File.Exists(log)) File.WriteAllText(log, "");
                Process.Start(log);
            }
            catch { }
        }));
        menu.Items.Add(new ToolStripMenuItem("Salir", null, delegate { Quit(); }));
        KeepOpenOnOptions(menu);
        return menu;
    }

    // WinForms cierra todo el menú al hacer clic en un elemento (antes incluso de lanzar su
    // Click). Las opciones llevan OptionTag: ItemClicked llega antes del cierre y lo cancela.
    // Las acciones (Limpiar, Abrir log, Salir...) sí cierran el menú.
    static readonly object OptionTag = new object();

    void KeepOpenOnOptions(ToolStripDropDown dd)
    {
        dd.ItemClicked += delegate(object s, ToolStripItemClickedEventArgs e)
        {
            if (e.ClickedItem.Tag == OptionTag) HoldMenu();
        };
        dd.Closing += delegate(object s, ToolStripDropDownClosingEventArgs e)
        {
            if (keepMenuOpen && e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true;
        };
        foreach (ToolStripItem it in dd.Items)
        {
            var mi = it as ToolStripMenuItem;
            if (mi != null && mi.HasDropDownItems) KeepOpenOnOptions(mi.DropDown);
        }
    }

    void HoldMenu()
    {
        keepMenuOpen = true;
        ui.Post(delegate(object o) { keepMenuOpen = false; }, null); // tras procesar este clic
    }

    void Quit()
    {
        timer.Stop();
        notify.Visible = false;
        notify.Dispose();
        if (prevHIcon != IntPtr.Zero) Native.DestroyIcon(prevHIcon);
        ExitThread();
    }

    void Balloon(string text, ToolTipIcon icon, bool isUpdate)
    {
        balloonIsUpdate = isUpdate;
        notify.BalloonTipTitle = "RamCleaner";
        notify.BalloonTipText = text;
        notify.BalloonTipIcon = icon;
        notify.ShowBalloonTip(isUpdate ? 10000 : 3000);
    }

    void ShowAbout()
    {
        var r = MessageBox.Show(
            "RamCleaner " + AppInfo.Version + "\r\n" +
            "Limpiador de RAM y vigilante de picos de CPU para Windows 10/11.\r\n\r\n" +
            "Código abierto bajo licencia MIT.\r\n" + AppInfo.Repo + "\r\n\r\n" +
            "¿Abrir la página del proyecto en el navegador?",
            "Acerca de RamCleaner", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (r == DialogResult.Yes) { try { Process.Start(AppInfo.Repo); } catch { } }
    }

    // ---------- actualizaciones ----------

    void CheckForUpdates(bool manual)
    {
        if (checkingUpdate || updating) return;
        checkingUpdate = true;
        nextUpdateCheck = DateTime.UtcNow.AddHours(12);
        ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            UpdateInfo info = null;
            string error = null;
            try { info = Updater.FetchLatest(); }
            catch (Exception ex) { error = ex.Message; }
            ui.Post(delegate(object o)
            {
                checkingUpdate = false;
                if (info == null)
                {
                    Log("[update] no se pudo comprobar: " + (error ?? "respuesta inesperada de GitHub"));
                    if (manual) Balloon("No se pudo comprobar si hay actualizaciones. Revisa tu conexión a Internet.", ToolTipIcon.Warning, false);
                    return;
                }
                if (info.Version > Updater.Current)
                {
                    available = info;
                    miUpdate.Text = "Actualizar a RamCleaner " + Updater.Pretty(info.Version);
                    miUpdate.Enabled = true;
                    miUpdate.Visible = true;
                    Log("[update] disponible " + Updater.Pretty(info.Version) + " (actual " + AppInfo.Version + ")");
                    Balloon("Hay una versión nueva: " + Updater.Pretty(info.Version) + ". Haz clic aquí para actualizar.", ToolTipIcon.Info, true);
                }
                else if (manual)
                {
                    Balloon("Ya tienes la última versión (" + AppInfo.Version + ").", ToolTipIcon.Info, false);
                }
            }, null);
        });
    }

    // Descarga el Setup nuevo y lo ejecuta en modo silencioso: cierra esta instancia,
    // reemplaza los archivos conservando config.ini y vuelve a abrir RamCleaner.
    void StartUpdate()
    {
        if (updating || available == null) return;
        if (available.DownloadUrl == null)
        {
            try { Process.Start(available.PageUrl); } catch { }
            return;
        }
        var r = MessageBox.Show(
            "Se descargará RamCleaner " + Updater.Pretty(available.Version) + " desde GitHub y se instalará sobre la versión actual.\r\n" +
            "RamCleaner se cerrará un momento y volverá a abrirse solo. Tu configuración se conserva.\r\n\r\n" +
            "¿Continuar?",
            "Actualizar RamCleaner", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;

        updating = true;
        miUpdate.Enabled = false;
        miUpdate.Text = "Descargando actualización...";
        string url = available.DownloadUrl;
        ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            string file = null;
            string error = null;
            try { file = Updater.Download(url); }
            catch (Exception ex) { error = ex.Message; }
            ui.Post(delegate(object o)
            {
                if (file == null)
                {
                    updating = false;
                    miUpdate.Enabled = true;
                    miUpdate.Text = "Actualizar a RamCleaner " + Updater.Pretty(available.Version);
                    Log("[update] descarga fallida: " + error);
                    Balloon("No se pudo descargar la actualización. Inténtalo más tarde o descárgala desde GitHub.", ToolTipIcon.Warning, false);
                    return;
                }
                Log("[update] instalando " + Updater.Pretty(available.Version) + " desde " + file);
                try
                {
                    var psi = new ProcessStartInfo(file, "/SILENT /NORESTART /SP-");
                    psi.UseShellExecute = true; // hereda la elevación de este proceso: sin segundo UAC
                    Process.Start(psi);
                }
                catch (Exception ex)
                {
                    updating = false;
                    miUpdate.Enabled = true;
                    miUpdate.Text = "Actualizar a RamCleaner " + Updater.Pretty(available.Version);
                    Log("[update] no se pudo iniciar el instalador: " + ex.Message);
                    Balloon("No se pudo iniciar el instalador. Descárgalo manualmente desde GitHub.", ToolTipIcon.Warning, false);
                    return;
                }
                Quit();
            }, null);
        });
    }

    ToolStripMenuItem CheckItem(string text, bool val, Action<bool> set)
    {
        var mi = new ToolStripMenuItem(text);
        mi.Checked = val;
        mi.CheckOnClick = true;
        mi.Tag = OptionTag;
        mi.CheckedChanged += delegate { set(mi.Checked); cfg.Save(); };
        return mi;
    }

    ToolStripMenuItem RadioGroup(string title, int[] values, string[] labels, int current, Action<int> set)
    {
        var parent = new ToolStripMenuItem(title);
        for (int i = 0; i < values.Length; i++)
        {
            int v = values[i];
            var mi = new ToolStripMenuItem(labels[i]);
            mi.Checked = v == current;
            mi.Tag = OptionTag;
            mi.Click += delegate
            {
                foreach (ToolStripMenuItem sib in parent.DropDownItems) sib.Checked = false;
                mi.Checked = true;
                set(v);
                cfg.Save();
            };
            parent.DropDownItems.Add(mi);
        }
        return parent;
    }

    void Tick(object s, EventArgs e)
    {
        var m = new Native.MEMORYSTATUSEX();
        if (!Native.GlobalMemoryStatusEx(m)) return;
        int pct = (int)m.dwMemoryLoad;

        UpdateIcon(pct);
        string txt = string.Format("RAM {0}% — {1:F1}/{2:F1} GB", pct,
            (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0, m.ullTotalPhys / 1073741824.0);
        miUsage.Text = txt;
        if (txt.Length > 63) txt = txt.Substring(0, 63);
        notify.Text = txt;

        if (cfg.UpdateCheck && !checkingUpdate && !updating && DateTime.UtcNow >= nextUpdateCheck)
            CheckForUpdates(false);

        if (pct < cfg.Threshold) thresholdArmed = true;
        if (cleaning) return;
        double sinceThreshold = (DateTime.UtcNow - lastThresholdClean).TotalMinutes;
        if (cfg.Threshold > 0 && pct >= cfg.Threshold &&
            (thresholdArmed ? sinceThreshold >= 1 : sinceThreshold >= 5))
        {
            thresholdArmed = false;
            lastThresholdClean = DateTime.UtcNow;
            StartClean(string.Format("auto {0}%", pct));
        }
        else if (cfg.IntervalMin > 0 && (DateTime.UtcNow - lastClean).TotalMinutes >= cfg.IntervalMin)
            StartClean("intervalo");
    }

    void UpdateIcon(int pct)
    {
        if (pct > 99) pct = 99;
        bool danger = cfg.Threshold > 0 && pct >= cfg.Threshold;
        using (var bmp = new Bitmap(iconSize, iconSize))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                using (var bg = new SolidBrush(danger ? Color.FromArgb(196, 43, 28) : Color.FromArgb(43, 43, 43)))
                    g.FillRectangle(bg, 0, 0, iconSize, iconSize);
                g.DrawString(pct.ToString(), fontDigits, Brushes.White,
                    new RectangleF(0, 1f, iconSize, iconSize), sfCenter);
            }
            IntPtr h = bmp.GetHicon();
            Icon ic = Icon.FromHandle(h);
            notify.Icon = ic;
            if (prevHIcon != IntPtr.Zero) Native.DestroyIcon(prevHIcon);
            if (prevIcon != null) prevIcon.Dispose();
            prevHIcon = h;
            prevIcon = ic;
        }
    }

    void StartClean(string reason)
    {
        if (cleaning) return;
        cleaning = true;
        lastClean = DateTime.UtcNow;
        bool manual = reason == "manual";
        ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            CleanResult r = DoClean(cfg, reason);
            ui.Post(delegate(object o)
            {
                bool show =
                    cfg.Notif == 0 ||
                    (cfg.Notif == 1 && (manual || !NotifBlocked())) ||
                    (cfg.Notif == 2 && manual);
                if (show)
                {
                    Balloon(r.FreedMB > 0
                        ? string.Format("Liberados {0} MB (uso {1}% → {2}%)", r.FreedMB, r.PctBefore, r.PctAfter)
                        : string.Format("Sin cambio apreciable (uso {0}% → {1}%)", r.PctBefore, r.PctAfter),
                        ToolTipIcon.Info, false);
                }
                cleaning = false;
            }, null);
        });
    }

    // modo -clean (CLI): misma config y mismo log que el tray, sin UI
    public static void OneShotClean()
    {
        EnablePrivilege("SeProfileSingleProcessPrivilege");
        EnablePrivilege("SeIncreaseQuotaPrivilege");
        EnablePrivilege("SeDebugPrivilege");
        DoClean(Config.Load(), "cli");
    }

    static CleanResult DoClean(Config cfg, string reason)
    {
        var res = new CleanResult();
        var m = new Native.MEMORYSTATUSEX();
        Native.GlobalMemoryStatusEx(m);
        res.PctBefore = (int)m.dwMemoryLoad;
        ulong beforeMB = m.ullAvailPhys / 1048576UL;
        var parts = new List<string>();

        if (cfg.CleanWS)
        {
            // No tocar el proceso en primer plano (un juego se congelaría al re-paginar)
            uint fgPid = 0;
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out fgPid);
            int ok = 0, skip = 0;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if ((uint)p.Id == fgPid) { skip++; continue; }
                    if (Native.EmptyWorkingSet(p.Handle)) ok++; else skip++;
                }
                catch { skip++; }
                finally { p.Dispose(); }
            }
            parts.Add(string.Format("ws {0}/{1}", ok, skip));
        }
        if (cfg.CleanModified) parts.Add("modified " + Purge(3));       // MemoryFlushModifiedList
        if (cfg.CleanStandbyLow) parts.Add("standby-low " + Purge(5));  // MemoryPurgeLowPriorityStandbyList
        if (cfg.CleanStandby) parts.Add("standby " + Purge(4));         // MemoryPurgeStandbyList
        if (cfg.CleanSysCache)
            parts.Add("syscache " + (Native.SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0) ? "OK" : "error"));

        Native.GlobalMemoryStatusEx(m);
        res.PctAfter = (int)m.dwMemoryLoad;
        ulong afterMB = m.ullAvailPhys / 1048576UL;
        res.FreedMB = (long)afterMB - (long)beforeMB;

        Log(string.Format("[{0}] libre {1} -> {2} MB ({3}{4} MB) | uso {5}% -> {6}% | {7}",
            reason, beforeMB, afterMB, res.FreedMB >= 0 ? "+" : "", res.FreedMB,
            res.PctBefore, res.PctAfter, string.Join(" | ", parts.ToArray())));
        return res;
    }

    static string Purge(int cmd)
    {
        int c = cmd;
        int st = Native.NtSetSystemInformation(80, ref c, 4); // SystemMemoryListInformation
        return st == 0 ? "OK" : "error 0x" + st.ToString("X8");
    }

    static string LogPath()
    {
        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RamCleaner.log");
    }

    static void Log(string msg)
    {
        try
        {
            string log = LogPath();
            var fi = new FileInfo(log);
            if (fi.Exists && fi.Length > 512 * 1024) fi.Delete();
            File.AppendAllText(log, string.Format("{0:yyyy-MM-dd HH:mm:ss}  {1}{2}", DateTime.Now, msg, Environment.NewLine));
        }
        catch { }
    }

    static bool EnablePrivilege(string name)
    {
        IntPtr tok;
        if (!Native.OpenProcessToken(Process.GetCurrentProcess().Handle, 0x28, out tok)) return false; // ADJUST_PRIVILEGES | QUERY
        try
        {
            Native.TokPriv1Luid tp;
            tp.Count = 1;
            tp.Attr = 2; // SE_PRIVILEGE_ENABLED
            if (!Native.LookupPrivilegeValue(null, name, out tp.Luid)) return false;
            return Native.AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero)
                && Marshal.GetLastWin32Error() == 0;
        }
        finally { Native.CloseHandle(tok); }
    }

    // Registra la tarea de arranque vía XML: schtasks /Create a secas hereda un
    // ExecutionTimeLimit de 72 h (mataría el tray al tercer día) y almacena la ruta
    // sin comillas (rompe autostart si hay espacios). El XML controla ambas cosas.
    static bool CreateStartupTask()
    {
        try
        {
            string user = System.Security.SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string cmd = System.Security.SecurityElement.Escape("\"" + Application.ExecutablePath + "\"");
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <Triggers>\r\n" +
                "    <LogonTrigger>\r\n" +
                "      <Enabled>true</Enabled>\r\n" +
                "      <UserId>" + user + "</UserId>\r\n" +
                "      <Delay>PT10S</Delay>\r\n" +
                "    </LogonTrigger>\r\n" +
                "  </Triggers>\r\n" +
                "  <Principals>\r\n" +
                "    <Principal id=\"Author\">\r\n" +
                "      <UserId>" + user + "</UserId>\r\n" +
                "      <LogonType>InteractiveToken</LogonType>\r\n" +
                "      <RunLevel>HighestAvailable</RunLevel>\r\n" +
                "    </Principal>\r\n" +
                "  </Principals>\r\n" +
                "  <Settings>\r\n" +
                "    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n" +
                "    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n" +
                "    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n" +
                "    <AllowHardTerminate>false</AllowHardTerminate>\r\n" +
                "    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n" +
                "    <Enabled>true</Enabled>\r\n" +
                "  </Settings>\r\n" +
                "  <Actions Context=\"Author\">\r\n" +
                "    <Exec>\r\n" +
                "      <Command>" + cmd + "</Command>\r\n" +
                "    </Exec>\r\n" +
                "  </Actions>\r\n" +
                "</Task>\r\n";
            string tmp = Path.Combine(Path.GetTempPath(), "RamCleanerTray-task.xml");
            File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
            bool ok = RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F");
            try { File.Delete(tmp); } catch { }
            return ok;
        }
        catch { return false; }
    }

    static bool RunSchtasks(string args)
    {
        try
        {
            var psi = new ProcessStartInfo("schtasks.exe", args);
            psi.CreateNoWindow = true;
            psi.UseShellExecute = false;
            using (var p = Process.Start(psi))
            {
                p.WaitForExit(15000);
                return p.HasExited && p.ExitCode == 0;
            }
        }
        catch { return false; }
    }

    // true si el sistema está en juego/pantalla completa/presentación (Windows no aceptaría notificaciones)
    static bool NotifBlocked()
    {
        int s;
        if (Native.SHQueryUserNotificationState(out s) != 0) return false; // ante la duda, mostrar
        return s != 5; // QUNS_ACCEPTS_NOTIFICATIONS
    }

    static bool TaskExists()
    {
        return RunSchtasks("/Query /TN \"" + TaskName + "\"");
    }
}

static class Program
{
    static Mutex mtx;

    [STAThread]
    static void Main(string[] args)
    {
        // modo CLI: limpieza silenciosa de un disparo y salir (antes era un exe aparte)
        if (args.Length > 0 && (args[0].Equals("-clean", StringComparison.OrdinalIgnoreCase)
                             || args[0].Equals("/clean", StringComparison.OrdinalIgnoreCase)))
        {
            TrayApp.OneShotClean();
            return;
        }

        bool created;
        mtx = new Mutex(true, "RamCleanerTray_single_instance", out created);
        if (!created) return; // ya hay una instancia corriendo
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // UIPI bloquea TaskbarCreated hacia procesos elevados: sin este filtro el icono
        // no reaparece si explorer se reinicia, ni cuando el logon arranca antes que la taskbar
        Native.ChangeWindowMessageFilter(Native.RegisterWindowMessage("TaskbarCreated"), 1); // MSGFLT_ADD
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        Application.Run(new TrayApp());
        GC.KeepAlive(mtx);
    }
}
