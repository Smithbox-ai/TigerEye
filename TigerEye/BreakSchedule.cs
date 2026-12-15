namespace TigerEye;

/// <summary>Local working hours. A shift ending before its start continues into the next day.</summary>
public sealed record WorkDay(bool Enabled, TimeOnly Start, TimeOnly End);

public enum MotionMode { Full, EyesOnly, Off }
public enum WarningPosition { Automatic, TopCenter, Center }
/// <summary>Numeric values are persisted in preferences.json. Keep existing selections stable.</summary>
public enum TrayIconKind
{
    LotusTiger = 0, MountainLotus = 1, SunsetTiger = 2, ZenTiger = 3,
    Tea = 4, Dawn = 5, Dream = 6, Gaze = 7
}

/// <summary>Local preferences; all values are normalized before entering the scheduler.</summary>
public sealed record BreakPreferences
{
    public bool ShortEnabled { get; init; } = true;
    public int ShortMinutes { get; init; } = 10;
    public int ShortSeconds { get; init; } = 20;
    /// <summary>One exercise for scheduled and tray breaks, or null for the automatic rotation.</summary>
    public Exercise? ShortExercise { get; init; }
    /// <summary>An independent five-second sample, or null to follow the short break selection.</summary>
    public Exercise? PreviewExercise { get; init; }
    public bool LongEnabled { get; init; } = true;
    public int LongMinutes { get; init; } = 50;
    public int LongLengthMinutes { get; init; } = 5;
    public int WarningSeconds { get; init; } = 30;
    public WarningPosition WarningPosition { get; init; }
    public int PostponeMinutes { get; init; } = 3;
    public int ShortPostponeMinutes { get; init; } = 1;
    public int LongPostponeMinutes { get; init; } = 3;
    public bool Strict { get; init; }
    public bool TrackIdle { get; init; } = true;
    public int IdleMinutes { get; init; } = 8;
    public bool CreditShortIdle { get; init; }
    public int ShortIdleSeconds { get; init; } = 60;
    public bool WorkHoursEnabled { get; init; }
    /// <summary>Seven shifts in Monday to Sunday order. Replace the array when editing.</summary>
    public WorkDay[] WorkWeek { get; init; } = DefaultWeek();
    public TrayIconKind TrayIcon { get; init; }
    public bool ProtectFullscreen { get; init; } = true;
    public bool Animate { get; init; } = true;
    // Keep reading the original Animate flag so an upgrade never turns motion back on.
    public bool EyesOnly { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public MotionMode Motion
    {
        get => !Animate ? MotionMode.Off : EyesOnly ? MotionMode.EyesOnly : MotionMode.Full;
        init { Animate = value != MotionMode.Off; EyesOnly = value == MotionMode.EyesOnly; }
    }
    public int ScreenRgb { get; init; }
    public int WarningRgb { get; init; }
    public bool Sound { get; init; }
    public bool FullscreenShort { get; init; }
    public bool WindowNearby { get; init; }
    public string Language { get; init; } = "system";

    private static WorkDay[] DefaultWeek() => Enumerable.Range(0, 7)
        .Select(day => new WorkDay(day < 5, new TimeOnly(9, 0), new TimeOnly(18, 0))).ToArray();

    public BreakPreferences Normalize() => this with
    {
        ScreenRgb = ScreenRgb is >= 0 and <= 0xFFFFFF ? ScreenRgb : 0,
        WarningRgb = WarningRgb is >= 0 and <= 0xFFFFFF ? WarningRgb : 0,
        ShortMinutes = Math.Clamp(ShortMinutes, 1, 120),
        ShortSeconds = Math.Clamp(ShortSeconds, 5, 120),
        ShortExercise = ShortExercise is { } cue && Enum.IsDefined(cue) ? cue : null,
        PreviewExercise = PreviewExercise is { } sample && Enum.IsDefined(sample) ? sample : null,
        LongMinutes = Math.Clamp(LongMinutes, 1, 240),
        LongLengthMinutes = Math.Clamp(LongLengthMinutes, 1, 30),
        WarningSeconds = Math.Clamp(WarningSeconds, 0, WarningLimit(LongMinutes)),
        WarningPosition = Enum.IsDefined(WarningPosition) ? WarningPosition : WarningPosition.Automatic,
        PostponeMinutes = Math.Clamp(PostponeMinutes, 1, 60),
        ShortPostponeMinutes = Math.Clamp(ShortPostponeMinutes, 1, 3),
        LongPostponeMinutes = Math.Clamp(LongPostponeMinutes, 3, 5),
        IdleMinutes = Math.Clamp(IdleMinutes, 1, 60),
        ShortIdleSeconds = Math.Clamp(ShortIdleSeconds, 5, 600),
        WorkWeek = WorkWeek is { Length: 7 } && WorkWeek.All(day => day != null && day.Start != day.End)
            && (!WorkHoursEnabled || WorkWeek.Any(day => day.Enabled)) ? WorkWeek : DefaultWeek(),
        TrayIcon = Enum.IsDefined(TrayIcon) ? TrayIcon : TrayIconKind.LotusTiger
    };

    public static int WarningLimit(int minutes) => Math.Min(120, Math.Clamp(minutes, 1, 240) * 60 - 1);
}

public enum BreakPhase { Working, Warning, Short, Long, Paused, AutoRest }
/// <summary>Stable preferences.json values, independent of the display language and the rotation order.</summary>
public enum Exercise
{
    Horizontal = 0, Blink = 1, Vertical = 2, Distance = 3, Circle = 4,
    CloseEyes = 5, Stretch = 6, Glare = 7, Posture = 8
}

/// <summary>Illustrations for the window view in the distance exercise.</summary>
internal enum WindowScene { Clear, Morning, Moon, Round, Rain, SummerGuest, Sunset, Dawn, Rainbow, Twilight, OpenWindow }

internal static class ExerciseGuide
{
    internal static bool IsStill(this Exercise exercise) =>
        exercise is Exercise.Distance or Exercise.Stretch or Exercise.Glare or Exercise.Posture;

