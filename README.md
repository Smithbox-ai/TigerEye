<h1 align="center">TigerEye</h1>

<p align="center">
  <strong>English</strong> · <a href="README.ru.md">Русский</a> &nbsp; | &nbsp;
  <a href="#get-started">Quick start</a> · <a href="docs/usage.md">User guide</a> · <a href="docs/development.md">Build and test</a>
</p>

<p align="center">
  A white tiger in the Windows tray reminds you to look away from your screen, blink and stretch.
</p>

<p align="center">
  <strong><a href="https://github.com/Smithbox-ai/TigerEye/releases/download/v1.0.1/TigerEye-1.0.1-win-x64.zip">Download TigerEye 1.0.1 for Windows x64</a></strong> · <a href="https://github.com/Smithbox-ai/TigerEye/releases/download/v1.0.1/TigerEye-1.0.1-win-x64.zip.sha256">SHA-256</a><br>
  Portable ZIP · Works offline · 8 languages · <a href="LICENSE">MIT license</a>
</p>

<p align="center">
  <img src="TigerEye/Assets/Window/Rain.jpg" width="32%" alt="The tiger resting its chin on its paws as sunlit raindrops splash on the sill">
  <img src="TigerEye/Assets/Window/Rainbow.jpg" width="32%" alt="The white tiger watching a butterfly beneath a rainbow over the mountains">
  <img src="TigerEye/Assets/Window/SummerGuest.jpg" width="32%" alt="The tiger looking up at a small green bird on a flowering branch">
  <br>
  <em><a href="#try-a-five-second-preview">Look into the distance</a> · 10:00 Sunshower · 11:00 Rainbow · 12:00 A winged visitor</em>
</p>

## How breaks work

<p align="center">
  <picture>
    <source media="(prefers-reduced-motion: reduce)" srcset="docs/images/en/preview.png">
    <img src="docs/images/en/demo.gif" width="800" alt="The tiger looks left and right, a warning counts down, then a five-minute break fills the screen">
  </picture>
  <br>
  <em><a href="docs/images/en/demo.gif">13-second demo</a> · A short exercise, an advance warning and the start of a long break</em>
</p>

