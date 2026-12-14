# LayarKiri

Cover the damaged or striped part of a laptop screen with a black strip, so Windows only uses the part of the screen that still works. Use it on any side: left, right, top or bottom, or several at once.

Made by **Sandy Mind** · [sandymind.my.id](http://sandymind.my.id/) · Support development on [Saweria](https://saweria.co/sandymind) ☕

![icon](icon-preview.png)

## How it works
Each covered side is registered with Windows as an *app bar*, the same mechanism the taskbar uses. Windows shrinks the work area, so maximized windows, snapped windows and desktop icons stay inside the good part of the screen.

## Install
1. Download `LayarKiri.exe` from the [latest release](https://github.com/sandymind/layarkiri/releases/latest).
2. Double-click it and choose **Yes** to install. Choose **No** to run it once without installing.
   - If **"Windows protected your PC"** (SmartScreen) appears: click **More info → Run anyway** (the EXE isn't digitally signed yet).
3. Done. LayarKiri is installed for your user only (no admin needed) in `%LOCALAPPDATA%\Programs\LayarKiri`, with shortcuts on the Desktop and Start Menu, and it starts with Windows.

Requires Windows 10 or 11 (uses the .NET Framework 4 that ships with Windows).

## Usage
- The **settings window** opens the first time. Move the **Left / Right / Top / Bottom** sliders until the damaged lines are covered. While the window is open the covered area is **red**; it turns black when you click **Done**. Set a side to 0 to turn it off.
- Open the settings again by double-clicking the tray icon, opening LayarKiri from the Start Menu, or running the EXE again.
- Right-click the tray icon for **Settings**, **About LayarKiri** and **Quit**.
- **About** checks [GitHub Releases](https://github.com/sandymind/layarkiri/releases) for a newer version. Run the downloaded `LayarKiri.exe` and choose **Yes** to update; your settings are kept.
- Uninstall from **Settings → Apps** (LayarKiri).

## Limitations
- The taskbar contents (Start, search, app icons, clock) shift away from a covered left or right side. This works with the Windows 10 taskbar at the bottom or top; the Windows 11 taskbar and vertical taskbars are not shifted.
- Fullscreen apps that accept being resized (for example VLC, borderless games) are shrunk into the safe area. Chrome and Edge fullscreen (F11, YouTube fullscreen) and exclusive-fullscreen games force themselves back to the whole screen and cannot be shrunk.
- If the lines stay visible even on a black area, those pixels are broken in hardware and no software can hide them.

## Build
Run `build.bat`. It uses the C# compiler that ships with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`); the output is `dist\LayarKiri.exe`. `make_icon.py` (needs Pillow) regenerates `icon.ico`.

Command-line options: `--install` (silent install), `--uninstall`, `--portable` (run without the install prompt), `--background` (start without opening settings), `--about`.
