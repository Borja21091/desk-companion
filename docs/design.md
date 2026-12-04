# How Desk Companion works

## Parts

- **`art/`** draws every sprite with Python and NumPy from signed-distance shapes. Frames are 160×160 with the ground line at y = 120, so paws can hang over a window corner. Each pixel stores a palette slot, a marking value (for coat patterns), and one plane per add-on; colours are applied by the app. `generate.py` writes the packed sprite sets to `src/DeskCompanion.Core/Assets` and reference renderings for the tests.
- **`src/DeskCompanion.Core`** has no operating-system code. `Sprites/` colours and scales frames; `Profiles/` holds settings, breeds, reminders, and saved state; `Behaviour/` the needs, the utility brain, and the visit scheduler; `World/` the desktop model (screens, windows, platforms), the companions and their scripts, and the props; `Updates/` the release check.
- **`src/DeskCompanion`** is the app: Avalonia for the tray and the settings window, and native sprite windows (`Platforms/`): Win32 layered windows on Windows, non-activating `NSPanel`s on macOS. Sprite windows never take the focus, and clicks on transparent pixels pass through.
- **`tools/SimPreview`** runs hours of simulated time on a changing fake desktop and reports stuck, lost, or overlong visits. **`tools/Showcase`** records the README's GIFs from the real simulation.

## Behaviour

- Companions stand on platforms: the bottom of each screen's work area, and the visible parts of window top edges (maximised windows and covered parts excluded). They ride windows that move slowly and fall when a window moves fast, closes, or is covered.
- Each companion has needs (rest, hunger, boredom, affection) that only bias choices. The brain scores actions by weight × temperament × needs, with cooldowns; the time of day shifts energy. Each action is a script (an iterator) that runs one step per tick.
- Visits: companions come on their own every few minutes (rare, normal, often), up to a set number at once, and leave after a while. Calling one always works, also during quiet hours. Full-screen apps, presentations, and a locked screen hide them.
- A fall longer than 280 px (times the size) opens a parachute after a short free fall: the companion sinks at about 95 px/s and drifts a little. The canopy is a prop drawn in the add-on colours whose lines end at the paws of the `chute` animation. One in five own visits floats in from the top of the screen.
- Several companions on the same edge may greet, play tag, or nap together.
- Breeds (`Breeds.cs`) list the coat patterns that suit them, each with matching colours; a mixed breed per species has every pattern.

## Updates

- The app asks `api.github.com/repos/Borja21091/desk-companion/releases/latest` one minute after start and then once a day. Only release files of this repository are accepted.
- By default a newer version is downloaded as soon as it is found and installed at a quiet moment (`UpdatePolicy`): every companion has been away for 30 s, and the settings window, focus timer, laser, and reminder notes are not in use. After a day of waiting it also installs when the computer has been idle for five minutes. With "Ask before installing" the tray offers the update instead.
- A download is checked against the release's `SHA256SUMS.txt` before it is used. On Windows the installer runs as `Setup.exe /S /UPDATE`: it waits for the app to quit, installs, and starts the new version. On macOS the app bundle is replaced after the app quits. The portable exe only points to the release page.
- Releases are built by `.github/workflows/release.yml` when a `v*.*.*` tag is pushed; the notes come from `CHANGELOG.md`.
