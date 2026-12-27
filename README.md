# DictaPad

![DictaPad's icon: a blue rounded square holding a small white keypad](docs/icon.png)

DictaPad is a small floating keypad for working **hands off the keyboard** with speech-to-text. Start and stop dictation, fix what was transcribed, and send it, all with the mouse. It never takes the focus, so every key lands in the window you were typing in.

![The two-row keypad in Dark mode, with a blue microphone key, an Awake key, and blue Shift+Enter and Ctrl+Enter labels](docs/keypad-dark.png)

## Get it

Download one of these from the [Releases](https://github.com/motormaroon/DictaPad/releases) page. Both need Windows 10 (version 1703) or later and nothing else.

- **DictaPad-Setup-x.y.z.exe**: installs for you alone, without an administrator prompt, into `%LocalAppData%\Programs\DictaPad`. It adds a Start menu entry and an uninstaller under **Settings > Apps > Installed apps**, and can start DictaPad when you sign in.
- **DictaPad-x.y.z-portable.zip**: just the program. Unzip it anywhere and run `DictaPad.exe`.

The files are not code-signed yet, so Windows SmartScreen may warn the first time you run one: choose **More info**, then **Run anyway**.

## The keys

| Key | What it does |
|---|---|
| 🎤 | Presses **Ctrl+Space** for your speech-to-text program (for example Handy or Hex). A quick click starts or stops dictation in toggle mode; hold it down for push-to-talk. |
| `.` `,` `?` `"` | Types the character, correctly on any keyboard layout. |
| ␣ (space bar) | Types a space. |
| ↶ / ↷ | Undo (Ctrl+Z) / Redo (Ctrl+Y). |
| Awake | Toggle automatic sleep prevention while plugged in. Blue **AC on** means active. **No AC** means enabled but paused until power returns. **AC off** restores normal sleep. Display timeout and manual sleep still work. The toggle resets on exit. |
| 📷 (camera) | Print Screen. DictaPad hides itself first, so it isn't in your screenshot, and comes back when the capture is done. |
| ⌫ | Backspace. Hold it to repeat, like the real key. |
| ⌫ Word | Ctrl+Backspace: deletes the word before the cursor. Repeats while held. |
| Del | Delete. Repeats while held. |
| ↵ | Enter. |
| ⇧ ↵ | Shift+Enter: usually a new line without sending. |
| Ctrl ↵ | Ctrl+Enter: sends in apps that use it. |
| ⋯ | Opens or closes a third row with the less common keys. |

The third row holds the zoom keys, a magnifier with **−**, a magnifier with **+**, and **100%** (Ctrl+Numpad −, Ctrl+Numpad +, Ctrl+0, for zooming browsers and most apps when you sit further from the screen), and the `!` `:` `'` characters.

Keys show a symbol wherever its meaning is obvious, and words only where it isn't (Del, ⌫ Word, Ctrl ↵, 100%).
The **Shift+Enter** and **Ctrl+Enter** labels are blue in the Dark and Light themes, with solid Shift and return arrowheads.

![DictaPad in Light with the third row open: zoom out and zoom in magnifiers, 100%, exclamation mark, colon and apostrophe](docs/keypad-fold-light.png)

Click a key to use it; to cancel a click, move off the key before letting go. The 🎤 and delete keys act as soon as you press them, like real keys.

## Two rows or three

The keypad comes in two shapes: **two rows** (wide and low) or **three rows** (narrower and taller, with typing keys on top, fixing keys in the middle and the Enter keys at the bottom). Switch between them with the small grid button in the top strip, beside the collapse and close buttons. The right edge stays where it is, and DictaPad remembers your choice.

![DictaPad's three-row layout in Dark mode, with the microphone on the left, Awake in the top row, and the blue shortcut labels in the bottom row](docs/keypad-three-rows-dark.png)

## Moving it and putting it away

- **Drag** the keypad by its top strip (the `⠿` dots on the left). It remembers where you leave it.
- The **three squares** in the top strip cycle the key size: Small, Medium, Large, then back to Small. The filled square shows the current size, and the top-right corner stays where it is.
- The **triangle** in the top strip collapses it to a small icon at the nearer side of the screen. Click the icon to bring the keypad back, or drag it to move it.
- **✕** hides it in the tray. Click the tray icon, or start DictaPad again, to bring it back.
- **Left-click the tray icon** to show or hide the keypad: it hides the keypad (or its collapsed icon) when it's on screen, and brings it back when it isn't.
- **Tuck away when unused** keeps the keypad from sitting lit in one place, which can burn into an OLED screen: after the chosen time without use it collapses to its icon, and after the same time again it hides in the tray.

## The tray menu

Right-click DictaPad's tray icon:

| Item | What it does |
|---|---|
| **Show DictaPad** | Brings the keypad back. Left-clicking the tray icon shows or hides it. |
| **Size** | **Small**, **Medium** or **Large** keys. Bigger keys are easier to hit from further away. The three-squares button in the keypad's top strip does the same. |
| **Theme** | **Dark** (the default), **Light**, or **System** to follow Windows' light or dark mode. Every label is 7:1 contrast or better. In Windows' high-contrast mode, DictaPad uses your high-contrast colours. |
| **Start with Windows** | **Off**, **Show keypad**, **Show minimized icon** or **Keep hidden in tray**. |
| **Tuck away when unused** | After **5**, **10** (the default), **15** or **30 minutes**, **1 hour**, or **Never**. |
| **Hide during screenshots** | On by default. Turn it off to keep the keypad in your screenshots. |
| **Help** | **Check for updates**, **Open log** and **About DictaPad**, which shows the version and a link to the project page. |
| **Exit** | Closes DictaPad. |

DictaPad cannot press keys in a window that runs as administrator (Windows does not allow it), and says so if you try.

## Updates

**Help > Check for updates** looks for a newer GitHub release, only when you ask. An installed copy downloads the installer, checks it against the release's `SHA256SUMS.txt`, and installs it; Setup closes DictaPad and starts the new version. A portable copy opens the release page instead.

## Command line

| Command | What it does |
|---|---|
| `DictaPad.exe` | Starts DictaPad, or brings up the keypad of the copy already running. |
| `DictaPad.exe --startup` | Starts with just the tray icon. |
| `DictaPad.exe --startup-visible` | Starts with the keypad showing. |
| `DictaPad.exe --startup-minimized` | Starts with the small floating icon. |
| `DictaPad.exe --exit` | Closes the running copy and waits until it has gone. |
| `DictaPad.exe --self-test` | Runs the built-in checks, writes `DictaPad.self-test.txt` next to the exe, and exits with 0 when all pass. |

## Settings

The portable copy keeps its settings in `DictaPad.settings.json` next to `DictaPad.exe`; keep the file with the program when you move the folder. Installed copies keep them in `HKCU\Software\DictaPad`; uninstalling keeps them for a later install, and deleting that key clears them.

**Start with Windows** is the `DictaPad` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Uninstalling removes it when it belongs to that installation.

## Build it

Everything uses the C# compiler that comes with Windows; there is no SDK to install.

```powershell
.\build.ps1                       # builds DictaPad.exe
.\release.ps1                     # builds the zip, installer and SHA256SUMS.txt into dist\ (needs Inno Setup 6)
.\release.ps1 -Publish            # ...and creates the GitHub release (needs gh)
.\installer\test-installer.ps1    # installs, upgrades and uninstalls a test copy, then checks the results
.\make-icon.ps1                   # redraws DictaPad.ico from src\IconArt.cs, when the icon's look changes
```

The version is set once, in `src\Program.cs`. To redraw the README pictures:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /out:tools\Screenshots.exe /main:Screenshots /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll src\*.cs tools\Screenshots.cs
.\tools\Screenshots.exe docs
```

The design and build plan are in [docs/design.md](docs/design.md) and [docs/plan.md](docs/plan.md).

## License

[MIT](LICENSE). Use, change and share it freely; keep the license notice with any copy.
