# Every screen, control and state

Written before the UI code. The rule: every action changes something you can see straight away,
and every failure says what went wrong and what to do next.

"n/a" means the state cannot happen, because the action is instant and stays on this PC.

## 1. Tray icon

| State | Icon | Tooltip |
|---|---|---|
| Counting | Blue tile with minutes left | `Next: eye break in 12 min` / `Then: Move break in 37 min` |
| Under a minute | Blue tile, `<1` | `Next: eye break in less than a minute` |
| Snoozed | Blue tile with minutes left | `Snoozed: Move break in 4 min` |
| On a break | Green tile | `Move break: 3 min left` |
| In a call | Grey tile, pause bars | `Paused: you're in a call` / `Teams is using your microphone` |
| Full screen | Grey tile, pause bars | `Paused: a full-screen app is running` |
| Do Not Disturb | Grey tile, pause bars | `Paused: Do Not Disturb is on` |
| Break waiting | Grey tile, pause bars | adds `Move break is waiting` |
| Paused by you | Grey tile, pause bars | `Paused until 9 AM` |
| Outside working hours | Grey tile, pause bars | `Paused until 9 AM` / `Outside your working hours` |
| Everything off | Grey tile, dash | `All reminders are off` / `Turn one on in Settings` |

Left click opens Today. Right click opens the menu.

## 2. Tray menu

| Item | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Status line | Same words as the tooltip | n/a | n/a | n/a | Always (information only) |
| Take a break now | Shows its hotkey | Becomes "Break in progress" | Break card says "Done" | n/a | While a break is running |
| Pause > 30 min, 1 hour, until tomorrow | Shows the three choices | n/a | Toast "Paused until 3:45 PM" with Resume; icon turns grey | n/a | Replaced by Resume while paused |
| Resume now | Only shown while you paused it | n/a | Toast "Reminders are back on" with the next time | n/a | n/a |
| Today, Settings, Exercises | Opens the window on that page | n/a | Window comes to the front | n/a | n/a |
| Quit Unhunch | Closes the app | n/a | Icon disappears | n/a | n/a |

## 3. First run (one screen)

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Three reminder toggles | On | n/a | Switch moves at once | n/a | n/a |
| Start with Windows toggle | On | n/a | Applied on Start | Banner: what went wrong + Try again | n/a |
| Start Unhunch | "Start Unhunch" | "Starting..." | Window closes; toast points to the tray icon | Banner: what went wrong + "Try again" | While working |

Closing this window with X keeps the defaults and starts, and the same toast says so.

## 4. Heads-up toast (10 s before a break)

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Countdown | "Starts in 10 s" with a bar | Counts down | Break card opens | n/a | n/a |
| Start now | "Start now" | n/a | Break card opens at once | n/a | n/a |
| Snooze 5 min | "Snooze 5 min (2 left)" | n/a | "Snoozed. Back in 5 min." | n/a | At the limit: greyed, with the reason in words under it |
| Skip | "Skip" | n/a | "Skipped" + when the next one is | n/a | Strict mode: not shown, a line says why |

After a call or game: 30 s instead of 10 s, and it opens with "Held back while you were in a call."

## 5. Break card and dimmed screen

The dimming is see-through and click-through, so it never blocks work. The card never takes the keyboard.

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Countdown | n/a | Time left and bar | "Done. Nice work." for 3 s | n/a | n/a |
| I'm done (Move only) | "I'm done" | n/a | "Done. Nice work." | n/a | n/a |
| Show another | "Show another" | n/a | Exercise swaps at once | n/a | Hidden if there is only one |
| Snooze 5 min | As in the toast | n/a | "Snoozed. Back in 5 min." | n/a | As in the toast |
| Skip | "Skip" | n/a | "Skipped" + next time | n/a | Strict mode: replaced by "End break" |
| End break (strict only) | "End break" | "Sure? Click again to end" | "Skipped" | n/a | n/a |
| Stop (break you started) | "Stop" | n/a | "Stopped" | n/a | n/a |

If a call starts mid-break, the card closes and the break waits until the call ends.

## 6. Small toasts

| Toast | Button | Goes away |
|---|---|---|
| Posture nudge | Got it | 10 s |
| "Welcome back, that counted as a break" | none (x closes) | 5 s |
| Paused / resumed / still running | Resume (when paused) | 6 s |
| A problem (file could not be saved, hotkey taken) | Try again or Open Settings | Stays until closed |

## 7. Today page

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Status card | Next break and time | Break time left | n/a | n/a | n/a |
| Take a break now | "Take a break now" | "Break in progress" | Back to idle | n/a | While on a break |
| Pause | "Pause" opens the three choices | n/a | Becomes "Resume" | n/a | n/a |
| What you did today | One line per exercise or eye break, with times | n/a | New line appears when a break is finished | n/a | "Nothing yet" hint until the first one |
| Earlier / later day arrows | "Today", with up to 30 days back | n/a | Date, numbers and list change at once; "Back to today" appears | n/a | Greyed at today, at the oldest recorded day, or 30 days back; tooltip says which |
| Number tiles | Values, or 0 with a hint on day one | n/a | n/a | n/a | n/a |

## 8. Exercises page

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Toggle on each item | On or off | n/a | Switch moves; "Saved" | Banner + Try again, switch keeps your choice | The last one on for a type stays on, with the reason shown |
| Type, name and instructions | Hint text | n/a | Cleared after adding | n/a | n/a |
| Add | "Add" | n/a | "Added", item appears in the list | "Give it a name first" beside the field | n/a |
| Remove (your own items) | "Remove" | n/a | "Removed" with Undo | Banner + Try again | Not shown on built-in items |
| Open icons folder | Opens the folder | n/a | Explorer opens | Banner with the folder's address | n/a |

## 9. Settings page

Changes apply at once. "Saved" appears at the top each time; if saving fails, a banner says why with "Try again".

| Control | Idle | Working | Done | Failed | Disabled |
|---|---|---|---|---|---|
| Reminder toggles | On or off | n/a | "Saved" | Banner | n/a |
| - and + for time, length, snoozes, hours | Current value | n/a | Value changes; "Saved" | Banner | Greyed at the lowest or highest value, tooltip says so |
| Strict mode | Off | n/a | "Saved" | Banner | n/a |
| Pause during calls / full screen / Do Not Disturb | On | n/a | "Saved" | Banner | n/a |
| "Don't pause for this app" | Shown while an app uses the mic or camera | n/a | App moves to the ignored list | Banner | n/a |
| Working hours and day buttons | Off | n/a | "Saved" | Banner | Times and days hidden while off |
| Start with Windows | On | n/a | "Saved" | Banner + Try again; switch goes back | If Windows itself has it off: says so, with a button to the right page |
| Hotkey: Change | Current keys | "Press the new keys..." + Cancel | "Saved" | "Another app already uses ..." + Try again; old keys kept | n/a |
| Reset stats / Reset settings | "Reset stats..." | Asks once: "Reset" or "Cancel" | "Stats cleared" with Undo | Banner + Try again | n/a |
| Open data folder | Opens the folder | n/a | Explorer opens | Banner with the folder's address | n/a |

## 10. Global hotkey (Ctrl+Alt+B unless changed)

| When | What it does |
|---|---|
| Nothing showing | Starts a Move break now, even during a call, because you asked |
| Heads-up toast showing | Starts that break now |
| Break card showing | Gives the card the keyboard, so Tab, Enter and Esc work |
| Keys already used by another app | Toast at start-up and a message in Settings, with a way to change them |
