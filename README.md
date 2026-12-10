# <img src="docs/images/AppIcon.png" width="30" height="30" alt="ScreenSketcher icon"> ScreenSketcher

[![Latest release](https://img.shields.io/github/v/release/Jan-Eric-B/screen-sketcher)](https://github.com/Jan-Eric-B/screen-sketcher/releases/latest)
[![License](https://img.shields.io/github/license/Jan-Eric-B/screen-sketcher)](LICENSE.txt)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)](https://dotnet.microsoft.com/download/dotnet/11.0)
[![Donate](https://img.shields.io/badge/Donate-PayPal-blue.svg)](https://paypal.me/JanEricBe)

A lightweight Windows tool for drawing and highlighting directly on your screen.

Press a hotkey, draw over whatever is on screen, then copy the result to the clipboard or save it as a screenshot. Useful for presentations, demos or explaining something during a call.

<img src="docs/images/Showcase_Drawing.png" alt="ScreenSketcher - Drawing on screen">

Built with WPF, .NET 11 and the MVVM pattern. It lives in the system tray until you need it.

## Features

- **Draw on screen** - Draw directly over anything that is currently visible.
- **Drawing tools** - Brush, highlighter and eraser. Hold `Shift` while dragging the brush or the highlighter for a straight line.
- **Color picker** - Pick any color, including transparency.
- **Adjustable brush size** - Change the size on the fly with `Ctrl + Mouse wheel`.
- **Undo / Redo** - Step back and forth through your strokes.
- **Copy to clipboard** - Copy the screenshot with your drawings and paste it into a chat or an email.
- **Save as PNG** - Save the screenshot together with your drawings (PNG is the only format). The save dialog starts in `Pictures\ScreenSketcher` and then in the folder you used last. A notification confirms the save; click it to show the file in Explorer.
- **Global hotkey** - Open the drawing overlay from anywhere with `Win + Shift + D` (one hand is enough).
- **Starts with Windows** - Optional: choose it during installation, or switch it on and off any time in the tray menu.

<img src="docs/images/Showcase_Toolbar.png" alt="ScreenSketcher - Toolbar and color picker">

## Requirements

- Windows 10 or Windows 11
- No .NET installation needed, the app is self-contained
- The overlay covers one monitor at a time: the one under the mouse pointer

## Installation

1. Download `ScreenSketcher_Setup_X.X.X.exe` from the [Releases](../../releases) page.
2. Run the installer.
3. Launch ScreenSketcher. It appears in the system tray.

Prefer no installer? The [Releases](../../releases) page also has a portable zip with the single `ScreenSketcher.exe`. Each release lists SHA256 checksums in `SHA256SUMS.txt`.

> [!NOTE]
> The installer is not code-signed, so Windows SmartScreen may show a warning on first launch. Click **More info** → **Run anyway**.

## Uninstall

Remove ScreenSketcher under **Settings** → **Apps** → **Installed apps**. If you use the portable exe, close it from the tray icon (menu: **Exit**) and delete the file. Untick **Start with Windows** in the tray menu first, otherwise Windows keeps a startup entry that points to the deleted file.

The single-file exe unpacks the .NET runtime to `%TEMP%\.net\ScreenSketcher` (about 186 MB per version). Old versions' folders are not removed automatically. After uninstalling, you can delete this folder.

## Usage

| Shortcut                | Action                                                    |
| ----------------------- | --------------------------------------------------------- |
| `Win + Shift + D`       | Open or hide the drawing overlay (or click the tray icon) |
| `Ctrl + Mouse wheel`    | Change the brush size                                     |
| `Shift + drag`          | Draw a straight line with the brush or the highlighter    |
| `Ctrl + Z` / `Ctrl + Y` | Undo / redo                                               |
| `Ctrl + N`              | Clear the drawing (`Ctrl + Z` brings it back)             |
| `Ctrl + C`              | Copy the screenshot with your drawings to the clipboard   |
| `Ctrl + S`              | Save the screenshot with your drawings                    |
| `Esc`                   | Hide the overlay (the drawing is kept)                    |

Right-click the tray icon for the menu: **Draw** (same as `Win + Shift + D`), **Start with Windows** (checked when the app starts with Windows) and **Exit**. A left click on the icon opens the overlay. Pointing at the icon shows the hotkey. Windows 11 may keep a new icon in the overflow of the notification area (the arrow next to the clock).

The toolbar at the top of the screen switches between tools, changes the color and has buttons for undo, redo, clear, copy, save and close. Hover over a button to see its shortcut. The toolbar follows the Windows light or dark mode, accent color and contrast theme.

## Known limitations

- The installer is not code-signed, so SmartScreen warns on first launch.
- The overlay covers only the monitor under the mouse pointer.
- Video and animations freeze while you draw, because the overlay is a still screenshot.

## Building from Source

**Prerequisites:**

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Inno Setup 6](https://jrsoftware.org/isinfo.php) (only for building the installer)

```bash
git clone https://github.com/Jan-Eric-B/screen-sketcher.git
cd screen-sketcher
dotnet publish src/ScreenSketcher/ScreenSketcher.csproj -c Release -o publish
```

This produces a self-contained single-file `publish/ScreenSketcher.exe`.

To build the installer, publish first, then compile `setup/setup.iss` (it packages `publish/ScreenSketcher.exe`) with Inno Setup (`iscc setup\setup.iss`). The installer is written to `setup_output/`. The version number is set once, in `src/ScreenSketcher/ScreenSketcher.csproj` (`Version`); the installer reads it from the published exe.

## Roadmap / Future Plans

- **Shapes** - Rectangle, circle and arrow.
- **Text tool** - Add labels to the drawing.
- **Multi-monitor support** - Draw on every connected screen.
- **More brush styles**

## Dependencies

| Library                                                                       | License            | Purpose                  |
| ----------------------------------------------------------------------------- | ------------------ | ------------------------ |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)           | MIT                | MVVM architecture        |
| [H.NotifyIcon.Wpf](https://github.com/HavenDV/H.NotifyIcon)                   | MIT                | Tray icon                |
| [Microsoft.Xaml.Behaviors.Wpf](https://github.com/microsoft/XamlBehaviorsWpf) | MIT                | Used by PixiEditor.ColorPicker |
| [PixiEditor.ColorPicker](https://github.com/PixiEditor/ColorPicker)           | MIT                | Color picker control     |
| [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)  | MIT                | Toolbar icons            |
| [Inno Setup](https://github.com/jrsoftware/issrc)                             | Inno Setup License | Windows installer        |

The license texts of the libraries and the bundled .NET runtime are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), which the installer copies next to the app.

## License

ScreenSketcher is licensed under the **GNU General Public License v3.0**. See [LICENSE.txt](LICENSE.txt) for the full text.
