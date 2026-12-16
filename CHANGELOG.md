# Changelog

## [3.0.4](docs/releases/3.0.4.md) · December 16, 2026

* The Convergence logo and loading dots animate while the main window opens. Removed the fixed startup wait.
* The loading card respects the Windows animation setting and can be dismissed with a click.
* An unavailable Windows profile path can no longer produce a relative folder suggestion.

## [3.0.3](docs/releases/3.0.3.md) · December 16, 2026

* Renamed the app to Screenshot File Organizer and the executable to `ScreenshotFileOrganizer.exe`.
* Kept the existing history, presets and saved corrections. The new build can remove an older Explorer shortcut.
* Updated the download links, release titles and Windows package checks.

## [3.0.2](docs/releases/3.0.2.md) · December 16, 2026

* Moved the always-on-top control to the top left and replaced its text with a pin. The pin starts upright and tilts when unpinned.
* Added a state description for screen readers and refreshed the GitHub screenshots. Startup can now finish even when Windows pauses animations.
* Preview now leaves potentially sensitive files unchecked during bulk selection. The app checks the source file again after writing undo history.
* Reduced false matches between screenshots with the same toolbar.
* Duplicate numbers now come before long date suffixes. A time such as `08-09-10` after a full date is read as a clock.

## [3.0.1](docs/releases/3.0.1.md) · December 16, 2026

* New screenshot-folder icon for Windows, with matching artwork in the app.
* Repositioned the Convergence mascot’s eyes and smile.
* Added model integrity checks, a Windows build workflow, screenshots, build instructions and third-party credits.

## 3.0 · December 16, 2026

* Added duplicate review, comparison overlays, protected keepers and explicit Recycle Bin confirmation.
* Added local search, document naming, multi-folder processing, privacy flags and saved undo history.
* Added naming formats, opt-in correction memory, presets, rules, archive options and folder watching.

## Earlier builds

The original screenshot organizer introduced local PE-Core labels, Windows OCR, an optional date suffix, separate Downloads and Documents modes, and recursive folder scanning.
