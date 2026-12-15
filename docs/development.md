# Building and testing TigerEye

[Home](../README.md) · [Русский](development.ru.md) · [User guide](usage.md)

[Build](#requirements-and-build) · [Launch options](#launch-options) · [Self-checks](#check-the-published-executable) · [Screenshots](#documentation-screenshots) · [Performance](#memory-and-cpu-usage) · [Manual tests](#interactive-testing) · [Source files](#project-map)

## Requirements and build

Build on Windows with the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0). TigerEye uses WPF for its windows and Windows Forms for the tray icon and context menu. The self-contained Windows x64 package includes .NET and the desktop runtime.

Open PowerShell at the repository root. Use an empty output directory for each build. Set `$out` to an absolute path if you want to place the artifacts elsewhere. Stop if any step fails.

```powershell
$ErrorActionPreference = 'Stop'
$out = Join-Path $PWD 'artifacts'
dotnet --version
if ($LASTEXITCODE -ne 0) { throw 'SDK check failed' }
dotnet build .\TigerEyeSolution.slnx -c Release --artifacts-path $out -warnaserror
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
dotnet "$out\bin\TigerEye.Checks\release\TigerEye.Checks.dll"
if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
dotnet publish .\TigerEye\TigerEye.csproj -c Release -r win-x64 --self-contained true --artifacts-path $out -p:DebugType=None -o "$out\publish"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
Copy-Item .\LICENSE "$out\publish\TigerEye-LICENSE.txt"
if (Test-Path "$out\publish\preferences.json") { throw 'Publish to a fresh folder before packaging' }
$zip = "$out\TigerEye-local-win-x64.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory("$out\publish", $zip)
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash
"$sha  TigerEye-local-win-x64.zip" | Set-Content "$zip.sha256" -Encoding ascii
```

The first command that runs `dotnet` should report SDK version 11. [TigerEye.Checks](../TigerEye.Checks/Program.cs) tests scheduling, animation and settings storage. It prints `PASS` or `FAIL` for each check and exits with code 1 if any check fails.

Run `$out\publish\TigerEye.exe`. Keep the entire `publish` folder together when moving the app. The ZIP contains the contents of that folder, including the license. The adjacent `.sha256` file contains the checksum of your local ZIP. To run from Visual Studio, open [TigerEyeSolution.slnx](../TigerEyeSolution.slnx) and select **TigerEye** as the startup project.

## Settings file format