    /// <summary>Choose the view once per break using only the local clock.</summary>
    internal static WindowScene SceneAt(TimeOnly local) => local.Hour switch
    {
        5 or 19 => WindowScene.Twilight,
        6 => WindowScene.Dawn,
        7 or 8 => WindowScene.Morning,
        9 or 14 => WindowScene.Clear,
        10 or 15 => WindowScene.Rain,
        11 or 16 => WindowScene.Rainbow,
        12 => WindowScene.SummerGuest,
        13 => WindowScene.OpenWindow,
        17 => WindowScene.Round,
        18 => WindowScene.Sunset,
        _ => WindowScene.Moon
    };
}

/// <summary>Coordinates both schedules. Elapsed time and platform observations are supplied by the caller.</summary>
public sealed class BreakSchedule
{
    private TimeSpan _short;
    private TimeSpan _long;
    private int? _postponedMinutes;
    private int _shortSnoozes;
    private int _longSnoozes;
    /// <summary>Unfinished rest time, also used for a one-off break started from the tray.</summary>
    internal TimeSpan? DeferredLong { get; private set; }
    private bool HasLongDeadline => Preferences.LongEnabled || DeferredLong.HasValue;
    public BreakPreferences Preferences { get; private set; }
    public BreakPhase Phase { get; private set; }
    public TimeSpan Remaining { get; private set; }
    public TimeSpan? NextShort => Preferences.ShortEnabled ? _short : null;
    public TimeSpan? NextLong => HasLongDeadline ? _long : null;
    /// <summary>Each break has two chances. A long break can be interrupted only once after it starts.</summary>
    public bool CanPostpone => !Preferences.Strict && Phase switch
    {
        BreakPhase.Short => _shortSnoozes < 2,
        BreakPhase.Warning or BreakPhase.Long => _longSnoozes < 2 && DeferredLong is null,
        _ => false
    };
    public bool CanRefuse => Phase == BreakPhase.Warning && _postponedMinutes.HasValue && !Preferences.Strict;
    public bool IsProtected { get; private set; }
    public bool IsShortIdle { get; private set; }
    public bool OutsideWorkHours => NextWorkStart.HasValue;
    /// <summary>Next local start while outside the schedule, otherwise null.</summary>
    public DateTime? NextWorkStart { get; private set; }
    public bool CanBeginShort => Phase == BreakPhase.Working && Preferences.ShortEnabled && !IsProtected && !OutsideWorkHours;
    private int _nextExercise;
    public Exercise CurrentExercise { get; private set; }
    // Every other automatic pause looks away. Interleave blinks with comfort and movement cues.
    private static readonly Exercise[] Rotation =
    [
        Exercise.Distance, Exercise.Blink, Exercise.Distance, Exercise.Stretch,
        Exercise.Distance, Exercise.Horizontal, Exercise.Distance, Exercise.Glare,
        Exercise.Distance, Exercise.Blink, Exercise.Distance, Exercise.Vertical,
        Exercise.Distance, Exercise.Posture, Exercise.Distance, Exercise.CloseEyes,
        Exercise.Distance, Exercise.Blink, Exercise.Distance, Exercise.Circle
    ];
    private bool ReplayingSoon => _shortSnoozes > 0 && Phase != BreakPhase.Short;
    public Exercise UpcomingExercise => ReplayingSoon ? CurrentExercise : Preferences.ShortExercise ?? Rotation[_nextExercise];

