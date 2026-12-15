global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
using System.ComponentModel;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using static TigerEye.Strings;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace TigerEye;

/// <summary>Owns the tray lifetime and connects the independent scheduler to Windows and WPF.</summary>
public partial class App : Application
{
    private BreakSchedule _schedule = null!;
    private PreferenceStore? _store;
    private MainWindow? _settings;
    private Mutex? _instance;
    private EventWaitHandle? _openRequest;
    private RegisteredWaitHandle? _openWait;
    private Forms.NotifyIcon? _tray;
    private Forms.ContextMenuStrip? _menu;
    private readonly Dictionary<TrayCommand, Forms.ToolStripMenuItem> _commands = [];
    private DispatcherTimer? _timer;
    private readonly List<BreakWindow> _windows = [];
    private BreakPhase? _rendered;
    private long _lastTick;
    private BreakPhase? _preview;
    private Exercise _previewExercise;
    private BreakPreferences? _draft;
    private TimeSpan _previewLeft;
    private long? _previewFrame;
    private bool _sessionLocked, _suspended;
    private bool _verifying;
    internal bool TestSession { get; private set; }
    private bool _openRequestedForCheck, _exitRequestedForCheck;
    private PowerModeChangedEventHandler? _powerHandler;
    private bool _shuttingDown;
    private Drawing.Icon? _trayIcon;
    private EventHandler? _displayHandler;
    private SessionSwitchEventHandler? _sessionHandler;
    private readonly Dictionary<string, object> _darkPalette = [];

    internal BreakPreferences Preferences => _schedule.Preferences;
    internal string StorageNotice => _store?.Issue switch
    {
        PreferenceIssue.Import => T("Прежние настройки не прочитаны. Нажми «Сохранить», чтобы создать новый файл."),
        PreferenceIssue.Unreadable => T("Не удалось прочитать preferences.json. Проверь файл и перезапусти TigerEye."),
        PreferenceIssue.NewerFormat => T("Для этого файла настроек нужна более новая версия TigerEye."),
        PreferenceIssue.Changed => T("Файл настроек изменился. Перезапусти TigerEye."),
        PreferenceIssue.Write => T("Не удалось записать preferences.json. Проверь права на запись в папке TigerEye.exe."),
        _ => ""
    };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        foreach (var key in new[] { "TigerPage", "TigerCard", "TigerText", "TigerMuted", "TigerAccent" })
            _darkPalette.Add(key, Resources[key]);
        if (SystemParameters.HighContrast) ApplyPalette();
        if (e.Args.Contains("--verify-ui", StringComparer.OrdinalIgnoreCase))
        {
            if (e.Args is ["--verify-ui", var resultFile]) RunStartupCheck(resultFile, null);
            else if (e.Args is ["--verify-ui", var report, "--render-art", var art]) RunStartupCheck(report, art);
            else if (e.Args is ["--verify-ui", var log, "--render-samples", var folder]) RunStartupCheck(log, null, folder);
            else if (e.Args is ["--verify-ui", var output, "--offscreen"]) RunStartupCheck(output, null, offscreen: true);
            else Shutdown(2);
            return;
        }

