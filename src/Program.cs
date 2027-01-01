// Startup, tray, saving, and reacting to sleep and shutdown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("TallyPane")]
[assembly: AssemblyProduct("TallyPane")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]

namespace TallyPane
{
    static class Program
    {
        public const string Name = "TallyPane";

        // Errors are shown and written next to the program, so it never disappears silently.
        static void Report(object error)
        {
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error-log.txt");
            try { File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + error + "\r\n\r\n", Encoding.UTF8); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            MessageBox.Show(Lang.T("Something went wrong. Details are in the file") + "\n" + file + "\n\n" + error, Program.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        [STAThread]
        static void Main()
        {
            AppDomain.CurrentDomain.UnhandledException += delegate(object o, UnhandledExceptionEventArgs e) { Report(e.ExceptionObject); };
            Run();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Run()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            bool first;
            using (Mutex one = new Mutex(true, "Local\\TallyPane", out first))
            using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\TallyPaneShow"))
            {
                if (!first) { show.Set(); return; } // already running: just show the widget
                Native.EnableDpi();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = Math.Max(1f, g.DpiX / 96f);
                Settings settings = new Settings(Path.Combine(Path.Combine(dir, "data"), "settings.txt"));
                App app;
                try { app = new App(dir, settings); }
                catch (Exception e)
                {
                    if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                    MessageBox.Show(Lang.T("The data file could not be opened. Nothing was changed, please start the program again.") + "\n\n" + e.Message, Program.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.ShowFromOtherThread(); }, null, -1, false);
                Application.Run(app);
                wait.Unregister(null);
                GC.KeepAlive(one);
            }
        }
    }

    sealed class App : ApplicationContext
    {
        const int SaveEveryMs = 30000, ExcelEveryMs = 300000;
        readonly string dataFile, excelFile;
        readonly Settings settings;
        readonly Tracker tracker;
        readonly Widget widget;
        readonly SystemWindow system;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Icon[] icons = new Icon[Journal.MaxActive + 1]; // 0: paused, then by color
        readonly Icon appIcon;
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer desktop = new System.Windows.Forms.Timer();
        readonly Native.WinEventProc onForeground;
        IntPtr hook;
        CalendarWindow calendar;
        bool dataDirty, excelDirty, ended, asking;
        long lastSave, lastExcelTry = -ExcelEveryMs;

        public App(string dir, Settings settings)
        {
            this.settings = settings;
            dataFile = Path.Combine(Path.Combine(dir, "data"), "time-data.txt");
            excelFile = Path.Combine(dir, "TallyPane.xlsx");
            string notice;
            tracker = new Tracker(Store.Load(dataFile, out notice), delegate { return DateTime.Now; }, Native.MonoMs, Native.AwakeMs);
            tracker.DayChanged += delegate { dataDirty = excelDirty = true; lastExcelTry = -ExcelEveryMs; };

            appIcon = Theme.TrayIcon(0, 32);
            widget = new Widget(tracker);
            widget.StartClicked += Start;
            widget.PauseClicked += Pause;
            widget.AddClicked += AddTimer;
            widget.RenameClicked += RenameTimer;
            widget.DeleteClicked += DeleteTimer;
            widget.EraseClicked += EraseTimer;
            widget.CalendarClicked += OpenCalendar;
            widget.HideClicked += HideWidget;
            widget.Moved += delegate { settings.X = widget.Left; settings.Y = widget.Top; settings.Save(); };
            Place();

            system = new SystemWindow(this);
            BuildMenu();
            tray.Icon = TrayIcon();
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowWidget(); };
            tray.Visible = true;

            clock.Tick += delegate { Tick(); };
            desktop.Tick += delegate { WatchDesktop(); };
            onForeground = delegate { ForegroundChanged(); };
            if (Native.IsWindows) hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, onForeground, 0, 0, 0);

            ShowWidget();
            dataDirty = excelDirty = true;
            Changed();
            Autostart.RepairIfMoved();
            if (notice != null) MessageBox.Show(notice, Program.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // ---------- timers ----------

        void Start(int id) { tracker.Start(id); dataDirty = excelDirty = true; Changed(); }
        void Pause() { tracker.Pause(); dataDirty = excelDirty = true; Changed(); }

        // Never open a second question on top of the first one.
        bool Busy() { return asking || ended; }

        Rectangle Near() { return widget.Visible ? widget.Bounds : Screen.PrimaryScreen.WorkingArea; }

        void AddTimer()
        {
            if (Busy() || tracker.Journal.Active().Count >= Journal.MaxActive) return;
            asking = true;
            bool ok = Dialog.AskName(Near(), Lang.T("New timer"), Lang.T("Add"), "", delegate(string name)
            {
                string error;
                tracker.Journal.Create(name, out error);
                return error;
            });
            asking = false;
            if (ok) TimersChanged();
        }

        void RenameTimer(int id)
        {
            if (Busy()) return;
            asking = true;
            bool ok = Dialog.AskName(Near(), Lang.T("Rename timer"), Lang.T("Save"), tracker.Journal.ById(id).Name, delegate(string name) { return tracker.Journal.Rename(id, name); });
            asking = false;
            if (ok) TimersChanged();
        }

        void DeleteTimer(int id)
        {
            if (Busy()) return;
            TimerInfo t = tracker.Journal.ById(id);
            asking = true;
            bool ok = Dialog.Confirm(Near(), Lang.T("Delete timer"),
                string.Format(Lang.T("Remove \"{0}\" from the widget?"), t.Name) + "\n\n"
                + Lang.T("Its time stays in the calendar and in Excel. If you later add a timer with the same name, it continues this history."),
                Lang.T("Delete"));
            asking = false;
            if (!ok) return;
            tracker.Delete(id);
            TimersChanged();
        }

        void EraseTimer(int id)
        {
            if (Busy()) return;
            tracker.Advance();
            TimerInfo t = tracker.Journal.ById(id);
            long ms; int days;
            tracker.Journal.Usage(id, out ms, out days);
            asking = true;
            bool ok = Dialog.Confirm(Near(), Lang.T("Erase forever"),
                string.Format(Lang.T("Erase \"{0}\" with all its history?"), t.Name) + "\n\n"
                + string.Format(Lang.T("Its Excel column and all its time in the calendar will be gone: {0} (days with entries: {1}). This cannot be undone."), TimeText.Full(ms), days),
                Lang.T("Erase"));
            asking = false;
            if (!ok) return;
            tracker.Erase(id);
            TimersChanged();
        }

        void TimersChanged()
        {
            dataDirty = excelDirty = true;
            widget.Rebuild();
            Place();
            if (calendar != null) calendar.TimersChanged();
            Changed();
        }

        public void Changed()
        {
            lastExcelTry = -ExcelEveryMs; // after a user action, try to update the workbook right away
            Persist(true);
            widget.Invalidate();
            UpdateAll();
            Schedule();
        }

        void Tick()
        {
            DateTime day = tracker.Today;
            bool ran = tracker.Running != Tracker.None;
            bool slept = tracker.Advance();
            if (Native.IsWindows && !desktop.Enabled) ForegroundChanged(); // fallback in case the event never arrived
            if (ran) dataDirty = excelDirty = true;
            if (slept || day != tracker.Today) { Changed(); return; }
            Persist(false);
            UpdateAll();
            Schedule();
        }

        void Schedule()
        {
            clock.Stop();
            if (ended) return;
            double toMidnight = (DateTime.Today.AddDays(1) - DateTime.Now).TotalMilliseconds + 20;
            double ms = 30000;
            if (tracker.Running != Tracker.None)
                ms = widget.Visible || calendar != null ? 1005 - tracker.Get(tracker.Today, tracker.Running) % 1000 : 5000;
            clock.Interval = (int)Math.Max(15, Math.Min(ms, toMidnight));
            clock.Start();
        }

        void UpdateAll()
        {
            TimerInfo r = tracker.Journal.ById(tracker.Running);
            Icon icon = TrayIcon();
            if (tray.Icon != icon) tray.Icon = icon;
            string t = r == null ? Program.Name + ": " + Lang.T("paused") : r.Name + "  " + TimeText.Short(tracker.Get(tracker.Today, r.Id));
            if (tray.Text != t) tray.Text = t;
            if (widget.Visible) widget.RefreshRunning();
            if (calendar != null) { calendar.RefreshAll(); calendar.SetStatus(excelDirty && lastExcelFailed ? Lang.T("The workbook is open in Excel. It will update once you close it.") : ""); }
        }

        Icon TrayIcon()
        {
            TimerInfo r = tracker.Journal.ById(tracker.Running);
            int i = r == null ? 0 : r.Color + 1;
            return icons[i] ?? (icons[i] = Theme.TrayIcon(i - 1, SystemInformation.SmallIconSize.Width));
        }

        bool lastExcelFailed;

        void Persist(bool now)
        {
            long t = Native.MonoMs();
            if (dataDirty && (now || t - lastSave >= SaveEveryMs))
            {
                lastSave = t;
                try { Store.Save(dataFile, tracker.Journal); dataDirty = false; if (widget.Warning != null) { widget.Warning = null; widget.Invalidate(); } }
                catch (Exception e)
                {
                    if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                    widget.Warning = Lang.T("Cannot save the data file");
                    widget.Invalidate();
                }
            }
            bool due = lastExcelFailed ? t - lastExcelTry >= SaveEveryMs : t - lastExcelTry >= ExcelEveryMs || tracker.Running == Tracker.None;
            if (excelDirty && due)
            {
                lastExcelTry = t;
                try { ExcelFile.Save(excelFile, tracker.Journal); excelDirty = false; lastExcelFailed = false; }
                catch (Exception e)
                {
                    if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                    lastExcelFailed = true; // the workbook is open: try again in half a minute
                }
            }
        }

        // ---------- system events ----------

        public void Sleep() { Pause(); }
        public void Wake() { Tick(); }

        public void EndSession() { if (!ended) { tracker.Pause(); dataDirty = excelDirty = true; lastExcelTry = -ExcelEveryMs; Persist(true); } }

        public void ScreensChanged() { Place(); }

        void ForegroundChanged()
        {
            if (!widget.Visible) { desktop.Stop(); return; }
            fastChecks = 8;
            desktop.Interval = 60;
            desktop.Start();
            CheckDesktop();
        }

        int fastChecks;

        void WatchDesktop()
        {
            if (!widget.Visible) { desktop.Stop(); return; }
            bool watch = CheckDesktop();
            if (fastChecks > 0) { fastChecks--; return; }
            if (!watch) desktop.Stop(); else if (desktop.Interval != 500) desktop.Interval = 500;
        }

        /// Rise only when the desktop itself is active. Our own menus and windows do not push a raised widget back down.
        bool CheckDesktop()
        {
            IntPtr f = Native.GetForegroundWindow();
            bool onDesktop = Native.IsDesktop(f);
            bool keep = onDesktop || widget.IsRaised && (f == IntPtr.Zero || Native.IsOurs(f));
            widget.SetRaised(keep && Native.DesktopIsRaised(system.Handle));
            return onDesktop || widget.IsRaised;
        }

        // ---------- windows ----------

        void Place()
        {
            Rectangle a = Screen.PrimaryScreen.WorkingArea;
            Point p = new Point(a.Right - widget.Width - Theme.S(24), a.Top + Theme.S(24));
            if (settings.X.HasValue && settings.Y.HasValue)
            {
                Rectangle w = new Rectangle(settings.X.Value, settings.Y.Value, widget.Width, widget.Height);
                a = Screen.FromRectangle(w).WorkingArea;
                p = new Point(Math.Max(a.Left, Math.Min(w.X, a.Right - w.Width)), Math.Max(a.Top, Math.Min(w.Y, a.Bottom - w.Height)));
            }
            widget.Location = p;
        }

        void ShowWidget()
        {
            if (!widget.Visible) widget.Show();
            widget.Sink();
            ForegroundChanged();
            Tick();
        }

        void HideWidget() { widget.Sink(); widget.Hide(); Schedule(); }

        public void ShowFromOtherThread()
        {
            try { widget.BeginInvoke(new Action(ShowWidget)); } catch (InvalidOperationException) { }
        }

        void OpenCalendar()
        {
            if (calendar == null)
            {
                calendar = new CalendarWindow(tracker, appIcon);
                calendar.Edited += delegate { dataDirty = excelDirty = true; Changed(); };
                calendar.OpenExcel += OpenExcel;
                calendar.FormClosed += delegate { calendar.Dispose(); calendar = null; Schedule(); };
                calendar.Show();
            }
            if (calendar.WindowState == FormWindowState.Minimized) calendar.WindowState = FormWindowState.Normal;
            calendar.Activate();
            Tick();
        }

        void OpenExcel()
        {
            tracker.Advance();
            if (tracker.Running != Tracker.None) excelDirty = true;
            lastExcelTry = -ExcelEveryMs;
            Persist(true);
            if (!File.Exists(excelFile)) return;
            try { Process.Start(excelFile); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show(Lang.T("No program is set up to open .xlsx files.") + "\n\n" + excelFile, Program.Name); }
        }

        // ---------- tray ----------

        void BuildMenu()
        {
            ContextMenu m = new ContextMenu();
            FillMenu(m);
            m.Popup += delegate { FillMenu(m); };
            tray.ContextMenu = m;
        }

        void FillMenu(ContextMenu m)
        {
            m.MenuItems.Clear();
            foreach (TimerInfo t in tracker.Journal.Active())
            {
                int id = t.Id;
                MenuItem item = m.MenuItems.Add(t.Name.Replace("&", "&&") + "\t" + TimeText.Full(tracker.Get(tracker.Today, id)),
                    delegate { if (tracker.Running == id) Pause(); else if (tracker.Journal.ById(id) != null) Start(id); });
                item.Checked = tracker.Running == id;
            }
            if (m.MenuItems.Count > 0) m.MenuItems.Add("-");
            m.MenuItems.Add(Lang.T("Add a timer\u2026"), delegate { AddTimer(); }).Enabled = !asking && tracker.Journal.Active().Count < Journal.MaxActive;
            m.MenuItems.Add(widget.Visible ? Lang.T("Hide widget") : Lang.T("Show widget"), delegate { if (widget.Visible) HideWidget(); else ShowWidget(); });
            m.MenuItems.Add(Lang.T("Calendar"), delegate { OpenCalendar(); });
            m.MenuItems.Add(Lang.T("Open Excel"), delegate { OpenExcel(); });
            m.MenuItems.Add("-");
            MenuItem language = m.MenuItems.Add(Lang.T("Language"));
            foreach (string code in Lang.Codes)
            {
                string c = code;
                MenuItem item = language.MenuItems.Add(Lang.NameOf(c), delegate { SetLanguage(c); });
                item.RadioCheck = true;
                item.Checked = Lang.Code == c;
            }
            m.MenuItems.Add(Lang.T("Start with Windows"), delegate { ToggleAutostart(); }).Checked = Autostart.Enabled;
            m.MenuItems.Add("-");
            m.MenuItems.Add(Lang.T("Exit"), delegate { Quit(); });
        }

        void SetLanguage(string code)
        {
            if (Lang.Code == code) return;
            Lang.Code = code;
            settings.Save();
            widget.ApplyLanguage();
            if (calendar != null)
            {
                DateTime day = calendar.SelectedDay;
                Rectangle at = calendar.WindowState == FormWindowState.Normal ? calendar.Bounds : calendar.RestoreBounds;
                calendar.Close();
                OpenCalendar();
                calendar.Location = at.Location;
                calendar.GoTo(day);
            }
            UpdateAll();
        }

        void ToggleAutostart()
        {
            try { Autostart.Set(!Autostart.Enabled); }
            catch (Exception e) { MessageBox.Show(Lang.T("Could not change the startup setting.") + "\n\n" + (e.InnerException ?? e).Message, Program.Name); }
        }

        void Quit()
        {
            EndSession();
            if (dataDirty && MessageBox.Show(Lang.T("The data file was not saved. If you exit now, the latest time may be lost. Exit anyway?"), Program.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) { Changed(); return; }
            ended = true;
            clock.Stop(); desktop.Stop();
            if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            tray.Visible = false;
            tray.Dispose();
            system.DestroyHandle();
            ExitThread();
        }
    }

    /// Hidden window: receives sleep, shutdown and display events, and marks the bottom of the window stack.
    sealed class SystemWindow : NativeWindow
    {
        readonly App app;
        public SystemWindow(App app)
        {
            this.app = app;
            CreateParams p = new CreateParams();
            p.Caption = "TallyPaneMarker";
            p.Style = unchecked((int)0x80000000);
            p.ExStyle = 0x80 | 0x08000000;
            CreateHandle(p);
            Native.SetZ(Handle, Native.Bottom);
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case 0x218: // WM_POWERBROADCAST
                    if ((int)m.WParam == 4) app.Sleep();
                    else if ((int)m.WParam == 0x12) app.Wake();
                    break;
                case 0x16: if (m.WParam != IntPtr.Zero) app.EndSession(); break; // WM_ENDSESSION
                case 0x1E: app.Wake(); break;          // the clock was changed
                case 0x7E: app.ScreensChanged(); break; // the display changed
            }
            base.WndProc(ref m);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLink // Windows defines the method order
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr findData, uint flags);
        void GetIDList(out IntPtr idl);
        void SetIDList(IntPtr idl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int max);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int max);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int max);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int cmd);
        void SetShowCmd(int cmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int max, out int icon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int icon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(IntPtr hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    /// A shortcut in the current user's Startup folder. The registry is never touched.
    static class Autostart
    {
        static readonly string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "TallyPane.lnk");
        public static bool Enabled { get { return File.Exists(Link); } }

        static string Target()
        {
            IShellLink l = (IShellLink)new ShellLink();
            ((IPersistFile)l).Load(Link, 0);
            StringBuilder to = new StringBuilder(1024);
            l.GetPath(to, to.Capacity, IntPtr.Zero, 0);
            return to.ToString();
        }

        public static void Set(bool on)
        {
            if (!on) { File.Delete(Link); return; }
            IShellLink s = (IShellLink)new ShellLink();
            s.SetPath(Application.ExecutablePath);
            s.SetWorkingDirectory(Path.GetDirectoryName(Application.ExecutablePath));
            ((IPersistFile)s).Save(Link, true);
        }

        /// If the program folder was moved, the shortcut points to the old place: update it.
        public static void RepairIfMoved()
        {
            if (!Native.IsWindows || !Enabled) return;
            try
            {
                if (!string.Equals(Target(), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) Set(true);
            }
            catch (Exception) { } // starting with Windows is not critical for keeping time
        }
    }
}