    /// <summary>Resolve both draft selections without advancing or changing the saved schedule.</summary>
    internal Exercise ExerciseForPreview(BreakPreferences draft) =>
        draft.PreviewExercise ?? (ReplayingSoon ? CurrentExercise : draft.ShortExercise ?? Rotation[_nextExercise]);

    // Keep at least 30 quiet seconds after postponing, even for a one-minute delay and a long warning.
    private TimeSpan WarningLead => TimeSpan.FromSeconds(_postponedMinutes is { } minutes
        ? Math.Min(Preferences.WarningSeconds, minutes * 60 - 30) : Preferences.WarningSeconds);

    /// <summary>Check more often during breaks and in the last two seconds before a scheduled transition.</summary>
    internal bool NeedsFastTick => Phase switch
    {
        BreakPhase.Short or BreakPhase.Warning or BreakPhase.Long => true,
        BreakPhase.Paused => Remaining <= TimeSpan.FromSeconds(2),
        BreakPhase.Working when !OutsideWorkHours && !IsProtected =>
            NextShort <= TimeSpan.FromSeconds(2) || NextLong <= WarningLead + TimeSpan.FromSeconds(2),
        _ => false
    };

    /// <summary>A scheduled surface always supersedes preview. Protection hides even an existing warning.</summary>
    public BreakPhase? VisiblePhase(BreakPhase? preview) => IsProtected || Phase == BreakPhase.AutoRest
        ? null
        : Phase is BreakPhase.Short or BreakPhase.Warning or BreakPhase.Long ? Phase : preview;

    public BreakSchedule(BreakPreferences preferences)
    {
        Preferences = preferences.Normalize();
        Restart();
    }

    /// <summary>Keep elapsed work, pauses and explicit postponements. A shorter interval caps the time left.</summary>
    public void Reconfigure(BreakPreferences preferences)
    {
        var old = Preferences;
        Preferences = preferences.Normalize();
        IsProtected &= Preferences.ProtectFullscreen;
        bool wasOutside = OutsideWorkHours;
        if (!Preferences.WorkHoursEnabled) NextWorkStart = null;
        if (wasOutside && Phase != BreakPhase.Paused)
        {
            Restart();
            return;
        }
        var shortLimit = TimeSpan.FromMinutes(Preferences.ShortMinutes);
        if (!Preferences.ShortEnabled) _shortSnoozes = 0;
        if (!old.ShortEnabled || !Preferences.ShortEnabled || Phase == BreakPhase.Short)
            _short = shortLimit;
        else if (_shortSnoozes == 0 && _short > shortLimit) _short = shortLimit;

        var longLimit = TimeSpan.FromMinutes(Preferences.LongMinutes);
        if (old.LongEnabled && !Preferences.LongEnabled) ResetLong();
        else if (_longSnoozes == 0 && (!old.LongEnabled || _long > longLimit)) _long = longLimit;

        if (Phase is BreakPhase.Paused or BreakPhase.Long) return;
        if (Phase == BreakPhase.AutoRest)
        {
            if (!Preferences.TrackIdle || (!Preferences.ShortEnabled && !Preferences.LongEnabled)) Restart();
            return;
        }
        if (HasLongDeadline && _long <= WarningLead)
            Enter(BreakPhase.Warning, _long);
        else if (Phase == BreakPhase.Warning || (Phase == BreakPhase.Short && !Preferences.ShortEnabled))
            Enter(BreakPhase.Working);
    }

