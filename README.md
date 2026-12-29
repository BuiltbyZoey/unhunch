# Unhunch

A free, open-source Windows app that reminds you to move, rest your eyes and fix your posture, without getting in the way. It waits while you're in a call or a game. No account, no internet, no tracking.

## Install with AI

Copy everything in the box and paste it into an AI assistant that can run commands on your PC, such as Claude Code. The same text is in [INSTALL_WITH_AI.md](INSTALL_WITH_AI.md).

```text
Please install the free Windows app Unhunch for me and get it running. It is a small tray app that reminds
me to take breaks. The source and releases are at https://github.com/BuiltbyZoey/unhunch

Explain each step in plain words, and ask before you install or download anything extra.

1. Check my PC. It needs 64-bit Windows 10 (version 1809 or later) or Windows 11. If mine isn't suitable,
   stop and tell me why.
2. Get the app from the latest release on that repo's GitHub Releases page:
   - Download Unhunch-<version>-setup.exe and SHA256SUMS.txt.
   - Work out the SHA256 of the installer and compare it with its line in SHA256SUMS.txt. If they differ,
     delete the download, don't run it, and tell me.
   - The installer already includes .NET, so nothing else is needed. Only the small "portable" zip needs the
     .NET 10 Desktop Runtime. If I prefer the zip, check for the runtime with "dotnet --list-runtimes" and
     ask me before installing it.
   If there is no release yet, build it from source instead:
   - Check for Git, the .NET 10 SDK and Inno Setup 6. Tell me what is missing and ask before installing it.
   - Clone the repo, run build.ps1 in PowerShell, and use the installer it puts in the "publish" folder.
3. Ask me where to install it. Suggest the normal Program Files folder. Then run the installer with my choice:
   Unhunch-<version>-setup.exe /SILENT /DIR="<my folder>" /TASKS="desktopicon"
   That puts a shortcut on my desktop. Add /CURRENTUSER if I don't want to use admin rights. Windows may say
   the publisher is unknown, because the app isn't signed. Tell me that before it appears, and let me decide.
4. Start Unhunch from the desktop shortcut. A welcome screen opens with three reminders, all on:
   - Posture nudge: a small reminder every 20 minutes
   - Eye break: 20 seconds every 20 minutes, looking at something 20 feet (6 metres) away
   - Move break: 5 minutes every 45 minutes, with an exercise such as air squats
   Tell me I can just press "Start Unhunch". Ask whether I want it to start with Windows. There is a switch
   for that on the same screen, on by default.
5. Confirm it works. Check that Unhunch.exe is running, and ask me whether I can see a small tile with a
   number near the clock. If not, tell me to click the ^ arrow there and drag the tile out. The number is the
   minutes until the next reminder.
6. Finish by telling me, briefly:
   - Left-click the tile for today's numbers, right-click it to pause or take a break.
   - Ctrl+Alt+B starts a break from any app.
   - It waits by itself during calls, full-screen apps and Do Not Disturb.
   - To uninstall: Windows Settings > Apps > Installed apps > Unhunch > Uninstall. It asks whether to delete
     my settings and stats too.
```

## Install it yourself

1. Download `Unhunch-<version>-setup.exe` from the [Releases page](https://github.com/BuiltbyZoey/unhunch/releases).
2. Run it and choose a folder. Windows may warn about an unknown publisher, because the app isn't signed. To check your download, compare the result of this command with `SHA256SUMS.txt` on the same page:

   ```powershell
   Get-FileHash .\Unhunch-1.0.0-setup.exe
   ```
3. Press **Start Unhunch** on the welcome screen. Look for its small tile near the clock.

Needs 64-bit Windows 10 (1809 or later) or Windows 11. The installer includes everything. The small portable zip needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).

To uninstall: Settings > Apps > Installed apps > Unhunch. It asks whether to delete your settings and stats too.

## Screenshots

<!-- Put the pictures in docs/screenshots with these names. -->
| Welcome | Heads-up | Break | Today |
|---|---|---|---|
| ![Welcome screen](docs/screenshots/welcome.png) | ![Heads-up toast](docs/screenshots/heads-up.png) | ![Break card](docs/screenshots/break.png) | ![Today page](docs/screenshots/today.png) |

## What it does

**Three reminders**
- Posture nudge: a small cue every 20 minutes
- Eye break: 20 seconds every 20 minutes (the 20-20-20 rule)
- Move break: 5 minutes every 45 minutes, with a suggested exercise such as air squats, calf raises or desk push-ups
- Reminders due within two minutes of each other become one

**Gentle**
- A 10-second heads-up first, then a soft dimming you can still click and type through
- Start now, Snooze 5 min, or Skip. After two snoozes in a row, Snooze rests, and it tells you why
- Optional strict mode with a darker screen and no Snooze or Skip

**Knows when to wait**
- Holds breaks while an app uses the microphone or camera, while something is full screen, and during Do Not Disturb. Then it offers the break and says why it was late
- Counts only active time. Five minutes away, locking the PC or sleep counts as a break
- Pause for 30 minutes, an hour or until tomorrow, and set working hours

**Clear**
- The tray icon shows the minutes left. Its tooltip says what's next, or why reminders are paused
- Today page: which exercises and eye breaks you did and when, active time, breaks taken and skipped, longest stretch, streak. Look back up to 30 days
- Ctrl+Alt+B starts a break from any app (you can change the keys)
- Add your own exercises and swap the icons

**Light and private**
- About 5 MB in Task Manager while idle, measured on Windows 11
- Never goes online. Settings and stats are plain files in `%LOCALAPPDATA%\Unhunch`

## Good to know

- Watching a video in a normal window without touching the PC for five minutes looks like stepping away. Full screen doesn't have this problem.
- An app that keeps the microphone open all day would pause reminders all day. Settings shows which app it is, with a button to ignore it.
- Windows has no official way to ask about Do Not Disturb, so Unhunch reads an internal setting. If a Windows update changes it, reminders will simply no longer wait for Do Not Disturb.
- The exercises are general suggestions, not medical advice. Stop if anything hurts.

## Swap the icons

Open Exercises > **Open icons folder** and add a `.png` or simple `.svg` named after the one it replaces:

`air-squat` `calf-raise` `desk-push-up` `reverse-lunge` `march` `wall-sit` `chest-opener` `side-reach` `walk` `look-far` `blink` `eyes-closed` `sit-tall` `shoulders` `chin` `feet` `lower-back` `own` `done` `pause` `hello` `problem`

An `.svg` may use only `path` and `circle` shapes. The originals are in `src/Unhunch.App/Icons`.

## Build it

You need Windows, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This tests the app and puts the installer, the portable zip and the checksums in `publish`. To try it with fast timers and separate data:

```powershell
dotnet run --project src\Unhunch.App -- --data C:\Temp\unhunch-test --minute 1
```

To publish a release, push a version tag such as `v1.0.0`. GitHub Actions does the rest.

[What each file does](docs/FILES.md) · [Every screen and state](docs/UI-STATES.md)

## Licence

[MIT](LICENSE). The bundled fonts, Inter and Newsreader, use the SIL Open Font License.
