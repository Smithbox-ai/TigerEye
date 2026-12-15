using System.ComponentModel;
using static TigerEye.Strings;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;
using System.Windows.Markup;
using Forms = System.Windows.Forms;

namespace TigerEye;

internal enum BreakAction { Start, Postpone, Refuse, Skip, Emergency, ClosePreview }

/// <summary>One lightweight, disposable canvas for a warning, short rest or full-screen overlay.</summary>
internal sealed class BreakWindow : Window
{
    internal const int CompactHeight = 176;
    private Brush Paper { get; } = (Brush)Application.Current.Resources["TigerText"];
    private Brush Muted { get; } = (Brush)Application.Current.Resources["TigerMuted"];
    private Brush Amber { get; } = (Brush)Application.Current.Resources["TigerAccent"];
    private readonly BreakPhase _phase;
    private readonly WarningPosition _warningPosition;
    private readonly bool _preview;
    private readonly bool _full;
    private readonly BreakAction? _exitAction;
    private readonly Size _logicalSize;
    private Button? _firstAction;
    private readonly Dictionary<BreakAction, Button> _buttons = [];
    internal FrameworkElement? Artwork { get; }
    private readonly TextBlock _time = new() { FontWeight = FontWeights.SemiBold };
    internal string TimeText => _time.Text;
    private bool _dismiss;

    internal event Action<BreakAction>? ActionRequested;

    internal BreakWindow(BreakPhase phase, BreakPreferences p, bool preview, bool full, bool primary, bool canRefuse, Exercise exercise,
        double duration = 5, BitmapSource? scene = null, bool canPostpone = true, TimeSpan? deferredLong = null)
    {
        _phase = phase;
        _warningPosition = p.WarningPosition;
        Language = XmlLanguage.GetLanguage(Strings.Code);
        _preview = preview;
        _full = full;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Brush background = (Brush)Application.Current.Resources["TigerCard"];
        if (!SystemParameters.HighContrast && (full || phase == BreakPhase.Warning))
        {
            var color = PaletteColor(full ? p.ScreenRgb : p.WarningRgb);
            background = new SolidColorBrush(color) { Opacity = full ? .8 : 210d / 255 };
            Paper = Muted = Amber = Ink(color);
        }
        Foreground = _time.Foreground = Paper;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Width = full ? 640 : 490;
        Height = full ? 540 : preview ? 210 : CompactHeight;

        Title = phase switch
        {
            BreakPhase.Warning => T("TigerEye: предупреждение"),
            BreakPhase.Short => T("TigerEye: короткий перерыв"),
            _ => T("TigerEye: большой перерыв")
        };
        var body = new Border
        {
            Background = background,
            BorderBrush = new SolidColorBrush(Color.FromArgb(120, 115, 144, 178)),
            BorderThickness = full ? new Thickness(0) : new Thickness(1),
            CornerRadius = full ? new CornerRadius(0) : new CornerRadius(16)
        };
        Content = body;
        canPostpone &= !preview && !p.Strict;
        if (phase == BreakPhase.Warning)
        {
            BuildWarning(body, p, canRefuse, canPostpone, deferredLong);
            _logicalSize = new Size(Width, Height);
            Activated += (_, _) => _firstAction?.Focus();
            return;
        }
        _logicalSize = new Size(Width, Height);

        var stack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = full ? new Thickness(24) : new Thickness(16, 9, 14, 9)
        };
        bool shortBreak = phase == BreakPhase.Short;
        var kicker = Text(preview ? T("ПРЕДПРОСМОТР") :
            shortBreak ? T("КОРОТКИЙ ПЕРЕРЫВ") : T("БОЛЬШОЙ ПЕРЕРЫВ"), 12, Amber);
        kicker.FontWeight = FontWeights.SemiBold;
        var (heading, tip) = Describe(exercise, p.WindowNearby);
        var title = Text(shortBreak ? heading : T("Экран подождёт"), full ? 40 : 22, Paper);
        title.FontWeight = FontWeights.SemiBold;
        var note = Text(shortBreak ? tip : T("Встань, разомнись или просто отойди от экрана."), full ? 19 : 14, Muted);
        _time.FontSize = full ? 53 : 20;
        _time.Margin = new Thickness(0, full ? 16 : 4, 0, 0);
        AutomationProperties.SetName(_time, T("Оставшееся время"));
        // Short exercises keep the same close-up at either size. Only long breaks show the whole tiger.
        double portraitSize = full ? 360 : 127;
        Artwork = scene is not null ? Illustration(scene, full, exercise, p.WindowNearby)
            : new MoonTiger(p.Animate && primary, exercise, duration, fullBody: !shortBreak, eyesOnly: p.EyesOnly)
                { Width = shortBreak ? portraitSize : 450, Height = shortBreak ? portraitSize : 300 };
        if (full)
        {
            Artwork.Margin = new Thickness(0, 0, 0, 12);
            stack.Children.Add(Artwork);
            foreach (var t in new[] { kicker, title, note, _time }) t.TextAlignment = TextAlignment.Center;
        }
        stack.Children.Add(kicker);
        stack.Children.Add(title);
        stack.Children.Add(note);