    public void Restart()
    {
        IsShortIdle = false;
        _shortSnoozes = 0;
        _short = TimeSpan.FromMinutes(Preferences.ShortMinutes);
        ResetLong();
        Enter(BreakPhase.Working);
    }

    /// <summary>Discard stale reminders after sleep or a session switch. Timed pauses include time away.</summary>
    public void Interrupt(TimeSpan elapsed)
    {
        IsProtected = false;
        if (Phase == BreakPhase.Paused) Tick(elapsed);
        else Restart();
    }

    /// <summary>Use local time for shift boundaries only. Elapsed time drives all countdowns.</summary>
    public void Tick(TimeSpan elapsed, bool idle = false, bool fullscreen = false,
        DateTime? localNow = null, TimeSpan? idleFor = null)
    {
        if (elapsed < TimeSpan.Zero) return;
        IsProtected = fullscreen && Preferences.ProtectFullscreen;
        IsShortIdle = false;
        bool wasOutside = OutsideWorkHours;
        if (Preferences.WorkHoursEnabled && localNow is { } now)
            NextWorkStart = FindNextStart(now);
        if (OutsideWorkHours && Phase != BreakPhase.Paused)
        {
            if (!wasOutside) Restart();
            return;
        }
        if (Phase is BreakPhase.Paused or BreakPhase.Long)
        {
            Remaining = Subtract(Remaining, elapsed);
            if (Remaining == TimeSpan.Zero) Restart();
            return;
        }
        if (wasOutside) elapsed = TimeSpan.Zero;
        if (idle && Preferences.TrackIdle && (Preferences.ShortEnabled || HasLongDeadline))
        {
            Enter(BreakPhase.AutoRest);
            return;
        }
        if (Phase == BreakPhase.AutoRest)
        {
            Restart();
            return;
        }
        // A user following an exercise may deliberately leave the mouse still. Let the exercise finish.
        IsShortIdle = Phase != BreakPhase.Short && Preferences.ShortEnabled && Preferences.CreditShortIdle
            && idleFor >= TimeSpan.FromSeconds(Preferences.ShortIdleSeconds);
        if (IsShortIdle)
        {
            _shortSnoozes = 0;
            _short = TimeSpan.FromMinutes(Preferences.ShortMinutes);
        }
        // Never start an overlay or consume work time while an application owns the full screen.
        if (IsProtected) return;

        if (HasLongDeadline)
        {
            _long = Subtract(_long, elapsed);
            if (_long == TimeSpan.Zero)
            {
                BeginLong();
                return;
            }
        }
        if (Preferences.ShortEnabled && !IsShortIdle && Phase != BreakPhase.Short) _short = Subtract(_short, elapsed);
        if (HasLongDeadline && _long <= WarningLead)
        {
            Enter(BreakPhase.Warning, _long);
            return;
        }
        if (Phase == BreakPhase.Short)
        {
            Remaining = Subtract(Remaining, elapsed);
            if (Remaining == TimeSpan.Zero) FinishBreak();
            return;
        }
        if (_short == TimeSpan.Zero) BeginShort();
    }

