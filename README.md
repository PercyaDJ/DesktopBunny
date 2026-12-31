# DesktopBunny

**A cute little bunny follows your mouse around on your Windows desktop.** It plays with the cursor, washes its face, nibbles a leaf, flops over and falls asleep.

![The bunny's gestures](docs/bunny.gif)

Free, offline, no account, no installation.

## Install

**[Download DesktopBunny.zip](https://github.com/PercyaDJ/DesktopBunny/raw/main/download/DesktopBunny.zip)** (6 MB, 64-bit Windows)

1. Right-click the ZIP, then **Extract all**.
2. Open the folder and double-click `DesktopBunny.exe`.
3. If Windows shows a blue warning, click **More info**, then **Run anyway**.

The warning appears because the program has no paid signature. If your antivirus reports a virus, do not run it. If Smart App Control is turned on in Windows, it may block the program.

## Use

| To | Do this |
|---|---|
| Pet the bunny | Leave the mouse on it for half a second |
| Change its size, pause it or start it with Windows | Right-click its icon near the clock |
| Close it | Same menu, **Quit** |
| Remove it | Untick **Start with Windows**, quit, delete the folder |

The bunny hides by itself while a movie or a game is in full screen. The menu is in French when Windows is in French, and in English otherwise.

## Privacy and security

- No network code, no keyboard reading, no screen capture, no administrator rights.
- It only writes its size setting in its own folder, and a Startup shortcut if you ask for it.
- Tested on Windows 11. Designed for Windows 10 too, but not tested there yet.
- Check your download with [SHA256SUMS.txt](download/SHA256SUMS.txt).

## Build it yourself

Double-click `build.cmd`. It uses the C# compiler already included in Windows, runs the tests and creates `out\DesktopBunny.zip`. Nothing to download.

| Folder | Content |
|---|---|
| `src` | The program |
| `tests` | Automatic tests |
| `art` | Python scripts that draw the bunny, only needed to change its look |

## License

[MIT](LICENSE)
