using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace TigerEye;

public partial class App
{
    /// <summary>Exercise the actual routed commands without opening a menu or touching user preferences.</summary>
    private void VerifyButtons(string? samples)
    {
        static void Check(bool success, string step)
        {
            if (!success) throw new InvalidOperationException($"Button check failed: {step}");
        }

        static void Click(Button button)
        {
            Check(button.IsEnabled, button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        }

        BreakWindow Surface(BreakPhase phase)
        {
            Check(_rendered == phase && _windows.Count > 0 && _windows.All(w => !w.IsVisible), $"hidden {phase}");
            return _windows[^1];
        }

        if (!_verifying || _tray is not null || _timer is not null || _windows.Count != 0 || _preview.HasValue ||
            _settings is not { IsVisible: false, AllowClose: false } form || _menu is not { Visible: false })
            throw new InvalidOperationException("Button checks require isolated hidden startup.");

        var originalSchedule = _schedule;
        var saved = Preferences;
        var language = Strings.Code;
        var heading = form.Heading.Text;
        var open = _commands[TrayCommand.Open];
        var shortNow = _commands[TrayCommand.Short];
        var longNow = _commands[TrayCommand.Long];
        var pause = _commands[TrayCommand.Pause];
        var resume = _commands[TrayCommand.Resume];
        var status = _commands[TrayCommand.Status];
        var trayCaption = open.Text;
        _schedule = new BreakSchedule(saved);
        try
        {
            form.ShortMinutes.Text = "0";
            form.ExerciseSample.SelectedIndex = 1;
            Click(form.TrayButton);
            Check(!form.IsVisible && form.ShortMinutes.Text == saved.ShortMinutes.ToString() &&
                  form.ExerciseSample.SelectedIndex == 0, "discard unsaved edits");

            var alternate = Strings.Codes.First(code => !code.Equals(language, StringComparison.OrdinalIgnoreCase));
            form.LongMinutes.Text = "";
            form.ShortExercise.SelectedValue = Exercise.Vertical;
            form.ExerciseSample.SelectedIndex = 2;
            form.TrayIconSelector.SelectedIndex = 4;
            form.ShortPostponeMinutes.SelectedItem = 3;
            form.LongPostponeMinutes.SelectedItem = 5;
            form.LanguageSelector.SelectedIndex = Array.IndexOf(Strings.Codes, alternate) + 1;
            var translated = saved with { Language = alternate };
            Check(Preferences == translated && Strings.Code == alternate && form.LongMinutes.Text == "" &&
                  form.ShortExercise.SelectedValue is Exercise.Vertical && form.ExerciseSample.SelectedIndex == 2 &&
                  form.TrayIconSelector.SelectedIndex == 4 && form.ShortPostponeMinutes.SelectedItem is 3 &&
                  form.LongPostponeMinutes.SelectedItem is 5 &&
                  open.Text != trayCaption && form.Heading.Text != heading, "instant language preserves drafts");
            Click(form.TrayButton);
            Check(Preferences == translated && Strings.Code == alternate && form.TrayIconSelector.SelectedIndex == 0 &&
                  form.ShortExercise.SelectedIndex == 0 && form.ExerciseSample.SelectedIndex == 0 &&
                  form.ShortPostponeMinutes.SelectedItem is 1 && form.LongPostponeMinutes.SelectedItem is 3 &&
                  form.LanguageSelector.SelectedIndex == Array.IndexOf(Strings.Codes, alternate) + 1,
                  "closing keeps language only");
            form.LongEnabled.IsChecked = true;
            form.LongMinutes.Text = "1";
            form.Warning.Text = "60";
            Click(form.SaveButton);
            Check(Preferences == translated && Strings.Code == alternate && form.Feedback.Text.Length > 0 &&
                  form.Warning.SelectedText == "60", "invalid warning does not apply the draft");

            form.LongMinutes.Text = "2";
            form.Warning.Text = "30";
            form.LongLength.Text = "1";
            form.ShortEnabled.IsChecked = true;
            form.ShortMinutes.Text = "1";
            form.ShortSeconds.Text = "9";
            form.Strict.IsChecked = false;
            form.Idle.IsChecked = false;
            form.FullShort.IsChecked = false;
            form.Fullscreen.IsChecked = false;
            form.ExerciseSample.SelectedItem = form.ExerciseSample.Items.OfType<ComboBoxItem>()
                .Single(item => item.Tag is Exercise.Distance);
            form.WindowNearby.IsChecked = false;
            Click(form.TryShort);
            Check(Surface(BreakPhase.Short).Artwork is Border { Background: System.Windows.Media.ImageBrush {
                ImageSource: System.Windows.Media.Imaging.BitmapImage distance } }
                && distance.UriSource.AbsolutePath.EndsWith("/Distance.png", StringComparison.OrdinalIgnoreCase),
                "cliff illustration without a window");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.ClosePreview);
            form.WindowNearby.IsChecked = true;
            foreach (bool full in new[] { false, true })
            {
                form.FullShort.IsChecked = full;
                Click(form.TryShort);
                var art = Surface(BreakPhase.Short).Artwork;
                Check(!Surface(BreakPhase.Short).HasAction(BreakAction.Postpone), "no short preview snooze");
                Check(art is Border { Background: System.Windows.Media.ImageBrush { ImageSource: { } source } }
                    && _windows.All(w => w.Artwork is Border { Background: System.Windows.Media.ImageBrush b }
                        && ReferenceEquals(b.ImageSource, source))
                    && Preferences.WindowNearby == saved.WindowNearby, "share window scene across screens using draft");
                Surface(BreakPhase.Short).VerifyButton(BreakAction.ClosePreview);
            }
            form.FullShort.IsChecked = false;
            form.MotionSelector.SelectedIndex = (int)MotionMode.EyesOnly;
            form.ScreenHex.Text = "#INVALID";
            Click(form.SaveButton);
            Check(form.SettingsTabs.SelectedIndex == 2 && Preferences.ScreenRgb == 0, "reject malformed RGB");
            Click((Button)form.ScreenPalette.Children[2]);
            form.WarningHex.Text = "#FAFCEF";
            Click(form.SaveButton);
            Check(Preferences is { Motion: MotionMode.EyesOnly, ScreenRgb: 0x123854, WarningRgb: 0xFAFCEF },
                "save independent palette and custom colors with eyes only");
            form.SettingsTabs.SelectedIndex = 0;
            form.MotionSelector.SelectedIndex = (int)MotionMode.Off;
            form.Sound.IsChecked = false;
            Click(form.SaveButton);
            Check(Preferences.Language == alternate && Strings.Code == alternate && open.Text != trayCaption &&
                  form.Heading.Text != heading && form.Language.IetfLanguageTag == Strings.Code, "apply language");
            Check(Preferences is { ShortEnabled: true, ShortMinutes: 1, ShortSeconds: 9, LongEnabled: true,
                LongMinutes: 2, LongLengthMinutes: 1, WarningSeconds: 30, Strict: false, TrackIdle: false,
                FullscreenShort: false, ProtectFullscreen: false, WindowNearby: true, Animate: false, Sound: false },
                "apply valid intervals and switches");

            form.ExerciseSample.SelectedItem = form.ExerciseSample.Items.OfType<ComboBoxItem>()
                .Single(item => item.Tag is Exercise.Circle);
            var deadlines = (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise);
            Click(form.TryShort);
            Check(_preview == BreakPhase.Short && _previewExercise == Exercise.Circle &&
                Surface(BreakPhase.Short).Artwork is Border { Background: System.Windows.Media.ImageBrush {
                    ImageSource: System.Windows.Media.Imaging.BitmapImage firefly } } &&
                firefly.SourceRect.X == 1237, "selected firefly panel with motion off");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.ClosePreview);
            Check(_preview is null && _windows.Count == 0, "close short sample");
            Click(form.TryLong);
            Check(_preview == BreakPhase.Long && _schedule.Phase == BreakPhase.Working &&
                !Surface(BreakPhase.Long).HasAction(BreakAction.Postpone), "long sample without snooze");
            if (!SystemParameters.HighContrast)
                Check(((Border)Surface(BreakPhase.Long).Content).Background is System.Windows.Media.SolidColorBrush brush
                    && brush.Color == BreakWindow.PaletteColor(0x123854) && Surface(BreakPhase.Long).HasReadableActions,
                    "custom full-screen color and legible close action");
            Surface(BreakPhase.Long).VerifyButton(BreakAction.ClosePreview);
            Check(_preview is null && _windows.Count == 0 &&
                  deadlines == (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise), "preview isolation");

            // Exercise the real handlers without opening the popup or sending input to the desktop.
            _openRequestedForCheck = _exitRequestedForCheck = false;
            open.PerformClick();
            Check(_openRequestedForCheck && !form.IsVisible && !_exitRequestedForCheck, "open settings request");
            Check(!status.Enabled && status.Text == WorkingStatus() && status.Text.Contains("01:00") &&
                status.Text.Contains("02:00"), "both tray timers");
            Advance(TimeSpan.FromSeconds(7), false, false);
            Check(status.Text == WorkingStatus() && status.Text.Contains("00:53"), "live tray countdown");
            Click(form.TryShort);
            shortNow.PerformClick();
            var manual = Surface(BreakPhase.Short);
            Check(_preview is null && !shortNow.Enabled && manual.Artwork is Border && _schedule.CurrentExercise == deadlines.UpcomingExercise &&
                _schedule.UpcomingExercise == Exercise.Blink && _schedule.NextLong == TimeSpan.FromSeconds(113) &&
                manual.HasAction(BreakAction.Skip) && !manual.HasAction(BreakAction.ClosePreview) && !manual.HasAction(BreakAction.Emergency) &&
                manual.TimeText == "00:09", "start a real compact rest from the tray, superseding the sample");
            Advance(TimeSpan.FromSeconds(9), false, false);
            Check(_windows.Count == 0 && shortNow.Enabled && _schedule.NextLong == TimeSpan.FromSeconds(104) &&
                _schedule.NextShort == TimeSpan.FromMinutes(1), "manual short rest resets only the short interval");
            shortNow.PerformClick();
            Advance(TimeSpan.FromSeconds(3), false, false);
            var compact = Surface(BreakPhase.Short);
            compact.VerifyButton(BreakAction.Skip);
            Check(_windows.Count == 0 && shortNow.Enabled && _schedule.Phase == BreakPhase.Working &&
                _schedule.NextShort == TimeSpan.FromMinutes(1) && _schedule.NextLong == TimeSpan.FromSeconds(101),
                "end a compact exercise without delaying the long break");
            shortNow.PerformClick();
            Check(!compact.RequestExit() && DismissActiveBreak() && _windows.Count == 0 && !DismissActiveBreak(),
                "Escape in settings ends the current compact exercise only");
            var durations = pause.DropDownItems;
            int[] minutes = [15, 60, 180];
            Check(durations.Count == minutes.Length, "pause options");
            for (int i = 0; i < durations.Count; i++)
            {
                durations[i].PerformClick();
                Check(!longNow.Enabled && !shortNow.Enabled && resume.Enabled, "pause menu availability");
                longNow.PerformClick();
                Check(_schedule.Phase == BreakPhase.Paused && _schedule.Remaining == TimeSpan.FromMinutes(minutes[i]) &&
                      _windows.Count == 0, $"pause {minutes[i]} and reject immediate break");
                resume.PerformClick();
                Check(longNow.Enabled && shortNow.Enabled && !resume.Enabled, "resumed menu availability");
                Check(_schedule.Phase == BreakPhase.Working && _schedule.NextShort == TimeSpan.FromMinutes(1) &&
                      _schedule.NextLong == TimeSpan.FromMinutes(2), $"resume {minutes[i]}");
            }
            longNow.PerformClick();
            Check(_schedule.Remaining == TimeSpan.FromMinutes(1), "start now");
            Check(!open.Enabled && !longNow.Enabled && !pause.Enabled, "no settings or pause during long break");
            Check(_windows.All(w => w.HasAction(BreakAction.Skip) && !w.HasAction(BreakAction.Emergency)),
                "ordinary exit on every long break display");
            Surface(BreakPhase.Long).VerifyButton(BreakAction.Skip);
            Check(_windows.Count == 0 && _schedule.Phase == BreakPhase.Working &&
                _schedule.NextShort == TimeSpan.FromMinutes(1) && _schedule.NextLong == TimeSpan.FromMinutes(2),
                "end the long break and restart both intervals");

            Advance(TimeSpan.FromSeconds(90), false, false);
            var warning = Surface(BreakPhase.Warning);
            if (!SystemParameters.HighContrast)
                Check(((Border)warning.Content).Background is System.Windows.Media.SolidColorBrush warningBrush &&
                    warningBrush.Color == BreakWindow.PaletteColor(0xFAFCEF) && warning.Foreground == System.Windows.Media.Brushes.Black &&
                    warning.HasReadableActions,
                    "custom light warning with dark text");
            Check(!form.TryShort.IsEnabled && !form.TryLong.IsEnabled && form.TryShort.ToolTip is string, "preview blocked during warning");
            Check(!shortNow.Enabled && !warning.HasAction(BreakAction.Refuse) && !DismissActiveBreak(),
                "first warning cannot be refused or ended by Escape");
            warning.VerifyButton(BreakAction.Postpone);
            Check(form.TryShort.IsEnabled && form.TryLong.IsEnabled && form.TryShort.ToolTip is null, "preview restored on postpone");
            Check(_schedule.NextLong == TimeSpan.FromMinutes(3) && _windows.Count == 0, "postpone");
            Advance(TimeSpan.FromSeconds(150), false, false);
            warning = Surface(BreakPhase.Warning);
            Check(warning.HasAction(BreakAction.Postpone), "repeat postponement available");
            var shortLeft = _schedule.NextShort;
            warning.VerifyButton(BreakAction.Refuse);
            Check(_schedule.NextLong == TimeSpan.FromMinutes(2) && _schedule.NextShort == shortLeft &&
                  _windows.Count == 0, "refuse only the long break");
            Advance(TimeSpan.FromSeconds(90), false, false);
            Surface(BreakPhase.Warning).VerifyButton(BreakAction.Start);
            Surface(BreakPhase.Long).VerifyButton(BreakAction.Skip);
            Check(_schedule.Phase == BreakPhase.Working && _windows.Count == 0, "start and skip");

            form.ShortPostponeMinutes.SelectedItem = 2;
            form.LongPostponeMinutes.SelectedItem = 4;
            Click(form.SaveButton);
            shortNow.PerformClick();
            var replayCue = _schedule.CurrentExercise;
            Surface(BreakPhase.Short).VerifyButton(BreakAction.Postpone);
            Check(_schedule.NextShort == TimeSpan.FromMinutes(2) && _windows.Count == 0, "compact snooze");
            form.FullShort.IsChecked = true;
            Click(form.SaveButton);
            shortNow.PerformClick();
            Check(_schedule.CurrentExercise == replayCue && _windows.All(w => w.HasAction(BreakAction.Postpone)),
                "same cue and snooze on every display");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.Postpone);
            shortNow.PerformClick();
            Check(_schedule.CurrentExercise == replayCue && !Surface(BreakPhase.Short).HasAction(BreakAction.Postpone),
                "third display has no snooze");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.Skip);
            longNow.PerformClick();
            Advance(TimeSpan.FromSeconds(11), false, false);
            Surface(BreakPhase.Long).VerifyButton(BreakAction.Postpone);
            Check(_schedule.NextLong == TimeSpan.FromMinutes(4) && _windows.Count == 0, "active long snooze");
            Advance(TimeSpan.FromSeconds(210), false, false);
            warning = Surface(BreakPhase.Warning);
            Check(!warning.HasAction(BreakAction.Postpone) && warning.HasAction(BreakAction.Refuse), "resume warning");
            warning.VerifyButton(BreakAction.Start);
            Check(_schedule.Remaining == TimeSpan.FromSeconds(49) && !Surface(BreakPhase.Long).HasAction(BreakAction.Postpone),
                "only remaining long rest without repeat snooze");
            Surface(BreakPhase.Long).VerifyButton(BreakAction.Skip);
            form.FullShort.IsChecked = false;
            form.ShortPostponeMinutes.SelectedItem = 1;
            form.LongPostponeMinutes.SelectedItem = 3;
            form.Warning.Text = "119";
            form.PostponeMinutes.Text = "1";
            Click(form.SaveButton);
            Advance(TimeSpan.FromSeconds(1), false, false);
            Surface(BreakPhase.Warning).VerifyButton(BreakAction.Postpone);
            Check(_schedule.NextLong == TimeSpan.FromSeconds(179) && _windows.Count == 0 &&
                status.Text == WorkingStatus(), "postpone from a long warning never brings the break forward");
            form.Warning.Text = "30";
            form.PostponeMinutes.Text = "3";
            Click(form.SaveButton);
            longNow.PerformClick();
            Surface(BreakPhase.Long).VerifyButton(BreakAction.Skip);

            // Outside the work window real timers stop. A deliberate sample is still available.
            form.SettingsTabs.SelectedIndex = 1;
            var monday = (Grid)form.WorkWeekRows.Children[0];
            var start = (TextBox)monday.Children[1];
            var end = (TextBox)monday.Children[2];
            var weekdays = form.WorkWeekRows.Children.OfType<Grid>().Select(row => (CheckBox)row.Children[0]).ToArray();
            form.WorkHoursEnabled.IsChecked = true;
            form.CreditShortIdle.IsChecked = true;
            form.ShortIdleSeconds.Text = "20";
            form.PostponeMinutes.Text = "7";
            form.WarningLocation.SelectedIndex = (int)WarningPosition.TopCenter;
            form.TrayIconSelector.SelectedIndex = (int)TrayIconKind.SunsetTiger;
            var previous = Preferences;
            foreach (var day in weekdays) day.IsChecked = false;
            Click(form.SaveButton);
            Check(Preferences == previous && form.Feedback.Text.Length > 0, "reject empty week");
            for (int i = 0; i < weekdays.Length; i++) weekdays[i].IsChecked = previous.WorkWeek[i].Enabled;
            start.Text = "24:10";
            Click(form.SaveButton);
            Check(Preferences == previous && form.Feedback.Text.Length > 0, "reject malformed work hours");
            start.Text = end.Text = "10:15";
            Click(form.SaveButton);
            Check(Preferences == previous, "reject ambiguous shift");
            end.Text = "17:45";
            form.PostponeMinutes.Text = "61";
            Click(form.SaveButton);
            Check(Preferences == previous, "reject invalid postpone duration");
            form.PostponeMinutes.Text = "7";
            form.ShortIdleSeconds.Text = "4";
            Click(form.SaveButton);
            Check(Preferences == previous, "reject invalid short absence");
            form.ShortIdleSeconds.Text = "20";
            Click(form.SaveButton);
            Check(Preferences is { WorkHoursEnabled: true, PostponeMinutes: 7, CreditShortIdle: true,
                    ShortIdleSeconds: 20, WarningPosition: WarningPosition.TopCenter, TrayIcon: TrayIconKind.SunsetTiger } &&
                Preferences.WorkWeek[0] == new WorkDay(true, new TimeOnly(10, 15), new TimeOnly(17, 45)),
                "apply advanced settings");
            var active = new DateTime(2026, 12, 14, 10, 15, 0);
            Advance(TimeSpan.Zero, false, false, active.AddMinutes(-1));
            Check(_schedule.OutsideWorkHours && !shortNow.Enabled && !longNow.Enabled &&
                status.Text!.Contains("10:15") && form.TryShort.IsEnabled, "outside schedule");
            Click(form.TryShort);
            Surface(BreakPhase.Short).VerifyButton(BreakAction.ClosePreview);
            Advance(TimeSpan.Zero, false, false, active);
            Advance(TimeSpan.FromSeconds(20), false, false, active.AddSeconds(20), TimeSpan.FromSeconds(20));
            Check(_schedule.IsShortIdle && _schedule.NextLong == TimeSpan.FromSeconds(100) &&
                _schedule.NextShort == TimeSpan.FromMinutes(1) && status.Text == WorkingStatus(), "credit a short absence");
            Advance(TimeSpan.FromSeconds(70), false, false, active.AddSeconds(90));
            warning = Surface(BreakPhase.Warning);
            warning.VerifyButton(BreakAction.Postpone);
            Check(_schedule.NextLong == TimeSpan.FromMinutes(7), "custom postponement");
            foreach (var kind in Enum.GetValues<TrayIconKind>())
            {
                var previousIcon = _trayIcon;
                form.TrayIconSelector.SelectedIndex = (int)kind;
                form.WorkHoursEnabled.IsChecked = false;
                form.CreditShortIdle.IsChecked = false;
                Click(form.SaveButton);
                Check(Preferences.TrayIcon == kind && form.Icon is not null && _trayIcon != previousIcon &&
                    _trayIcon is { Width: > 0 }, $"select {kind}");
            }
            var applied = Preferences;
            Click(form.SaveButton);
            Check(Preferences == applied, "saving unchanged hours preserves preferences");
            form.SettingsTabs.SelectedIndex = 0;
            _schedule.Restart();
            form.ShortExercise.SelectedValue = Exercise.Stretch;
            form.ExerciseSample.SelectedIndex = 0;
            Click(form.TryShort);
            Check(_previewExercise == Exercise.Stretch && Preferences.ShortExercise is null,
                "preview matches unsaved short exercise without applying it");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.ClosePreview);
            form.ExerciseSample.SelectedValue = Exercise.Circle;
            form.FullShort.IsChecked = true;
            Click(form.SaveButton);
            form.ShortExercise.SelectedIndex = form.ExerciseSample.SelectedIndex = 0;
            Click(form.TrayButton);
            Check(form.ShortExercise.SelectedValue is Exercise.Stretch && form.ExerciseSample.SelectedValue is Exercise.Circle,
                "hiding settings restores both saved selections");
            Advance(TimeSpan.FromMinutes(1), false, false);
            Check(_schedule.CurrentExercise == Exercise.Stretch && _windows.Count > 0 &&
                _windows.All(w => w.HasAction(BreakAction.Skip) && !w.HasAction(BreakAction.Emergency)),
                "ordinary exit on every short break display");
            Check(_windows.All(w => w.Artwork is Border { Background: System.Windows.Media.ImageBrush {
                ImageSource: System.Windows.Media.Imaging.BitmapImage image } } &&
                image.UriSource.AbsolutePath.EndsWith("/Stretch.png", StringComparison.OrdinalIgnoreCase)),
                "full-screen timer uses the scheduled stretch illustration even with a separate circle preview");
            _windows[0].VerifyButton(BreakAction.Skip);
            Check(_schedule.NextLong == TimeSpan.FromMinutes(1) && _windows.Count == 0, "end a full-screen exercise");
            form.Strict.IsChecked = true;
            form.FullShort.IsChecked = false;
            Click(form.SaveButton);
            shortNow.PerformClick();
            Check(_schedule.CurrentExercise == Exercise.Stretch && !Surface(BreakPhase.Short).HasAction(BreakAction.Skip)
                && !Surface(BreakPhase.Short).HasAction(BreakAction.Postpone),
                "strict compact tray break uses the selected exercise and has no normal exit");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.Emergency);
            Check(_windows.Count == 0 && _schedule.NextLong == TimeSpan.FromMinutes(1), "strict compact emergency exit");
            _schedule.Restart();
            form.FullShort.IsChecked = true;
            Click(form.SaveButton);
            Check(Preferences.Strict && Preferences.FullscreenShort, "strict fullscreen switches");
            Advance(TimeSpan.FromMinutes(1), false, false);
            Check(!Surface(BreakPhase.Short).HasAction(BreakAction.Postpone), "no strict fullscreen snooze");
            Surface(BreakPhase.Short).VerifyButton(BreakAction.Emergency);
            Check(_schedule.NextLong == TimeSpan.FromMinutes(1) && _windows.Count == 0, "short emergency exit");
            Advance(TimeSpan.FromSeconds(30), false, false);
            warning = Surface(BreakPhase.Warning);
            Check(!warning.HasAction(BreakAction.Postpone) && !warning.HasAction(BreakAction.Refuse), "strict warning");
            warning.VerifyButton(BreakAction.Start);
            var rest = Surface(BreakPhase.Long);
            Check(_windows.All(w => w.HasAction(BreakAction.Emergency) && !w.HasAction(BreakAction.Skip) &&
                !w.HasAction(BreakAction.Postpone)),
                "strict exit on every display");
            rest.VerifyButton(BreakAction.Emergency);
            Check(_windows.Count == 0 && _schedule.Phase == BreakPhase.Working, "long emergency exit");
            longNow.PerformClick();
            Check(DismissActiveBreak() && _windows.Count == 0 && _schedule.Phase == BreakPhase.Working &&
                  !DismissActiveBreak(), "escape from settings ends the active break only");
            var beforeLanguage = (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise);
            for (int i = 0; i < Strings.Codes.Length; i++)
            {
                var code = Strings.Codes[i];
                form.LanguageSelector.SelectedIndex = i + 1;
                var author = code == "ru" ? "Масленков Станислав" : "Maslenkov Stanislav";
                Check(form.Portrait.ToolTip is string tip && tip.EndsWith(author, StringComparison.Ordinal) &&
                      AutomationProperties.GetHelpText(form.Heading) == tip, $"program author in {code}");
                Check(Preferences.Language == code && Strings.Code == code &&
                      form.Language.IetfLanguageTag == code && form.Heading.Text == Strings.T("Расписание отдыха") &&
                      open.Text == Strings.T("Открыть TigerEye") && shortNow.Text == Strings.T("Короткий перерыв сейчас") &&
                      durations[2].Text == Strings.T("На 3 часа") &&
                      beforeLanguage == (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise),
                      $"apply {code} to settings, menu and submenu without restarting");
                Click(form.TryShort);
                var sample = Surface(BreakPhase.Short);
                Check(sample.Title == Strings.T("TigerEye: короткий перерыв") && _previewExercise == Exercise.Circle &&
                    form.ShortExercise.SelectedValue is Exercise.Stretch && form.ExerciseSample.SelectedValue is Exercise.Circle,
                    $"independent preview in {code}");
                sample.VerifyButton(BreakAction.ClosePreview);
            }
            var beforeReset = Preferences;
            var timing = (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise);
            form.ShortMinutes.Text = "";
            form.WarningHex.Text = "bad";
            form.SettingsTabs.SelectedIndex = 2;
            Click(form.DefaultsButton);
            Check(Preferences == beforeReset && form.ShortMinutes.Text == "10" && form.ShortSeconds.Text == "20" &&
                form.WarningHex.Text == "#000000" && form.ScreenHex.Text == "#000000" &&
                form.AutostartChange == null && form.ShortExercise.SelectedIndex == 0 && form.ExerciseSample.SelectedIndex == 0 &&
                timing == (_schedule.NextShort, _schedule.NextLong, _schedule.UpcomingExercise), "defaults are a draft");
            Click(form.TrayButton);
            Check(Preferences == beforeReset && form.ShortMinutes.Text == beforeReset.ShortMinutes.ToString() &&
                form.WarningHex.Text == $"#{beforeReset.WarningRgb:X6}", "dismiss defaults without saving");
            Click(form.DefaultsButton);
            form.LanguageSelector.SelectedIndex = 2;
            Check(Preferences == (beforeReset with { Language = "en" }), "language change does not save defaults");
            Click(form.SaveButton);
            var defaults = new BreakPreferences { Language = "en" };
            Check(Preferences.WorkWeek.SequenceEqual(defaults.WorkWeek) &&
                Preferences == (defaults with { WorkWeek = Preferences.WorkWeek }) && form.AutostartChange == null,
                "save defaults including disabled schedule and idle values");
            if (samples is not null)
            {
                // Render the guides with the default intervals, before the temporary file tests.
                _schedule.Restart();
                foreach (var locale in new[] { "en", "ru" })
                {
                    void Capture(string name) => SavePng(Snapshot(form.WindowBody, 760, 656, form.Background, scale: 2),
                        Path.Combine(samples, $"{name}-{locale}.png"));
                    form.LanguageSelector.SelectedIndex = Array.IndexOf(Strings.Codes, locale) + 1;
                    Click(form.TrayButton);
                    Render();
                    // Show the opt-in default in the guide. Discard this display-only draft before saving.
                    form.Autostart.IsChecked = false;
                    Capture("settings");
                    form.SettingsTabs.SelectedIndex = 1;
                    form.WorkHoursEnabled.IsChecked = true;
                    form.CreditShortIdle.IsChecked = true;
                    Capture("schedule");
                    form.SettingsTabs.SelectedIndex = 0;
                    form.WorkHoursEnabled.IsChecked = false;
                    form.CreditShortIdle.IsChecked = false;
                    form.ShortExercise.SelectedValue = Exercise.Stretch;
                    form.ExerciseSample.SelectedValue = Exercise.Blink;
                    Capture("exercises");
                    Click(form.TrayButton);
                    form.LongMinutes.Text = "1";
                    form.Warning.Text = "60";
                    Click(form.SaveButton);
                    Capture("validation");
                    Click(form.DefaultsButton);
                    Capture("defaults");
                    Click(form.TrayButton);
                }
            }
            form.LanguageSelector.SelectedIndex = 0;
            Check(Preferences.Language == "system", "follow system language");

            Check(PreferenceStore.ForApplication().FilePath == Path.Combine(AppContext.BaseDirectory, "preferences.json"),
                "portable settings path");
            var scratch = Directory.CreateTempSubdirectory("TigerEye.UI-");
            try
            {
                _store = new PreferenceStore(scratch.FullName, legacyFile: null);
                File.WriteAllText(_store.FilePath, """{"ShortMinutes":10}""");
                _store.Load();
                Check(File.ReadAllText(_store.FilePath).Contains("SchemaVersion"), "upgrade before pressing Save");
                form.ShortMinutes.Text = "17";
                form.ShortExercise.SelectedValue = Exercise.Horizontal;
                form.ExerciseSample.SelectedValue = Exercise.Blink;
                form.LanguageSelector.SelectedIndex = 2;
                var reader = new PreferenceStore(scratch.FullName, legacyFile: null);
                Check(reader.Load() is { Language: "en", ShortMinutes: 10, ShortExercise: null, PreviewExercise: null },
                    "save only the language to disk");
                using (File.Open(_store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Click(form.SaveButton);
                    Check(Preferences.ShortMinutes == 10 && form.ShortMinutes.Text == "17" &&
                        StorageNotice.Length > 0 && form.Feedback.Text.Contains(StorageNotice), "keep the draft after a write error");
                }
                Click(form.SaveButton);
                Check(reader.Load() is { Language: "en", ShortMinutes: 17, ShortExercise: Exercise.Horizontal,
                    PreviewExercise: Exercise.Blink } && StorageNotice == "", "retry portable save including both exercises");
            }
            finally
            {
                _store = null;
                scratch.Delete(recursive: true);
            }
            _commands[TrayCommand.Exit].PerformClick();
            Check(_exitRequestedForCheck && !_shuttingDown, "exit request");
        }
        finally
        {
            CancelPreview();
            CloseWindows();
            _schedule.Restart();
            SavePreferences(saved, null);
            // Restart resets deadlines but preserves the exercise rotation. Keep the caller's original rotation.
            _schedule = originalSchedule;
            _schedule.Restart();
            Click(form.TrayButton);
            _openRequestedForCheck = _exitRequestedForCheck = false;
            Render();
        }
        Check(Preferences == saved && Strings.Code == language && form.Heading.Text == heading && open.Text == trayCaption &&
              _schedule.Phase == BreakPhase.Working && _windows.Count == 0, "restore after button checks");
    }
}