    private DateTime? FindNextStart(DateTime now)
    {
        int index = ((int)now.DayOfWeek + 6) % 7;
        var week = Preferences.WorkWeek;
        var yesterday = week[(index + 6) % 7];
        var today = week[index];
        var time = TimeOnly.FromDateTime(now);
        // The overnight part belongs to the day on which the shift started, including Sunday to Monday.
        if (yesterday.Enabled && yesterday.Start > yesterday.End && time < yesterday.End) return null;
        if (today.Enabled && time >= today.Start && (today.Start > today.End || time < today.End)) return null;
        for (int offset = 0; offset <= 7; offset++)
        {
            var shift = week[(index + offset) % 7];
            if (shift.Enabled && (offset != 0 || time < shift.Start))
                return now.Date.AddDays(offset).Add(shift.Start.ToTimeSpan());
        }
        return null;
    }

    /// <summary>Start one real exercise without changing the long break deadline.</summary>
    public bool BeginShort()
    {
        if (!CanBeginShort) return false;
        if (_shortSnoozes == 0)
        {
            CurrentExercise = UpcomingExercise;
            // Advance only on first display, never on a replay or a pinned exercise.
            if (Preferences.ShortExercise is null) _nextExercise = (_nextExercise + 1) % Rotation.Length;
        }
        _short = TimeSpan.FromMinutes(Preferences.ShortMinutes);
        Enter(BreakPhase.Short, TimeSpan.FromSeconds(Preferences.ShortSeconds));
        return true;
    }

    public void BeginLong()
    {
        if (!OutsideWorkHours) Enter(BreakPhase.Long, DeferredLong ?? TimeSpan.FromMinutes(Preferences.LongLengthMinutes));
    }

    public void Pause(TimeSpan duration)
    {
        if (duration > TimeSpan.Zero) Enter(BreakPhase.Paused, duration);
    }

    /// <summary>Replay a short exercise from the start, or preserve the unspent part of a long break.</summary>
    public bool Postpone()
    {
        if (!CanPostpone) return false;
        if (Phase == BreakPhase.Short)
        {
            _shortSnoozes++;
            _short = TimeSpan.FromMinutes(Preferences.ShortPostponeMinutes);
            Enter(BreakPhase.Working);
            return true;
        }

        bool active = Phase == BreakPhase.Long;
        if (active) DeferredLong = Remaining;
        int minutes = active ? Preferences.LongPostponeMinutes : Preferences.PostponeMinutes;
        var delay = TimeSpan.FromMinutes(minutes);
        // A countdown from the click could bring a break forward during a long warning.
        // Use one rule throughout that warning, even if the user clicks near its end.
        _long = !active && WarningLead >= delay ? _long + delay : delay;
        if (_short < TimeSpan.FromSeconds(3)) _short = TimeSpan.FromSeconds(3);
        _longSnoozes++;
        _postponedMinutes = minutes;
        Enter(BreakPhase.Working);
        return true;
    }

    public bool Refuse()
    {
        if (!CanRefuse) return false;
        ResetLong();
        Enter(BreakPhase.Working);
        return true;
    }

    /// <summary>End a real break early in normal mode. Warning and pause commands are separate.</summary>
    public bool Skip() => !Preferences.Strict && FinishBreak();

    /// <summary>Keep the emergency exit available even in strict mode.</summary>
    public bool EmergencyEnd() => FinishBreak();

    private bool FinishBreak()
    {
        if (Phase == BreakPhase.Short)
        {
            // BeginShort already reset the short interval and handled the exercise selection.
            _shortSnoozes = 0;
            Enter(BreakPhase.Working);
            return true;
        }
        if (Phase != BreakPhase.Long) return false;
        Restart();
        return true;
    }

    private void ResetLong()
    {
        _long = TimeSpan.FromMinutes(Preferences.LongMinutes);
        _postponedMinutes = null;
        _longSnoozes = 0;
        DeferredLong = null;
    }

    private void Enter(BreakPhase phase, TimeSpan remaining = default)
    {
        if (phase is not (BreakPhase.Working or BreakPhase.Warning)) IsShortIdle = false;
        Phase = phase;
        Remaining = remaining;
    }

    private static TimeSpan Subtract(TimeSpan time, TimeSpan elapsed) => elapsed >= time ? TimeSpan.Zero : time - elapsed;
}
