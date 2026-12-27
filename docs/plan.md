# DictaPad: build plan

Date: 2026-12-12
Design: [design.md](design.md) (approved 2026-12-12)

This is the original build plan. The [README](../README.md) documents the shipped controls and layouts.

Each step ends with something that builds with no warnings and can be tried. All code is written for DictaPad: nothing is copied from, linked to or shared with other projects.

## Step 0: Throwaway test (before anything else)

A small console + window program kept in the scratchpad, not in the repository.

1. **Ctrl+Space via `SendInput`:** a no-activate test window with two buttons:
   - "Click": sends Ctrl down, Space down, Space up, Ctrl up.
   - "Hold": sends the downs on mouse-down and the ups on mouse-up.

   The owner tries each with Handy and with Hex, in toggle and push-to-talk mode, typing into Notepad.
2. **End of a Print Screen capture:** send Print Screen, then for 30 s log every 100 ms the foreground window's class, title and process name, plus any new top-level windows. The owner takes one capture and cancels another. Read the log to find what marks the overlay being open and closed (for example the `ScreenClippingHost` or `SnippingTool` process, or a window class).

**Done when:** both questions have an answer written into `design.md`. If Ctrl+Space doesn't work, stop and agree a new plan for the 🎤 key with the owner.

## Step 1: Repository skeleton

New files:
- `build.ps1`: compiles `src\*.cs` with the Windows `csc.exe` (`/langversion:5 /warnaserror+`), and refuses while DictaPad is running from that folder
- `.gitignore` (`DictaPad.exe`, `dist/`, the portable settings file)
- `LICENSE` (MIT)
- `README.md` (a stub until step 8)

Version `0.1.0` in the assembly attributes.

Files under `src\`, split by job:

| File | Holds |
|---|---|
| `Program.cs` | Entry point, single-instance mutex `Local\DictaPad.Instance`, `--exit` and `--startup*` switches, show/exit events |
| `Tray.cs` | Tray icon, tray menu, tooltip, tuck-away timer, startup modes |
| `Keypad.cs` | The keypad window: layout, painting, mouse handling, drag strip, collapse, fold-out row |
| `KeyLayout.cs` | The list of keys: label, what it sends, grid row/column/span, repeat yes/no |
| `KeySender.cs` | Everything that calls `SendInput`, and the record of what is held down |
| `Screenshot.cs` | Hide, send Print Screen, wait for the capture to end, show again |
| `Settings.cs` | Registry or portable JSON settings |
| `Theme.cs` | Dark / Light / System / high contrast, menu renderer |
| `Native.cs` | P/Invoke declarations, admin-window check, DPI |

**Done when:** `.\build.ps1` makes a `DictaPad.exe` that shows a tray icon and exits from the tray menu.

## Step 2: Sending keys

`KeySender`:
- `Down(key)` / `Up(key)` for single virtual keys, `Tap(shortcut)` for combinations (modifiers down, key down, key up, modifiers up, in one `SendInput` call).
- `TypeChar(char)` with `KEYEVENTF_UNICODE`.
- Keeps a set of keys it has pressed and not released; `ReleaseAll()` sends the missing ups. It's called on mouse capture lost, window hide, session end, `--exit` and normal exit.
- Before sending, check whether the foreground window's process is elevated (`GetWindowThreadProcessId`, `OpenProcess` with limited query rights, `OpenProcessToken`, `GetTokenInformation(TokenElevation)`), and whether DictaPad itself is. If the target is elevated and DictaPad isn't, send nothing and show the "runs as administrator" message.

A `--self-test` switch checks the key table: every key has an action, no layout cells overlap, every modifier pressed by a combination is released in the same input list.

**Done when:** a temporary tray item sends Ctrl+Enter, `"` and Ctrl+Space correctly into Notepad, and `--self-test` passes.

## Step 3: The keypad window

