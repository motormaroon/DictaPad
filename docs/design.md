# DictaPad: design

Date: 2026-12-12
Status: implemented. The layout sketch below shows the original design. See the README for current screenshots.

## Why

The owner dictates with a speech-to-text program (Handy or Hex, both started with **Ctrl+Space**) and wants to work **hands off the keyboard**: talk, then use only the mouse to start and stop dictation, fix what was transcribed, and send it. Sometimes they sit further from the screen, so zooming the app they're in, and the size of the keypad itself, matter.

DictaPad is a small floating keypad of mouse-clickable keys. It is a completely independent app: its own code, written for DictaPad, with no files, settings or code shared with any other project.

## Goals

- Every key a click away, on a compact keypad that floats above other windows.
- Keys go to the window you were typing in. The keypad never takes the focus.
- Big enough to hit reliably from a distance (three sizes).
- A tidy, complete small Windows app: themes, tray icon, Start with Windows, installer and checked updates.

## Non-goals

- Doing speech-to-text itself. DictaPad only presses Ctrl+Space for Handy or Hex.
- Showing whether dictation is on. Neither program can be asked, so a light would only be a guess.
- Arrow keys, Home/End, Tab or a full keyboard. Clicking places the cursor and double-click or drag selects text, so these aren't needed.
- Customisable keys or layouts in version 1.
- A Settings window. The few options live in the tray menu.

## Anti-goals (failure even if it "works")

- **A modifier key left held down.** If Ctrl or Shift stays pressed after a click, every later keystroke on the PC goes wrong. Every key-down DictaPad sends must get its key-up, including when the mouse leaves the button, the window hides, or the app exits.
- **Stealing focus.** If a click moves focus to the keypad, the key lands nowhere and the user's text field loses its cursor.
- **Appearing in screenshots taken with its own Print Screen key.**
- **Always being in the way.** It must be easy to move, collapse and tuck away.

## Constraints

- C# 5 compiled with the .NET Framework 4 `csc.exe` that ships with Windows (`/langversion:5 /warnaserror+`), WinForms. No SDK, no NuGet packages. A `build.ps1` runs the compiler.
- Windows 10 1703 or later (needed for per-monitor DPI scaling).
- Windows won't let a normal app send keys to a window running as administrator. DictaPad must detect that and say so.
- MIT licence, GitHub repository `motormaroon/DictaPad` (created only when the owner asks).

## Approaches considered

| Approach | Trade-off | Decision |
|---|---|---|
| **Separate C# WinForms app, written from scratch** | Small, no extra runtime, the compiler that ships with Windows. Fully independent: nothing shared with other projects, so nothing to keep in step. Cost: the window, key sending, theme, tray, updater and installer are all written new. | **Chosen** |
| Add the keys to one of the owner's existing apps | No new app to maintain. Mixes unrelated jobs into one tool. | Rejected by owner |
| Go with direct Win32 calls | One small EXE, nice fit for a custom-drawn grid. Nothing to reuse, and no ready dialogs. | Owner chose C# instead |
| AutoHotkey | Fastest to get keys flowing. Theming, press-and-hold buttons, fold-out row and an installer get fiddly; different toolchain. | Rejected |

## The keypad

Two main rows plus a fold-out row. The 🎤 key spans both main rows because it is the most used. A thin strip across the top holds the drag handle, collapse arrow and close button.

```
┌─⠿──────────────────────────────────────────────────── ◂ ─ × ┐
├────────┬─────┬─────┬─────┬─────┬───────┬──────┬──────┬───────┤
│        │  .  │  ,  │  ?  │  "  │ Space │ Undo │ Redo │ PrtSc │
│   🎤   ├─────┼─────┴─┬───┴─┬───┴───────┼──────┼──────┼───────┤
│        │  ⌫  │ ⌫Word │ Del │     ⏎     │  ⇧⏎  │ Ctrl⏎│   ⋯   │
├────────┴─────┴───────┴─────┴───────────┴──────┴──────┴───────┤
│ Zoom − │ Zoom + │ 100% │  !  │  :  │  '  │                     │  ← only while ⋯ is open
└──────────────────────────────────────────────────────────────┘
```

### What each key sends

| Key | Sends | Notes |
|---|---|---|
| 🎤 | Ctrl+Space | Key-down when the mouse button goes down, key-up when it comes up. A quick click works for toggle mode, holding works for push-to-talk. |
| `.` `,` `?` `"` `!` `:` `'` | The character | Sent as a Unicode character (`KEYEVENTF_UNICODE`), not as a key, so it's right on any keyboard layout. `"` is one straight double quote. |
| Space | The character U+0020 | Same as above. |
| Undo | Ctrl+Z | |
| Redo | Ctrl+Y | Works in Windows apps, Office, browsers, VS Code. |
| Awake | No keystroke | Prevents automatic system sleep on AC power. The keypad thread requests `ES_SYSTEM_REQUIRED` and releases it when unplugged, toggled off, or closed. Display timeout and manual sleep remain available. |
| PrtSc | Print Screen | See "Hiding for screenshots". |
| ⌫ | Backspace | Repeats while held. |
| ⌫Word | Ctrl+Backspace | Deletes the previous word. Repeats while held. |
| Del | Delete | Repeats while held. |
| ⏎ | Enter | Wider than the others. |
| ⇧⏎ | Shift+Enter | |
| Ctrl⏎ | Ctrl+Enter | |
| ⋯ | Opens or closes the fold-out row | Stays open until closed again; remembered between runs. |
| Zoom − / Zoom + / 100% | Ctrl+Numpad −, Ctrl+Numpad +, Ctrl+0 | The numpad + and − keys, which browsers and Electron apps accept for zoom on any keyboard layout. |

