# Changelog

All notable changes to ScreenSketcher are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.1.0]

### Added

- Copy to clipboard with `Ctrl + C` or the toolbar: copies the screenshot with the drawing and hides the overlay.
- Toolbar buttons for undo, redo, clear, copy, save and close; their tooltips name the shortcuts.

### Changed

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
