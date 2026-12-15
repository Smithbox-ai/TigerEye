using System.Text.Json;
using TigerEye;

var normal = new BreakPreferences { LongMinutes = 2, LongLengthMinutes = 1, ShortMinutes = 1, ShortSeconds = 8, WarningSeconds = 30 };
static void Is(bool value, string assertion)
{
    if (!value) Environment.ExitCode = 1;
    Console.WriteLine((value ? "PASS  " : "FAIL  ") + assertion);
}
static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

CheckPreferenceFiles();

static void CheckPreferenceFiles()
{
    Is(PreferenceStore.ForApplication().FilePath == Path.Combine(AppContext.BaseDirectory, "preferences.json"),
        "portable path follows the executable, independent of the working directory");
    var root = Directory.CreateTempSubdirectory("TigerEye.Checks-");
    try
    {
        string legacy = Path.Combine(root.FullName, "legacy.json");
        PreferenceStore Folder(string name) => new(root.CreateSubdirectory(name).FullName, legacy);
        var first = Folder("First");
        var defaults = first.Load();
        Is(first.Issue == PreferenceIssue.None && File.Exists(first.FilePath) && !File.Exists(legacy)
            && defaults.ShortSeconds == 20, "first run creates portable defaults only");

        const string old = """{"ShortMinutes":17,"Language":"ja","Animate":false,"TrayIcon":5,"ScreenRgb":1193046}""";
        File.WriteAllText(legacy, old);
        var second = Folder("Second");
        var imported = second.Load();
        Is(imported is { ShortMinutes: 17, Language: "ja", Motion: MotionMode.Off, TrayIcon: TrayIconKind.Dawn, ScreenRgb: 0x123456 }
            && File.ReadAllText(legacy) == old && File.Exists(second.FilePath), "import legacy preferences without touching the source");
        Is(second.TrySave(imported with { Language = "en" }) && first.Load().Language == "system"
            && second.Load().Language == "en" && File.ReadAllText(legacy) == old, "independent folders and local language changes");

        var upgrade = Folder("Upgrade");
        File.WriteAllText(upgrade.FilePath, """{"LongMinutes":42,"ShortSeconds":2,"EyesOnly":true,"Extra":{"n":7}}""");
        var p = upgrade.Load();
        using var json = JsonDocument.Parse(File.ReadAllText(upgrade.FilePath));
        var data = json.RootElement;
        Is(p is { LongMinutes: 42, Motion: MotionMode.EyesOnly } && data.GetProperty("LongMinutes").GetInt32() == 42
            && data.GetProperty("SchemaVersion").GetInt32() == PreferenceStore.CurrentSchema
            && data.GetProperty("ShortSeconds").GetInt32() == 5 && data.GetProperty("WorkWeek").GetArrayLength() == 7
            && data.GetProperty("Extra").GetProperty("n").GetInt32() == 7, "upgrade local v0 in place with defaults, limits and extra keys");
        using (File.Open(upgrade.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var current = upgrade.Load();
            Is(upgrade.Issue == PreferenceIssue.None && current.LongMinutes == 42, "current schema loads without rewriting");
            Is(!upgrade.TrySave(current with { LongMinutes = 12 }) && upgrade.Issue == PreferenceIssue.Write,
                "a locked destination reports a write failure");
        }
        Is(File.ReadAllText(upgrade.FilePath) == data.GetRawText() && upgrade.TrySave(p with { LongMinutes = 12 })
            && upgrade.Load().LongMinutes == 12, "failed write keeps old settings and allows retry");

        var portable = Folder("Portable");
        File.WriteAllText(portable.FilePath, """{"SchemaVersion":1,"ShortMinutes":23,"Language":"fr","Extra":42}""");
        var migrated = portable.Load();
        using var updated = JsonDocument.Parse(File.ReadAllText(portable.FilePath));
        Is(migrated is { ShortMinutes: 23, Language: "fr", ShortExercise: null, PreviewExercise: null }
            && updated.RootElement.GetProperty("SchemaVersion").GetInt32() == PreferenceStore.CurrentSchema
            && updated.RootElement.GetProperty("ShortExercise").ValueKind == JsonValueKind.Null
            && updated.RootElement.GetProperty("PreviewExercise").ValueKind == JsonValueKind.Null
            && updated.RootElement.GetProperty("Extra").GetInt32() == 42, "upgrade v1 with automatic exercises and keep existing settings");
        Is(portable.TrySave(migrated with { ShortExercise = Exercise.Horizontal, PreviewExercise = Exercise.Posture })
            && Folder("Portable").Load() is { ShortExercise: Exercise.Horizontal, PreviewExercise: Exercise.Posture, ShortMinutes: 23 },
            "reload independent exercise choices including exercise zero from a fresh store");
        File.WriteAllText(portable.FilePath, """{"SchemaVersion":2,"ShortExercise":0,"PreviewExercise":8,"PostponeMinutes":11}""");
        var v2 = portable.Load();
        using var v3 = JsonDocument.Parse(File.ReadAllText(portable.FilePath));
        Is(v2 is { ShortExercise: Exercise.Horizontal, PreviewExercise: Exercise.Posture, PostponeMinutes: 11 } &&
            v3.RootElement.GetProperty("SchemaVersion").GetInt32() == 3 &&
            v3.RootElement.GetProperty("ShortPostponeMinutes").GetInt32() == 1 &&
            v3.RootElement.GetProperty("LongPostponeMinutes").GetInt32() == 3,
            "upgrade v2 keeps exercises and warning delay, adds both active snooze durations");
        Is(portable.TrySave(v2 with { ShortPostponeMinutes = 3, LongPostponeMinutes = 5 }) &&
            Folder("Portable").Load() is { ShortPostponeMinutes: 3, LongPostponeMinutes: 5, PostponeMinutes: 11 },
            "reload three independent snooze durations");
        File.WriteAllText(portable.FilePath, """{"SchemaVersion":2,"ShortExercise":-1,"PreviewExercise":90,"ShortMinutes":14}""");
        Is(portable.Load() is { ShortExercise: null, PreviewExercise: null, ShortMinutes: 14 },
            "unknown exercise IDs fall back to rotation without losing other preferences");

        var locked = Folder("Locked");
        File.WriteAllText(locked.FilePath, old);
        using (File.Open(locked.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Is(locked.Load().ShortMinutes == 17 && locked.Issue == PreferenceIssue.Write
                && File.ReadAllText(locked.FilePath) == old, "failed migration retains existing settings in memory and on disk");
        }
        Is(locked.Load().ShortMinutes == 17 && locked.Issue == PreferenceIssue.None
            && File.ReadAllText(locked.FilePath) != old, "retry the upgrade at the next launch");

        var broken = Folder("Broken");
        void CheckProtected(string content, PreferenceIssue expected = PreferenceIssue.Unreadable)
        {
            File.WriteAllText(broken.FilePath, content);
            var fallback = broken.Load();
            Is(broken.Issue == expected
                && fallback.ShortMinutes == 10 && !broken.TrySave(fallback) && File.ReadAllText(broken.FilePath) == content,
                $"protect invalid or future settings ({content})");
        }
        CheckProtected("{");
        CheckProtected("null");
        CheckProtected("[]");
        CheckProtected("""{"SchemaVersion":"1"}""");
        CheckProtected("""{"SchemaVersion":-1}""");
        CheckProtected("""{"SchemaVersion":99,"SchemaVersion":0}""");
        CheckProtected("""{"SchemaVersion":99,"LongMinutes":"new format"}""", PreferenceIssue.NewerFormat);
        File.WriteAllText(second.FilePath, """{"SchemaVersion":99}""");
        Is(!second.TrySave(imported) && second.Issue == PreferenceIssue.Changed
            && File.ReadAllText(second.FilePath) == """{"SchemaVersion":99}""", "preserve external settings edits after startup");
        File.WriteAllText(legacy, "bad JSON");
        var recovery = Folder("Recovery");
        var clean = recovery.Load();
        Is(recovery.Issue == PreferenceIssue.Import && !File.Exists(recovery.FilePath) && recovery.TrySave(clean)
            && File.ReadAllText(legacy) == "bad JSON", "unreadable legacy file permits an explicit fresh local save");
        Is(!root.EnumerateFiles("*.tmp", SearchOption.AllDirectories).Any(), "no temporary files remain after saving preferences");
    }
    finally { root.Delete(recursive: true); }
}

WindowScene[] sceneByHour =
[
    /* 00–03 */ WindowScene.Moon, WindowScene.Moon, WindowScene.Moon, WindowScene.Moon,
    /* 04–07 */ WindowScene.Moon, WindowScene.Twilight, WindowScene.Dawn, WindowScene.Morning,
    /* 08–11 */ WindowScene.Morning, WindowScene.Clear, WindowScene.Rain, WindowScene.Rainbow,
    /* 12–15 */ WindowScene.SummerGuest, WindowScene.OpenWindow, WindowScene.Clear, WindowScene.Rain,
    /* 16–19 */ WindowScene.Rainbow, WindowScene.Round, WindowScene.Sunset, WindowScene.Twilight,
    /* 20–23 */ WindowScene.Moon, WindowScene.Moon, WindowScene.Moon, WindowScene.Moon
];
var scenes = new HashSet<WindowScene>();
for (int hour = 0; hour < 24; hour++)
{
    var start = new TimeOnly(hour, 0);
    var lastTick = start.AddHours(1).Add(TimeSpan.FromTicks(-1));
    var expected = sceneByHour[hour];
    scenes.Add(ExerciseGuide.SceneAt(start));
    Is(Enumerable.Range(0, 60).All(minute => ExerciseGuide.SceneAt(start.AddMinutes(minute)) == expected) &&
        ExerciseGuide.SceneAt(lastTick) == expected, $"{expected} throughout local hour {hour:00}");
}
Is(scenes.SetEquals(Enum.GetValues<WindowScene>()), "all window illustrations occur in a single day");

var timer = new BreakSchedule(normal);
Is(!timer.NeedsFastTick, "ordinary work needs only a one-second tick");
timer.Tick(S(59));
Is(timer.NeedsFastTick, "imminent short break needs subsecond checks");
Is(timer.Phase == BreakPhase.Working && timer.NextShort == S(1), "short break does not begin early");
timer.Tick(S(1));
Is(timer.NeedsFastTick, "active short break retains subsecond checks");
Is(timer.Phase == BreakPhase.Short && timer.Remaining == S(8), "short break starts at the configured interval");
timer.Tick(S(8));
Is(!timer.NeedsFastTick, "return to low frequency after a short break");
Is(timer.Phase == BreakPhase.Working && timer.NextLong == S(52), "short break does not reset or stall the long countdown");
timer.Tick(S(22));
Is(timer.Phase == BreakPhase.Warning && timer.Remaining == S(30), "long warning uses the configured lead time");
Is(timer.Postpone() && timer.Phase == BreakPhase.Working && timer.NextLong == S(180), "postpone schedules a long break in three minutes");
timer.Tick(S(150));
Is(timer.Phase == BreakPhase.Warning && timer.Refuse(), "long break can be refused after postponement");
Is(timer.NextLong == S(120), "refusal resets the long interval");
timer.BeginLong();
Is(timer.Phase == BreakPhase.Long && timer.Skip(), "normal long break can be skipped");
Is(timer.NextShort == S(60) && timer.NextLong == S(120), "ending a long break resets both intervals");

Is((normal with { ShortPostponeMinutes = -1, LongPostponeMinutes = 99 }).Normalize()
    is { ShortPostponeMinutes: 1, LongPostponeMinutes: 5 } &&
    (normal with { ShortPostponeMinutes = 99, LongPostponeMinutes = 0 }).Normalize()
    is { ShortPostponeMinutes: 3, LongPostponeMinutes: 3 }, "snooze ranges are independent");
var replay = new BreakSchedule(normal with { LongMinutes = 10, ShortPostponeMinutes = 3 });
Is(!replay.CanPostpone && !replay.Postpone() && replay.BeginShort(), "no snooze while working");
replay.Tick(S(4));
Is(replay.Postpone() && !replay.Postpone() && replay.NextShort == S(180) && replay.NextLong == S(596) &&
    replay.UpcomingExercise == Exercise.Distance, "short snooze preserves the cue and long deadline, rejects a stale click");
replay.Reconfigure(replay.Preferences with { ShortExercise = Exercise.Circle, ShortPostponeMinutes = 1 });
Is(replay.NextShort == S(180) && replay.ExerciseForPreview(replay.Preferences) == Exercise.Distance &&
    replay.ExerciseForPreview(replay.Preferences with { PreviewExercise = Exercise.Stretch }) == Exercise.Stretch,
    "a pending exercise survives edits and an independent preview");
replay.Tick(S(179.5));
Is(replay.Phase == BreakPhase.Working && replay.NeedsFastTick, "short replay waits the full delay");
replay.Tick(S(.5));
Is(replay.CurrentExercise == Exercise.Distance && replay.Remaining == S(8) && replay.Postpone() &&
    replay.NextShort == S(60), "second short snooze uses the new duration");
replay.Tick(S(60));
Is(replay.Phase == BreakPhase.Short && replay.CurrentExercise == Exercise.Distance && !replay.CanPostpone &&
    !replay.Postpone() && replay.Remaining == S(8), "two snoozes per short exercise");
replay.Tick(S(8));
Is(replay.BeginShort() && replay.CurrentExercise == Exercise.Circle && replay.CanPostpone &&
    replay.Postpone() && replay.BeginShort() && replay.CurrentExercise == Exercise.Circle && replay.Skip(),
    "pinned exercise and manual replay share a new budget");
replay.Reconfigure(replay.Preferences with { ShortExercise = null });
Is(replay.UpcomingExercise == Exercise.Blink, "short replays do not advance the rotation");
replay.BeginShort();
replay.Postpone();
replay.Reconfigure(replay.Preferences with { CreditShortIdle = true });
replay.Tick(S(60), idleFor: S(60));
Is(replay.IsShortIdle && replay.UpcomingExercise == Exercise.Distance, "credited rest clears pending short replay");

var overlap = new BreakSchedule(normal);
overlap.Tick(S(60));
overlap.Postpone();
overlap.Tick(S(30));
Is(overlap.Phase == BreakPhase.Warning && overlap.Postpone() && overlap.NextShort == S(30),
    "long warning takes priority while short snooze keeps its own deadline");
overlap.Tick(S(30));
Is(overlap.Phase == BreakPhase.Short && overlap.CurrentExercise == Exercise.Distance && overlap.Postpone(),
    "warning snooze does not consume a short snooze");
overlap.BeginLong();
overlap.Tick(S(17.5));
Is(overlap.Postpone() && overlap.NextLong == S(180) && !overlap.Postpone(), "one active snooze after one warning snooze");
overlap.Tick(S(150));
Is(overlap.Phase == BreakPhase.Warning && overlap.CanRefuse && !overlap.CanPostpone && !overlap.Postpone(),
    "return warning still offers skip but no third snooze");
overlap.Tick(S(30));
Is(overlap.Phase == BreakPhase.Long && overlap.Remaining == S(42.5) && !overlap.Postpone(),
    "resume exact remaining long rest even with an overdue short exercise");
overlap.Tick(S(42.5));
Is(overlap.Phase == BreakPhase.Working && overlap.NextShort == S(60) && overlap.UpcomingExercise == Exercise.Blink &&
    overlap.NextLong == S(120), "completed long rest clears pending short replay");
overlap.BeginLong();
Is(overlap.CanPostpone, "completed cycle resets the active long snooze budget");

var cap = new BreakSchedule(normal with { ShortEnabled = false });
cap.Tick(S(90));
cap.Postpone();
cap.Tick(S(150));
cap.Postpone();
cap.Tick(S(150));
Is(cap.CanRefuse && !cap.Postpone(), "two consecutive warning snoozes exhaust the long budget");
cap.BeginLong();
Is(!cap.Postpone() && cap.Skip(), "starting now cannot bypass the warning cap");
cap.Tick(S(90));
Is(cap.CanPostpone && !cap.CanRefuse, "ending a break resets the warning budget");

var oneOff = new BreakSchedule(normal with
    { ShortEnabled = false, LongEnabled = false, WarningSeconds = 0, LongPostponeMinutes = 5 });
oneOff.BeginLong();
oneOff.Tick(S(10));
Is(oneOff.Postpone() && oneOff.NextLong == S(300), "a manual long break can be postponed with both schedules off");
oneOff.Reconfigure(oneOff.Preferences with { Language = "en", LongLengthMinutes = 8 });
oneOff.Tick(S(100), fullscreen: true);
Is(oneOff.NextLong == S(300), "fullscreen protection freezes an explicit one-off snooze");
oneOff.Tick(S(300));
Is(oneOff.Phase == BreakPhase.Long && oneOff.Remaining == S(50) && !oneOff.Postpone(),
    "one active snooze only, even without a warning");
oneOff.Tick(S(50));
Is(oneOff.Phase == BreakPhase.Working && oneOff.NextLong is null, "manual replay does not enable a disabled schedule");
var strictSnooze = new BreakSchedule(normal with { Strict = true });
Is(strictSnooze.BeginShort() && !strictSnooze.Postpone() && strictSnooze.EmergencyEnd(),
    "strict short break keeps only emergency exit");
strictSnooze.BeginLong();
Is(!strictSnooze.Postpone() && strictSnooze.EmergencyEnd(), "strict long break has no snooze");

var early = new BreakSchedule(normal);
early.Tick(S(60));
early.Tick(S(3));
Is(early.Skip() && early.Phase == BreakPhase.Working && early.Remaining == TimeSpan.Zero &&
   early.NextShort == S(60) && early.NextLong == S(57) && early.UpcomingExercise == Exercise.Blink,
   "ending a scheduled short break preserves the long deadline and the next exercise");
early.Tick(S(7));
Is(!early.Skip() && early.NextShort == S(53) && early.NextLong == S(50), "duplicate end cannot restart either timer");
Is(early.BeginShort() && early.Skip() && early.NextShort == S(60) && early.NextLong == S(50),
   "ending a manual short break starts a fresh short interval");
early.Tick(S(20));
Is(early.Phase == BreakPhase.Warning && !early.Skip() && !early.EmergencyEnd(), "end break cannot skip a warning");
early.Tick(S(30));
early.Tick(S(4));
Is(early.Skip() && early.Remaining == TimeSpan.Zero && early.NextShort == S(60) && early.NextLong == S(120),
   "ending a scheduled long break resets both intervals immediately");
early.Pause(S(120));
Is(!early.Skip() && !early.EmergencyEnd() && early.Remaining == S(120), "end break cannot cancel a manual pause");

var cadence = new BreakSchedule(normal with { ShortEnabled = false, PostponeMinutes = 1, WarningSeconds = 45 });
cadence.Tick(S(73));
Is(cadence.NeedsFastTick, "warning lead time counts even when short breaks are off");
cadence.Tick(S(2));
Is(cadence.NeedsFastTick && cadence.Postpone(), "warning stays responsive until postponed");
cadence.Tick(S(20));
Is(!cadence.NeedsFastTick, "postponed warning uses the actual reduced lead time");
cadence.Tick(S(8));
Is(cadence.NeedsFastTick, "postponed warning is imminent");
cadence.Tick(S(1), fullscreen: true);
Is(!cadence.NeedsFastTick, "hidden work countdown stays quiet in fullscreen protection");
cadence.Pause(S(10));
Is(!cadence.NeedsFastTick, "pause does not require a fast tick");
cadence.Tick(S(8));
Is(cadence.NeedsFastTick, "resume on time after a pause");

var collision = new BreakSchedule(normal with { LongMinutes = 1, WarningSeconds = 0 });
collision.Tick(S(60));
Is(collision.Phase == BreakPhase.Long, "long break wins when both intervals expire together");
collision.Tick(S(60));
Is(collision.Phase == BreakPhase.Working, "long break ends without intervention");

var strict = new BreakSchedule(normal with { Strict = true });
strict.Tick(S(90));
Is(!strict.Postpone() && !strict.Refuse(), "strict warning rejects ordinary postponement and refusal");
strict.BeginLong();
Is(!strict.Skip() && strict.EmergencyEnd() && strict.Phase == BreakPhase.Working, "strict break still has an emergency exit");

var idle = new BreakSchedule(normal);
idle.Tick(S(45));
idle.Tick(S(1), idle: true);
Is(idle.Phase == BreakPhase.AutoRest, "inactive user enters auto rest");
idle.Tick(S(20), idle: true);
idle.Tick(S(1));
Is(idle.Phase == BreakPhase.Working && idle.NextShort == S(60), "return after idle starts a new cycle");

var pause = new BreakSchedule(normal);
pause.Pause(S(15));
pause.Tick(S(14));
Is(pause.Phase == BreakPhase.Paused && pause.Remaining == S(1), "manual pause has a separate countdown");
pause.Tick(S(1));
Is(pause.Phase == BreakPhase.Working && pause.NextShort == S(60), "manual pause expiry starts a fresh cycle");

var full = new BreakSchedule(normal);
full.Tick(S(100), fullscreen: true);
Is(full.NextLong == S(120) && full.Phase == BreakPhase.Working, "protected fullscreen does not launch a break or consume work time");
full.Tick(S(90));
full.Tick(S(40), fullscreen: true);
Is(full.Phase == BreakPhase.Warning && full.Remaining == S(30), "fullscreen during a warning preserves remaining time");

var invalid = new BreakSchedule(normal with { LongMinutes = 0, ShortSeconds = 0 });
Is(invalid.NextLong > S(0), "invalid settings cannot create a zero-time cycle");
var off = new BreakSchedule(normal with { ShortEnabled = false, LongEnabled = false });
off.Tick(S(10000));
Is(off.Phase == BreakPhase.Working && off.NextLong is null && off.NextShort is null, "both reminder types can be disabled independently");

var extended = new BreakSchedule(normal with { ShortSeconds = 120, LongEnabled = false });
extended.Tick(S(60));
extended.Tick(S(120));
extended.Tick(S(.25));
Is(extended.Phase == BreakPhase.Working && extended.NextShort == S(59.75), "a long short rest cannot trigger another at the next tick");

pause.Pause(S(900));
pause.Tick(S(50));
pause.Reconfigure(normal with { Sound = true });
Is(pause.Phase == BreakPhase.Paused && pause.Remaining == S(850), "saving settings preserves the pending pause");

var mini = new BreakSchedule(normal with { FullscreenShort = true, Strict = true });
mini.Tick(S(60));
Is(!mini.Skip() && mini.Phase == BreakPhase.Short, "strict short break rejects a normal skip");
Is(mini.EmergencyEnd() && mini.Phase == BreakPhase.Working && mini.NextLong == S(60), "strict fullscreen short rest can end without resetting long deadline");
Is(!mini.EmergencyEnd(), "stale emergency cannot restart a working cycle");
pause.Interrupt(S(849));
Is(pause.Remaining == S(1) && pause.Phase == BreakPhase.Paused, "sleep counts against a manual pause exactly once");
pause.Interrupt(S(2));
Is(pause.Phase == BreakPhase.Working && pause.NextShort == S(60), "pause expired during sleep does not replay a missed break");
full.Tick(S(5), fullscreen: true);
Is(full.VisiblePhase(BreakPhase.Short) is null && full.IsProtected, "fullscreen suppresses even an existing warning");
full.Tick(S(1));
Is(full.VisiblePhase(null) == BreakPhase.Warning && full.Remaining == S(29), "warning reappears after fullscreen");
full.Interrupt(S(1));
Is(full.NextLong == S(120) && full.Phase == BreakPhase.Working, "unlock discards a pending warning");
var preview = new BreakSchedule(normal);
preview.Tick(S(59));
Is(preview.VisiblePhase(BreakPhase.Long) == BreakPhase.Long && preview.NextShort == S(1), "preview does not move scheduled deadlines");
preview.Tick(S(1));
Is(preview.VisiblePhase(BreakPhase.Long) == BreakPhase.Short && preview.VisiblePhase(null) == BreakPhase.Short, "real short break preempts preview and remains visible");
preview.Tick(S(3), fullscreen: true);
Is(preview.VisiblePhase(null) is null && preview.Remaining == S(8), "short timer freezes while protected");
preview.Tick(S(1), idle: true);
Is(preview.VisiblePhase(BreakPhase.Short) is null && preview.Phase == BreakPhase.AutoRest, "idle suppresses all overlays");
preview.Tick(S(1));
preview.Tick(S(90));
Is(preview.VisiblePhase(BreakPhase.Short) == BreakPhase.Warning && !preview.Refuse(), "warning takes priority and cannot be refused before postponement");
preview.Tick(S(30));
Is(preview.VisiblePhase(BreakPhase.Short) == BreakPhase.Long, "real long rest preempts preview");
preview.Tick(S(5), fullscreen: true);
Is(preview.VisiblePhase(null) is null && preview.Remaining == S(55), "an active long rest continues quietly behind fullscreen");
preview.Interrupt(S(120));
Is(preview.Phase == BreakPhase.Working && preview.NextLong == S(120), "resume discards stale long overlay");
var optOut = new BreakSchedule(normal with { TrackIdle = false, ProtectFullscreen = false });
optOut.Tick(S(60), idle: true, fullscreen: true);
Is(optOut.VisiblePhase(null) == BreakPhase.Short, "disabled protections do not swallow work time");
Is(BreakPreferences.WarningLimit(1) == 59 && BreakPreferences.WarningLimit(3) == 120, "warning must leave at least one second of work");

var edits = new BreakSchedule(normal);
edits.Tick(S(59));
edits.Reconfigure(normal with { Animate = false, Sound = true });
Is(edits.NextShort == S(1) && edits.NextLong == S(61), "cosmetic changes preserve both deadlines");
edits.Reconfigure(normal with { ShortMinutes = 3, LongMinutes = 1 });
Is(edits.NextShort == S(1) && edits.NextLong == S(60), "new intervals only cap the current countdown");
edits.Reconfigure(normal with { ShortEnabled = false });
edits.Tick(S(1));
edits.Reconfigure(normal);
Is(edits.NextShort == S(60) && edits.NextLong == S(59), "re-enabling one schedule leaves the other alone");

var grace = new BreakSchedule(normal with { ShortMinutes = 2 });
grace.Tick(S(119));
Is(grace.Postpone() && grace.NextShort == S(3), "postpone gives at least three seconds before the next short rest");
grace.Tick(S(2.99));
Is(grace.Phase == BreakPhase.Working, "short rest cannot start inside the grace period");
grace.Tick(S(.01));
Is(grace.Phase == BreakPhase.Short, "short rest starts at the end of the grace period");

var almostDue = new BreakSchedule(normal with { ShortEnabled = false });
almostDue.Tick(S(100));
almostDue.Reconfigure(almostDue.Preferences with { LongMinutes = 1 });
Is(almostDue.Phase == BreakPhase.Warning && almostDue.Remaining == S(20),
    "shortening a normal work interval never delays a warning already due");
almostDue.Postpone();
almostDue.Reconfigure(almostDue.Preferences with { LongMinutes = 2 });
almostDue.Reconfigure(almostDue.Preferences with { LongMinutes = 1 });
Is(almostDue.Phase == BreakPhase.Working && almostDue.NextLong == S(180),
    "shortening a work interval preserves an explicit snooze");

var retained = new BreakSchedule(normal);
retained.Tick(S(90));
retained.Postpone();
retained.Reconfigure(normal with { Animate = false });
Is(retained.NextLong == S(180), "cosmetic changes preserve an explicit three-minute postponement");
retained.Tick(S(150));
retained.Reconfigure(normal with { Sound = true });
Is(retained.CanRefuse && retained.Remaining == S(30), "a saved draft does not lose the right to refuse");
retained.Reconfigure(normal with { LongEnabled = false });
Is(retained.Phase == BreakPhase.Working && retained.NextLong is null && !retained.CanRefuse, "disabling long breaks dismisses a warning");

Is(new BreakPreferences().ShortSeconds == 20 && normal.ShortSeconds == 8, "default duration and existing custom timing");
Is(System.Text.Json.JsonSerializer.Deserialize<BreakPreferences>("{\"Animate\":false}")!.Motion == MotionMode.Off,
    "legacy motion opt-out");
foreach (var mode in Enum.GetValues<MotionMode>())
{
    var json = System.Text.Json.JsonSerializer.Serialize(normal with { Motion = mode, ScreenRgb = 0x112233, WarningRgb = 0xC0FFEE });
    var roundTrip = System.Text.Json.JsonSerializer.Deserialize<BreakPreferences>(json)!.Normalize();
    Is(roundTrip.Motion == mode && roundTrip.ScreenRgb == 0x112233 && roundTrip.WarningRgb == 0xC0FFEE, $"restore {mode} and colors");
}
Is((normal with { ScreenRgb = -1, WarningRgb = 0x1000000 }).Normalize() is { ScreenRgb: 0, WarningRgb: 0 }, "invalid colors fall back to black");
var rotation = new BreakSchedule(normal with { LongEnabled = false });
var seen = new HashSet<Exercise>();
for (int i = 0; i < 20; i++)
{
    var before = rotation.UpcomingExercise;
    Is((before == Exercise.Distance) == (i % 2 == 0), $"distance cue at alternating slot {i}");
    rotation.VisiblePhase(BreakPhase.Short);
    rotation.Tick(S(60));
    seen.Add(rotation.CurrentExercise);
    Is(rotation.CurrentExercise == before && rotation.UpcomingExercise != before, $"one real rest advances {before} exactly once");
    rotation.Tick(S(8));
}
Is(seen.Count == Enum.GetValues<Exercise>().Length && rotation.UpcomingExercise == Exercise.Distance, "all tips included before repeat");
foreach (var exercise in Enum.GetValues<Exercise>())
{
    var choice = new BreakSchedule(normal with { ShortExercise = exercise, PreviewExercise = Exercise.Glare });
    choice.Tick(S(60));
    Is(choice.Phase == BreakPhase.Short && choice.CurrentExercise == exercise && choice.UpcomingExercise == exercise &&
       choice.Skip() && choice.BeginShort() && choice.CurrentExercise == exercise && choice.NextLong == S(60),
       $"use {exercise} for both scheduled and manual breaks");
}
var switching = new BreakSchedule(normal);
switching.BeginShort();
switching.Tick(S(2));
switching.Reconfigure(normal with { ShortExercise = Exercise.Stretch, PreviewExercise = Exercise.Vertical });
Is(switching.CurrentExercise == Exercise.Distance && switching.Remaining == S(6) &&
   switching.UpcomingExercise == Exercise.Stretch && switching.NextLong == S(118),
   "a new selection leaves an active break unchanged");
switching.Skip();
Is(switching.ExerciseForPreview(switching.Preferences) == Exercise.Vertical &&
   switching.ExerciseForPreview(normal with { ShortExercise = Exercise.Posture }) == Exercise.Posture &&
   switching.ExerciseForPreview(normal) == Exercise.Blink && switching.UpcomingExercise == Exercise.Stretch,
   "preview uses the draft override, draft exercise or pending automatic cue without advancing it");
switching.BeginShort();
switching.Skip();
switching.Tick(S(12));
switching.Reconfigure(normal);
Is(switching.NextShort == S(48) && switching.NextLong == S(106) && switching.UpcomingExercise == Exercise.Blink &&
   switching.BeginShort() && switching.CurrentExercise == Exercise.Blink && switching.UpcomingExercise == Exercise.Distance,
   "return to the previous rotation slot without resetting timers");
rotation.Tick(S(60));
rotation.Tick(S(3));
rotation.Reconfigure(rotation.Preferences with { Sound = true });
Is(rotation.Phase == BreakPhase.Short && rotation.Remaining == S(5), "preserve an ongoing rest when changing the sound");
rotation.Reconfigure(rotation.Preferences with { ShortEnabled = false });
Is(rotation.Phase == BreakPhase.Working && rotation.NextShort is null, "disabling short reminders closes the active one");
off.Tick(S(600), idle: true, fullscreen: true);
Is(off.Phase == BreakPhase.Working && off.VisiblePhase(null) is null, "disabled reminders cannot enter auto rest");
var idleOff = new BreakSchedule(normal);
idleOff.Tick(S(1), idle: true);
idleOff.Reconfigure(normal with { LongEnabled = false, ShortEnabled = false });
Is(idleOff.Phase == BreakPhase.Working, "turning off both timers clears idle status");

var legacy = JsonSerializer.Deserialize<BreakPreferences>("""{"LongMinutes":42}""")!.Normalize();
foreach (var icon in Enum.GetValues<TrayIconKind>())
{
    var json = JsonSerializer.Serialize(normal with { TrayIcon = icon });
    Is(JsonSerializer.Deserialize<BreakPreferences>(json)!.Normalize().TrayIcon == icon,
        $"saved icon {icon} survives restart");
}
Is((TrayIconKind)0 == TrayIconKind.LotusTiger && (TrayIconKind)1 == TrayIconKind.MountainLotus &&
   (TrayIconKind)2 == TrayIconKind.SunsetTiger, "preserve all three legacy icon IDs");
Is(legacy.LongMinutes == 42 && !legacy.WorkHoursEnabled && !legacy.CreditShortIdle && legacy.PostponeMinutes == 3 &&
   legacy.TrayIcon == TrayIconKind.LotusTiger && legacy.WarningPosition == WarningPosition.Automatic &&
   legacy.WorkWeek.Length == 7 && legacy.WorkWeek.Count(day => day.Enabled) == 5,
   "old settings retain their intervals and opt out of new automatic rules");
var repaired = (normal with
{
    TrayIcon = (TrayIconKind)91, WarningPosition = (WarningPosition)(-1), WorkWeek = null!,
    ShortIdleSeconds = 700, PostponeMinutes = 0
}).Normalize();
Is(repaired.WorkWeek.SequenceEqual(normal.WorkWeek) && repaired.TrayIcon == TrayIconKind.LotusTiger &&
    repaired.WarningPosition == WarningPosition.Automatic && repaired.ShortIdleSeconds == 600 &&
    repaired.PostponeMinutes == 1, "invalid preferences fall back to safe values");
Is((normal with { WorkWeek = new WorkDay[7] }).Normalize().WorkWeek.SequenceEqual(normal.WorkWeek) &&
    (normal with { WorkWeek = [] }).Normalize().WorkWeek.SequenceEqual(normal.WorkWeek) &&
    (normal with { ShortIdleSeconds = 0, PostponeMinutes = 90 }).Normalize() is { ShortIdleSeconds: 5, PostponeMinutes: 60 },
    "null entries, truncated weeks and out-of-range durations are normalized");

var manual = new BreakSchedule(normal);
manual.Tick(S(25));
Is(manual.CanBeginShort && manual.BeginShort() && manual.Phase == BreakPhase.Short && manual.Remaining == S(8) &&
    manual.NextShort == S(60) && manual.NextLong == S(95), "a manual exercise restarts only the short interval");
Is(!manual.BeginShort() && manual.UpcomingExercise == Exercise.Blink && manual.CurrentExercise == Exercise.Distance,
    "a second command cannot start another exercise during a real break");
manual.Tick(S(8));
manual.Tick(S(1), fullscreen: true);
Is(!manual.BeginShort() && !off.BeginShort(), "manual exercises respect fullscreen and disabled reminders");
manual.Tick(S(57));
Is(manual.Phase == BreakPhase.Warning && !manual.BeginShort(), "an imminent long break outranks the manual command");
manual.Tick(S(30));
Is(manual.Phase == BreakPhase.Long && !manual.BeginShort(), "a manual exercise cannot replace a long break");
manual.Skip();
manual.Pause(S(15));
Is(!manual.BeginShort(), "a manual short command cannot bypass a pause");

var credited = new BreakSchedule(normal with { TrackIdle = false, CreditShortIdle = true, ShortIdleSeconds = 5 });
credited.Tick(S(59), idleFor: S(4.99));
Is(!credited.IsShortIdle && credited.NextShort == S(1), "short absences below the threshold do not count as a break");
credited.Tick(S(1), idleFor: S(5));
credited.Tick(S(12), idleFor: S(17));
Is(credited.IsShortIdle && credited.Phase == BreakPhase.Working && credited.NextShort == S(60) &&
   credited.NextLong == S(48) && credited.UpcomingExercise == Exercise.Distance,
   "short absence cancels a due reminder without consuming exercises or resetting the long interval");
credited.Tick(S(0), idleFor: S(0));
Is(!credited.IsShortIdle && credited.BeginShort(), "a short break can start immediately after returning");
credited.Tick(S(5), idleFor: S(5));
Is(!credited.IsShortIdle && credited.Phase == BreakPhase.Short && credited.Remaining == S(3),
    "following an exercise without input does not cut it short");
credited.Tick(S(3), idleFor: S(8));
credited.Tick(S(10), idleFor: S(18));
Is(credited.Phase == BreakPhase.Warning && credited.Remaining == S(30), "short credit never suppresses a long warning");
credited.Tick(S(30), idleFor: S(48));
Is(credited.Phase == BreakPhase.Long && !credited.IsShortIdle, "long breaks still occur during short-only absence");
var bothCredits = new BreakSchedule(normal with { CreditShortIdle = true });
bothCredits.Tick(S(60), idle: true, idleFor: S(480));
Is(bothCredits.Phase == BreakPhase.AutoRest && !bothCredits.IsShortIdle, "full idle rest overrides short credit");
var noCredit = new BreakSchedule(normal);
noCredit.Tick(S(60), idleFor: S(60));
Is(noCredit.Phase == BreakPhase.Short && !noCredit.IsShortIdle, "short credit requires explicit opt-in");

var delayed = new BreakSchedule(normal with { ShortMinutes = 10, WarningSeconds = 119, PostponeMinutes = 1 });
delayed.Tick(S(1));
Is(delayed.Remaining == S(119) && delayed.Postpone() && delayed.NextLong == S(179) &&
   delayed.Phase == BreakPhase.Working && delayed.NextShort == S(599),
   "one-minute snooze during a 119-second warning delays the deadline without moving the short break");
delayed.Reconfigure(delayed.Preferences with { PostponeMinutes = 7 });
delayed.Tick(S(148));
Is(delayed.Phase == BreakPhase.Working && delayed.NextLong == S(31), "the previous postponement retains a quiet period after edits");
delayed.Tick(S(1));
Is(delayed.CanRefuse && delayed.Remaining == S(30) && delayed.Postpone() && delayed.NextLong == S(420),
   "repeat warning retains refusal and uses the new delay on the next click");

var equalLead = new BreakSchedule(normal with { ShortEnabled = false, WarningSeconds = 60, PostponeMinutes = 1 });
equalLead.Tick(S(60));
Is(equalLead.Postpone() && equalLead.NextLong == S(120), "a snooze equal to the warning still delays the break");
equalLead.Tick(S(90));
Is(equalLead.CanRefuse && equalLead.Remaining == S(30) && equalLead.Postpone() && equalLead.NextLong == S(60),
   "a shorter repeat warning measures the snooze from the click");
equalLead.Tick(S(29));
Is(equalLead.Phase == BreakPhase.Working && equalLead.NextLong == S(31), "a repeat snooze keeps its quiet period");
equalLead.Tick(S(1));
Is(equalLead.CanRefuse && equalLead.Remaining == S(30), "the postponed warning returns at the reduced lead");
equalLead.Tick(S(30));
Is(equalLead.Phase == BreakPhase.Long, "a postponed break starts automatically when the warning expires");

var lateClick = new BreakSchedule(normal with { ShortEnabled = false, WarningSeconds = 119, PostponeMinutes = 1 });
lateClick.Tick(S(60.25));
Is(lateClick.Postpone() && lateClick.NextLong == S(119.75),
   "clicking just below one minute left uses the same deadline as clicking early in the long warning");

var weekdays = normal with { WorkHoursEnabled = true };
var hours = new BreakSchedule(weekdays);
var monday = new DateTime(2026, 12, 14, 9, 0, 0);
hours.Tick(S(120), localNow: monday.AddMinutes(-1));
hours.BeginLong();
Is(hours.OutsideWorkHours && hours.NextWorkStart == monday && !hours.BeginShort() && hours.Phase == BreakPhase.Working &&
    hours.VisiblePhase(BreakPhase.Short) == BreakPhase.Short, "outside working hours explicit samples are still available");
hours.Tick(S(60), localNow: monday);
Is(!hours.OutsideWorkHours && hours.NextShort == S(60) && hours.NextLong == S(120),
   "the first tick in a shift does not charge time spent outside");
hours.Tick(S(90), localNow: monday.AddHours(9).AddSeconds(-1));
Is(hours.Phase == BreakPhase.Warning, "the last second of a shift is active");
hours.Tick(S(1), localNow: monday.AddHours(9));
Is(hours.OutsideWorkHours && hours.VisiblePhase(null) == null && hours.NextWorkStart == monday.AddDays(1) &&
    hours.NextLong == S(120), "shift end dismisses stale warnings and points to tomorrow");
hours.Tick(S(1), localNow: monday.AddDays(4).AddHours(9));
Is(hours.NextWorkStart == monday.AddDays(7), "Friday evening skips the weekend");
hours.Pause(S(90));
hours.Tick(S(30), localNow: monday.AddDays(7).AddSeconds(-30));
hours.Tick(S(30), localNow: monday.AddDays(7));
Is(hours.Phase == BreakPhase.Paused && !hours.OutsideWorkHours && hours.Remaining == S(30),
    "timed pauses continue across shift boundaries");
hours.Tick(S(30), localNow: monday.AddDays(7).AddSeconds(30));
hours.BeginLong();
hours.Tick(S(1), localNow: monday.AddDays(7).AddHours(9));
Is(hours.OutsideWorkHours && hours.Phase == BreakPhase.Working, "shift end closes an existing long rest");
hours.Reconfigure(normal);
Is(!hours.OutsideWorkHours && hours.BeginShort(), "disabling the work schedule re-enables manual commands");

var shifts = weekdays.WorkWeek.Select(day => day with { Enabled = false }).ToArray();
shifts[6] = new WorkDay(true, new TimeOnly(22, 30), new TimeOnly(6, 15));
var nights = weekdays with { WorkWeek = shifts, WarningPosition = WarningPosition.Center, TrayIcon = TrayIconKind.SunsetTiger };
var restored = JsonSerializer.Deserialize<BreakPreferences>(JsonSerializer.Serialize(nights))!.Normalize();
Is(restored.WorkWeek.SequenceEqual(shifts) && restored == restored.Normalize() && (restored with { WorkWeek = shifts }) == nights,
   "night shifts and appearance survive JSON round-trip and repeated normalization");
var night = new BreakSchedule(restored);
var sunday = monday.AddDays(-1).Date.AddHours(22.5);
night.Tick(S(0), localNow: sunday.AddSeconds(-1));
Is(night.NextWorkStart == sunday, "an upcoming night shift starts on its assigned day");
night.Tick(S(1), localNow: sunday);
night.Tick(S(5), localNow: monday.Date.AddHours(6));
Is(!night.OutsideWorkHours && night.NextLong == S(115), "Sunday night extends into a disabled Monday");
night.Tick(S(1), localNow: monday.Date.AddHours(6.25));
Is(night.NextWorkStart == sunday.AddDays(7), "overnight end is exclusive and handles week wraparound");

foreach (double length in new[] { 5, 8, 20, 120, 300, 1800 })
{
    int loops = TigerPose.Cycles(length);
    double period = (length - 2 * TigerPose.Edge) / loops;
    bool continuous = true;
    foreach (var exercise in Enum.GetValues<Exercise>())
    {
        for (int i = 0; i <= loops; ++i)
        {
        double join = TigerPose.Edge + i * period;
        var (breath, nod, tail, ear) = TigerPose.Body(join, length);
        continuous &= Math.Abs(breath) + Math.Abs(nod) + Math.Abs(tail) + Math.Abs(ear) < .00001;
            foreach (double offset in new[] { -.0001, 0, .0001 })
            {
                var pose = TigerPose.At(exercise, join + offset, length);
                continuous &= Math.Abs(pose.X) + Math.Abs(pose.Y) + pose.Lid + pose.Glow < 0.00001;
            }
        }
        continuous &= TigerPose.At(exercise, 0, length) == TigerPose.At(exercise, length, length);
    }
    Is(continuous, $"neutral intro, loop and outro joins over {length} seconds");
}
Is(TigerPose.At(Exercise.Horizontal, 1.6, 5).X < 0 && TigerPose.At(Exercise.Horizontal, 3.2, 5).X > 0,
    "directional exercise looks both ways");
Is(TigerPose.Body(0, 5) == default && TigerPose.Body(5, 5) == default && TigerPose.Body(1, 2) == default,
    "body rests at both edges and for short durations");
Is(TigerPose.Body(2.4, 5).Breath > .95 && TigerPose.Body(2.4, 5).Nod > .90 &&
   TigerPose.Body(1.7, 5).Tail * TigerPose.Body(3.3, 5).Tail < 0 && TigerPose.Body(3.14, 5).Ear > .9,
   "shoulders rise, head follows, tail reverses and ear flicks");
Is(TigerPose.At(Exercise.Blink, .35, 5).Glow > .99 && TigerPose.At(Exercise.Blink, 4.65, 5).Lid > .99,
    "intro glint and closing blink");