        _exitAction = preview ? BreakAction.ClosePreview : p.Strict ? BreakAction.Emergency : BreakAction.Skip;
        var actions = new WrapPanel();
        // A passive card never takes focus from the foreground app. Esc is local to the focused window.
        string label = preview ? T("Закрыть предпросмотр") : p.Strict
            ? full ? T("Аварийный выход (Esc)") : T("Аварийный выход")
            : full ? T("Завершить перерыв (Esc)") : T("Завершить перерыв");
        AddAction(actions, label, _exitAction.Value);
        if (canPostpone)
            AddAction(actions, T("Отложить на {0} мин", shortBreak ? p.ShortPostponeMinutes : p.LongPostponeMinutes),
                BreakAction.Postpone);
        DockPanel? footer = null;
        if (!preview && !full)
        {
            // Use the entire width below the picture for the timer and both translated actions.
            footer = new DockPanel { Margin = new Thickness(16, 2, 8, 6) };
            _time.Margin = new Thickness(0);
            _time.VerticalAlignment = VerticalAlignment.Center;
            footer.Children.Add(_time);
            actions.HorizontalAlignment = HorizontalAlignment.Right;
            footer.Children.Add(actions);
        }
        else
        {
            stack.Children.Add(_time);
            actions.Margin = new Thickness(0, full ? 16 : 6, 0, 0);
            actions.HorizontalAlignment = full ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            stack.Children.Add(actions);
        }

