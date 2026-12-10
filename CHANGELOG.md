# Changelog

All notable changes to ScreenSketcher are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0]

### Added

- Tray menu with Draw, Start with Windows and Exit. Start with Windows can be switched at any time and shares one setting with the installer's startup task.
- The tray tooltip names the hotkey.
- A tray notification after saving (click it to show the file in Explorer) and after copying.
- Copy to clipboard with `Ctrl + C` or the toolbar: copies the screenshot with the drawing and hides the overlay.
- Toolbar buttons for undo, redo, clear, copy, save and close; their tooltips name the shortcuts.

### Changed

- The save dialog starts in `Pictures\ScreenSketcher`, then in the folder last used while the app runs. The suggested name is `ScreenSketch_yyyy-MM-dd_HH-mm-ss.png`.
- The installer starts the app with Windows through the per-user `Run` registry value instead of a Startup folder shortcut, and removes that old shortcut when upgrading.
- Message boxes carry the app name, belong to the overlay when it is showing, and no longer show technical error text; details go to the error log.
- The toolbar has the Windows 11 look and follows the light or dark mode, accent color and contrast theme.
- Strokes are smoothed.
- The drawing-mode frame uses the accent color instead of red.
- Clearing the drawing (`Ctrl + N`) can be undone.
- The overlay now draws on a frozen screenshot of the monitor under the mouse pointer.
- The installer installs the 64-bit app and requires Windows 10 version 1809 or later.
- The installer closes a running ScreenSketcher before upgrading.
- The installer ships the license and the third-party notices.
- The app and installer carry version and publisher metadata.

### Fixed

- Only one instance of the app can run at a time.
- Errors are logged instead of crashing the app.
- Cancelling the save dialog no longer clears the drawing.
- Undo and redo follow every stroke change, including erasing.
- Brush, highlighter and eraser settings stay correct when switching tool, color or size.
- The overlay is created and closed by the app, which removes duplicate windows.
- The global hotkey is registered reliably.
- The tray icon is loaded from the exe.
- The brush and highlighter buttons show their own icons (they were swapped).

[Unreleased]: https://github.com/Jan-Eric-B/screen-sketcher/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/Jan-Eric-B/screen-sketcher/compare/v0.0.2...v0.1.0
