# Install with AI

Copy everything in the box and paste it into an AI assistant that can run commands on your PC, such as Claude Code.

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