        // Separate interactive Windows sessions get separate tray instances.
        TestSession = e.Args.Contains("--test-session", StringComparer.OrdinalIgnoreCase);
        var scope = TestSession ? ".Test" : "";
        _instance = new Mutex(initiallyOwned: false, "Local\\TigerEye.Desktop.v1" + scope, out bool firstInstance);
        bool showSettings = ShouldShowSettings(firstInstance, e.Args);
        _openRequest = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\TigerEye.OpenSettings.v1" + scope);
        if (!firstInstance)
        {
            if (showSettings) _openRequest.Set();
            Shutdown();
            return;
        }
        if (!TestSession) _store = PreferenceStore.ForApplication();
        _schedule = new BreakSchedule(_store?.Load() ?? new BreakPreferences { Language = "ru" });
        ObserveDesktop(TimeSpan.Zero);
        Strings.SetLanguage(Preferences.Language);
        SystemParameters.StaticPropertyChanged += OnSystemSettingChanged;
        CreateTray();
        if (!showSettings && StorageNotice.Length != 0)
            _tray?.ShowBalloonTip(5000, "TigerEye", StorageNotice, Forms.ToolTipIcon.Warning);
        if (TestSession) ObserveTestSession();
        _openWait = ThreadPool.RegisterWaitForSingleObject(_openRequest,
            (_, _) => Dispatcher.BeginInvoke(OpenSettings), null, Timeout.Infinite, executeOnlyOnce: false);
        _timer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _lastTick = DesktopIntegration.Uptime;
        _timer.Start();
        _displayHandler = (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (_shuttingDown) return;
            CloseWindows();
            Tick();
        });
        _sessionHandler = (_, e) =>
        {
            if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock)
                Dispatcher.BeginInvoke(() => Interrupt(locked: e.Reason == SessionSwitchReason.SessionLock));
        };
        _powerHandler = (_, e) =>
        {
            if (e.Mode is PowerModes.Suspend or PowerModes.Resume)
                Dispatcher.BeginInvoke(() => Interrupt(suspended: e.Mode == PowerModes.Suspend));
        };
        try
        {
            SystemEvents.DisplaySettingsChanged += _displayHandler;
            SystemEvents.SessionSwitch += _sessionHandler;
            SystemEvents.PowerModeChanged += _powerHandler;
        }
        catch (InvalidOperationException) { /* Platform notifications are optional; the timer remains available. */ }
        if (showSettings) EnsureSettings().Show();
        Render();
    }

    /// <summary>Start in the tray. Reopening the EXE is also a way back if Windows hides its icon.</summary>
    private static bool ShouldShowSettings(bool firstInstance, string[] args) =>
        !args.Contains("--minimized", StringComparer.OrdinalIgnoreCase) &&
        (!firstInstance || args.Contains("--settings", StringComparer.OrdinalIgnoreCase));

    private void OnSystemSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SystemParameters.HighContrast)) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_shuttingDown) return;
            ApplyPalette();
            CloseWindows();
            Render();
        });
    }

    private void ApplyPalette()
    {
        foreach (var (key, brush) in _darkPalette)
            Resources[key] = !SystemParameters.HighContrast ? brush :
                key is "TigerPage" or "TigerCard" ? SystemColors.WindowBrush : SystemColors.WindowTextBrush;
    }

    // Consume each interval once even if unlock precedes the next timer tick.
    private TimeSpan TakeElapsed()
    {
        long now = DesktopIntegration.Uptime;
        var elapsed = TimeSpan.FromMilliseconds(Math.Max(0, now - _lastTick));
        _lastTick = now;
        return elapsed;
    }

    private void Interrupt(bool? locked = null, bool? suspended = null)
    {
        if (_shuttingDown) return;
        _sessionLocked = locked ?? _sessionLocked;
        _suspended = suspended ?? _suspended;
        _schedule.Interrupt(TakeElapsed());
        if (!_sessionLocked && !_suspended) ObserveDesktop(TimeSpan.Zero);
        CancelPreview();
        Render();
    }

    private void Tick()
    {
        if (_shuttingDown || _sessionLocked || _suspended) return;
        var elapsed = TakeElapsed();
        if (elapsed > TimeSpan.FromSeconds(12))
        {
            _schedule.Interrupt(elapsed);
            CancelPreview();
            elapsed = TimeSpan.Zero;
        }
        ObserveDesktop(elapsed);
        Render();
    }

    // Sample Windows once per tick. The two idle thresholds share the same last-input timestamp.
    private void ObserveDesktop(TimeSpan elapsed)
    {
        var idleFor = Preferences.TrackIdle || Preferences.CreditShortIdle ? DesktopIntegration.IdleFor() : TimeSpan.Zero;
        bool idle = Preferences.TrackIdle && idleFor >= TimeSpan.FromMinutes(Preferences.IdleMinutes);
        bool fullscreen = (Preferences.ProtectFullscreen || _draft?.ProtectFullscreen == true)
            && DesktopIntegration.OtherAppIsFullscreen();
        if (fullscreen && _draft?.ProtectFullscreen == true) CancelPreview();
        UpdateSchedule(elapsed, idle, fullscreen, DateTime.Now, idleFor);
    }

    private void UpdateSchedule(TimeSpan elapsed, bool idle, bool fullscreen, DateTime localNow, TimeSpan idleFor)
    {
        var phase = _schedule.Phase;
        if (_preview.HasValue)
        {
            if (_verifying && !_checkOffscreen) _previewLeft -= elapsed;
            else if (_previewFrame is { } start)
                _previewLeft = TimeSpan.FromSeconds(5) - TimeSpan.FromMilliseconds(Math.Max(0, _lastTick - start));
            if (_previewLeft <= TimeSpan.Zero) CancelPreview();
        }
        _schedule.Tick(elapsed, idle, fullscreen, localNow, idleFor);
        if (phase == BreakPhase.Long && _schedule.Phase == BreakPhase.Working && Preferences.Sound &&
            !_schedule.OutsideWorkHours && !fullscreen && !idle && !_verifying)
            SystemSounds.Asterisk.Play();
    }

    internal void CancelPreview()
    {
        if (_preview is null) return;
        _preview = null;
        _previewFrame = null;
        _draft = null;
        CloseWindows();
    }

    private void Render()
    {
        var phase = _schedule.Phase;
        if (_schedule.IsProtected || phase is BreakPhase.Short or BreakPhase.Warning or BreakPhase.Long or BreakPhase.AutoRest)
            CancelPreview();

        var visible = _schedule.VisiblePhase(_preview);
        if (_rendered != visible)
        {
            CloseWindows();
            if (visible is { } show)
            {
                try
                {
                    OpenBreakWindows(show, _draft ?? Preferences, _preview.HasValue);
                    _rendered = show;
                }
                catch (Win32Exception) when (!_verifying)
                {
                    // A monitor may disappear between enumeration and placement. Never leave partial coverage.
                    CancelFailedSurface();
                    _tray?.ShowBalloonTip(3000, "TigerEye", T("Экран недоступен. Показ отменён."), Forms.ToolTipIcon.Warning);
                    phase = _schedule.Phase;
                }
            }
        }
        if (_timer is not null)
        {
            // Keep subsecond checks around transitions and while a surface can need immediate dismissal.
            var interval = _preview.HasValue || _schedule.NeedsFastTick
                ? TimeSpan.FromMilliseconds(250) : TimeSpan.FromSeconds(1);
            if (_timer.Interval != interval) _timer.Interval = interval;
        }
        foreach (var window in _windows) window.UpdateTime(_preview.HasValue ? _previewLeft : _schedule.Remaining);

        string status = ScheduleStatus(phase);
        if (_menu is not null && (_menu.Visible || _verifying)) RefreshTrayCommands(status);
        if (_preview.HasValue) status = T("Предпросмотр {0}  ·  {1}", BreakWindow.FormatTime(_previewLeft), status);
        if (_verifying || _settings is { IsVisible: true }) _settings?.UpdateStatus(status, PreviewUnavailable);
        if (_tray is not null)
        {
            string tooltip = (TestSession ? "TigerEye · TEST · " : "TigerEye · ") + status;
            if (tooltip.Length > 63) tooltip = tooltip[..60] + "…";
            if (_tray.Text != tooltip) _tray.Text = tooltip;
        }
    }

    private string ScheduleStatus(BreakPhase phase)
    {
        string status = phase switch
        {
            BreakPhase.Paused => T("Пауза: {0}", BreakWindow.FormatTime(_schedule.Remaining)),
            BreakPhase.AutoRest => T("Отсутствие засчитывается как отдых"),
            BreakPhase.Short => T("Короткий перерыв: {0}", BreakWindow.FormatTime(_schedule.Remaining)),
            BreakPhase.Long => T("Большой перерыв: {0}", BreakWindow.FormatTime(_schedule.Remaining)),
            BreakPhase.Warning => T("Большой перерыв через {0}", BreakWindow.FormatTime(_schedule.Remaining)),
            _ => WorkingStatus()
        };
        if (phase == BreakPhase.Working && _schedule.NextShort is null && _schedule.NextLong is null)
            status = T("Напоминания выключены");
        else if (_schedule.OutsideWorkHours && phase != BreakPhase.Paused)
        {
            status = T("Вне рабочего времени");
            if (_schedule.NextWorkStart is { } start)
                status += "  •  " + T("Начало работы — {0}", start.ToString("ddd HH:mm", System.Globalization.CultureInfo.GetCultureInfo(Strings.Code)));
        }
        else if (_schedule.IsProtected && phase is not (BreakPhase.Paused or BreakPhase.AutoRest))
            status = phase == BreakPhase.Long ? T("Полный экран · {0}", status) : T("Полный экран · отсчёт приостановлен");
        return status;
    }

    private void CancelFailedSurface()
    {
        if (_preview.HasValue) CancelPreview();
        else
        {
            CloseWindows();
            _schedule.Interrupt(TimeSpan.Zero);
        }
    }

    private string WorkingStatus()
    {
        var shortText = _schedule.IsShortIdle ? T("Короткий отдых засчитан") :
            _schedule.NextShort is { } shortLeft ? T("Короткий: {0}", BreakWindow.FormatTime(shortLeft)) : null;
        var longText = _schedule.NextLong is { } longLeft ? T("Большой: {0}", BreakWindow.FormatTime(longLeft)) : null;
        if (shortText is null) return longText ?? T("Напоминания выключены");
        return longText is null ? shortText : shortText + "  •  " + longText;
    }

    // Both entry points show the same menu, including its current enabled states and shortcuts.
    internal void ShowTrayMenu(Point screenPoint)
    {
        if (_shuttingDown || _tray?.ContextMenuStrip is not { } menu) return;
        menu.Show(new Drawing.Point((int)Math.Round(screenPoint.X), (int)Math.Round(screenPoint.Y)));
    }

    private void RefreshTrayCommands(string status)
    {
        var phase = _schedule.Phase;
        if (_commands[TrayCommand.Status].Text != status) _commands[TrayCommand.Status].Text = status;
        _commands[TrayCommand.Open].Enabled = phase != BreakPhase.Long;
        _commands[TrayCommand.Short].Enabled = _schedule.CanBeginShort;
        _commands[TrayCommand.Long].Enabled = CanStartLong;
        _commands[TrayCommand.Pause].Enabled = phase != BreakPhase.Long;
        _commands[TrayCommand.Resume].Enabled = phase == BreakPhase.Paused;
    }

    private bool CanStartLong => !_schedule.OutsideWorkHours && !_schedule.IsProtected &&
        _schedule.Phase is BreakPhase.Working or BreakPhase.Short or BreakPhase.Warning;

    private void StartFromTray(bool shortBreak)
    {
        if (_sessionLocked || _suspended || _shuttingDown) return;
        // A scheduled warning can become due while the menu is open. It takes precedence over a short rest.
        if (!_verifying) Tick();
        if (shortBreak)
        {
            if (!_schedule.BeginShort()) return;
        }
        else
        {
            if (!CanStartLong) return;
            _schedule.BeginLong();
        }
        Render();
    }

    private void TranslateTray()
    {
        _commands[TrayCommand.Open].Text = T("Открыть TigerEye");
        _commands[TrayCommand.Short].Text = T("Короткий перерыв сейчас");
        _commands[TrayCommand.Long].Text = T("Большой перерыв сейчас");
        var pause = _commands[TrayCommand.Pause];
        pause.Text = T("Приостановить");
        pause.DropDownItems[0].Text = T("На 15 минут");
        pause.DropDownItems[1].Text = T("На 1 час");
        pause.DropDownItems[2].Text = T("На 3 часа");
        _commands[TrayCommand.Resume].Text = T("Возобновить");
        _commands[TrayCommand.Exit].Text = T("Выйти");
    }

    private void ApplyTrayIcon()
    {
        if (_settings is not null)
            _settings.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(DesktopIntegration.IconUri(Preferences.TrayIcon));
        var previous = _trayIcon;
        _trayIcon = DesktopIntegration.CreateIcon(Preferences.TrayIcon);
        if (_tray is not null) _tray.Icon = _trayIcon;
        previous?.Dispose();
        if (TestSession && Console.IsOutputRedirected) Console.WriteLine($"icon: {Preferences.TrayIcon}");
    }

    private void CreateTray()
    {
        if (!_verifying) System.Windows.Forms.Integration.WindowsFormsHost.EnableWindowsFormsInterop();
        _menu = new Forms.ContextMenuStrip();
        Forms.ToolStripMenuItem Add(TrayCommand command, EventHandler? handler = null)
        {
            var item = new Forms.ToolStripMenuItem { Tag = command };
            if (handler is not null) item.Click += handler;
            _commands.Add(command, item);
            _menu.Items.Add(item);
            return item;
        }

        var status = Add(TrayCommand.Status);
        status.Enabled = false;
        status.AccessibleRole = Forms.AccessibleRole.StaticText;
        _menu.Items.Add(new Forms.ToolStripSeparator());
        Add(TrayCommand.Open, (_, _) => OpenSettings());
        Add(TrayCommand.Short, (_, _) => StartFromTray(true));
        Add(TrayCommand.Long, (_, _) => StartFromTray(false));
        var pause = Add(TrayCommand.Pause);
        foreach (var minutes in new[] { 15, 60, 180 })
        {
            var duration = new Forms.ToolStripMenuItem { Tag = minutes };
            pause.DropDownItems.Add(duration);
            duration.Click += (_, _) =>
            {
                if (_schedule.Phase == BreakPhase.Long) return;
                CancelPreview();
                _lastTick = DesktopIntegration.Uptime;
                _schedule.Pause(TimeSpan.FromMinutes(minutes));
                Render();
            };
        }
        Add(TrayCommand.Resume, (_, _) =>
        {
            if (_schedule.Phase != BreakPhase.Paused) return;
            CancelPreview();
            _lastTick = DesktopIntegration.Uptime;
            _schedule.Restart();
            if (!_verifying) ObserveDesktop(TimeSpan.Zero);
            Render();
        });
        _menu.Items.Add(new Forms.ToolStripSeparator());
        Add(TrayCommand.Exit, (_, _) =>
        {
            if (_verifying) _exitRequestedForCheck = true;
            else Shutdown();
        });
        TranslateTray();
        // Set text before the menu measures localized labels, even on the very first right-click.
        _menu.Opening += (_, _) => RefreshTrayCommands(ScheduleStatus(_schedule.Phase));
        TrayMenu.Apply(_menu);
        if (!_verifying)
        {
            _tray = new Forms.NotifyIcon { Text = "TigerEye", ContextMenuStrip = _menu };
            _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) OpenSettings(); };
        }
        ApplyTrayIcon();
        if (_tray is not null) _tray.Visible = true;
    }

    // Tray-only sessions need neither the settings visual tree nor its artwork and icon gallery.
    private MainWindow EnsureSettings()
    {
        if (_settings is not null) return _settings;
        _settings = new MainWindow(this)
        {
            Icon = System.Windows.Media.Imaging.BitmapFrame.Create(DesktopIntegration.IconUri(Preferences.TrayIcon))
        };
        MainWindow = _settings;
        if (TestSession)
        {
            _settings.Title += " · TEST";
            ObserveTestSettings(_settings);
        }
        return _settings;
    }

    private void OpenSettings()
    {
        if (_shuttingDown) return;
        if (_schedule.Phase == BreakPhase.Long)
        {
            // A second launch should always lead back to a visible exit when the break owns focus.
            if (!_verifying && !_schedule.IsProtected && !_suspended && !_sessionLocked &&
                _windows.LastOrDefault() is { } active)
            {
                if (!active.IsVisible) active.Show();
                active.Activate();
            }
            return;
        }
        if (_verifying) { _openRequestedForCheck = true; return; }
        var settings = EnsureSettings();
        if (!settings.IsVisible) settings.Show();
        if (settings.WindowState == WindowState.Minimized) settings.WindowState = WindowState.Normal;
        settings.Activate();
        // A reminder may already have appeared while settings were hidden. Re-evaluate the free corner.
        if (!_preview.HasValue && (_rendered == BreakPhase.Warning ||
            (_rendered == BreakPhase.Short && !Preferences.FullscreenShort))) CloseWindows();
        Render();
    }

    internal string? SavePreferences(BreakPreferences preferences, bool? autostart)
    {
        if (_schedule.Phase == BreakPhase.Long) return T("Дождись завершения перерыва.");
        if (_store is not null && !_store.TrySave(preferences)) throw new IOException(StorageNotice);
        if (preferences != Preferences)
        {
            bool languageChanged = preferences.Language != Preferences.Language;
            bool iconChanged = preferences.TrayIcon != Preferences.TrayIcon;
            CancelPreview();
            _schedule.Reconfigure(preferences);
            if (_verifying) _schedule.Tick(TimeSpan.Zero, localNow: DateTime.Now);
            else ObserveDesktop(TimeSpan.Zero);
            if (iconChanged) ApplyTrayIcon();
            CloseWindows();
            if (languageChanged)
            {
                Strings.SetLanguage(Preferences.Language);
                _settings?.RefreshLanguage();
                if (_menu is not null) TranslateTray();
            }
        }
        Render();
        if (_verifying || TestSession || autostart is null) return null;
        try { DesktopIntegration.SetAutostart(autostart.Value); return null; }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return T("Параметры перерывов сохранены, но изменить автозапуск не удалось.");
        }
    }

    internal bool DismissActiveBreak() => _windows.FirstOrDefault()?.RequestExit() == true;

    private string? PreviewUnavailable =>
        _schedule.Phase is BreakPhase.Long or BreakPhase.Warning or BreakPhase.Short or BreakPhase.AutoRest
            ? T("Предпросмотр будет доступен после перерыва.")
            : _sessionLocked || _suspended || _schedule.IsProtected
                ? T("Предпросмотр недоступен в полноэкранном режиме.") : null;

    internal string? Preview(BreakPreferences draft, bool isLong)
    {
        // Charge time since the last dispatcher tick to the existing cycle, not to the new sample.
        if (!_verifying) Tick();
        if (PreviewUnavailable is { } reason) return reason;
        if (!_verifying && draft.ProtectFullscreen && DesktopIntegration.OtherAppIsFullscreen())
            return T("Предпросмотр недоступен в полноэкранном режиме.");
        CancelPreview();
        _preview = isLong ? BreakPhase.Long : BreakPhase.Short;
        _previewExercise = _schedule.ExerciseForPreview(draft);
        _draft = draft;
        _previewLeft = TimeSpan.FromSeconds(5);
        Render();
        // A minimized owner may suppress ContentRendered. The preview must still expire.
        if (_preview.HasValue) _previewFrame ??= DesktopIntegration.Uptime;
        return _preview.HasValue ? null : T("Экран недоступен. Показ отменён.");
    }

    private void OpenBreakWindows(BreakPhase phase, BreakPreferences p, bool preview)
    {
        bool full = phase == BreakPhase.Long || (phase == BreakPhase.Short && p.FullscreenShort);
        var anchor = !full && _settings is { IsVisible: true, WindowState: not WindowState.Minimized }
            ? new System.Windows.Interop.WindowInteropHelper(_settings).Handle : IntPtr.Zero;
        var origin = !preview || anchor == IntPtr.Zero ? Forms.Screen.FromPoint(Forms.Cursor.Position) : Forms.Screen.FromHandle(anchor);
        var owner = anchor == IntPtr.Zero ? null : DesktopIntegration.BoundsOf(anchor);
        var screens = full && !TestSession ? Forms.Screen.AllScreens : [origin];
        var exercise = phase != BreakPhase.Short ? Exercise.Horizontal :
            preview ? _previewExercise : _schedule.CurrentExercise;
        // Resolve once so even displays created on opposite sides of an hour share one frozen bitmap.
        var scene = phase == BreakPhase.Short
            ? MoonTiger.Advice(exercise, p.WindowNearby, full, p.Animate, DateTime.Now) : null;
        foreach (var screen in screens.OrderBy(s => s.DeviceName == origin.DeviceName))
        {
            bool primary = !full || screen.DeviceName == origin.DeviceName;
            var surface = new BreakWindow(phase, p, preview, full, primary, _schedule.CanRefuse, exercise,
                (preview ? _previewLeft : _schedule.Remaining).TotalSeconds, scene,
                _schedule.CanPostpone, _schedule.DeferredLong)
            {
                ShowActivated = !_verifying && primary && (full || preview)
            };
            if (preview && !full && anchor != IntPtr.Zero) surface.Owner = _settings;
            if (preview && primary && (!_verifying || _checkOffscreen))
            {
                // Count five seconds from the first rendered frame. Loading assets still consumes work time.
                surface.ContentRendered += (_, _) =>
                {
                    if (_preview.HasValue && _windows.Contains(surface)) _previewFrame = DesktopIntegration.Uptime;
                };
            }
            surface.ActionRequested += action =>
            {
                // Charge elapsed time to the old interval. A due warning or long break can replace this surface.
                if (!_verifying && !preview) Tick();
                if (_windows.Contains(surface) && !_shuttingDown) HandleAction(action, preview);
            };
            _windows.Add(surface);
            if (TestSession && Console.IsOutputRedirected)
            {
                surface.ContentRendered += (_, _) => Console.WriteLine($"shown: {phase} preview={preview} full={full}");
                surface.Closed += (_, _) => Console.WriteLine($"closed: {phase}");
            }
            surface.UpdateTime(preview ? _previewLeft : _schedule.Remaining);
            if (_verifying && _checkOffscreen && !full && phase == BreakPhase.Short)
                surface.VerifyOffscreen();
            else if (_verifying) surface.VerifyHidden(screen);
            else if (TestSession && full)
            {
                // Inspect normal full-break controls without covering the desktop or other displays.
                surface.Topmost = false;
                if (_settings is { IsVisible: true })
                {
                    surface.Owner = _settings;
                    surface.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }
                else surface.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                surface.Show();
            }
            else surface.ShowOn(screen, owner);
        }
    }

    private void HandleAction(BreakAction action, bool preview)
    {
        if (TestSession && Console.IsOutputRedirected) Console.WriteLine($"action: {action}");
        if (preview)
        {
            CancelPreview();
            Render();
            return;
        }
        switch (action)
        {
            case BreakAction.Start: _schedule.BeginLong(); break;
            case BreakAction.Postpone: _schedule.Postpone(); break;
            case BreakAction.Refuse: _schedule.Refuse(); break;
            case BreakAction.Skip: _schedule.Skip(); break;
            case BreakAction.Emergency: _schedule.EmergencyEnd(); break;
            default: return;
        }
        Render();
    }

    private void CloseWindows()
    {
        _rendered = null;
        foreach (var window in _windows) window.Dismiss();
        _windows.Clear();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shuttingDown = true;
        SystemParameters.StaticPropertyChanged -= OnSystemSettingChanged;
        _openWait?.Unregister(null);
        _openRequest?.Dispose();
        _timer?.Stop();
        if (_displayHandler is not null) SystemEvents.DisplaySettingsChanged -= _displayHandler;
        if (_sessionHandler is not null) SystemEvents.SessionSwitch -= _sessionHandler;
        if (_powerHandler is not null) SystemEvents.PowerModeChanged -= _powerHandler;
        CloseWindows();
        if (_settings is not null) _settings.AllowClose = true;
        if (_tray is not null) { _tray.Visible = false; _tray.Dispose(); }
        _menu?.Dispose();
        _trayIcon?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}

