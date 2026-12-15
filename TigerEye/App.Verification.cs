using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace TigerEye;

public partial class App
{
    private bool _checkOffscreen;

    private void Advance(TimeSpan elapsed, bool idle, bool fullscreen, DateTime? now = null, TimeSpan idleFor = default)
    {
        UpdateSchedule(elapsed, idle, fullscreen, now ?? DateTime.Now, idleFor);
        Render();
    }

    // Test runs can redirect stdout for independent evidence of Shell input versus the settings menu.
    // Record only control names and actions, never text fields, pointer positions or other windows.
    private void ObserveTestSession()
    {
        if (!Console.IsOutputRedirected || _tray is null || _menu is null) return;
        Console.WriteLine($"test: tray visible={_tray.Visible}, settings visible={_settings?.IsVisible == true}");
        _tray.MouseDown += (_, e) => Console.WriteLine($"tray: {e.Button}");
        _menu.Opened += (_, _) => Console.WriteLine("menu: opened");
        _menu.ItemClicked += (_, e) => Console.WriteLine($"menu: {e.ClickedItem?.Tag}");
        var pause = _commands[TrayCommand.Pause];
        pause.DropDownItemClicked += (_, e) => Console.WriteLine($"pause: {pause.DropDownItems.IndexOf(e.ClickedItem!)}");
    }