- `Keypad : Form`: borderless, `TopMost`, `ShowInTaskbar = false`, `ShowWithoutActivation = true`; `CreateParams` adds `WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`; `WndProc` answers `WM_MOUSEACTIVATE` with `MA_NOACTIVATE`; shown and hidden with `SetWindowPos(... SWP_NOACTIVATE)`.
- Grid from `KeyLayout`: 🎤 spans two rows; ⏎ spans two columns. Key size from the Size setting (32 / 44 / 56 logical px), scaled by `GetDpiForWindow`. Re-layout on `WM_DPICHANGED`.
- Painting: background, key faces, hover and pressed states, labels in Segoe UI (Segoe UI Symbol / Emoji for ⌫ ⏎ ⇧ 🎤), theme colours, 1 px lines between keys.
- The top strip: ⠿ drag handle, ◂ collapse to a small floating icon at the nearest screen edge, × hide to the tray.

**Done when:** the keypad shows in all three sizes, in Dark and Light, at 100% and 150% scaling, and looks like the sketch in the design.

## Step 4: Clicking, holding and repeating

- Mouse down on a key: capture the mouse and draw it pressed. Then:
  - 🎤: `Down` Ctrl+Space.
  - Repeating keys: tap once, then start a timer at `KeyboardDelay`, then repeat at `KeyboardSpeed`.
  - Other keys: act on mouse up, and only if the pointer is still over the key, as a normal button does.
- Mouse up or capture lost: `Up` for 🎤, stop the repeat timer.
- ⋯ toggles the fold-out row and resizes the window upward or downward so it stays on screen.

**Done when:** every key works into Notepad and a browser text box, holding ⌫ repeats, and dragging off a held 🎤 still releases Ctrl+Space.

## Step 5: Hiding for screenshots

`Screenshot.Capture()`:
1. Hide the keypad.
2. Wait about 150 ms.
3. `Tap` Print Screen.
4. Watch for the capture to end, using the marker found in step 0: poll every 200 ms, return after 1 s if no capture started, and give up after 60 s.
5. Show the keypad again.

Skip the hiding when the setting is off.

**Done when:** the keypad never appears in a snip, and it comes back after a snip, a cancelled snip, and with Print Screen set to copy straight to the clipboard.

## Step 6: Tray menu, settings and startup

- The tray menu as in the design.
- Settings in `HKCU\Software\DictaPad`, or `DictaPad.settings.json` next to the EXE for the portable copy (portable = no `unins000.exe` beside it). Stored values:
  - size, theme, startup mode, tuck-away minutes
  - hide during screenshots
  - fold-out open, position
- Position kept on screen when monitors change.
- Start with Windows (the `HKCU\...\Run` value `DictaPad`, with a `--startup*` switch per mode) and the tuck-away timer. `--exit` closes the running copy through a named event and waits on the single-instance mutex. Clicking the tray icon shows the keypad.

**Done when:** every menu item works and survives a restart, both installed and portable.

## Step 7: Updates, installer and release

- `src\Updater.cs`: Help ▸ Check for updates asks the GitHub API for the latest release of `motormaroon/DictaPad`, downloads the installer and `SHA256SUMS.txt`, checks the hash, then runs Setup with `/SILENT /SUPPRESSMSGBOXES /NORESTART`; Setup closes DictaPad with `--exit` and restarts it. Portable copies open the release page instead.
- `installer\DictaPad.iss` (Inno Setup 6, per user, `%LocalAppData%\Programs\DictaPad`, no admin prompt).
- `release.ps1`: builds the ZIP, installer and `SHA256SUMS.txt` into `dist\`.
- `installer\test-installer.ps1`: installs, upgrades and uninstalls a test copy and checks the results.
- `make-icon.ps1`: draws `DictaPad.ico`.

**Done when:** `.\release.ps1` builds the ZIP and installer, and the installer test passes. Creating the GitHub repository and publishing wait for the owner.

## Step 8: README and screenshots

README sections: Get it, Use it (with the keypad picture), the tray menu, Updates, Command line, Settings, Build it, License. Screenshots of the keypad in Dark and Light, the fold-out row, and the tray menu.

## Manual test list (before 1.0.0)

- Handy and Hex: click and hold 🎤, toggle and push-to-talk.
- Every key in Notepad, a browser text box, VS Code, Claude desktop, Word.
- Keys aimed at an administrator window show the message, and nothing gets stuck.
- Ctrl and Shift never stuck after: dragging off a key, Alt+Tab while holding, locking the PC while holding, exiting while holding.
- Two monitors with different scaling: drag across, sizes stay right.
- High-contrast mode.
- DictaPad alongside other always-on-top windows.
