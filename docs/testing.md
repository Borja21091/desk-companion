# Checks on real systems

The unit tests and the simulator run anywhere (`dotnet test`, `tools/SimPreview`). The native code for Windows and macOS can only be checked on those systems; these are the checks to do before a release.

## Windows

Install with `DeskCompanion-Setup-<version>.exe` on Windows 11 (or run the portable `DeskCompanion-<version>.exe`). None of this could be run on Linux.

1. **First start:** settings open once; the tray icon appears; the companion comes within 15 seconds.
2. **Look:** edges are clean on light and dark wallpaper; no black box around the companion.
3. **Click-through:** clicks beside the companion, inside its window but on transparent pixels, reach the app below.
4. **Focus:** type in Notepad while clicking, petting, and dragging the companion. No key press is lost. It is not in Alt+Tab or the taskbar.
5. **Call:** tray click, tray menu, and Ctrl+Alt+Shift+C. Set the hotkey to one that another program uses; settings show a warning.
6. **Window tops:** it jumps or climbs onto a window, rides a slow drag, and falls on a fast drag, minimise, close, or when another window covers the edge. Feet touch the edge exactly.
7. **Corners:** hanging paws stay outside the window's side; the corner is at the right place for adult and young, left and right.
8. **Screens:** two monitors with different scaling (100% and 150%); it crosses where the floors line up. Unplug one monitor while it is there.
9. **Auto-hidden taskbar:** it walks on the bottom of the screen.
10. **Quiet:** a fullscreen video or game and a PowerPoint show make it vanish and prevent visits; an explicit call works over a fullscreen browser. Lock the screen.
11. **Play:** pet, drag and drop, treat, ball, bed (place, drag, sleep, remove, still there after a restart).
12. **Cursor play:** rest the cursor near it on the same height.
13. **Caret:** type in Notepad beside it; it moves when the caret goes below it. Some apps do not report a caret.
14. **Settings:** every option for cat, kitten, dog, and puppy; size 0.5x, 1x, 1.5x, 2x, 4x; export and import.
15. **Ghost option:** all clicks pass through.
16. **Start with the computer:** on, sign out and in; off, again.
17. **Load:** Task Manager after 10 minutes. Targets: under 1% CPU at rest, under 200 MB.

## Added on 2026-12-02

18. **Icon:** the paw-heart icon in the tray, the settings window, and the exe in Explorer.
19. **Right click:** on a companion (goes away), on a ball, treat, bed, post, or box (put away). No context menu of another app opens.
20. **Throw:** drag the ball and let go while moving; it flies. A dog brings it back near the cursor. Drop a toy at the left or right edge of the screen; it is put away.
21. **Several companions:** make a second profile, call both from Companions. Both are shown; they greet or play tag now and then. Right-click one.
22. **Furniture:** scratching post and box from Furniture; the cat scratches and climbs into the box. Restart: they are still there.
23. **Tricks:** each trick from Companions, a companion, Tricks. Ask a companion that is away: it comes and does it.
24. **Laser pointer:** it chases the dot along the taskbar and onto windows; a star shows a catch. It stops after two minutes without moving the mouse.
25. **Focus timer:** start; it sleeps; the tray shows minutes left; at the break it wakes with a cup bubble. Stop.
26. **Reminders:** add one for two minutes from now. A companion brings a note with the text near the cursor. Click the note. Accents and other letters show correctly.
27. **Typing:** type in Notepad; it sits and taps along. Scroll with the wheel: this can also count as typing (Windows reports only the time of the last input).
28. **Idle:** leave the PC for three minutes; it falls asleep. Move the mouse; it wakes up.
29. **Window drag:** drag a window; it watches it and may jump onto it.
30. **Statistics:** the Stats tab after some use; still there after a restart.
31. **Pictures in lists:** in Settings, the lists for preview, species, age, ears, coat, pattern, bed, add-ons, and temperament show a small picture beside each name. Change a colour, open the coat list again: the pictures use the new colour.
32. **Installer:** `DeskCompanion-Setup-<version>.exe` installs without an administrator prompt, also on a managed PC. Start menu entry and optional desktop shortcut work; the app starts from `%LOCALAPPDATA%\Programs\Desk Companion` and nothing is unpacked into `%TEMP%\.net`. Installing a newer version over it works with the app running. Uninstall from Settings, Apps: files, shortcuts, and start-with-computer are removed; settings in `%AppData%\DeskCompanion` stay.
33. **Hats and breeds:** Head "None" shows no hat in December; "Seasonal" shows the Santa hat. Each breed offers its own patterns, and each pattern looks different.

## macOS

Use the build for your Mac's processor. None of this could be run on Linux; the native code has never run on a Mac.

1. **First start:** allow the app in System Settings, Privacy & Security. Note the exact message that macOS shows. No Dock icon; the menu bar icon appears; settings open once.
2. **Look:** transparent around the companion; pixels are sharp on a Retina screen.
3. **Click-through:** clicks beside the companion reach the app below; clicks on it do not.
4. **Focus:** type in TextEdit while clicking, petting, and dragging it. The front app stays active.
5. **Call:** menu and Ctrl+Option+Shift+C.
6. **Position:** it stands on top of the Dock; also with the Dock hidden or at a side, and on a second screen above, below, left, and right of the main one.
7. **Window tops and corners:** as in the Windows list. No permission prompt may appear.
8. **Spaces:** it is on all desktops; it is not over fullscreen apps; Mission Control leaves it alone.
9. **Quiet:** fullscreen video, lock screen.
10. **Play and settings:** as in the Windows list. The caret is not tracked on macOS.
11. **Start with the computer:** on, sign out and in; off, again.
12. **Load:** Activity Monitor after 10 minutes.
13. **Intel Mac** (if available): start, position of screens and windows (it uses a different call convention).
14. **Added on 2026-12-02:** items 18 to 30 of the Windows list. Right click uses the right-click counter of macOS: check that a right click on a companion sends it away and that no menu of the app below opens.
15. **Typing on macOS:** the key-press counter (`CGEventSourceCounterForEventType`) may stay at zero without the Input Monitoring permission. If the companion never taps along while you type, tell me; the app does not ask for that permission.

## Updates

1. Install the previous release, publish a newer one, and choose **Check now** in Settings → About: the tray shows "Update to x.y.z".
2. **Update** on Windows: the app quits, the installer runs silently, and the new version starts; the desktop-shortcut choice is kept.
3. **Update** on macOS: the app quits and reopens as the new version, without a Gatekeeper prompt.
4. The portable exe shows "Version x.y.z is out" and opens the release page.
5. "Skip this version" hides the tray item until the next release. Turning the check off stops it.
6. **Automatic (default):** with an older version running and no companion out, the new version downloads, installs, and starts within a minute or two of being found; the tray tooltip says "Desk Companion was updated to x.y.z". With a companion out, it waits until the companion leaves. With the settings window open, it waits until it is closed.
