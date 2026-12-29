# What each file does

The app has two halves. **Core** decides *when* to remind you and *what words* to use. **App** shows things and talks to Windows. Keeping them apart means the rules can be tested in a second with a pretend clock.

## Core (`src/Unhunch.Core`)

| File | What it does |
|---|---|
| `BreakEngine.cs` | The brain. Counts active time and decides when to nudge, wait, offer or reset |
| `AppSettings.cs` | Every setting and its default |
| `Wording.cs` | Status sentences, such as "Paused: you're in a call", so the tray and windows always agree |
| `Ideas.cs` | The exercises, eye tips and posture cues. **Edit the list here to change the built-in texts** |
| `Stats.cs` | Today's numbers and the streak |
| `JsonFile.cs` | Saves files safely, keeps a backup, and explains problems in plain words |

## App (`src/Unhunch.App`)

| File | What it does |
|---|---|
| `App.xaml`, `App.xaml.cs` | Where the program starts. Makes sure only one copy runs |
| `Host.cs` | The coordinator. Checks Windows about once a second, tells the engine, shows the result |
| `System/PauseSources.cs` | Notices calls, full-screen apps and Do Not Disturb |
| `System/TrayIcon.cs` | The icon near the clock, its tooltip and menu |
| `System/Hotkey.cs` | The keyboard shortcut |
| `System/Autostart.cs` | Start with Windows |
| `System/Screens.cs` | Remembers window positions, and dims the screens |
| `System/Native.cs` | The list of Windows functions the app uses |
| `Ui/Theme.cs` | **The colours**, taken from Plainly |
| `Ui/Styles.xaml` | How buttons, switches and text look |
| `Ui/Parts.cs`, `Ui/IconView.cs` | Shared building blocks: rows, cards, - and + controls, icons |
| `Windows/FirstRunWindow.cs` | The welcome screen |
| `Windows/MainWindow.cs` | The main window with its three tabs |
| `Windows/TodayPage.cs`, `ExercisesPage.cs`, `SettingsPage.cs` | One file per tab |
| `Windows/PopupWindow.cs` | What toasts and the break card share: they float, can be dragged, never take the keyboard |
| `Windows/ToastWindow.cs`, `BreakWindow.cs` | The corner message, and the break card |
| `Windows/Popups.cs` | Makes sure only one toast and one card show at a time |
| `Icons/`, `Fonts/` | Icons you can swap, and the two fonts |

## Everything else

| File | What it does |
|---|---|
| `tests/Unhunch.Tests/EngineTests.cs` | Checks the rules: calls, snoozes, sleep, night shifts and more |
| `installer/Unhunch.iss` | Recipe for the installer |
| `build.ps1` | Builds everything with one command |
| `.github/workflows/release.yml` | Makes GitHub build and publish a release for each version tag |
| `tools/make-icon.ps1` | Draws the app icon |

## Where later features fit

| Feature | Where it goes |
|---|---|
| Calendar pausing | A new class next to the ones in `PauseSources.cs`, a new `BlockKind`, and its wording |
| Webcam posture check | A new file in `System/` that asks for a posture nudge, off by default |
| Themes | More columns in `Theme.cs` |
| Custom sounds | `Popups.Handle`, which sees every break start and end |
| Weekly trends | `stats.json` already keeps one entry per day |

## Colours: what changed from Plainly

Colours come from Plainly's `src/design/tokens.ts`. These parts were adapted for a small desktop app:

| Change | Why |
|---|---|
| Popups use Plainly's dark grey card colour, not pure black | A black popup over a dark app has no visible edge |
| Buttons are 36 px high, not 44 | 44 is for fingers. A mouse needs less, and toasts stay small |
| Small grey text uses the darker of Plainly's two greys | The lighter one is hard to read at this size |
| Window corners are rounded by Windows, not at Plainly's 14 to 20 | Matches other Windows apps and uses less memory. Cards inside keep 14 and 20 |
| Meal and nutrition colours are left out | Nothing here needs them |