**Holding to repeat:** ⌫, ⌫Word and Del repeat while the mouse button is held, using the user's Windows keyboard repeat delay and rate (`SystemInformation.KeyboardDelay` / `KeyboardSpeed`), so they behave like holding the real key.

**Feedback:** a key draws pressed while the mouse button is down on it, and shows a hover state. At rest, the microphone uses a blue fill. Shift+Enter and Ctrl+Enter use the regular key background with blue labels and solid arrowheads. The light theme uses a darker blue for readable labels, and Windows high-contrast mode uses system colours.

### Sizes

The tray menu offers **Small**, **Medium** (default) and **Large**. Each is a key height at 100% scaling, scaled by the monitor's DPI: about 32, 44 and 56 px. The 🎤 key is two keys tall; ⏎ is two keys wide; the rest are one key wide, with text keys (Space, Undo, Redo, PrtSc, ⌫Word, Ctrl⏎) wide enough for their label.

### Hiding for screenshots

When PrtSc is clicked and **Hide during screenshots** is on (default on):

1. Hide the keypad and wait for the screen to redraw without it (about 150 ms).
2. Send Print Screen.
3. Bring the keypad back when the capture is finished. "Finished" means the Snipping Tool's capture overlay is gone. Watch for it, polling a few times a second, and use a timeout of about 60 s so the keypad always returns. If no overlay appears within about 1 s (Print Screen set to copy the screen straight to the clipboard), show the keypad again at once.

**Found in the first test (2026-12-12):** Print Screen starts the `SnippingTool` process, which shows a top-level window of class `SnipOverlayRootWindow` titled "Snipping Tool Overlay" about 0.6 s later. The window disappears the moment the capture ends, and the process exits shortly after. So: wait up to about 2 s for that window to appear (not 1 s: it took 0.6 s here), then bring the keypad back once it has gone.

## Window behaviour

- A borderless, always-on-top tool window with `WS_EX_NOACTIVATE`, answering `WM_MOUSEACTIVATE` with `MA_NOACTIVATE`, so clicking it never moves the focus.
- Drag by the ⠿ handle; the position is remembered and kept on screen if monitors change.
- The ◂ arrow collapses the keypad to a small floating icon at the nearest screen edge; clicking the icon expands it.
- × hides it to the tray; clicking the tray icon, or starting DictaPad again, shows it.
- **Tuck away when unused** (collapse after the chosen time without use, hide after the same time again), for OLED screens. Default 10 minutes.
- If the window in front runs as administrator, a click shows a short message saying Windows doesn't allow sending keys there, instead of silently failing.

## Tray menu

```
Show DictaPad
──────────
Size              ▸  Small · Medium · Large
Theme             ▸  Dark · Light · System
Start with Windows ▸ Off · Show keypad · Show minimized icon · Keep hidden in tray
Tuck away when unused ▸ After 5 / 10 / 15 / 30 minutes / 1 hour · Never
☑ Hide during screenshots
──────────
Help              ▸  Check for updates · About DictaPad
──────────
Exit
```

Theme: Dark (default), Light, and System, which follows Windows' light or dark mode. Windows' high-contrast colours are used when high contrast is on.

## Settings storage, install and updates

- Installed copies store settings in `HKCU\Software\DictaPad`; the portable ZIP uses `DictaPad.settings.json` next to the EXE.
- Settings: size, theme, start-with-Windows mode, tuck-away time, hide-during-screenshots, fold-out row open, position.
- Inno Setup installer per user into `%LocalAppData%\Programs\DictaPad`, portable ZIP, GitHub releases with checksums, **Check for updates** verifying the checksum, and `--exit` / `--startup*` command-line switches (see the plan).
- Single instance: starting it again shows the running copy's keypad.

## First step: a throwaway test

Before building the real app, a small test program checks the two things that could break the design:

1. **Do Handy and Hex respond to a Ctrl+Space sent with `SendInput`?** Some global-shortcut listeners ignore keys marked as sent by a program. Test click (toggle) and hold (push-to-talk), with each program.
2. **How to tell when the Windows 11 Snipping Tool's Print Screen capture has finished**, for bringing the keypad back.

**Result (2026-12-12): both pass.** All six Ctrl+Space buttons (three ways of sending, click and hold) worked with Handy and with Hex, so DictaPad sends Ctrl+Space as plain virtual keys (`VK_CONTROL` + `VK_SPACE`), the simplest way. The Print Screen finding is under "Hiding for screenshots". A side finding: Hex shows a window titled `hex-hud` while it's recording, so for Hex the 🎤 key *could* show whether dictation is on. Not in version 1; noted for later.

If (1) had failed, the 🎤 key needs another plan before any other work starts (for example, the owner sets a different shortcut in Handy/Hex, or DictaPad uses a lower-level way of sending keys).

## Left to the builder

- Code layout within the files listed in the plan.
- Exact colours (7:1 text contrast or better), fonts, key widths and the icon.
- Exact repeat and timing values not set above.
- The tray tooltip text and README wording.

## Calls made while writing this up (check these)

- **Theme has a System option**; Dark is the default.
- **Punctuation and Space sent as Unicode characters**, so they come out right on any keyboard layout.
- **Repeat timing follows Windows' own keyboard repeat settings.**
- **Zoom uses the numpad + and − keys**, plus Ctrl+0 for 100%.
- **Fold-out row remembers whether it was open.**
- **The first build is the throwaway test** for Ctrl+Space with Handy/Hex and for spotting the end of a Snipping Tool capture.