Package a clean publish directory before the first regular launch. The app creates `preferences.json` under `AppContext.BaseDirectory` regardless of the working directory. See [portable settings](usage.md#portable-settings).

The root JSON field `SchemaVersion` holds the settings format number (`3`), independent of the application version. `ShortExercise` and `PreviewExercise` accept a numeric exercise ID or `null`. A null `ShortExercise` enables rotation. A null `PreviewExercise` follows the short break selection.

The three snooze values are in minutes. `PostponeMinutes` controls warnings (1–60, default 3), `ShortPostponeMinutes` controls short exercises (1–3, default 1) and `LongPostponeMinutes` controls active long breaks (3–5, default 3). The scheduler keeps the replay exercise, remaining long rest and snooze counts in memory. Each short exercise has two snoozes. A long break shares two between its warning and active window, with at most one after it starts.

On save, TigerEye writes the complete document to a temporary file in the same directory and renames it into place. It leaves a valid file in the current format untouched at startup. Unsupported or unreadable local files block saving.

When changing the JSON format, increment `PreferenceStore.CurrentSchema`, handle renamed or retyped fields before deserializing into `BreakPreferences` and test that a second launch leaves the saved file untouched.

## Launch options

| Arguments | Behavior |
| --- | --- |
| None | The first launch creates a tray icon. Launch again to open settings or return to an active long break. |
| `--settings` | Open settings on the first launch. |
| `--minimized` | Start in the tray without asking a running instance to open settings. Takes precedence over `--settings`. |
| `--test-session` | Run a separate test instance with in-memory settings. Can be combined with `--settings`. |
| `--verify-ui <report>` | Run the UI self-check with hidden windows, write a report and exit. |

## Check the published executable

The self-check needs a Windows desktop session. Run this block after publishing in the same PowerShell session so `$out` still points to your build. The quotes around the report path allow spaces in directory names.

```powershell
$exe = Join-Path $out 'publish\TigerEye.exe'
$report = Join-Path $out 'verify-ui.txt'
$arguments = '--verify-ui "{0}"' -f $report
$check = Start-Process -FilePath $exe -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
Get-Content -LiteralPath $report
if ($check.ExitCode -ne 0) { throw "TigerEye exited with code $($check.ExitCode)" }
```

Use a fresh report path for each run. Exit code 0 and a `PASS` line indicate success. Code 1 means a check failed. Code 2 means the arguments to `--verify-ui` were invalid.

The self-check covers the following areas.

- **Resources.** Load the XAML, eight icons in nine sizes each, both tiger portraits, illustrations for nine exercises, eleven window scenes and the clock badge.
- **Settings.** Open settings on demand, discard and save a reset, and check all three tabs in eight languages. Check work hours, warning placement, window sizes, independent RGB choices, contrast and background opacity.
- **Breaks and motion.** Compare illustrations, crops and animation frames across compact and full-screen short breaks. Check all nine exercises and eleven window scenes. Make sure the body stays still in **Eyes only** mode.
- **Commands.** Exercise the button and menu handlers, including a manual short break, changing the snooze duration and strict mode. Check the timer text as the app changes state.

The self-check exercises the requests to open settings and quit without creating a system tray icon or starting a regular instance. It uses a temporary settings file to test loading, immediate language changes, a locked file and a successful retry. It leaves user settings and Windows startup unchanged.

You can add **one** option after the report path. Replace the `$arguments` assignment in the example above with the corresponding expression.

| Value of `$arguments` | Result |
| --- | --- |
| `'--verify-ui "{0}" --offscreen' -f $report` | Show two five-second previews and two exercises outside the desktop without activation. The first exercise ends after eight seconds. Check the WPF hit target for **Postpone** on the second, replay it from the tray and test **End break**. Both actions must preserve the long break deadline. |
| `'--verify-ui "{0}" --render-samples "{1}"' -f $report, "$out\samples"` | Export PNGs of windows and menus plus three five-second GIFs. The `samples` directory must not already exist. |
| `'--verify-ui "{0}" --render-art "{1}"' -f $report, "$out\tiger.png"` | Export a PNG portrait of the tiger. |

The compact cards for both guides come from `short-{language}.png`, `stretch-{language}.png` and `window-summer-guest-{language}.png` in the sample directory. Use `en` or `ru` for the language. `emergency-{language}.png` shows the strict-mode button. Use `schedule-{language}.png` for the three snooze fields. These images are rendered at twice the logical size.

Inspect `Window-*.png` to check the scene selection. Each of the eleven scenes has a compact card and a full-screen version with a `-Full` suffix. Check that `window-summer-guest.png` shows “A winged visitor” from 12:00 to 12:59 on any date.

`Advice-*.png` shows the still illustrations for each exercise. The full-screen versions also use the `-Full` suffix. To check the transition to animation, choose **Gentle blinking** in the app and compare the preview in **Off** and **Eyes only** modes.

Open `Body.gif` to inspect full-body motion. Compare `Rest.png` and `Breath.png` at the same zoom level. The shoulders should rise while the paws stay planted. `Horizontal.gif` and `Blink.gif` show close-ups. The GIFs are for review. WPF animates the tiger at runtime.

## Documentation screenshots

The [English README](../README.md) and [English user guide](usage.md) use [images/en](images/en). The [Russian README](../README.ru.md) and [Russian user guide](usage.ru.md) use [images](images). Both sets use the same PNG filenames. Switch the app to the target language before capturing each set. Check the buttons, headings, menu items and timer labels.

The screenshots come from TigerEye's WPF windows and Windows Forms menus. For the **Breaks** tab, `--render-samples` exports `settings`, `exercises`, `validation` and `defaults` with an `-en.png` or `-ru.png` suffix. Use these files for the guides. The separate layout tests use shorter intervals.

| File | State to capture |
| --- | --- |
| `settings.png`, `tray.png` | Default 10- and 50-minute intervals, animation enabled |
| `exercises.png` | **Time to stretch** for short breaks and **Gentle blinking** for previews |
| `validation.png` | Set the long break interval to 1 minute and the warning to 60 seconds. Select **Save**. The allowed range should be 0–59 seconds. |
| `defaults.png` | Select **Defaults** and capture the message before saving. |
| `pause-menu.png` | **Pause reminders** submenu with all three durations |
| `stretch.png` | Compact **Time to stretch** card with 20 seconds remaining |
| `schedule.png` | Weekdays from 09:00 to 18:00 with brief inactivity enabled |
| `colors.png` | Full-screen background `#123854` and warning background `#FFD8A3` |
| `short.png`, `window-summer-guest.png` | **Look into the distance** at 20 seconds, first on the cliff and then by the window at noon |
| `preview.png` | Five-second **Side to side** preview with animation off |
| `reminder.png` | First warning at 30 seconds in normal mode |
| `postponed.png` | Follow-up warning after postponing, with **Skip this cycle** available |
| `long.png` | Five-minute long break in strict mode with **Emergency exit (Esc)** |

## Memory and CPU usage

When started in the tray, TigerEye creates the settings window on first request and then reuses it. To compare builds, run each with `--test-session --minimized`. Allow the app to warm up, then record its working set, private bytes and CPU time consumed over the same interval before opening settings. Repeat after opening and hiding the window. Keep these two sets of measurements separate. The `--verify-ui` path loads all illustrations and is unsuitable for measuring idle use.

The scheduler normally checks once a second. It checks every 250 ms during previews, warnings and breaks, and in the last two seconds before a scheduled transition. The countdowns use actual elapsed time. Animation has its own frame rate.

`TigerRig` alternates between two vertex buffers for body motion. After warmup, `--verify-ui` checks that computing 32 poses allocates at most 1 MiB of managed memory on the UI thread. Rendering the same pose again after swapping buffers must produce identical pixels.

## Interactive testing

Run `TigerEye.exe --test-session` from the publish directory. The test instance has its own icon and a window marked **TEST**. It keeps settings in memory and disables changes to Windows startup. Full-screen tests use a single 640 × 540 window without forcing it above other apps.

The test instance starts in Russian. To use the English labels below, choose **English** in the language selector after opening settings. The choice lasts until you quit the test instance.

1. Verify that settings start hidden. Right-click the **TEST** tray icon and choose **Open TigerEye** (the first menu command). Close settings with the title bar close button and reopen them by left-clicking the tray icon.
2. Clear **Show full screen** and select **Preview · 5 sec**. Check that the card appears on the same monitor as settings, counts down and closes automatically. Repeat and use **Close preview**. Neither preview should change the exercise queue or break deadlines.
   Start a short break from the tray. Select **End break** on the card. Check that the long break deadline stays the same. Repeat in full screen, then end a long break and check that both intervals restart. In strict mode, check **Emergency exit** on the compact card as well.
3. Try **Preview long break · 5 sec** and exit with <kbd>Esc</kbd>. Try each of the three **Pause reminders** durations and select **Resume** after each. **Take a long break now** should be unavailable while paused.
4. To trigger a warning quickly, set the long break interval to 2 minutes and the warning to 119 seconds. Turn off strict mode and save. Select **Postpone 3 min**. About a minute later, check **Skip this cycle** on the next warning.
5. Enable strict mode, save and start a long break from the menu. Test the emergency exit button. Start another long break and test <kbd>Esc</kbd>.
6. Select **Defaults** and **Save** to restore normal mode, compact short breaks and the usual intervals. This prevents the test warning from interrupting the next checks. On **Hours and appearance**, try all eight tray icons, selecting **Save** each time. Compare the title bar icon with the tray icon. Check both timers in the menu and choose **Take a short break now**. The long timer should continue counting down.
7. Set work hours that exclude the current time. Check the next shift start in the menu. Both manual break commands should be unavailable, and previews should still work. Restore work hours, change **Warning position** and **Before start**, then repeat step 4 with the new snooze duration.
8. Change a color and an interval and save. Select **Defaults** on the **Colors** tab, press <kbd>Esc</kbd> and reopen settings. Your saved color and interval should remain. Repeat the reset and save it. Verify black backgrounds in both palettes, a 10-minute short break interval, work hours turned off and the selected language preserved.
9. Restore the default schedule. Postpone a compact short break, switch to full screen and save. Check that the same exercise returns after a minute without moving the long deadline. Postpone it again, then start it from the tray. Only **End break (Esc)** should remain. Check that the next new break offers snooze again.
10. Start a long break. After a few seconds, postpone it and verify that the next warning shows the remaining rest time. Resume it and check the countdown and absence of a second snooze. Repeat with warnings disabled. Check that previews and strict breaks never offer postponement.
11. Choose **Quit** from the test icon's menu. Confirm that the test instance exits.

**Expected result for step 4.** The follow-up warning in normal mode includes a third button. This screenshot shows the final 30 seconds of the countdown.

<img src="images/en/postponed.png" width="490" alt="The next warning after postponing offers Start now, Postpone 3 min and Skip this cycle">

For troubleshooting, redirect the test instance's standard output to a file. It logs icon, menu and button events without recording field contents. For example, `icon: Gaze` identifies the selected icon, and `shown: Short preview=False full=False` confirms a real compact exercise. The sequence `tray: Right`, `menu: opened`, `menu: Open` confirms a right-click followed by **Open TigerEye**. The **…** button opens the same menu from settings. Test the system tray entry point separately.

Reserve an uninterrupted Windows session for testing full-screen coverage on physical displays, mixed DPI scaling, waking from sleep and interaction with games. The 640 × 540 test window cannot verify those scenarios.

## Project map

| Files | Responsibility |
| --- | --- |
| [BreakSchedule.cs](../TigerEye/BreakSchedule.cs) | Local shifts, intervals, priorities, postponement, skipping a cycle, two idle thresholds and manual pauses |
| [App.xaml.cs](../TigerEye/App.xaml.cs) | Startup, single-instance behavior, Windows events, preferences, tray icon and window coordination |
| [PreferenceStore.cs](../TigerEye/PreferenceStore.cs) | Portable settings, profile import, format validation and file replacement |
| [MainWindow.xaml](../TigerEye/MainWindow.xaml) and [MainWindow.xaml.cs](../TigerEye/MainWindow.xaml.cs) | Title bar, settings fields, input validation and previews |
| [BreakWindow.cs](../TigerEye/BreakWindow.cs) and [App.xaml](../TigerEye/App.xaml) | Cards, full-screen windows, placement across monitors and colors |
| [TrayMenu.cs](../TigerEye/TrayMenu.cs) | Windows Forms menu rendering |
| [Strings.cs](../TigerEye/Strings.cs) | Eight languages, system language selection and checks for format placeholders |
| [MoonTiger.xaml.cs](../TigerEye/Assets/MoonTiger.xaml.cs), [TigerPose.cs](../TigerEye/Assets/TigerPose.cs) and [TigerRig.cs](../TigerEye/Assets/TigerRig.cs) | Breathing and movement of the head, eyes, ear, tail and pendant |
| [App.Verification.cs](../TigerEye/App.Verification.cs) and [App.ButtonChecks.cs](../TigerEye/App.ButtonChecks.cs) | WPF self-checks, commands, graphics and sample export |

The [application project](../TigerEye/TigerEye.csproj) embeds `TigerEye.ico`, `MountainLotus.ico`, `SunsetTiger.ico`, `ZenTiger.ico`, `Tea.ico`, `Dawn.ico`, `Dream.ico`, `Gaze.ico`, `BreakClock.png`, `Tiger09.png` and `Tiger07.png`. The executable uses `TigerEye.ico`. The tray and title bar use the saved selection. JSON stores the numeric values of `TrayIconKind`. Keep existing numbers stable and name each new ICO after its enum member.

The tiger with a clock marks a long break warning. The primary portrait supports eye motion, and the second is the fallback. The opening and closing phases of the animation last 0.7 seconds each. A whole number of cycles fits between them, with a neutral pose at each boundary.

The [exercise artwork](../TigerEye/Assets/Advice) includes six transparent PNGs and the `EyeCues.png` sheet. For four eye close-ups, `MoonTiger.Advice` selects regions of that sheet without the divider lines. Check the `SourceRect` coordinates when replacing it. Short breaks with eye movement use animation when both the app and Windows allow it.

The window scenes use [ten landscapes](../TigerEye/Assets/Window) and [OpenWindow.png](../TigerEye/Assets/Advice/OpenWindow.png). `ExerciseGuide.SceneAt` uses only the local hour when the card opens. The [daily schedule](usage.md#the-tiger-at-the-window) applies year-round. For example, hours 10 and 15 select `Rain` (sunshower), hour 12 selects `SummerGuest` (a bird on a flowering branch), 13 selects `OpenWindow` and 17 selects `Round` (golden leaves). All monitors share a single copy. Compact mode decodes the JPEGs at 512 pixels wide and `OpenWindow.png` at 510 pixels wide.