        if (!full && shortBreak)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Artwork.Width + 14) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            if (!preview) Artwork.Margin = new Thickness(0, 7, 0, 2);
            Artwork.VerticalAlignment = VerticalAlignment.Center;
            Artwork.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(stack, 1);
            row.Children.Add(Artwork);
            row.Children.Add(stack);
            var card = new StackPanel { Width = _logicalSize.Width - 2 };
            card.Children.Add(row);
            if (footer is not null) card.Children.Add(footer);
            body.Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = card };
        }
        else body.Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = stack, Margin = full ? new Thickness(22) : new Thickness(0) };

        if (_firstAction is not null)
            Activated += (_, _) => _firstAction.Focus();
    }

    // Fit the entire silhouette, landscape or portrait into the available space without clipping the gesture.
    private static Border Illustration(BitmapSource scene, bool full, Exercise exercise, bool windowNearby)
    {
        double ratio = (double)scene.PixelWidth / scene.PixelHeight;
        double height = full ? 360 : Math.Min(130, 180 / ratio);
        bool transparent = scene.PixelWidth * 2 == scene.PixelHeight * 3;
        var picture = new Border
        {
            Width = height * ratio, Height = height,
            CornerRadius = new CornerRadius(transparent ? 0 : full ? 20 : 10),
            Background = new ImageBrush(scene) { Stretch = Stretch.Uniform },
            IsHitTestVisible = false
        };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        AutomationProperties.SetName(picture, exercise switch
        {
            Exercise.Distance when windowNearby => T("Белый тигр смотрит в окно на горы"),
            Exercise.Distance => T("Тигр смотрит вдаль со скалы"),
            Exercise.Stretch => T("Тигр потягивается"),
            Exercise.Glare => T("Тигр заслоняет глаза лапой"),
            Exercise.Posture => T("Тигр сидит прямо"),
            Exercise.CloseEyes => T("Тигр спит на лапах"),
            Exercise.Horizontal => T("Тигр следит за бабочкой"),
            Exercise.Vertical => T("Тигр смотрит на лист"),
            Exercise.Circle => T("Тигр следит за светлячком"),
            _ => T("Тигр прикрыл глаза")
        });
        return picture;
    }

    internal static Color PaletteColor(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    // Choose black or white using relative luminance in linear RGB.
    internal static Brush Ink(Color c) =>
        .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB > .179 ? Brushes.Black : Brushes.White;

    // Give the countdown its own fixed column so changing digits never move the actions.
    private void BuildWarning(Border body, BreakPreferences p, bool canRefuse, bool canPostpone, TimeSpan? deferredLong)
    {
        var panel = new StackPanel { Width = Width - 2, VerticalAlignment = VerticalAlignment.Center };
        var header = new DockPanel { Margin = new Thickness(18, 14, 18, 0) };
        var badge = new Image
        {
            Source = new BitmapImage(new Uri("pack://application:,,,/Assets/BreakClock.png")),
            Width = 60, Height = 60, Margin = new Thickness(0, 0, 14, 0)
        };
        RenderOptions.SetBitmapScalingMode(badge, BitmapScalingMode.HighQuality);
        header.Children.Add(badge);

        var clock = new StackPanel { Width = 108, VerticalAlignment = VerticalAlignment.Center };
        var label = Text(T("До начала"), 13, Muted);
        label.TextAlignment = _time.TextAlignment = TextAlignment.Right;
        _time.FontSize = 29;
        _time.Foreground = Amber;
        clock.Children.Add(label);
        clock.Children.Add(_time);
        DockPanel.SetDock(clock, Dock.Right);
        header.Children.Add(clock);

        var details = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = Text(deferredLong is { } rest ? T("Большой перерыв: {0}", FormatTime(rest))
            : T("Перерыв на {0} мин", p.LongLengthMinutes), 20, Paper);
        title.FontWeight = FontWeights.SemiBold;
        details.Children.Add(title);
        details.Children.Add(Text(p.Strict ? T("Строгий режим. Отложить нельзя.") : T("Сохрани работу перед перерывом."), 14, Muted));
        header.Children.Add(details);
        panel.Children.Add(header);

        var actions = new WrapPanel { Margin = new Thickness(18, 10, 12, 12) };
        AddAction(actions, T("Начать сейчас"), BreakAction.Start);
        if (!p.Strict)
        {
            if (canPostpone) AddAction(actions, T("Отложить на {0} мин", p.PostponeMinutes), BreakAction.Postpone);
            if (canRefuse) AddAction(actions, T("Пропустить цикл"), BreakAction.Refuse);
        }
        panel.Children.Add(actions);
        // Long translations can add a second row. Grow the card instead of shrinking button labels.
        panel.Measure(new Size(panel.Width, double.PositiveInfinity));
        Height = Math.Max(144, Math.Ceiling(panel.DesiredSize.Height) + 2);
        body.Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = panel };
    }

    internal static (string Title, string Tip) Describe(Exercise exercise, bool windowNearby) => exercise switch
        {
            Exercise.Horizontal => (T("Взгляд в стороны"), T("Посмотри влево, затем вправо. Верни взгляд в центр.")),
            Exercise.Vertical => (T("Вверх и вниз"), T("Посмотри вверх, затем вниз. Двигай глазами плавно.")),
            Exercise.Circle => (T("По кругу"), T("Нарисуй взглядом небольшой круг в удобном темпе.")),
            Exercise.CloseEyes => (T("Глаза отдыхают"), T("Мягко закрой глаза на пару секунд и снова открой.")),
            Exercise.Distance => (T("Взгляд вдаль"), windowNearby ? T("Посмотри за окно на дерево или здание в 6 м или дальше.") : T("Отведи взгляд от экрана. Посмотри вдаль, по возможности на 6 м или дальше.")),
            Exercise.Glare => (T("Без бликов"), T("Если на экране блики, поверни монитор или прикрой шторы.")),
            Exercise.Posture => (T("Удобная поза"), T("Обопрись на спинку кресла, расслабь плечи и поставь стопы на опору.")),
            Exercise.Stretch => (T("Время размяться"), T("Опусти плечи и немного потянись. Экран подождёт.")),
            _ => (T("Мягкое моргание"), T("Отведи взгляд от экрана и спокойно поморгай."))
        };

    private static TextBlock Text(string text, double size, Brush color) => new()
    {
        Text = text, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2)
    };

    private void AddAction(Panel actions, string label, BreakAction action)
    {
        var button = new Button { Content = label, Padding = new Thickness(12, 6, 12, 6) };
        // Fluent uses translucent fills even on hover. Keep the action legible on any user-selected backdrop.
        button.SetResourceReference(ForegroundProperty, "TigerText");
        var backing = new Border { Child = button, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 6, 3) };
        backing.SetResourceReference(Border.BackgroundProperty, "TigerPage");
        _firstAction ??= button;
        _buttons.Add(action, button);
        button.Click += (_, _) => ActionRequested?.Invoke(action);
        actions.Children.Add(backing);
    }

    internal void UpdateTime(TimeSpan left)
    {
        string formatted = FormatTime(left);
        if (_time.Text == formatted) return;
        _time.Text = formatted;
        AutomationProperties.SetName(_time, _phase == BreakPhase.Warning
            ? T("Большой перерыв через {0}", formatted) : T("Оставшееся время {0}", formatted));
    }

    internal static string FormatTime(TimeSpan time)
    {
        long seconds = Math.Max(0, (long)Math.Ceiling(time.TotalSeconds));
        return seconds >= 3600
            ? $"{seconds / 3600}:{seconds % 3600 / 60:00}:{seconds % 60:00}"
            : $"{seconds / 60:00}:{seconds % 60:00}";
    }

    /// <summary>Convert the original DIP size and inset once. Monitor origins are already physical pixels.</summary>
    internal static System.Drawing.Rectangle Fit(System.Drawing.Rectangle work, Size dip, uint dpi)
    {
        double scale = dpi == 0 ? 1 : dpi / 96d;
        int inset = (int)Math.Round(18 * scale);
        int width = Math.Min((int)Math.Ceiling(dip.Width * scale), work.Width);
        int height = Math.Min((int)Math.Ceiling(dip.Height * scale), work.Height);
        return new(Math.Max(work.Left, work.Right - width - inset),
                   Math.Max(work.Top, work.Bottom - height - inset), width, height);
    }

    private Drawing.Rectangle Position(Forms.Screen screen, Drawing.Rectangle? owner = null, Drawing.Point? pointer = null)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var bounds = screen.Bounds;
        // A hidden move selects the target monitor's DPI before the first visible frame.
        if (!IsVisible && !_full) Place(handle, Fit(screen.WorkingArea, _logicalSize, GetDpiForWindow(handle)));
        var target = _full ? bounds : Fit(screen.WorkingArea, _logicalSize, GetDpiForWindow(handle));
        if (_preview && !_full && owner is { } anchor)
            target = CenterSample(target, anchor, screen.WorkingArea);
        else if (_phase == BreakPhase.Warning)
            target = PlaceWarning(_warningPosition, target, owner, screen.WorkingArea, pointer);
        else if (!_full && !_preview)
            target = AvoidSettings(target, owner, screen.WorkingArea, pointer);
        Place(handle, target);
        return target;
    }

    /// <summary>Apply a fixed position only to warnings. Use the actual work area, excluding the taskbar.</summary>
    internal static Drawing.Rectangle PlaceWarning(WarningPosition position, Drawing.Rectangle target,
        Drawing.Rectangle? owner, Drawing.Rectangle work, Drawing.Point? pointer)
    {
        if (position == WarningPosition.Automatic) return AvoidSettings(target, owner, work, pointer);
        int inset = work.Bottom - target.Bottom;
        target = CenterSample(target, work, work);
        if (position == WarningPosition.TopCenter) target.Y = work.Top + inset;
        return target;
    }

    internal static System.Drawing.Rectangle CenterSample(System.Drawing.Rectangle target,
        System.Drawing.Rectangle owner, System.Drawing.Rectangle work)
    {
        target.X = Math.Clamp(owner.Left + (owner.Width - target.Width) / 2, work.Left, work.Right - target.Width);
        target.Y = Math.Clamp(owner.Top + (owner.Height - target.Height) / 2, work.Top, work.Bottom - target.Height);
        return target;
    }

    /// <summary>Choose a corner once. Avoid covering the pointer, visible settings and window controls.</summary>
    internal static Drawing.Rectangle AvoidSettings(Drawing.Rectangle target, Drawing.Rectangle? settings,
        Drawing.Rectangle work, Drawing.Point? pointer = null)
    {
        int left = work.Left + (work.Right - target.Right);
        int inset = work.Bottom - target.Bottom;
        // Two standard 18 DIP insets keep the top edge below the 28 DIP caption on a maximized form.
        int top = Math.Min(work.Bottom - target.Height, work.Top + inset * 2);
        var lowerLeft = new Drawing.Rectangle(left, target.Top, target.Width, target.Height);
        var upperRight = new Drawing.Rectangle(target.Left, top, target.Width, target.Height);
        var upperLeft = new Drawing.Rectangle(left, top, target.Width, target.Height);
        var corners = new[] { target, lowerLeft, upperRight, upperLeft };
        bool Clear(Drawing.Rectangle area) => pointer is not { } p || !area.Contains(p);
        foreach (var corner in corners)
            if (Clear(corner) && (settings is null || !corner.IntersectsWith(settings.Value))) return corner;
        // With maximized settings preserve access to Save and Hide. Never follow a moving pointer.
        return Clear(upperRight) ? upperRight : Clear(upperLeft) ? upperLeft :
            Clear(target) ? target : lowerLeft;
    }

    internal void ShowOn(Forms.Screen screen, Drawing.Rectangle? owner)
    {
        Drawing.Point? pointer = _full || _preview ? null : Forms.Cursor.Position;
        ShowPlaced(() => Position(screen, owner, pointer));
    }

    // WPF can recalculate the first visible bounds when the HWND changes monitor DPI.
    private void ShowPlaced(Action place)
    {
        place();
        // ShowActivated only controls the initial show. Keep a passive card out of focus
        // when Windows chooses another foreground window later in the countdown.
        if (_phase == BreakPhase.Short && !_full && !ShowActivated)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int style = GetWindowLongW(hwnd, ExtendedStyle);
            if (style == 0 && Marshal.GetLastWin32Error() != 0)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if (SetWindowLongW(hwnd, ExtendedStyle, style | NoActivate) == 0 && Marshal.GetLastWin32Error() != 0)
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        Show();
        place();
    }

    /// <summary>Show only non-activating compact exercise cards outside the virtual desktop.</summary>
    internal void VerifyOffscreen()
    {
        if (_phase != BreakPhase.Short || _full || ShowActivated)
            throw new InvalidOperationException("Expected an unactivated compact exercise.");
        Topmost = false;
        var desktop = Forms.SystemInformation.VirtualScreen;
        int x = desktop.Left - 6000;
        if (x < -31000) throw new InvalidOperationException("Insufficient offscreen space.");
        Left = x;
        Top = desktop.Top;
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var work = new System.Drawing.Rectangle(x, desktop.Top, 4000, 3000);
        var owner = new System.Drawing.Rectangle(x + 100, desktop.Top + 100, 1600, 1600);
        var target = Fit(work, _logicalSize, GetDpiForWindow(handle));
        target = _preview ? CenterSample(target, owner, work) : AvoidSettings(target, owner, work);
        if (target.Right >= desktop.Left) throw new InvalidOperationException("Unsafe compact window bounds.");
        ShowPlaced(() => Place(handle, target));
        Dispatcher.Invoke(() => UpdateLayout(), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        var actual = DesktopIntegration.BoundsOf(handle);
        if ((GetWindowLongW(handle, ExtendedStyle) & NoActivate) == 0)
            throw new InvalidOperationException("The passive card can take focus.");
        if (actual != target || IsActive || ActualWidth < 100 || _firstAction is not { ActualWidth: > 0 } ||
            _time.ActualWidth <= 0 || !IsVisible)
            throw new InvalidOperationException($"Offscreen placement: target {target}, actual {actual}, DIP {ActualWidth}x{ActualHeight}, button {_firstAction?.ActualWidth}, timer {_time.ActualWidth}.");
    }

    internal void VerifyHidden(Forms.Screen screen)
    {
        var target = Position(screen);
        var hwnd = new WindowInteropHelper(this).Handle;
        if (IsVisible || hwnd == IntPtr.Zero || Content is not Border body)
            throw new InvalidOperationException("Expected hidden break window.");
        if (DesktopIntegration.BoundsOf(hwnd) != target)
            throw new InvalidOperationException("Unexpected hidden window bounds.");
        body.Measure(_logicalSize);
        body.Arrange(new Rect(_logicalSize));
        body.UpdateLayout();
        if (_firstAction is not { IsEnabled: true, ActualWidth: > 0 })
            throw new InvalidOperationException("Missing actionable control.");
    }

    internal bool HasAction(BreakAction action) => _buttons.ContainsKey(action);

    internal void VerifyCompactAction(bool strict)
    {
        var body = (FrameworkElement)Content;
        var action = strict ? BreakAction.Emergency : BreakAction.Skip;
        if (_buttons.Count != (strict ? 1 : 2) || !HasAction(action) || HasAction(BreakAction.Postpone) == strict ||
            !HasReadableActions)
            throw new InvalidOperationException($"Missing compact action in {Strings.Code}");
        var timer = _time.TransformToAncestor(body).TransformBounds(new Rect(_time.RenderSize));
        var occupied = new List<Rect> { timer };
        foreach (var button in _buttons.Values)
        {
            var bounds = button.TransformToAncestor(body).TransformBounds(new Rect(button.RenderSize));
            if (!button.IsEnabled || !button.IsHitTestVisible || bounds.Height < 26 || bounds.Width < 40 ||
                !new Rect(body.RenderSize).Contains(bounds) || occupied.Any(bounds.IntersectsWith))
                throw new InvalidOperationException($"Compact action in {Strings.Code}: {bounds}, timer {timer}");
            occupied.Add(bounds);
        }
    }

    /// <summary>Check the actual WPF hit target without moving the pointer or sending desktop input.</summary>
    internal void VerifyOffscreenAction(BreakAction action)
    {
        if (!IsVisible || IsActive || _phase != BreakPhase.Short || _preview || _full || ShowActivated ||
            DesktopIntegration.BoundsOf(new WindowInteropHelper(this).Handle) is not { } rect ||
            rect.Right >= Forms.SystemInformation.VirtualScreen.Left)
            throw new InvalidOperationException("Expected a passive offscreen exercise.");
        var button = _buttons[action];
        var center = button.TranslatePoint(new Point(button.ActualWidth / 2, button.ActualHeight / 2), this);
        if (InputHitTest(center) is not DependencyObject hit || (hit != button && !button.IsAncestorOf(hit)))
            throw new InvalidOperationException($"{action} button is not clickable.");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    internal bool HasReadableActions => _buttons.Count > 0 && _buttons.Values.All(button =>
        button.Parent is Border { Background: SolidColorBrush { Color.A: 255, Opacity: 1 } fill } &&
        button.Foreground is SolidColorBrush text && Ink(fill.Color) != Ink(text.Color));

    internal void VerifyButton(BreakAction action)
    {
        if (IsVisible || !_buttons.TryGetValue(action, out var button) || !button.IsEnabled)
            throw new InvalidOperationException($"Unavailable action {action}");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    internal void VerifyExit(bool keyboard)
    {
        if (IsVisible || _firstAction is null) throw new InvalidOperationException("Expected hidden action.");
        if (keyboard)
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)
                ?? throw new InvalidOperationException("Hidden input source unavailable.");
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape)
                { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            RaiseEvent(args);
            if (!args.Handled) throw new InvalidOperationException("Escape ignored.");
        }
        else _firstAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void Place(IntPtr handle, System.Drawing.Rectangle rect)
    {
        const uint noActivateOrZOrder = 0x0010 | 0x0004;
        if (rect.Width <= 0 || rect.Height <= 0 || !SetWindowPos(handle, IntPtr.Zero,
            rect.Left, rect.Top, rect.Width, rect.Height, noActivateOrZOrder))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    /// <summary>Route Escape and window close through the same action as the visible button. Warnings have no exit.</summary>
    internal bool RequestExit()
    {
        if (_dismiss || _exitAction is not { } action) return false;
        ActionRequested?.Invoke(action);
        return true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && RequestExit())
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_dismiss) return;
        e.Cancel = true;
        if (_exitAction.HasValue) Dispatcher.BeginInvoke(() => RequestExit());
    }

    protected override void OnClosed(EventArgs e)
    {
        _dismiss = true;
        base.OnClosed(e);
    }

    internal void Dismiss()
    {
        if (_dismiss) return;
        _dismiss = true;
        Close();
    }

    private const int ExtendedStyle = -20, NoActivate = 0x08000000;
    [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLongW(IntPtr hwnd, int index);
    [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLongW(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