- **After 10 minutes**, a card appears for **20 seconds** without taking focus from your work. The tiger alternates distance reminders with [other exercises and tips](docs/usage.md#how-tips-rotate).
- **30 seconds before a long break**, a warning lets you start early or postpone for 3 minutes.
- **After 50 minutes**, including short breaks, a translucent window appears on every monitor for **5 minutes**.

You can [change these defaults](docs/usage.md#set-up-your-schedule) or start either break from the tray.

> Follow the white tiger’s gaze during eye exercises or watch its shoulders rise and fall on a long break. Its bronze bell and red lotus appear in all 11 [window scenes](docs/usage.md#the-tiger-at-the-window).

<details>
<summary>See a normal warning and a long break in strict mode</summary>

<img src="docs/images/en/reminder.png" width="490" alt="Normal mode warning with 30 seconds remaining and options to start now or postpone">

In normal mode, use **End break** or press <kbd>Esc</kbd> while TigerEye has focus. Ending a long break restarts both timers. In **Strict mode**, you can't postpone or skip a cycle. **Emergency exit** stays available.

<img src="docs/images/en/long.png" width="760" alt="A five-minute long break in strict mode with the Emergency exit button">

</details>

## Get started

1. **Extract the entire ZIP** to a writable folder. The .NET Desktop Runtime is included.
2. Run `TigerEye.exe`. Look for the round tiger and golden lotus near the clock or under the hidden icons arrow. If you can't find it, run the EXE again to open settings.
3. **Left-click** the tray icon for settings. **Right-click** to see both timers, start a break or pause reminders for 15 minutes, 1 hour or 3 hours.

<p align="center">
  <img src="docs/images/en/desktop.png" width="800" alt="A small Time to stretch card over the lower-right corner of a code editor on a clean desktop">
  <br>
  <em>A 490 × 176 break card on a <a href="docs/images/en/desktop.png">1440 × 900 sample desktop</a> at 100% Windows scaling</em>
</p>

<details>
<summary>Check the ZIP in PowerShell</summary>

Run this command in the download folder and compare the result with the **SHA-256** file linked above.

```powershell
Get-FileHash .\TigerEye-1.0.1-win-x64.zip -Algorithm SHA256
```

</details>

<details>
<summary>See the tray menu and break settings</summary>

<img src="docs/images/en/tray.png" width="315" alt="Tray menu with both countdowns, manual breaks and pause controls">

Select **…** in settings to open the same menu. **Take a short break now** keeps your long break on schedule.

<img src="docs/images/en/settings.png" width="760" alt="Breaks tab with the default intervals, exercise choices and preview buttons">

TigerEye saves your language immediately. Select **Save** for other changes. Closing settings discards unsaved edits and keeps reminders running. Choose **Quit** in the tray menu to exit.

</details>

## Try a five-second preview

1. On the **Breaks** tab, clear **Show full screen** and select **Suggest looking out the window**.
2. Set **Exercise to preview** to **Look into the distance** and select **Preview · 5 sec**. The [view from the window](docs/usage.md#the-tiger-at-the-window) follows the same daily schedule all year, based on your local Windows clock. TigerEye never asks for your location.

<p align="center">
  <img src="docs/images/en/window-summer-guest.png" width="390" alt="Look into the distance at noon with the tiger watching a bird and a 20-second timer">
  <img src="docs/images/en/stretch.png" width="390" alt="Time to stretch with the tiger stretching its paws and an option to postpone for one minute">
</p>

<details>
<summary>Compare Side to side with and without animation</summary>

Choose **Side to side** and preview it. Under **Behavior**, switch **Animation** from **Full** to **Off** and preview it again to see the butterfly.

<p align="center">
  <img src="docs/images/horizontal.gif" width="210" alt="Animated close-up of the tiger looking left and right">
  <img src="docs/images/en/preview.png" width="490" alt="The same Side to side exercise with animation off in a five-second preview">
</p>

</details>

With **Animation** set to **Full**, select **Preview long break · 5 sec** to see the tiger breathe and move its tail. Both previews leave your timers and exercise queue unchanged.

## Fit breaks into your day

- [Set work hours](docs/usage.md#hours-and-appearance) for each day, including overnight shifts. You can also count brief periods away from your computer as short breaks.
- [Full-screen protection](docs/usage.md#full-screen-apps) pauses reminders during games and presentations.
- [Choose colors](docs/usage.md#colors) for warnings and full-screen breaks separately. You can also pick one of eight tray icons and switch between **Full**, **Eyes only** and **Off** for animation.

<details>
<summary>See the weekly schedule, tray icons and color palettes</summary>

<img src="docs/images/en/schedule.png" width="760" alt="Weekday schedule with brief inactivity enabled and eight tray icons">

<img src="docs/images/en/colors.png" width="760" alt="Separate palettes for a blue full-screen background and a peach warning">

</details>

## Privacy and settings

TigerEye checks the time of the last input to detect inactivity. It doesn't record keystrokes or send data over the network. Starting with Windows is optional.

**[Portable settings](docs/usage.md#portable-settings).** TigerEye keeps `preferences.json` next to `TigerEye.exe`. To keep your preferences when moving the app, take the entire folder with you.

## Build from source

On Windows, install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) and run PowerShell from the repository root.

```powershell
$out = Join-Path $PWD 'artifacts'
dotnet publish .\TigerEye\TigerEye.csproj -c Release -r win-x64 --self-contained true --artifacts-path $out -o "$out\publish"
```

Run `artifacts\publish\TigerEye.exe`. The [developer guide](docs/development.md) covers tests, packaging and screenshots.

## Credits and inspiration

**Maslenkov Stanislav** wrote TigerEye in C# and WPF. **Smithbox-AI** created the tiger artwork and icons.

[EyeLeo by Yamatao](https://github.com/Yamatao/eyeleoapp/tree/5dd7c45be17095856374261f4d971060a02fd529) inspired the combination of short eye exercises, longer breaks and advance warnings.
