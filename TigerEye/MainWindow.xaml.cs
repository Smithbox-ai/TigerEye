using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using static TigerEye.Strings;

namespace TigerEye;

/// <summary>Edits local settings without resetting a live timer until they are saved.</summary>
public partial class MainWindow : Window
{
    private readonly App _app;
    private readonly (CheckBox Enabled, TextBox Start, TextBox End)[] _days = new (CheckBox, TextBox, TextBox)[7];
    internal bool AllowClose { get; set; }
    private bool? _initialAutostart;
    private BreakPreferences? _resetDraft;
    internal bool? AutostartChange => _initialAutostart.HasValue && Autostart.IsChecked != _initialAutostart
        ? Autostart.IsChecked : null;

    internal MainWindow(App app)
    {
        _app = app;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            // Keep the footer accessible on small screens at high display scaling.
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            var work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
            FitSettings(work.Width / dpi.DpiScaleX, work.Height / dpi.DpiScaleY);
        };
        StateChanged += (_, _) =>
        {
            RefreshCaption();
            FitMaximizedWindow();
        };
        SizeChanged += (_, _) => FitMaximizedWindow();
        LocationChanged += (_, _) => FitMaximizedWindow();
        DpiChanged += (_, _) => FitMaximizedWindow();
        Portrait.Child = new MoonTiger(false);
        CreateWorkWeekRows();
        ShortPostponeMinutes.ItemsSource = Enumerable.Range(1, 3);
        LongPostponeMinutes.ItemsSource = Enumerable.Range(3, 3);
        SetupPalette(ScreenPalette, ScreenHex, ScreenSample, ScreenSampleText, .8);
        SetupPalette(WarningPalette, WarningHex, WarningSample, WarningSampleText, 210d / 255);
        ToolTipService.SetShowOnDisabled(TryShort, true);
        ToolTipService.SetShowOnDisabled(TryLong, true);
        LanguageSelector.Items.Add(new ComboBoxItem());
        foreach (var name in Strings.Names) LanguageSelector.Items.Add(name);
        RefreshLanguage();
        LongMinutes.TextChanged += (_, _) => UpdateWarningLimit();
        ContentRendered += (_, _) => ShortEnabled.Focus();
        LoadForm();
        Feedback.Text = _app.StorageNotice;
    }

    private void CreateWorkWeekRows()
    {
        for (int i = 0; i < _days.Length; i++)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var enabled = new CheckBox { VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(enabled);
            TextBox TimeField()
            {
                var field = new TextBox { MaxLength = 5, Margin = new Thickness(6, 0, 0, 0) };
                field.IsEnabledChanged += (_, _) => field.Opacity = field.IsEnabled || SystemParameters.HighContrast ? 1 : 0.65;
                field.SetBinding(IsEnabledProperty, new Binding(nameof(CheckBox.IsChecked)) { Source = enabled });
                Grid.SetColumn(field, row.ColumnDefinitions.Count);
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
                row.Children.Add(field);
                return field;
            }
            _days[i] = (enabled, TimeField(), TimeField());
            WorkWeekRows.Children.Add(row);
        }
    }

    internal void FitSettings(double workWidth, double workHeight)
    {
        MinWidth = Math.Min(MinWidth, workWidth);
        MinHeight = Math.Min(MinHeight, workHeight);
        Width = Math.Min(Width, workWidth);
        Height = Math.Min(Height, workHeight);
    }

    // A maximized HWND can extend beyond the work area by the invisible resize frame.
    // Keep the caption buttons inside the visible part on the window's current monitor.
    private void FitMaximizedWindow()
    {
        if (WindowState != WindowState.Maximized)
        {
            WindowBody.Margin = default;
            return;
        }
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero || DesktopIntegration.BoundsOf(handle) is not { } bounds) return;
        var work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
        WindowBody.Margin = new Thickness(
            Math.Max(0, work.Left - bounds.Left) / dpi.DpiScaleX,
            Math.Max(0, work.Top - bounds.Top) / dpi.DpiScaleY,
            Math.Max(0, bounds.Right - work.Right) / dpi.DpiScaleX,
            Math.Max(0, bounds.Bottom - work.Bottom) / dpi.DpiScaleY);
    }

    private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMaximize(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void RefreshCaption()
    {
        bool maximized = WindowState == WindowState.Maximized;
        // Leave the upper-right sizing grip available until the window fills the work area.
        CaptionActions.Margin = maximized ? default : new Thickness(0, 4, 4, 0);
        MinimizeButton.ToolTip = T("Свернуть");
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = maximized ? T("Восстановить") : T("Развернуть");
        CloseButton.ToolTip = T("Закрыть в трей");
    }

    /// <summary>Apply the saved locale without changing the schedule or discarding an exercise selection.</summary>
    internal void RefreshLanguage()
    {
        Language = XmlLanguage.GetLanguage(Strings.Code);
        RefreshCaption();
        Heading.Text = T("Расписание отдыха");
        MenuButton.ToolTip = T("Меню значка в трее");
        AutomationProperties.SetName(MenuButton, T("Меню значка в трее"));
        LanguageSelector.ToolTip = T("Язык · сохраняется сразу");
        AutomationProperties.SetName(LanguageSelector, T("Язык · сохраняется сразу"));
        ((ComboBoxItem)LanguageSelector.Items[0]).Content = T("Язык системы");
        AutomationProperties.SetName(Portrait.Child, T("Белый тигр в лунном свете"));
        var author = T("Автор программы — {0}", Strings.Code == "ru" ? "Масленков Станислав" : "Maslenkov Stanislav");
        Portrait.ToolTip = author;
        AutomationProperties.SetHelpText(Heading, author);
        BasicTab.Header = T("Перерывы");
        ScheduleTab.Header = T("График и оформление");
        RefreshScheduleLanguage();
        ShortEnabled.Content = T("Короткие перерывы");
        ShortMinutesLabel.Content = T("Интервал, мин (1–{0})", 120);
        ShortSecondsLabel.Content = T("Длительность, с (5–120)");
        AutomationProperties.SetName(ShortMinutes, T("Интервал коротких перерывов, минуты"));
        AutomationProperties.SetName(ShortSeconds, T("Длительность короткого перерыва, секунды"));
        FullShort.Content = T("Показывать на весь экран");
        WindowNearby.Content = T("Предлагать посмотреть за окно");
        WindowNearby.ToolTip = T("В упражнении «Взгляд вдаль» вид из окна зависит только от местного времени суток.");
        AutomationProperties.SetHelpText(WindowNearby, (string)WindowNearby.ToolTip);
        ShortExerciseLabel.Content = T("Упражнение на перерыве");
        ExerciseLabel.Content = T("Для предпросмотра");
        FillExercises(ShortExercise, T("Чередовать"), T("Упражнение на перерыве"),
            T("Для коротких перерывов по таймеру и из трея. Нажми «Сохранить» для применения."));
        FillExercises(ExerciseSample, T("Как на перерыве"), T("Упражнение для предпросмотра"),
            T("Выбор влияет только на предпросмотр"));
        TryShort.Content = T("Попробовать · 5 с");
        AutomationProperties.SetName(TryShort, T("Предпросмотр короткого перерыва, 5 секунд"));
        LongEnabled.Content = T("Большие перерывы");
        LongMinutesLabel.Content = T("Интервал, мин (1–{0})", 240);
        LongLengthLabel.Content = T("Длительность, мин (1–30)");
        AutomationProperties.SetName(LongMinutes, T("Интервал больших перерывов, минуты"));
        AutomationProperties.SetName(LongLength, T("Длительность большого перерыва, минуты"));
        UpdateWarningLimit();
        Strict.Content = T("Строгий режим · выход по Esc");
        TryLong.Content = T("Попробовать большой · 5 с");
        BehaviorLabel.Text = T("Поведение");
        Idle.Content = T("Считать бездействие отдыхом");
        IdleMinutesLabel.Content = T("Порог, мин (1–60)");
        AutomationProperties.SetName(IdleMinutes, T("Порог бездействия, минуты"));
        Fullscreen.Content = T("Не мешать полноэкранным приложениям");
        MotionLabel.Content = T("Анимация");
        AutomationProperties.SetName(MotionSelector, T("Анимация"));
        int motion = MotionSelector.SelectedIndex;
        MotionSelector.ItemsSource = new[] { T("Полная"), T("Только глаза"), T("Отсутствует") };
        MotionSelector.SelectedIndex = motion;
        ColorsTab.Header = T("Цвета");
        ScreenColorLabel.Content = T("Полноэкранный фон");
        WarningColorLabel.Content = T("Фон предупреждения");
        ScreenSampleText.Text = T("Экран подождёт") + "   05:00";
        WarningSampleText.Text = T("До начала") + "   00:30";
        PaletteHint.Text = T("Выбери цвет или введи #RRGGBB. По умолчанию оба фона чёрные.");
        Sound.Content = T("Звук после большого перерыва");
        UpdateAutostartCaption();
        SaveButton.Content = T("_Сохранить");
        DefaultsButton.Content = T("По _умолчанию");
        DefaultsButton.ToolTip = T("Вернуть стандартные настройки всех вкладок, сохранив язык и автозапуск.");
        AutomationProperties.SetHelpText(DefaultsButton, (string)DefaultsButton.ToolTip);
        TrayButton.Content = T("В _трей");
        TrayButton.ToolTip = T("Esc · Закрыть без сохранения");
    }

    private static void FillExercises(ComboBox box, string automatic, string name, string hint)
    {
        AutomationProperties.SetName(box, name);
        AutomationProperties.SetHelpText(box, hint);
        box.ToolTip = hint;
        var selection = box.SelectedValue as Exercise?;
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = automatic });
        foreach (var exercise in Enum.GetValues<Exercise>())
            box.Items.Add(new ComboBoxItem { Content = BreakWindow.Describe(exercise, false).Title, Tag = exercise });
        SelectExercise(box, selection);
    }

    private static void SelectExercise(ComboBox box, Exercise? exercise)
    {
        if (exercise.HasValue) box.SelectedValue = exercise.Value;
        else box.SelectedIndex = 0;
    }

    private void RefreshScheduleLanguage()
    {
        WorkHoursEnabled.Content = T("Только в рабочие часы");
        WeekdayHeader.Text = T("День недели");
        StartHeader.Text = T("Начало");
        EndHeader.Text = T("Конец");
        HoursHint.Text = T("Местное время, 24 часа. Для ночной смены укажи конец раньше начала.");
        var culture = CultureInfo.GetCultureInfo(Strings.Code);
        for (int i = 0; i < _days.Length; i++)
        {
            var (enabled, start, end) = _days[i];
            string day = culture.DateTimeFormat.GetDayName((DayOfWeek)((i + 1) % 7));
            enabled.Content = char.ToUpper(day[0], culture) + day[1..];
            AutomationProperties.SetName(start, $"{enabled.Content}, {StartHeader.Text}");
            AutomationProperties.SetName(end, $"{enabled.Content}, {EndHeader.Text}");
        }
        CreditShortIdle.Content = T("Засчитывать короткое бездействие");
        ShortIdleHint.Text = T("До общего порога бездействия сбрасывается только короткий таймер.");
        ShortIdleLabel.Content = T("Порог, с (5–600)");
        AutomationProperties.SetName(ShortIdleSeconds, T("Порог, с (5–600)"));
        PositionLabel.Text = T("Положение предупреждения");
        AutomationProperties.SetName(WarningLocation, T("Положение предупреждения"));
        int position = WarningLocation.SelectedIndex;
        WarningLocation.ItemsSource = new[] { T("Свободный угол"), T("Сверху по центру"), T("По центру экрана") };
        WarningLocation.SelectedIndex = position;
        PostponeHeader.Text = T("Отсрочка, мин");
        ShortPostponeLabel.Content = T("Короткий");
        PostponeLabel.Content = T("До старта");
        LongPostponeLabel.Content = T("Большой");
        AutomationProperties.SetName(ShortPostponeMinutes, $"{ShortPostponeLabel.Content} · {PostponeHeader.Text}");
        PostponeMinutes.ToolTip = $"{T("Предупреждение")} · {T("Отсрочка, мин (1–60)")}";
        AutomationProperties.SetName(PostponeMinutes, (string)PostponeMinutes.ToolTip);
        AutomationProperties.SetName(LongPostponeMinutes, $"{LongPostponeLabel.Content} · {PostponeHeader.Text}");
        TrayIconLabel.Content = T("Значок в трее");
        AutomationProperties.SetName(TrayIconSelector, T("Значок в трее"));
        int selection = TrayIconSelector.SelectedIndex;
        TrayIconSelector.Items.Clear();
        foreach (var kind in Enum.GetValues<TrayIconKind>())
        {
            string caption = kind switch
            {
                TrayIconKind.LotusTiger => T("Тигр и лотос"),
                TrayIconKind.MountainLotus => T("Лотос и горы"),
                TrayIconKind.SunsetTiger => T("Закат"),
                TrayIconKind.ZenTiger => T("Дзен"),
                TrayIconKind.Tea => T("Чай"),
                TrayIconKind.Dawn => T("Рассвет"),
                TrayIconKind.Dream => T("Сон"),
                TrayIconKind.Gaze => T("Взгляд"),
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            var image = BitmapDecoder.Create(DesktopIntegration.IconUri(kind), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
                .Frames.MaxBy(frame => frame.PixelWidth);
            var content = new StackPanel();
            content.Children.Add(new Image { Source = image, Width = 40, Height = 40 });
            var label = kind switch
            {
                TrayIconKind.LotusTiger => T("Тигр"),
                TrayIconKind.MountainLotus => T("Горы"),
                _ => caption
            };
            content.Children.Add(new TextBlock { Text = label, TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 2, 0, 0) });
            var item = new ListBoxItem { Content = content, ToolTip = caption };
            AutomationProperties.SetName(item, caption);
            TrayIconSelector.Items.Add(item);
        }
        TrayIconSelector.SelectedIndex = selection;
    }

    /// <summary>Keep the selector in sync without turning a programmatic refresh into a save.</summary>
    internal void SelectLanguage(string code)
    {
        LanguageSelector.SelectionChanged -= LanguageSelected;
        try { LanguageSelector.SelectedIndex = Array.IndexOf(Strings.Codes, code) + 1; }
        finally { LanguageSelector.SelectionChanged += LanguageSelected; }
    }

    private void LanguageSelected(object sender, SelectionChangedEventArgs e)
    {
        int index = LanguageSelector.SelectedIndex;
        if (index < 0) return;
        var saved = _app.Preferences;
        string code = index == 0 ? "system" : Strings.Codes[index - 1];
        if (code == saved.Language) return;
        try
        {
            // Only persist the language. Other controls can still contain an incomplete draft.
            Feedback.Text = _app.SavePreferences(saved with { Language = code }, null) ?? "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Feedback.Text = T("Не удалось сохранить. {0}", ex.Message);
        }
        if (_app.Preferences.Language != code) SelectLanguage(saved.Language);
    }

    private void UpdateWarningLimit()
    {
        if (!int.TryParse(LongMinutes.Text, out int minutes)) minutes = _app.Preferences.LongMinutes;
        WarningLabel.Content = T("Предупреждение, с (0–{0})", BreakPreferences.WarningLimit(minutes));
    }

    private void RestoreDefaults(object sender, RoutedEventArgs e)
    {
        _app.CancelPreview();
        LoadForm(new BreakPreferences());
        Feedback.Text = T("Стандартные значения подставлены. Нажми «Сохранить» для применения или Esc для отмены.");
    }

    private void LoadForm(BreakPreferences? defaults = null)
    {
        _resetDraft = defaults;
        var p = defaults ?? _app.Preferences;
        SelectLanguage(_app.Preferences.Language);
        ShortEnabled.IsChecked = p.ShortEnabled;
        ShortMinutes.Text = p.ShortMinutes.ToString();
        ShortSeconds.Text = p.ShortSeconds.ToString();
        SelectExercise(ShortExercise, p.ShortExercise);
        SelectExercise(ExerciseSample, p.PreviewExercise);
        FullShort.IsChecked = p.FullscreenShort;
        WindowNearby.IsChecked = p.WindowNearby;
        LongEnabled.IsChecked = p.LongEnabled;
        LongMinutes.Text = p.LongMinutes.ToString();
        LongLength.Text = p.LongLengthMinutes.ToString();
        Warning.Text = p.WarningSeconds.ToString();
        Strict.IsChecked = p.Strict;
        Idle.IsChecked = p.TrackIdle;
        IdleMinutes.Text = p.IdleMinutes.ToString();
        Fullscreen.IsChecked = p.ProtectFullscreen;
        MotionSelector.SelectedIndex = (int)p.Motion;
        ScreenHex.Text = $"#{p.ScreenRgb:X6}";
        WarningHex.Text = $"#{p.WarningRgb:X6}";
        Sound.IsChecked = p.Sound;
        WorkHoursEnabled.IsChecked = p.WorkHoursEnabled;
        for (int i = 0; i < _days.Length; i++)
        {
            var (enabled, start, end) = _days[i];
            enabled.IsChecked = p.WorkWeek[i].Enabled;
            start.Text = p.WorkWeek[i].Start.ToString("HH:mm", CultureInfo.InvariantCulture);
            end.Text = p.WorkWeek[i].End.ToString("HH:mm", CultureInfo.InvariantCulture);
        }
        CreditShortIdle.IsChecked = p.CreditShortIdle;
        ShortIdleSeconds.Text = p.ShortIdleSeconds.ToString();
        WarningLocation.SelectedIndex = (int)p.WarningPosition;
        PostponeMinutes.Text = p.PostponeMinutes.ToString();
        ShortPostponeMinutes.SelectedItem = p.ShortPostponeMinutes;
        LongPostponeMinutes.SelectedItem = p.LongPostponeMinutes;
        TrayIconSelector.SelectedIndex = (int)p.TrayIcon;
        LoadAutostart();
    }

    private void LoadAutostart()
    {
        _initialAutostart = _app.TestSession ? null : DesktopIntegration.IsAutostartEnabled();
        Autostart.IsChecked = _initialAutostart;
        Autostart.IsEnabled = _initialAutostart.HasValue;
        UpdateAutostartCaption();
    }

    private void UpdateAutostartCaption() =>
        Autostart.Content = _initialAutostart.HasValue ? T("Запускать вместе с Windows") : T("Автозапуск недоступен");

    private void HideToTray(object sender, RoutedEventArgs e) => Close();

    private void OpenTrayMenu(object sender, RoutedEventArgs e) =>
        _app.ShowTrayMenu(MenuButton.PointToScreen(new Point(0, MenuButton.ActualHeight + 4)));

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape) return;
        e.Handled = true;
        if (!_app.DismissActiveBreak()) Close();
    }

    internal void UpdateStatus(string text, string? unavailable)
    {
        if (StatusText.Text != text) StatusText.Text = text;
        if (Equals(TryShort.ToolTip, unavailable)) return;
        TryShort.ToolTip = TryLong.ToolTip = unavailable;
        TryShort.IsEnabled = TryLong.IsEnabled = unavailable is null;
        if (unavailable is null && Feedback.Text == T("Предпросмотр будет доступен после перерыва."))
            Feedback.Text = "";
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose) return;
        e.Cancel = true;
        _app.CancelPreview();
        Hide();
        SettingsTabs.SelectedIndex = 0;
        SettingsScroll.ScrollToTop();
        ScheduleScroll.ScrollToTop();
        LoadForm();
        Feedback.Text = _app.StorageNotice;
    }

    private BreakPreferences ReadForm()
    {
        // Disabled fields (including the weekly shifts) must use the same defaults as the visible draft.
        var saved = _resetDraft ?? _app.Preferences;
        bool shortOn = ShortEnabled.IsChecked == true;
        bool longOn = LongEnabled.IsChecked == true;
        bool trackIdle = Idle.IsChecked == true;
        bool workHours = WorkHoursEnabled.IsChecked == true;
        bool creditIdle = CreditShortIdle.IsChecked == true;
        int work = longOn ? Read(LongMinutes, 1, 240, "Интервал большого перерыва") : saved.LongMinutes;
        return new BreakPreferences
        {
            Language = _app.Preferences.Language,
            ShortEnabled = shortOn,
            ShortMinutes = shortOn ? Read(ShortMinutes, 1, 120, "Интервал короткого перерыва") : saved.ShortMinutes,
            ShortSeconds = shortOn ? Read(ShortSeconds, 5, 120, "Длительность короткого перерыва") : saved.ShortSeconds,
            ShortExercise = ShortExercise.SelectedValue as Exercise?,
            PreviewExercise = ExerciseSample.SelectedValue as Exercise?,
            FullscreenShort = FullShort.IsChecked == true,
            WindowNearby = WindowNearby.IsChecked == true,
            LongEnabled = longOn,
            LongMinutes = work,
            LongLengthMinutes = longOn ? Read(LongLength, 1, 30, "Длительность большого перерыва") : saved.LongLengthMinutes,
            WarningSeconds = longOn ? Read(Warning, 0, BreakPreferences.WarningLimit(work), "Предупреждение") : saved.WarningSeconds,
            Strict = Strict.IsChecked == true,
            TrackIdle = trackIdle,
            IdleMinutes = trackIdle ? Read(IdleMinutes, 1, 60, "Порог бездействия") : saved.IdleMinutes,
            ProtectFullscreen = Fullscreen.IsChecked == true,
            Motion = (MotionMode)MotionSelector.SelectedIndex,
            ScreenRgb = ReadColor(ScreenHex),
            WarningRgb = ReadColor(WarningHex),
            Sound = Sound.IsChecked == true,
            WorkHoursEnabled = workHours,
            WorkWeek = workHours ? ReadWeek(saved.WorkWeek) : saved.WorkWeek,
            CreditShortIdle = creditIdle,
            ShortIdleSeconds = creditIdle ? Read(ShortIdleSeconds, 5, 600, "Порог бездействия", 1) : saved.ShortIdleSeconds,
            WarningPosition = (WarningPosition)WarningLocation.SelectedIndex,
            PostponeMinutes = Read(PostponeMinutes, 1, 60, "Отсрочка", 1),
            ShortPostponeMinutes = (int)ShortPostponeMinutes.SelectedItem,
            LongPostponeMinutes = (int)LongPostponeMinutes.SelectedItem,
            TrayIcon = TrayIconSelector.SelectedIndex >= 0 ? (TrayIconKind)TrayIconSelector.SelectedIndex : saved.TrayIcon
        };
    }

    private static int? ParseColor(string text)
    {
        if (text.StartsWith('#')) text = text[1..];
        return text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier,
            CultureInfo.InvariantCulture, out int rgb) ? rgb : null;
    }

    private int ReadColor(TextBox field) => ParseColor(field.Text)
        ?? throw InvalidField(field, 2, T("Введи цвет в формате #RRGGBB."));

    private static void SetupPalette(WrapPanel panel, TextBox field, Border sample, TextBlock caption, double opacity)
    {
        int[] colors = [0, 0x1C2836, 0x123854, 0x164844, 0x25462C, 0x433155, 0x54283E, 0x553320,
            0xFFD8A3, 0xBCE7DF, 0xC5DBFC, 0xFFFFFF];
        foreach (var rgb in colors)
        {
            string code = $"#{rgb:X6}";
            var color = BreakWindow.PaletteColor(rgb);
            var button = new Button
            {
                Width = 44, Height = 34, Padding = new Thickness(0), Margin = new Thickness(2),
                Background = new System.Windows.Media.SolidColorBrush(color), Foreground = BreakWindow.Ink(color),
                ToolTip = code, Tag = rgb
            };
            AutomationProperties.SetName(button, code);
            button.Click += (_, _) => field.Text = code;
            panel.Children.Add(button);
        }
        field.TextChanged += (_, _) =>
        {
            int? value = ParseColor(field.Text);
            foreach (Button button in panel.Children) button.Content = value == (int)button.Tag ? "✓" : "";
            sample.Visibility = value.HasValue ? Visibility.Visible : Visibility.Hidden;
            if (value is not int rgb) return;
            var color = BreakWindow.PaletteColor(rgb);
            sample.Background = new System.Windows.Media.SolidColorBrush(color) { Opacity = opacity };
            caption.Foreground = BreakWindow.Ink(color);
        };
    }

    private WorkDay[] ReadWeek(WorkDay[] saved)
    {
        if (!_days.Any(day => day.Enabled.IsChecked == true))
            throw InvalidField(_days[0].Enabled, 1, T("Выбери хотя бы один рабочий день."));
        var week = new WorkDay[_days.Length];
        for (int i = 0; i < week.Length; i++)
        {
            var (enabled, start, end) = _days[i];
            if (enabled.IsChecked != true)
            {
                week[i] = saved[i] with { Enabled = false };
                continue;
            }
            TimeOnly ReadTime(TextBox field)
            {
                if (TimeOnly.TryParseExact(field.Text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
                    return time;
                throw InvalidField(field, 1, T("{0}. Введи время в формате 09:00.", enabled.Content));
            }
            week[i] = new WorkDay(true, ReadTime(start), ReadTime(end));
            if (week[i].Start == week[i].End)
                throw InvalidField(end, 1, T("{0}. Начало и конец смены должны отличаться.", enabled.Content));
        }
        // Retain reference equality for an unchanged preferences record.
        return week.SequenceEqual(saved) ? saved : week;
    }

    private int Read(TextBox field, int min, int max, string label, int page = 0)
    {
        if (int.TryParse(field.Text, out int value) && value >= min && value <= max) return value;
        throw InvalidField(field, page, T("{0}. Введи число от {1} до {2}.", T(label), min, max));
    }

    private ArgumentOutOfRangeException InvalidField(Control field, int page, string message)
    {
        SettingsTabs.SelectedIndex = page;
        SettingsTabs.UpdateLayout();
        field.BringIntoView();
        field.Focus();
        if (field is TextBox box) box.SelectAll();
        return new ArgumentOutOfRangeException(null, message);
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            bool? change = AutostartChange;
            Feedback.Text = _app.SavePreferences(ReadForm(), change)
                ?? T("Настройки сохранены.");
            LoadForm();
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IOException or UnauthorizedAccessException)
        {
            Feedback.Text = T("Не удалось сохранить. {0}", ex.Message);
        }
    }

    private void PreviewShort(object sender, RoutedEventArgs e) => Preview(false);
    private void PreviewLong(object sender, RoutedEventArgs e) => Preview(true);

    private void Preview(bool isLong)
    {
        // A five-second sample uses only presentation settings, even while a numeric field is being edited.
        var draft = _app.Preferences with
        {
            ShortExercise = ShortExercise.SelectedValue as Exercise?,
            PreviewExercise = ExerciseSample.SelectedValue as Exercise?,
            FullscreenShort = FullShort.IsChecked == true,
            WindowNearby = WindowNearby.IsChecked == true,
            Motion = (MotionMode)MotionSelector.SelectedIndex,
            ScreenRgb = ParseColor(ScreenHex.Text) ?? _app.Preferences.ScreenRgb,
            ProtectFullscreen = Fullscreen.IsChecked == true
        };
        Feedback.Text = _app.Preview(draft, isLong) ?? "";
    }
}
