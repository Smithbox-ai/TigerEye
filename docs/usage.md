# TigerEye user guide

[Home](../README.md) · [Русский](usage.ru.md) · [Build and test guide](development.md)

[Schedule](#set-up-your-schedule) · [Defaults](#restore-defaults) · [Work hours](#hours-and-appearance) · [Short breaks](#short-breaks-and-previews) · [Long breaks](#long-breaks) · [Pause reminders](#tray-menu-and-pauses) · [Keyboard](#keyboard) · [FAQ](#frequently-asked-questions)

## Set up your schedule

Left-click the TigerEye icon near the Windows clock to open settings. On the **Breaks** tab, choose which breaks to enable and how often you want them. TigerEye saves your language immediately. Select **Save** to apply everything else across all tabs.

If a value is out of range, TigerEye opens the relevant tab, selects the field and shows the allowed range. Your previous schedule stays in effect until you correct the value and save.

<img src="images/en/settings.png" width="760" alt="Breaks tab with the default 10- and 50-minute intervals and the Defaults button">

The screenshot shows the default schedule. You can adjust the settings within these ranges.

| Setting | Default | Allowed range |
| --- | --- | --- |
| Short break interval | 10 min | 1–120 min |
| Short break duration | 20 sec | 5–120 sec |
| Long break interval | 50 min | 1–240 min |
| Long break duration | 5 min | 1–30 min |
| Advance warning | 30 sec | 0–120 sec, less than the long break interval |
| Snooze a short break | 1 min | 1–3 min |
| Snooze before a long break | 3 min | 1–60 min |
| Snooze a long break in progress | 3 min | 3–5 min |
| Count brief inactivity as a short break | Off, 60 sec threshold | 5–600 sec |
| Idle time threshold | 8 min | 1–60 min |

Set **Warning** to zero to turn off advance warnings. If you schedule a long break every minute, you can set the warning up to 59 seconds in advance. With a two-minute interval, the maximum is 119 seconds.

<details>
<summary>Why can't I save a 60-second warning?</summary>

With a one-minute interval, a 60-second warning would appear as soon as the work interval starts. Enter a value from 0 to 59 seconds or increase the interval, then select **Save** again.

<img src="images/en/validation.png" width="760" alt="A 60-second warning is invalid for a one-minute interval. The form shows the allowed range of 0 to 59 seconds.">

</details>

The next short interval begins when the exercise ends. The long break timer keeps counting down during short breaks. If both breaks are due at the same time, the long break takes priority.

**Changing an interval.** If a break is due in six minutes and you shorten the interval to four minutes, it will be due in four minutes. Increasing the interval leaves the next break where it was. Changing the language, animation or sound preserves both deadlines and any manual pause.

### Restore defaults

Select **Defaults** at the bottom of any tab to load the standard settings across all tabs, including work hours, the tray icon, colors and animation. TigerEye keeps your language and current **Start with Windows** setting.

Select **Save** to apply the reset. To keep your previous settings, press <kbd>Esc</kbd> before saving. This also discards any other unsaved edits.

<details>
<summary>What you'll see before saving a reset</summary>

<img src="images/en/defaults.png" width="760" alt="Defaults loaded, with instructions to save or cancel and Start with Windows still selected">

In this example, **Start with Windows** was already selected before the reset. Restoring defaults does not turn it on.

</details>

## Hours and appearance

<img src="images/en/schedule.png" width="760" alt="Weekday schedule with brief inactivity enabled and eight tray icons">

**Work hours.** By default, TigerEye can remind you at any time. Select **Only during work hours** to limit reminders to your shifts. The initial schedule covers Monday through Friday from 09:00 to 18:00. Select at least one day and enter local start and end times in 24-hour `HH:mm` format. The two times must differ.

For an overnight shift, enter an end time earlier than the start. A Friday shift from 22:00 to 06:00 runs into Saturday even if Saturday is unchecked. When a shift ends, warnings and breaks close. The menu shows the next start time, and previews remain available. Both timers start fresh at the next shift. A manual pause stays in effect until it expires.

**Brief inactivity.** Select **Count brief inactivity as a short break** to reset just the short timer when you step away. With a 60-second threshold, a minute away is enough. When you return, you have a full interval before the next exercise. The long timer keeps running, and the exercise queue stays in place.

If **Count idle time as a break** is enabled on the **Breaks** tab, a longer absence can still reset both timers. Set the brief inactivity threshold below the main idle threshold to use both features.

**Warnings.** Choose **Free corner**, **Top center** or **Screen center** under **Warning position**. This affects only the advance warning for a long break. Under **Snooze, min**, set **Short break**, **Before start** (the long break warning) and **Long break** (already in progress), then select **Save**.

**Tray icon.** Choose an icon and select **Save**. The top row contains Tiger, Peaks, Sunset and Zen. The bottom row contains Tea, Dawn, Dream and Gaze. To use the keyboard, press <kbd>Tab</kbd> to reach the gallery and move with the arrow keys. The selection changes the tray and title bar icons. The executable keeps the round tiger and lotus icon.

## Short breaks and previews

A compact card appears on the monitor with your pointer, in a free corner when possible. It leaves focus in your current app and closes automatically. Select **Show full screen** to see the exercise on every monitor.

Select **End break** to return to work early. The next short interval starts immediately. The long break keeps its original deadline. In **Strict mode**, use **Emergency exit**. The same controls are available for breaks started from the tray.

<img src="images/en/short.png" width="490" alt="Look into the distance, a 20-second short break with the tiger on a cliff">

### Snooze a break

In normal mode, select **Postpone** on the break window. The button shows the delay you chose. The countdown in settings and the tray menu tells you when the break will return.

- **Short break.** Snooze the same exercise up to twice. It restarts at its full duration in compact or full-screen view. The long break keeps its deadline and takes priority if it falls due first.
- **Long break.** You have two snoozes in total, including the warning. Once the break starts you can use at most one of them, even if you skipped the warning or disabled it. If you took 2 minutes of a 5-minute break, you will have 3 minutes left when you return.
- **Come back sooner.** Start the same type of break from the tray. This uses the pending exercise or remaining rest time and keeps the same limit.

The button disappears when you reach the limit. Previews and strict mode never offer **Postpone**. A completed long rest or a fresh work cycle clears pending breaks. Quitting TigerEye keeps your settings but clears running timers.

### Choose an exercise

On the **Breaks** tab, use the two lists under **Short breaks**.

| List | Default | When you choose one exercise |
| --- | --- | --- |
| **Short break exercise** | **Rotate exercises** | It repeats on every short break, including **Take a short break now** from the tray |
| **Exercise to preview** | **Match short break** | It appears in the five-second preview without changing your scheduled exercise |

For example, set **Short break exercise** to **Time to stretch** and **Exercise to preview** to **Gentle blinking**. Select **Preview · 5 sec** to try blinking. Select **Save** to remember both choices. Your next short break will prompt you to stretch.

<img src="images/en/exercises.png" width="760" alt="Time to stretch selected for short breaks and Gentle blinking selected for previews">

**Match short break** shows a postponed exercise first. Otherwise it previews your current selection even before you save. With **Rotate exercises**, it shows the next tip without advancing the queue. If you switch back to rotation during the same session, TigerEye resumes where you left off. A new selection applies after any pending replay and leaves the timers running.

### How tips rotate

With **Rotate exercises**, TigerEye suggests looking into the distance on the first short break and every second one thereafter. If **Suggest looking out the window** is enabled, the tiger suggests a distant tree or building. If you have no window nearby, choose the farthest object you can see.

The [National Eye Institute](https://www.nei.nih.gov/eye-health-information/healthy-vision/how-eyes-work/keep-your-eyes-healthy) suggests the 20-20-20 rule. Every 20 minutes, spend about 20 seconds looking at an object roughly 20 feet (6 m) away. By default, TigerEye schedules a 20-second short break every 10 minutes. Long breaks, idle time, manual commands and your settings all affect the exact timing.

Between distance reminders, the tips follow this sequence.

1. Gentle blinking
2. Time to stretch
3. Side to side
4. Reduce glare
5. Gentle blinking
6. Up and down
7. Sit comfortably
8. Rest your eyes
9. Gentle blinking
10. In a circle

The sequence then repeats. Starting a new short break from the tray advances the queue. Replaying a postponed exercise leaves the queue in place. A preview leaves it unchanged.

<img src="images/en/stretch.png" width="490" alt="Time to stretch, a 20-second reminder with the tiger stretching its front paws">

The [American Optometric Association](https://www.aoa.org/healthy-eyes/eye-and-vision-conditions/computer-vision-syndrome) recommends blinking regularly, reducing glare and sitting comfortably at your workstation. TigerEye includes optional eye movements for variety. They are not intended to treat eye conditions or correct vision. Skip any exercise that feels uncomfortable.

### The tiger at the window

On the **Breaks** tab, select **Suggest looking out the window**. Choose **Look into the distance** under **Exercise to preview** and select **Preview · 5 sec**. To see these scenes on every short break, also choose **Look into the distance** under **Short break exercise** and select **Save**. Clear the checkbox to see the tiger looking into the distance from a cliff.

<img src="images/en/window-summer-guest.png" width="490" alt="The tiger watching a small bird on a flowering branch at noon">

TigerEye picks one of 11 scenes when the break or preview starts. It uses the local Windows clock and the same schedule every day of the year.

| Local time | View from the window |
| --- | --- |
| 20:00–04:59 | Moonlight |
| 05:00–05:59 and 19:00–19:59 | Twilight |
| 06:00–06:59 | Dawn |
| 07:00–08:59 | Morning light |
| 09:00–09:59 and 14:00–14:59 | Clear skies |
| 10:00–10:59 and 15:00–15:59 | Sunshower |
| 11:00–11:59 and 16:00–16:59 | Rainbow |
| 12:00–12:59 | A winged visitor |
| 13:00–13:59 | Open shutters |
| 17:00–17:59 | Golden leaves |
| 18:00–18:59 | Sunset |

TigerEye does not request your location or a weather forecast. The scene stays the same on every monitor until the break ends, even if the hour changes.

### Preview a break

The tiger may stretch, sit upright or shield its eyes from glare. With animation off, a butterfly, a falling leaf and a firefly’s golden trail illustrate the gaze exercises. A close-up shows blinking, and a sleeping tiger illustrates **Rest your eyes**.

<img src="images/en/preview.png" width="490" alt="Five-second Side to side preview with animation off and a Close preview button">

Clear **Show full screen** and select **Preview · 5 sec** to see a card centered over settings. **Exercise to preview** changes only the example. To try a long break, select **Preview long break · 5 sec**.

- Both previews run for five seconds. Select **Close preview** or press <kbd>Esc</kbd> to end one early.
- You can preview unsaved changes without affecting your schedule or the exercise queue.
- Previews work during a manual pause and after postponement. A scheduled warning or break closes the preview. If a preview button is unavailable, hover over it to see why.

## Long breaks

Before a long break, a warning appears on the monitor with your pointer. By default, TigerEye tries to find a corner clear of the pointer and settings window. The warning leaves focus in your current app. The title shows the break duration. The timer on the right shows how soon the break starts.

<img src="images/en/reminder.png" width="490" alt="Thirty-second warning with Start now and Postpone 3 min buttons">

Select **Start now** or wait for the countdown to finish. In normal mode you also have these options.

| Action | Result |
| --- | --- |
| **Postpone 3 min** | During a warning, delays the break by the time set under **Before start**. The next warning appears at least 30 seconds later. |
| **Skip this cycle** | Available on the next warning after postponement. Only the long break interval starts over. |
| **End break (Esc)** | Ends a long break already in progress and restarts both work intervals. |

During the warning, the snooze timer usually starts when you click. If the warning lasts as long as the snooze or longer, TigerEye adds the snooze to the scheduled start instead. For example, with a two-minute warning and a one-minute snooze, clicking with 1:40 left changes the countdown to 2:40.

After the first warning snooze, the next warning includes **Skip this cycle**. After a second snooze or a snooze during the break, only **Start now** and **Skip this cycle** remain. When a break is due to resume, the title shows the rest time left.

<img src="images/en/postponed.png" width="490" alt="The next warning after postponing offers Start now, Postpone 3 min and Skip this cycle">

On any display, select **End break (Esc)** to close all full-screen break windows. In **Strict mode**, you can start the break early and use **Emergency exit (Esc)**. You cannot postpone it or skip the cycle.

<img src="images/en/long.png" width="760" alt="Five-minute long break in strict mode with the Emergency exit button">

The full-screen background is 80% opaque, so the desktop remains partly visible. In high contrast mode the background is opaque.

## Tray menu and pauses

<img src="images/en/tray.png" width="345" alt="Tray menu with both countdowns, manual breaks and pause controls">

Right-click the tray icon or select **…** beside the language selector. The first line shows the countdowns for enabled breaks or the current status.

- **Take a short break now** starts the next exercise for its full duration and keeps the long break deadline. Short breaks must be enabled. A pending long break warning takes priority.
- **Take a long break now** starts or resumes a long break immediately. You can postpone a manual break even with scheduled long breaks turned off. When you finish, scheduled breaks stay off. Both manual break commands are unavailable during a manual pause, outside working hours or while full-screen protection is active.
- **Pause reminders** suspends reminders for 15 minutes, 1 hour or 3 hours. Time asleep or locked counts toward the pause.
- **Resume** ends the pause early. Both intervals start over when the pause ends.
- **Quit** exits TigerEye. The timers start fresh on the next launch.

<img src="images/en/pause-menu.png" width="227" alt="Pause reminders for 15 minutes, 1 hour or 3 hours">

With **Count idle time as a break** enabled, a long period without input counts as rest. A new cycle starts when you return. Waking or unlocking Windows also starts a new cycle unless a manual pause is still in effect.

## Full-screen apps

**Avoid interrupting full-screen apps** keeps reminders out of the way during a game or presentation. It works independently of **Show full screen** for short breaks.

While the active window fills the screen, TigerEye pauses work timers, hides any warning or short break and closes the preview. A long break already in progress keeps counting down in the background. If it ends while hidden, TigerEye stays silent.

Detection depends on the size of the active window. Before an important presentation, especially on multiple displays, you can [pause reminders manually](#tray-menu-and-pauses).

## Language, animation and keyboard

TigerEye supports English, Russian, Spanish, German, French, Portuguese, Simplified Chinese and Japanese. **System language** follows the Windows display language and falls back to English if a translation is unavailable. Language changes take effect immediately and persist even if you close settings without saving other edits.

Short breaks use the same illustration or animated close-up for each exercise in both layouts. **Show full screen** enlarges the picture and puts it above the instructions. Long breaks show the whole tiger.

Under **Behavior**, choose an **Animation** setting.

| Mode | What moves |
| --- | --- |
| **Full** | Body and eyes |
| **Eyes only** | Eyes and eyelids |
| **Off** | Nothing. A still illustration appears. |

The tiger stays still when Windows disables animation or uses high contrast. Distance, stretching, posture and glare reminders always use still illustrations.

### Colors

On the **Colors** tab, choose one of twelve swatches or enter a six-digit RGB value such as `#164844`. Each palette has a live example with a timer. Select **Save** to apply the colors. The first swatch restores black. In the standard theme, buttons keep a dark background and light text on every color. The compact short break card keeps its dark theme.

<img src="images/en/colors.png" width="760" alt="Separate palettes with a blue full-screen background and a peach warning background">

Both backgrounds default to black. The full-screen background is 80% opaque and the warning background is about 82% opaque. In high contrast mode TigerEye uses system colors.

### Keyboard

| Key in TigerEye | Action |
| --- | --- |
| <kbd>Tab</kbd> or <kbd>Shift</kbd> + <kbd>Tab</kbd> | Move forward or back between controls |
| <kbd>Enter</kbd> while editing a number | Save settings |
| <kbd>Esc</kbd> with TigerEye focused during a preview or break | Close the preview or end the current short or long break |
| <kbd>Esc</kbd> in settings with no preview or break | Hide settings and discard unsaved changes |

TigerEye does not intercept keys globally. A compact card leaves focus in your current app. Click its button directly, or press <kbd>Esc</kbd> in TigerEye settings. This first keypress ends the break and keeps any unsaved edits.

## Portable settings

TigerEye keeps `preferences.json` in the same folder as `TigerEye.exe`. Use a folder where you can create and replace files. Anyone using the same copy of the app shares that file.

If there is no settings file next to the executable, TigerEye checks `%LOCALAPPDATA%\TigerEye\preferences.json`. It copies any readable settings into the app folder and leaves the profile file intact. When neither file exists, it creates a file with the defaults.

**Moving the app.** If **Start with Windows** is enabled, turn it off and save first. Quit TigerEye and move the entire folder, including the settings file. Launch the app from its new location and enable startup again if needed. Windows stores the path to the executable separately.

### If settings won't save

If a save fails, keep the window open, check that the folder is writable and close any editor locking the file. Select **Save** again. If you need to move TigerEye, quit first and copy the entire folder to a location you can write to.

If TigerEye cannot read the file or recognize its format, it leaves the file untouched and uses the defaults. Quit before making a backup and restoring a working copy. If another program edited the file while TigerEye was running, restart TigerEye to load those changes.

## Frequently asked questions

**Why does nothing happen when I start TigerEye?** TigerEye starts in the tray. Check hidden icons near the clock or run `TigerEye.exe` again. Use `--settings` to open settings on the first launch.

**Can I run two copies at once?** Only one regular instance runs per Windows session. A second launch opens the running app’s settings. To switch folders, select **Quit** in the tray menu, then start the copy you want. See [portable settings](#portable-settings).
