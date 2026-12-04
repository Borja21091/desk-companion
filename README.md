<p align="center">
  <img src="docs/images/icon.png" width="96" alt="">
</p>

<h1 align="center">Desk Companion</h1>

<p align="center">
  <b>A companion that lives on your desktop.</b><br>
  A pixel-art cat or dog that walks on your taskbar, naps on your windows, and comes to say hello now and then.
</p>

<p align="center">
  <a href="https://github.com/Borja21091/desk-companion/releases/latest"><img src="https://img.shields.io/github/v/release/Borja21091/desk-companion?label=download" alt="Latest release"></a>
  <a href="https://github.com/Borja21091/desk-companion/actions/workflows/ci.yml"><img src="https://github.com/Borja21091/desk-companion/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <img src="https://img.shields.io/badge/Windows%2011%20%7C%20macOS%2014%2B-informational" alt="Windows 11 and macOS 14 or later">
  <a href="LICENSE"><img src="https://img.shields.io/badge/licence-MIT-green" alt="MIT licence"></a>
</p>

<p align="center">
  <img src="docs/images/hero.gif" width="800" alt="A cat climbs onto a window corner while a dog fetches a ball on the taskbar">
</p>

## What it does

Your companion lives on the edges of your screen: the taskbar (or the Dock) and the tops of your windows. It walks, climbs, jumps, grooms, plays, and naps, and it goes away again after a while. You can call it whenever you like. It never takes the keyboard focus, never moves your cursor or your windows, and clicks pass straight through the empty space around it.

<table>
  <tr>
    <td align="center"><img src="docs/images/tricks.gif" width="360" alt="A dog rolls over and gives a paw"><br><b>Tricks</b>: sit, paw, roll over, speak, spin, fetch</td>
    <td align="center"><img src="docs/images/friends.gif" width="360" alt="A cat and a puppy play tag"><br><b>Friends</b>: several companions greet, play tag, and nap together</td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/laser.gif" width="360" alt="A cat chases a red laser dot onto a window"><br><b>Laser pointer</b>: chase the red dot all over the desktop</td>
    <td align="center"><img src="docs/images/furniture.gif" width="360" alt="A cat scratches a post and sits in a cardboard box"><br><b>Furniture</b>: scratching post, cardboard box, and a bed of its own</td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/parachute.gif" width="360" alt="A cat floats down by parachute and a puppy jumps off a window with one"><br><b>Parachute</b>: long falls end gently, and some visits drop in from the sky</td>
    <td align="center"><img src="docs/images/sleep.gif" width="280" alt="A cat curls up in its bed"><br><b>Naps</b>: five ways to fall asleep, four ways to sleep</td>
  </tr>
  <tr>
    <td align="center" colspan="2"><br>✏️ <b>Reacts to you</b>: taps along while you type, watches windows you drag, peeks over window edges, and naps when you leave the computer.<br><br>⏰ <b>Focus timer and reminders</b>: it sleeps while you work, wakes you for the break, and brings notes at the times you set.</td>
  </tr>
</table>

## Make it yours

Cat, kitten, dog, or puppy. Pick a breed, a coat pattern, any colours, eye colours (odd eyes too), floppy or pointed ears, a size from 0.5x to 4x, and a temperament from lazy to rascal.

<p align="center"><img src="docs/images/breeds.png" width="800" alt="Seventeen breeds of cats and dogs"></p>

Dress it up with a collar, bow tie, bandana, glasses, or a hat. Choose "Seasonal" and it wears a Santa hat in December and a pumpkin at the end of October.

<p align="center"><img src="docs/images/addons.png" width="800" alt="A cat wearing each of the add-ons"></p>

Everything is set in one window, with a live preview:

<p align="center"><img src="docs/images/settings.png" width="700" alt="The settings window with the breed list open"></p>

## Download

