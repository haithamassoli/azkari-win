using System;
using System.Collections.Generic;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace Azkari;

public partial class App : Application
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int dwProcessId);
    const int ATTACH_PARENT_PROCESS = -1;

    Mutex? _mutex;
    Forms.NotifyIcon _tray = null!;
    Forms.ToolStripMenuItem _pauseItem = null!;
    Forms.ToolStripMenuItem _startupItem = null!;
    DispatcherTimer _timer = null!;
    Settings _settings = null!;
    List<Dhikr> _azkar = null!;
    Dhikr? _last;
    PopupWindow? _popup;
    ManagerWindow? _manager;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // `Azkari.exe --selftest` runs the logic self-checks and exits.
        if (e.Args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            var (ok, report) = Store.SelfTest();
            AttachConsole(ATTACH_PARENT_PROCESS);
            Console.WriteLine(report);
            Shutdown(ok ? 0 : 1);
            return;
        }

        _mutex = new Mutex(true, @"Local\Azkari_SingleInstance_v1", out bool created);
        if (!created) { Shutdown(); return; }   // already running

        _settings = Store.LoadSettings();
        _azkar = Store.LoadAzkar();

        SetupTray();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(Math.Max(1, _settings.IntervalMinutes)) };
        _timer.Tick += (_, _) => ShowPopup();
        if (_settings.Enabled) _timer.Start();

        _tray.ShowBalloonTip(3000, "أذكاري",
            $"يعمل في الخلفية — تذكير كل {_settings.IntervalMinutes} دقيقة.", Forms.ToolTipIcon.Info);
    }

    void SetupTray()
    {
        _tray = new Forms.NotifyIcon
        {
            Icon = CreateTrayIcon(),
            Visible = true,
            Text = "أذكاري — Azkari",
        };

        var menu = new Forms.ContextMenuStrip { RightToLeft = Forms.RightToLeft.Yes };
        menu.Items.Add(new Forms.ToolStripMenuItem("إظهار الآن", null, (_, _) => ShowPopup()));
        menu.Items.Add(new Forms.ToolStripMenuItem("إدارة الأذكار…", null, (_, _) => OpenManager()));
        _pauseItem = new Forms.ToolStripMenuItem("", null, (_, _) => TogglePause());
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        _startupItem = new Forms.ToolStripMenuItem("التشغيل عند بدء Windows", null, (_, _) => ToggleStartup())
        { CheckOnClick = true, Checked = Store.IsStartupEnabled() };
        menu.Items.Add(_startupItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("خروج", null, (_, _) => ExitApp()));

        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => ShowPopup();
        UpdatePauseItem();
    }

    // ponytail: tray icon drawn at runtime (a "ذ" on an indigo disc) so there's no .ico to ship.
    // Drop an app.ico + <ApplicationIcon> in the csproj if you want a custom one.
    static Drawing.Icon CreateTrayIcon()
    {
        using var bmp = new Drawing.Bitmap(32, 32);
        using var g = Drawing.Graphics.FromImage(bmp);
        g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Drawing.Color.Transparent);
        using (var bg = new Drawing.SolidBrush(Drawing.Color.FromArgb(0x3F, 0x51, 0xB5)))
            g.FillEllipse(bg, 1, 1, 30, 30);
        using var font = new Drawing.Font("Segoe UI", 17, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
        using var fg = new Drawing.SolidBrush(Drawing.Color.White);
        var sf = new Drawing.StringFormat { Alignment = Drawing.StringAlignment.Center, LineAlignment = Drawing.StringAlignment.Center };
        g.DrawString("ذ", font, fg, new Drawing.RectangleF(0, 0, 32, 33), sf);
        return Drawing.Icon.FromHandle(bmp.GetHicon());
    }

    void ShowPopup()
    {
        var d = NextDhikr();
        if (d == null) return;
        if (_settings.SoundEnabled) SystemSounds.Exclamation.Play();
        _popup?.Close();                         // never stack popups
        var popup = new PopupWindow(d, _settings, NextDhikr);
        _popup = popup;
        popup.Closed += (_, _) => { if (ReferenceEquals(_popup, popup)) _popup = null; };
        popup.Show();
    }

    Dhikr? NextDhikr()
    {
        var d = Store.PickNext(DateTime.Now, _azkar, _settings, _last);
        _last = d;
        return d;
    }

    void OpenManager()
    {
        if (_manager != null) { _manager.Activate(); return; }
        var m = new ManagerWindow(_azkar, _settings, OnDataSaved);
        _manager = m;
        m.Closed += (_, _) => { if (ReferenceEquals(_manager, m)) _manager = null; };
        m.Show();
        m.Activate();
    }

    // Manager persisted to disk; reload so the running app reflects the changes.
    void OnDataSaved()
    {
        _settings = Store.LoadSettings();
        _azkar = Store.LoadAzkar();
        ApplyTimer();
        UpdatePauseItem();
        _startupItem.Checked = Store.IsStartupEnabled();
    }

    void ApplyTimer()
    {
        _timer.Interval = TimeSpan.FromMinutes(Math.Max(1, _settings.IntervalMinutes));
        if (_settings.Enabled) _timer.Start(); else _timer.Stop();
    }

    void TogglePause()
    {
        _settings.Enabled = !_settings.Enabled;
        Store.SaveSettings(_settings);
        ApplyTimer();
        UpdatePauseItem();
    }

    void UpdatePauseItem() => _pauseItem.Text = _settings.Enabled ? "إيقاف مؤقت" : "استئناف";

    void ToggleStartup() => Store.SetStartup(_startupItem.Checked);

    void ExitApp()
    {
        _tray.Visible = false;
        _tray.Dispose();
        Shutdown();
    }
}