/// <summary>Windows integration contains no input hooks and never modifies another application's window.</summary>
internal static class DesktopIntegration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    internal static bool? IsAutostartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("TigerEye") is string;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException) { return null; }
    }

    internal static void SetAutostart(bool enabled)
    {
        if (!enabled)
        {
            using var existing = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            existing?.DeleteValue("TigerEye", throwOnMissingValue: false);
            return;
        }
        var exe = Environment.ProcessPath ?? throw new IOException(T("Не удалось определить путь к TigerEye."));
        if (!string.Equals(Path.GetFileName(exe), "TigerEye.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException(T("Для автозапуска запусти TigerEye.exe напрямую."));
        using var key = Registry.CurrentUser.CreateSubKey(RunKey) ?? throw new IOException(T("Раздел автозапуска недоступен."));
        key.SetValue("TigerEye", $"\"{exe}\" --minimized");
    }

    // .NET 11 Environment.TickCount excludes sleep. LASTINPUTINFO and timed pauses need Win32 uptime.
    internal static long Uptime => (long)GetTickCount64();

    internal static TimeSpan IdleDuration(long uptime, uint lastInput) =>
        TimeSpan.FromMilliseconds(unchecked((uint)uptime - lastInput));

    internal static TimeSpan IdleFor()
    {
        var input = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        return GetLastInputInfo(ref input)
            ? IdleDuration(Uptime, input.Tick)
            : TimeSpan.Zero;
    }

    internal static bool OtherAppIsFullscreen()
    {
        var foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero || foreground == GetDesktopWindow() || foreground == GetShellWindow()) return false;
        GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == (uint)Environment.ProcessId || BoundsOf(foreground) is not { } area) return false;
        var screen = Forms.Screen.FromHandle(foreground).Bounds;
        // Allow a pixel of rounding but avoid treating a maximized desktop window as fullscreen.
        return Math.Abs(area.Left - screen.Left) <= 1 && Math.Abs(area.Top - screen.Top) <= 1
            && Math.Abs(area.Right - screen.Right) <= 1 && Math.Abs(area.Bottom - screen.Bottom) <= 1;
    }

    internal static Drawing.Rectangle? BoundsOf(IntPtr window) =>
        GetWindowRect(window, out Rect area)
            ? Drawing.Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom)
            : null;

    internal static Uri IconUri(TrayIconKind kind) =>
        new($"pack://application:,,,/Assets/{(kind == TrayIconKind.LotusTiger ? "TigerEye" : kind.ToString())}.ico");

    /// <summary>Use the embedded artwork at the shell's small-icon size for the current desktop.</summary>
    internal static Drawing.Icon CreateIcon(TrayIconKind kind, int? size = null)
    {
        int side = size ?? Forms.SystemInformation.SmallIconSize.Width;
        using var stream = Application.GetResourceStream(IconUri(kind)).Stream;
        using var icon = new Drawing.Icon(stream, side, side);
        return (Drawing.Icon)icon.Clone();
    }

    [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size, Tick; }
    [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(IntPtr handle, out Rect rect);
}