    private static void ObserveTestSettings(MainWindow form)
    {
        if (!Console.IsOutputRedirected) return;
        form.IsVisibleChanged += (_, _) => Console.WriteLine($"settings visible={form.IsVisible}");
        form.StateChanged += (_, _) => Console.WriteLine($"settings: {form.WindowState}");
        form.AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent,
            new RoutedEventHandler((_, e) =>
            {
                if (e.Source is FrameworkElement { Name.Length: > 0 } button)
                    Console.WriteLine($"settings: {button.Name}");
            }), handledEventsToo: true);
    }

    private void RunStartupCheck(string resultFile, string? artFile, string? samples = null, bool offscreen = false)
    {
        _verifying = true;
        static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException(step);
        }

        try
        {
            Strings.Verify();
            Strings.SetLanguage("ru");
            Require(!ShouldShowSettings(true, []) && ShouldShowSettings(false, []) &&
                ShouldShowSettings(true, ["--settings"]) && !ShouldShowSettings(false, ["--minimized"]) &&
                !ShouldShowSettings(true, ["--test-session"]), "Tray startup and reactivation");
            int[] sides = [16, 20, 24, 32, 40, 48, 64, 128, 256];
            foreach (var kind in Enum.GetValues<TrayIconKind>())
            {
                using var stream = GetResourceStream(DesktopIntegration.IconUri(kind)).Stream;
                var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                Require(decoder.Frames.Select(f => f.PixelWidth).Order().SequenceEqual(sides) &&
                    decoder.Frames.All(f => f.PixelWidth == f.PixelHeight), $"Embedded frames for {kind}");
                foreach (int side in sides[..^1])
                {
                    using var icon = DesktopIntegration.CreateIcon(kind, side);
                    using var pixels = icon.ToBitmap();
                    Require(icon.Width == side && icon.Height == side && pixels.GetPixel(0, 0).A == 0 &&
                        pixels.GetPixel(side / 2, side / 2).A > 240, $"Embedded tray icon {kind} at {side}px");
                }
            }
            var strict = new BreakPreferences { Language = "ru", LongMinutes = 2, ShortMinutes = 1, ShortSeconds = 8, FullscreenShort = true, Strict = true, Animate = false };
            _schedule = new BreakSchedule(strict);
            Render();
            Require(_settings is null, "Tray status without settings");
            _settings = EnsureSettings();
            Require(EnsureSettings() == _settings && MainWindow == _settings, "Reuse settings on reopen");
            _settings.ShowActivated = false;
            var handle = new System.Windows.Interop.WindowInteropHelper(_settings).EnsureHandle();
            Require(handle != IntPtr.Zero && !_settings.IsVisible && _settings.AutostartChange is null, "Settings / startup intent");
            var layout = new Size(760, 656);
            _settings.WindowBody.Measure(layout);
            _settings.WindowBody.Arrange(new Rect(layout));
            Require(_settings.CaptionBar.ActualHeight == 28 && _settings.Icon != null &&
                new[] { _settings.MinimizeButton, _settings.MaximizeButton, _settings.CloseButton }.All(b =>
                    b.ActualHeight >= 23 && b.ActualWidth >= 40 && b.IsEnabled &&
                    System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(b)), "Caption controls");
            if (_settings.Autostart.IsEnabled)
            {
                bool initial = _settings.Autostart.IsChecked == true;
                _settings.Autostart.IsChecked = !initial;
                Require(_settings.AutostartChange == !initial, "Explicit autostart change");
                _settings.Autostart.IsChecked = initial;
                Require(_settings.AutostartChange is null, "Cancelled autostart change");
            }
            Require(MoonTiger.Guardian is { PixelWidth: 1536, PixelHeight: 1024 } &&
                    MoonTiger.HasBackup, "Guardian and fallback PNG resources");
            Require(DesktopIntegration.Uptime > 0 &&
                DesktopIntegration.IdleDuration(0x1_0000_0010, 0xffff_fff0) == TimeSpan.FromMilliseconds(32),
                "Win32 uptime and last-input wraparound");
            _settings.ShortMinutes.Text = "77";
            _settings.CloseButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(!_settings.IsVisible && _settings.ShortMinutes.Text == "1" &&
                new System.Windows.Interop.WindowInteropHelper(_settings).Handle == handle, "Close to tray and discard draft");
            CreateTray();
            if (samples is not null)
            {
                if (Directory.Exists(samples)) throw new IOException("Choose a new sample directory.");
                Directory.CreateDirectory(samples);
            }
            VerifyButtons(samples);
            if (offscreen || samples is not null)
            {
                _checkOffscreen = offscreen;
                _settings.FullShort.IsChecked = false;
                _settings.MotionSelector.SelectedIndex = (int)(offscreen ? MotionMode.EyesOnly : MotionMode.Off);
                _settings.ExerciseSample.SelectedIndex = 1;
                _settings.TryShort.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                Require(_windows.Count == 1 && _windows[0].IsVisible == offscreen && !_windows[0].IsActive, "Compact preview");
                if (samples is not null)
                    SavePng(Snapshot((FrameworkElement)_windows[0].Content, 490, 210), Path.Combine(samples, "Preview.png"));
                if (offscreen) VerifyCompactCountdown(_windows[0], 5);
                else Advance(TimeSpan.FromSeconds(5), false, false);
                Require(_windows.Count == 0 && _preview == null, "Compact timeout");
                if (offscreen)
                {
                    _settings.MotionSelector.SelectedIndex = (int)MotionMode.Full;
                    _settings.ExerciseSample.SelectedItem = _settings.ExerciseSample.Items
                        .OfType<System.Windows.Controls.ComboBoxItem>().Single(item => item.Tag is Exercise.Stretch);
                    _settings.TryShort.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    Require(_windows.Single().Artwork is System.Windows.Controls.Border
                        { Background: ImageBrush { ImageSource: BitmapImage stretch } } &&
                        stretch.UriSource.AbsolutePath.EndsWith("/Stretch.png", StringComparison.OrdinalIgnoreCase),
                        "Stretch preview with animation enabled");
                    VerifyCompactCountdown(_windows[0], 5, false);
                    var realSchedule = _schedule;
                    _schedule = new BreakSchedule(strict with { Strict = false, FullscreenShort = false, Animate = true, WindowNearby = true });
                    Render();
                    _commands[TrayCommand.Short].PerformClick();
                    Require(_preview is null && _schedule.Phase == BreakPhase.Short &&
                        _windows.Count == 1 && !_windows[0].HasAction(BreakAction.ClosePreview), "Tray exercise");
                    Require(_windows[0].Artwork is System.Windows.Controls.Border { Background: ImageBrush }, "Tray window illustration");
                    VerifyCompactCountdown(_windows[0], 8, false);
                    Require(_schedule.NextShort == TimeSpan.FromMinutes(1) &&
                        _schedule.NextLong <= TimeSpan.FromSeconds(112) && _schedule.UpcomingExercise == Exercise.Blink &&
                        _windows.Count == 0 && _commands[TrayCommand.Short].Enabled, "Live tray exercise completion");
                    _commands[TrayCommand.Short].PerformClick();
                    var longDeadline = _schedule.NextLong;
                    _windows.Single().VerifyOffscreenAction(BreakAction.Postpone);
                    Require(_schedule.NextLong == longDeadline && _schedule.Phase == BreakPhase.Working &&
                        _schedule.UpcomingExercise == Exercise.Blink && _windows.Count == 0, "Offscreen snooze");
                    _commands[TrayCommand.Short].PerformClick();
                    Require(_schedule.CurrentExercise == Exercise.Blink, "Offscreen replay");
                    _windows.Single().VerifyOffscreenAction(BreakAction.Skip);
                    Require(_schedule.NextLong == longDeadline && _schedule.Phase == BreakPhase.Working &&
                        _windows.Count == 0 && _commands[TrayCommand.Short].Enabled, "Offscreen End break action");
                    _schedule = realSchedule;
                }
                _settings.FullShort.IsChecked = strict.FullscreenShort;
                _settings.MotionSelector.SelectedIndex = (int)strict.Motion;
                _settings.ExerciseSample.SelectedIndex = 0;
                _checkOffscreen = false;
                _schedule.Restart();
            }
            var pauseMenu = _commands[TrayCommand.Pause];
            pauseMenu.DropDownItems[0].PerformClick();
            _commands[TrayCommand.Long].PerformClick();
            Require(_schedule.Remaining == TimeSpan.FromMinutes(15), "Tray pause");
            _commands[TrayCommand.Resume].PerformClick();
            Require(_schedule.Phase == BreakPhase.Working, "Tray resume");
            Require(BreakWindow.FormatTime(TimeSpan.FromMilliseconds(1)) == "00:01" &&
                BreakWindow.FormatTime(TimeSpan.FromMinutes(180)) == "3:00:00", "Timer rounding");
            var work = new Drawing.Rectangle(-1920, -180, 1920, 1040);
            Require(BreakWindow.Fit(work, new Size(490, BreakWindow.CompactHeight), 144) == new Drawing.Rectangle(-762, 569, 735, 264), "150% DPI");
            var small = new Drawing.Rectangle(-450, 200, 400, 250);
            Require(BreakWindow.Fit(small, new Size(490, BreakWindow.CompactHeight), 192) == small, "Clamped 200% DPI");
            var sampleSize = BreakWindow.Fit(work, new Size(490, 210), 144);
            var centered = BreakWindow.CenterSample(sampleSize, new Drawing.Rectangle(-1550, 0, 1100, 800), work);
            Require(centered == new Drawing.Rectangle(-1368, 242, 735, 315), "Centered compact preview at 150% DPI");
            Require(work.Contains(BreakWindow.CenterSample(sampleSize, small, work)), "Partly offscreen owner");
            var middle = BreakWindow.PlaceWarning(WarningPosition.Center, sampleSize, null, work, null);
            var high = BreakWindow.PlaceWarning(WarningPosition.TopCenter, sampleSize, null, work, null);
            Require(middle == new Drawing.Rectangle(-1328, 182, 735, 315) &&
                high == new Drawing.Rectangle(-1328, -153, 735, 315), "Warning anchors at 150% DPI");
            foreach (var position in Enum.GetValues<WarningPosition>())
                Require(BreakWindow.PlaceWarning(position, small, small, small, small.Location) == small, "Clamped warning");
            var settingsArea = new Drawing.Rectangle(-1080, -120, 970, 980);
            var reminder = BreakWindow.PlaceWarning(WarningPosition.Automatic, sampleSize, settingsArea, work, null);
            Require(work.Contains(reminder) && !settingsArea.IntersectsWith(reminder), "Warning leaves settings accessible");
            var onMaximized = BreakWindow.AvoidSettings(sampleSize, work, work);
            Require(work.Contains(onMaximized) && onMaximized.Top >= work.Top + 42 &&
                onMaximized.Bottom < work.Bottom - 100, "Caption and footer on maximized settings");
            var pointer = new Drawing.Point(sampleSize.X + 100, sampleSize.Y + 60);
            var clear = BreakWindow.AvoidSettings(sampleSize, null, work, pointer);
            Require(work.Contains(clear) && !clear.Contains(pointer) && clear.Bottom == sampleSize.Bottom, "Avoid pointer at 150% DPI");
            var topRight = new Drawing.Point(onMaximized.Left + 20, onMaximized.Top + 50);
            var topLeft = BreakWindow.AvoidSettings(sampleSize, work, work, topRight);
            Require(!topLeft.Contains(topRight) && work.Contains(topLeft) && topLeft.Top == onMaximized.Top,
                "Prefer opposite top corner");
            Require(BreakWindow.AvoidSettings(small, small, small, small.Location) == small, "Constrained working area");

            Advance(TimeSpan.FromSeconds(59), false, false);
            _settings.LongMinutes.Text = "";
            _settings.ExerciseSample.SelectedIndex = 2;
            _settings.TryShort.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(_preview == BreakPhase.Short && _previewExercise == Exercise.Blink &&
                    _schedule.UpcomingExercise == Exercise.Distance && _windows.Count > 0, "Short sample with an unfinished long interval");
            _settings.LongMinutes.Text = "2";
            _settings.ExerciseSample.SelectedIndex = 0;
            CancelFailedSurface();
            Require(_schedule.NextShort == TimeSpan.FromSeconds(1) && _windows.Count == 0, "Preview placement failure");
            Require(Preview(strict, true) is null && _windows.Count > 0, "Long preview");
            var art = _windows[0].Artwork as MoonTiger ?? throw new InvalidOperationException("Portrait control");
            Require(art.Portrait.Source == MoonTiger.Guardian &&
                    art.Viewport.Width == 1536 && art.Viewport.Height == 1024, "Full tiger");
            art.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Require(!art.IsMoving && art.ActualWidth > 0, "Static artwork");
            art.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            var animated = new MoonTiger(true);
            animated.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Require(animated.IsMoving == (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast), "System motion policy");
            animated.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            Require(!animated.IsMoving, "Motion cleanup");
            if (artFile is not null) RenderArt(new MoonTiger(false), artFile);
            VerifyDrawings(samples);
            Advance(TimeSpan.FromSeconds(1), false, false);
            Require(_preview is null && _rendered == BreakPhase.Short && _windows.Count == Forms.Screen.AllScreens.Length, "Real short takes priority");
            Require(_schedule.CurrentExercise == Exercise.Distance && _windows.All(w =>
                w.Artwork is System.Windows.Controls.Border { Background: ImageBrush { ImageSource: BitmapImage image } } &&
                image.UriSource.AbsolutePath.EndsWith("/Distance.png", StringComparison.OrdinalIgnoreCase)),
                "Automatic full-screen break shows the first rotation exercise on every display");
            _windows[0].VerifyExit(keyboard: true);
            Require(_windows.Count == 0 && _schedule.NextLong == TimeSpan.FromMinutes(1), "Strict short Escape");
            Advance(TimeSpan.FromSeconds(30), false, false);
            Require(_rendered == BreakPhase.Warning && Preview(strict, false) is not null, "Warning priority");
            Advance(TimeSpan.FromSeconds(3), false, true);
            Require(_windows.Count == 0 && _schedule.Remaining == TimeSpan.FromSeconds(30), "Hidden warning");
            Advance(TimeSpan.Zero, false, false);
            _windows.Single().VerifyExit(keyboard: false); // Start button on the resumed warning
            Require(_rendered == BreakPhase.Long, "Start from warning");
            _windows[^1].VerifyExit(keyboard: false);
            Require(_windows.Count == 0 && _schedule.Phase == BreakPhase.Working, "Emergency button");
            _schedule.BeginLong();
            Render();
            _windows[0].VerifyExit(keyboard: true);
            Require(_windows.Count == 0 && _schedule.Phase == BreakPhase.Working, "Strict long Escape");

            _schedule.Pause(TimeSpan.FromMinutes(15));
            Preview(strict with { FullscreenShort = false }, false);
            Advance(TimeSpan.FromSeconds(5), false, false);
            Require(_windows.Count == 0 && _schedule.Remaining == TimeSpan.FromSeconds(895), "Preview timeout while paused");
            Preview(strict, true);
            _windows[^1].VerifyExit(keyboard: true);
            Require(_windows.Count == 0 && _schedule.Phase == BreakPhase.Paused, "Close preview");
            Require(!_settings.IsVisible && _tray is null && _timer is null, "Isolated startup");
            _settings.FitSettings(640, 450);
            Require(_settings.Width <= 640 && _settings.Height <= 450, "Small work area at high DPI");
            _settings.AllowClose = true;
            _settings.Close();
            File.WriteAllText(resultFile, "PASS: matching compact and full-screen exercise artwork and portrait frames, " +
                "independent break and preview selections, portable settings upgrade, language-only save and locked-file retry, " +
                $"tray startup and second launch policy, {Enum.GetValues<TrayIconKind>().Length} 9-frame icons, settings and validation, weekly hours, short idle credit, manual short break and live tray status, custom postponement, {Strings.Codes.Length} languages and system choice, 760x656 and 490x480 layouts, warning actions and placement, hidden tray commands, autostart intent, preview collision and timeout, all break actions, strict Escape and button, simulated DPI bounds, tiger and clock artwork, background alpha, {Enum.GetValues<Exercise>().Length} illustrated exercises, {Enum.GetValues<WindowScene>().Length} window scenes, palette, motion policy and cleanup. " +
                "Short replay, long resume, independent snooze durations and limits. " +
                (offscreen ? "Compact previews and tray exercises beyond the desktop, no activation, countdowns, automatic close, Postpone and End break hit test." : "Hidden HWNDs only."));
            Shutdown(0);
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(resultFile, ex.ToString()); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
            Shutdown(1);
        }
    }

    /// <summary>Use real dispatcher intervals while keeping idle, session and foreground observations synthetic.</summary>
    private void VerifyCompactCountdown(BreakWindow surface, int seconds, bool animated = true)
    {
        if (!_verifying || !_checkOffscreen || !surface.IsVisible || surface.IsActive || _tray is not null || _timer is not null)
            throw new InvalidOperationException("Expected an isolated exercise.");
        var frames = new HashSet<string> { surface.TimeText };
        var loop = new DispatcherFrame();
        var clock = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
        var art = surface.Artwork ?? throw new InvalidOperationException("Expected exercise portrait.");
        bool activated = false;
        bool motion = art is MoonTiger { IsMoving: true };
        bool allowMotion = animated && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
        _lastTick = DesktopIntegration.Uptime;
        long start = _preview.HasValue
            ? _previewFrame ?? throw new InvalidOperationException("Preview clock missing.")
            : _lastTick;
        clock.Tick += (_, _) =>
        {
            activated |= surface.IsActive;
            Advance(TakeElapsed(), false, false);
            if (!surface.IsVisible || _lastTick - start >= (seconds + 3) * 1000) loop.Continue = false;
            else frames.Add(surface.TimeText);
        };
        clock.Start();
        try { Dispatcher.PushFrame(loop); }
        finally { clock.Stop(); }
        if (activated || motion != allowMotion || surface.IsVisible || _lastTick - start < seconds * 1000 ||
            !frames.SetEquals(Enumerable.Range(1, seconds).Select(s => BreakWindow.FormatTime(TimeSpan.FromSeconds(s)))))
            throw new InvalidOperationException($"Compact countdown ({_lastTick - start} ms): {string.Join(", ", frames)}. " +
                $"Artwork={art.GetType().Name}, motion={motion}, expected={allowMotion}, activated={activated}, visible={surface.IsVisible}.");
    }

    private static void RenderArt(MoonTiger art, string file)
    {
        art.Measure(new Size(205, 205));
        art.Arrange(new Rect(0, 0, 205, 205));
        art.UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(410, 410, 192, 192, System.Windows.Media.PixelFormats.Pbgra32);
        var drawing = new System.Windows.Media.DrawingVisual();
        using (var context = drawing.RenderOpen())
            context.DrawRectangle(new System.Windows.Media.VisualBrush(art), null, new System.Windows.Rect(0, 0, 205, 205));
        bitmap.Render(drawing);
        SavePng(bitmap, file);
    }

    // Only the self-check renders offscreen samples. It never calls Show, starts timers or saves preferences.
    private void VerifyDrawings(string? samples)
    {
        VerifyIllustrations(samples);
        var eyes = new MoonTiger(false, fullBody: true, eyesOnly: true);
        eyes.PrepareMotionSample();
        var rest = Pose(eyes, 0);
        var gaze = Pose(eyes, 1.6);
        var lower = new Int32Rect(0, 155, 540, 205);
        if (SamePixels(rest, gaze) || !SamePixels(new CroppedBitmap(rest, lower), new CroppedBitmap(gaze, lower))
            || !SamePixels(rest, Pose(eyes, .35)))
            throw new InvalidOperationException("Eyes-only mode must move the eyes without animating the body or pendant.");

        var bodySample = new MoonTiger(false, fullBody: true);
        bodySample.PrepareMotionSample();
        var restFrame = Pose(bodySample, 0);
        var inhale = Pose(bodySample, 2.45);
        // Exercise both buffers after warmup. One new vertex array per pose would exceed 2.6 MB.
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 1; i <= 32; i++) bodySample.SeekForCheck(i / 30d);
        if (GC.GetAllocatedBytesForCurrentThread() - allocated > 1024 * 1024)
            throw new InvalidOperationException("Excessive allocations during body motion.");
        var shoulder = new Int32Rect(180, 39, 93, 65);
        if (SamePixels(new CroppedBitmap(restFrame, shoulder), new CroppedBitmap(inhale, shoulder)) ||
            !SamePixels(inhale, Pose(bodySample, 2.45)) || !SamePixels(restFrame, Pose(bodySample, 5)))
            throw new InvalidOperationException("Shoulders must rise and return to rest across frame swaps.");
        if (samples is not null)
        {
            SavePng(restFrame, Path.Combine(samples, "Rest.png"));
            SavePng(inhale, Path.Combine(samples, "Breath.png"));
            SaveMotion(bodySample, Path.Combine(samples, "Body.gif"));
        }

        foreach (var exercise in Enum.GetValues<Exercise>())
        {
            var surface = new BreakWindow(BreakPhase.Short, Preferences, false, false, true, false, exercise);
            var full = new BreakWindow(BreakPhase.Short, Preferences, false, true, true, false, exercise);
            try
            {
                var body = (FrameworkElement)surface.Content;
                surface.UpdateTime(TimeSpan.FromSeconds(8));
                var frame = Snapshot(body, 490, BreakWindow.CompactHeight);
                if (samples is not null && exercise == Exercise.Horizontal)
                    SavePng(frame, Path.Combine(samples, "Short.png"));
                var portrait = surface.Artwork as MoonTiger ?? throw new InvalidOperationException($"Missing portrait for {exercise}.");
                bool still = exercise.IsStill();
                if (portrait.Portrait.Source is not BitmapSource { PixelWidth: 1536, PixelHeight: 1024 } ||
                    (portrait.Portrait.Source == MoonTiger.Guardian) == still || portrait.Viewport.Width != 768)
                    throw new InvalidOperationException($"Missing embedded tiger for {exercise}.");
                if (full.Artwork is not MoonTiger enlarged || enlarged.Portrait.Source != portrait.Portrait.Source ||
                    enlarged.Viewport.Width != portrait.Viewport.Width || enlarged.Viewport.Height != portrait.Viewport.Height ||
                    enlarged.Width != enlarged.Height || enlarged.Width <= portrait.Width)
                    throw new InvalidOperationException($"Full-screen short break changed the portrait crop for {exercise}.");
                portrait.SeekForCheck(1.7);
                enlarged.SeekForCheck(1.7);
                // Compare the same point in the exercise before the two viewboxes scale it for display.
                if (!SamePixels(Snapshot(portrait.Viewport, 768, 768), Snapshot(enlarged.Viewport, 768, 768)))
                    throw new InvalidOperationException($"Different short break frames for {exercise}.");
                var active = Snapshot(body, 490, BreakWindow.CompactHeight);
                if (still)
                {
                    if (!SamePixels(frame, active)) throw new InvalidOperationException("Static frame changed.");
                    if (samples is not null && exercise == Exercise.Distance) SavePng(frame, Path.Combine(samples, "Distance.png"));
                    continue;
                }
                portrait.SeekForCheck(5);
                if (SamePixels(frame, active) || !SamePixels(frame, Snapshot(body, 490, BreakWindow.CompactHeight)))
                    throw new InvalidOperationException($"Unexpected animation frames for {exercise}.");
                if (samples is null) continue;
                var sample = new MoonTiger(false, exercise);
                sample.PrepareMotionSample();
                if (exercise == Exercise.Horizontal)
                    SavePng(Pose(sample, 0), Path.Combine(samples, "tiger.png"));
                if (exercise is Exercise.Horizontal or Exercise.Blink) SaveMotion(sample, Path.Combine(samples, $"{exercise}.gif"));
            }
            finally { full.Dismiss(); surface.Dismiss(); }
        }
        // Check the rendered alpha, not just the XAML values. A parent opacity would also fade the controls.
        foreach (var phase in new[] { BreakPhase.Short, BreakPhase.Long, BreakPhase.Warning })
        {
            bool full = phase != BreakPhase.Warning;
            var surface = new BreakWindow(phase, Preferences with { Animate = false, ScreenRgb = 0, WarningRgb = 0 }, false, full, true, false, Exercise.Horizontal);
            try
            {
                surface.UpdateTime(TimeSpan.FromSeconds(phase == BreakPhase.Long ? 300 : phase == BreakPhase.Short ? 8 : 30));
                var body = (FrameworkElement)surface.Content;
                var frame = full ? Snapshot(body, 1280, 800) : Snapshot(body, (int)surface.Width, (int)surface.Height);
                byte[] pixel = new byte[4];
                frame.CopyPixels(new Int32Rect(26, 26, 1, 1), pixel, 4, 0);
                int expected = SystemParameters.HighContrast ? 255 : full ? 204 : 210;
                if (!SystemParameters.HighContrast && (pixel[0] != 0 || pixel[1] != 0 || pixel[2] != 0))
                    throw new InvalidOperationException($"Unexpected {phase} default color.");
                if (Math.Abs(pixel[3] - expected) > 1 || surface.Opacity != 1 || body.Opacity != 1)
                    throw new InvalidOperationException($"Unexpected {phase} backdrop alpha {pixel[3]}.");
                if (samples is not null)
                    SavePng(frame, Path.Combine(samples, phase == BreakPhase.Short ? "FullShort.png" : $"{phase}.png"));
            }
            finally { surface.Dismiss(); }
        }
        VerifyLayout(samples);
        if (samples is null) return;
        TrayMenu.RenderSample(_menu!, Path.Combine(samples, "Tray.png"));
        TrayMenu.RenderSample((Forms.ToolStripDropDownMenu)_commands[TrayCommand.Pause].DropDown,
            Path.Combine(samples, "PauseMenu.png"));
    }

    private void VerifyIllustrations(string? samples)
    {
        var compact = new Dictionary<string, (Uri, Int32Rect)>();
        foreach (bool full in new[] { false, true })
        {
            foreach (var scene in Enum.GetValues<WindowScene>())
            {
                var image = MoonTiger.LoadScene(scene, full);
                var size = scene == WindowScene.OpenWindow ? (full ? (1152, 768) : (510, 340))
                    : (full ? (1448, 1086) : (512, 384));
                VerifyFrame(image, size, full, Exercise.Distance, true, $"Window-{scene}");
            }
            var panels = new HashSet<Int32Rect>();
            foreach (var exercise in Enum.GetValues<Exercise>())
            {
                var now = new DateTime(2026, 12, 14, 13, 30, 0);
                var image = MoonTiger.Advice(exercise, false, full, false, now);
                bool panel = exercise is Exercise.Blink or Exercise.Horizontal or Exercise.Vertical or Exercise.Circle;
                if (panel && (image is not BitmapImage tile || !panels.Add(tile.SourceRect)))
                    throw new InvalidOperationException($"Missing or repeated panel for {exercise}.");
                var size = panel ? (292, 365) : full ? (1152, 768) : (510, 340);
                VerifyFrame(image, size, full, exercise, false, $"Advice-{exercise}");
                bool moving = !exercise.IsStill() && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
                if ((MoonTiger.Advice(exercise, false, full, true, now) is null) != moving)
                    throw new InvalidOperationException($"Unexpected animation choice for {exercise}.");
            }
        }

        void VerifyFrame(BitmapSource? image, (int, int) size, bool full, Exercise exercise, bool window, string name)
        {
            if (image is not BitmapImage { IsFrozen: true } bitmap || (image.PixelWidth, image.PixelHeight) != size)
                throw new InvalidOperationException($"Missing or distorted illustration: {name}, full={full}");
            var source = (bitmap.UriSource, bitmap.SourceRect);
            if (!full) compact.Add(name, source);
            else if (compact[name] != source)
                throw new InvalidOperationException($"Full-screen short break changed the illustration for {name}.");
            var surface = new BreakWindow(BreakPhase.Short, Preferences with { WindowNearby = window, Animate = false },
                false, full, true, false, exercise, scene: image);
            try
            {
                surface.UpdateTime(TimeSpan.FromSeconds(20));
                var frame = Snapshot((FrameworkElement)surface.Content, full ? 1280 : 490, full ? 800 : BreakWindow.CompactHeight);
                if (surface.Artwork is not { ActualWidth: > 0 } art ||
                    Math.Abs(art.ActualWidth * image.PixelHeight - art.ActualHeight * image.PixelWidth) > 0.01)
                    throw new InvalidOperationException($"Bad view size: {name}");
                if (samples is not null)
                    SavePng(frame, Path.Combine(samples, $"{name}{(full ? "-Full" : "")}.png"));
            }
            finally { surface.Dismiss(); }
        }
    }

    private void VerifyLayout(string? samples)
    {
        var form = _settings!;
        var saved = Strings.Code;
        var savedStatus = form.StatusText.Text;
        try
        {
            foreach (var language in Strings.Codes)
            {
                Strings.SetLanguage(language);
                form.RefreshLanguage();
                form.SelectLanguage(language);
                form.UpdateStatus(WorkingStatus(), null);
                var small = Snapshot(form.WindowBody, 490, 480, form.Background);
                if (form.SettingsScroll.ViewportHeight < 120 || form.SaveButton.ActualWidth <= 0 ||
                    form.TrayButton.ActualWidth <= 0 || form.DefaultsButton.ActualWidth <= 0 ||
                    form.TrayButton.ActualWidth + form.SaveButton.ActualWidth + form.DefaultsButton.ActualWidth + 20 > 450 ||
                    form.SettingsScroll.ScrollableHeight <= 0)
                    throw new InvalidOperationException($"Narrow settings in {language}");
                var normal = Snapshot(form.WindowBody, 760, 656, form.Background);
                var overflow = form.SettingsScroll.ScrollableHeight;
                form.SettingsTabs.SelectedIndex = 2;
                var palette = Snapshot(form.WindowBody, 760, 656, form.Background);
                if (form.ScreenPalette.Children.Count != 12 || form.WarningSample.ActualHeight <= 0)
                    throw new InvalidOperationException($"Palette in {language}");
                if (samples is not null && language == "ru") SavePng(palette, Path.Combine(samples, "Colors.png"));
                form.SettingsTabs.SelectedIndex = 1;
                form.WorkHoursEnabled.IsChecked = true;
                form.CreditShortIdle.IsChecked = true;
                var scheduleSmall = Snapshot(form.WindowBody, 490, 480, form.Background);
                var narrowHeight = form.ScheduleScroll.ScrollableHeight;
                var schedule = Snapshot(form.WindowBody, 760, 656, form.Background);
                var scheduleOverflow = form.ScheduleScroll.ScrollableHeight;
                if (samples is not null && language is ("ru" or "de" or "fr"))
                {
                    var suffix = language == "ru" ? "" : $"-{language}";
                    SavePng(schedule, Path.Combine(samples, $"Schedule{suffix}.png"));
                    SavePng(scheduleSmall, Path.Combine(samples, $"ScheduleSmall{suffix}.png"));
                }
                form.WorkHoursEnabled.IsChecked = Preferences.WorkHoursEnabled;
                form.CreditShortIdle.IsChecked = Preferences.CreditShortIdle;
                form.SettingsTabs.SelectedIndex = 0;
                form.WindowBody.UpdateLayout();
                if (samples is not null && language is ("ru" or "de" or "fr"))
                {
                    var suffix = language == "ru" ? "" : $"-{language}";
                    SavePng(normal, Path.Combine(samples, $"Settings{suffix}.png"));
                    SavePng(small, Path.Combine(samples, $"Narrow{suffix}.png"));
                }
                if (overflow > 1 || form.TryShort.ActualHeight < 28 || form.TryLong.ActualHeight < 28 ||
                    scheduleOverflow > 1 || narrowHeight <= 0 || form.TrayIconSelector.Items.Count != Enum.GetValues<TrayIconKind>().Length)
                    throw new InvalidOperationException($"Settings in {language}: overflow {overflow}, schedule {scheduleOverflow}, narrow {narrowHeight}");

                foreach (var (name, exercise, window, strict) in new[]
                {
                    ("short", Exercise.Distance, false, false), ("window-summer-guest", Exercise.Distance, true, false),
                    ("stretch", Exercise.Stretch, false, false), ("emergency", Exercise.Distance, false, true)
                })
                {
                    var image = MoonTiger.Advice(exercise, window, false, false, new DateTime(2026, 12, 14, 12, 0, 0));
                    var card = new BreakWindow(BreakPhase.Short, Preferences with { Strict = strict, WindowNearby = window },
                        false, false, true, false, exercise, scene: image) { ShowActivated = false };
                    try
                    {
                        card.UpdateTime(TimeSpan.FromSeconds(20));
                        var frame = Snapshot((FrameworkElement)card.Content, (int)card.Width, (int)card.Height, scale: 2);
                        card.VerifyCompactAction(strict);
                        if (samples is not null && language is "en" or "ru")
                            SavePng(frame, Path.Combine(samples, $"{name}-{language}.png"));
                    }
                    finally { card.Dismiss(); }
                }
                foreach (bool repeat in new[] { false, true })
                {
                    var warning = new BreakWindow(BreakPhase.Warning, Preferences with { Strict = false }, false,
                        false, true, repeat, Exercise.Horizontal) { ShowActivated = false };
                    try
                    {
                        warning.UpdateTime(TimeSpan.FromSeconds(30));
                        var frame = Snapshot((FrameworkElement)warning.Content, (int)warning.Width, (int)warning.Height);
                        if (!warning.HasAction(BreakAction.Postpone) || warning.HasAction(BreakAction.Refuse) != repeat ||
                            warning.Height > 230 || warning.IsVisible || warning.TimeText != "00:30")
                            throw new InvalidOperationException($"Warning layout in {language}");
                        if (samples is not null && language is ("ru" or "de" or "fr"))
                        {
                            var name = repeat ? "Postponed" : "Reminder";
                            SavePng(frame, Path.Combine(samples, $"{name}-{language}.png"));
                        }
                    }
                    finally { warning.Dismiss(); }
                }
            }
        }
        finally
        {
            Strings.SetLanguage(saved);
            form.RefreshLanguage();
            form.SelectLanguage(Preferences.Language);
            form.UpdateStatus(savedStatus, PreviewUnavailable);
        }
    }

    private static BitmapSource Pose(MoonTiger tiger, double seconds)
    {
        tiger.SeekForCheck(seconds);
        return Snapshot(tiger, tiger.Viewport.Width > 768 ? 540 : 360, 360, new SolidColorBrush(Color.FromRgb(17, 31, 49)));
    }

    private static RenderTargetBitmap Snapshot(FrameworkElement element, int width, int height, Brush? background = null, int scale = 1)
    {
        var size = new Size(width, height);
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        var bitmap = new RenderTargetBitmap(width * scale, height * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        if (background is not null)
        {
            var backdrop = new DrawingVisual();
            using (var dc = backdrop.RenderOpen()) dc.DrawRectangle(background, null, new Rect(size));
            bitmap.Render(backdrop);
        }
        bitmap.Render(element);
        return bitmap;
    }

    private static bool SamePixels(BitmapSource left, BitmapSource right)
    {
        int stride = left.PixelWidth * 4;
        byte[] a = new byte[stride * left.PixelHeight], b = new byte[a.Length];
        left.CopyPixels(a, stride, 0);
        right.CopyPixels(b, stride, 0);
        return a.AsSpan().SequenceEqual(b);
    }

    private static void SavePng(BitmapSource source, string file)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var stream = File.Create(file);
        encoder.Save(stream);
    }

    private static void SaveMotion(MoonTiger portrait, string file)
    {
        // WPF's GIF encoder emits zero frame delays on Windows. Use its compressed image blocks,
        // write full frames because motion spans the shoulders, tail and face.
        using var output = File.Open(file, FileMode.CreateNew, FileAccess.Write);
        var previous = Pose(portrait, 0);
        int start = 0;
        for (int i = 1; i <= 100; ++i)
        {
            var next = Pose(portrait, i / 20d);
            if (SamePixels(previous, next) && i < 100) continue;
            bool first = start == 0;
            var encoder = new GifBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(previous));
            using var buffer = new MemoryStream();
            encoder.Save(buffer);
            var gif = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);
            // Require a logical screen without a global palette, a control extension and a local palette.
            if (gif.Length < 33 || (gif[10] & 128) != 0 || !gif[13..16].SequenceEqual(new byte[] { 33, 249, 4 }) ||
                gif[21] != 44 || (gif[30] & 128) == 0 || gif[^1] != 59)
                throw new InvalidDataException("Unexpected WPF GIF layout.");
            if (first)
            {
                output.Write(gif[..13]);
                output.Write(new byte[] { 33, 255, 11 });
                output.Write("NETSCAPE2.0"u8);
                output.Write(new byte[] { 3, 1, 0, 0, 0 });
            }

            gif[16] = 4;
            BitConverter.TryWriteBytes(gif[17..], (ushort)((i - start) * 5));
            output.Write(gif[13..^1]);
            previous = next;
            start = i;
        }
        output.WriteByte(59);
    }
}