Get the latest version from the **[releases page](https://github.com/Borja21091/desk-companion/releases/latest)**.

| System | File |
| --- | --- |
| Windows 11 (64-bit) | `DeskCompanion-Setup-x.y.z.exe` (installer), or `DeskCompanion-x.y.z.exe` (portable) |
| macOS 14 or later, Apple silicon (M1 and later) | `DeskCompanion-x.y.z-osx-arm64.zip` |
| macOS 14 or later, Intel | `DeskCompanion-x.y.z-osx-x64.zip` |

### Windows

Run the installer. It installs for your user only, so it needs **no administrator rights** (it also works on many work and university PCs), and it adds Desk Companion to the Start menu. Remove it any time from Settings → Apps.

The app is not code-signed, so Windows SmartScreen may say it protected your PC. Click **More info → Run anyway**.

### macOS

Unzip the file and move **Desk Companion** to Applications. The app is not notarised by Apple, so the first time macOS refuses to open it: open **System Settings → Privacy & Security**, scroll down, and click **Open Anyway**. Desk Companion lives in the menu bar, not in the Dock.

If macOS says the app "is damaged and can't be opened", it is the download quarantine, not a broken app. Run this once in Terminal, then open it again:

```bash
xattr -dr com.apple.quarantine "/Applications/Desk Companion.app"
```

## Using it

| To | Do this |
| --- | --- |
| Call it or send it away | Click the tray icon (Windows), use the tray menu, or press **Ctrl+Alt+Shift+C** (you can change it). Right-click a companion to send it away. |
| Pet it | Rest the cursor on it for a moment, then stroke. A click works too. |
| Carry it | Press and drag. Let go and it lands on whatever is below. |
| Play | Tray menu: give a treat, throw a ball, or turn on the laser pointer. Flick the ball with the mouse to throw it again. |
| Put toys away | Right-click a toy, drop it at the edge of the screen, or choose **Pick up toys**. |
| Ask for a trick | Tray menu → Companions → a companion → Tricks. Cats sometimes decline. |
| Focus | Tray menu → Start focus timer (25 minutes of work, 5 of break; you can change both). |
| Change anything else | Tray menu → Settings. |

## Updates

Desk Companion keeps itself up to date. Once a day it asks this repository whether there is a new version. If there is, it downloads it in the background, checks it against the release's SHA-256 checksums, and installs it the next time no companion is out. The app then starts again by itself, and the tray tooltip says it was updated.

Prefer to decide yourself? In Settings → About choose **Ask before installing** (the tray then shows **Update to x.y.z**) or **Don't check**. The portable exe cannot replace itself: it tells you about a new version and opens the download page.

## Privacy

- The only network requests are the daily update check to GitHub and, when there is a new version, its download. Both can be switched off. It sends no information about you or your computer.
- Typing reactions use only how many keys were pressed, never which keys.
- Settings and statistics stay on your computer: `%AppData%\DeskCompanion` on Windows and `~/Library/Application Support/DeskCompanion` on macOS.

## FAQ

**It doesn't show up.** It comes on its own every few minutes; to see it now, press Ctrl+Alt+Shift+C or click the tray icon. It stays hidden while a full-screen app or a presentation runs, and during quiet hours if you set them.

**Can I have more than one?** Yes. Add companions in Settings; "At the same time" sets how many may visit on their own, and you can call the others from the Companions menu.

**Will it get in the way?** It walks on the edges of windows, not over their contents, and on Windows it moves away from the text cursor. Turn on **Ghost** in Settings → Behaviour and every click goes straight through it.

**How much does it use?** It sleeps between visits and updates only as often as it needs: 30 times a second while moving, much less while resting.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download). Redrawing the sprites also needs Python 3 with NumPy and Pillow.

```bash
dotnet test                                        # unit tests
dotnet run -c Release --project tools/SimPreview   # 24 simulated hours on a fake desktop
tools/publish.sh                                   # builds for Windows and macOS into dist/ (the installer needs NSIS)
python3 art/generate.py                            # redraws all sprites (the results are in the repository)
```

- `art/` draws every sprite from code: no images are hand-painted or taken from elsewhere.
- `src/DeskCompanion.Core` holds the companions' behaviour, with no operating-system code, so it is tested on any system.
- `src/DeskCompanion` is the app: tray and settings ([Avalonia](https://avaloniaui.net)), with native sprite windows for Windows and macOS.
- `docs/testing.md` lists the checks that need a real Windows PC or Mac. `docs/design.md` explains how it works.

To publish a release, add the version to `CHANGELOG.md` and push a tag such as `v0.3.1`; GitHub Actions builds and publishes everything.

## Licence

[MIT](LICENSE)
