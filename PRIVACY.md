# Privacy and local data

The organizer reads folders you select. Include subfolders and Watch are optional. Watch ends when you stop it or close the app.

Image recognition, document reading, search and duplicate detection run on the PC. The app has no account, telemetry client, external inference API or background model service. The company link opens the [Convergence Development website](https://convergence-development.com/) in your browser. Files in synced folders remain subject to your sync provider.

## What stays on disk

The Windows account running the app stores its records under `%LOCALAPPDATA%\Convergence Development\Organizer`. The app uses [Windows data protection](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.protecteddata) for these records.

| Item | Contents |
| --- | --- |
| History | Original paths, new names, groups, timestamps, sizes, file fingerprints and restore status. |
| Saved presets | Folder paths, filters, rules and naming choices that you save. |
| Remembered corrections | Short edited labels, a matching type and thumbnail fingerprints when enabled. |
| Incremental processing | File paths, sizes and modification times for runs with the new-files filter enabled. |

Search results and recognized text are held in memory. A generated filename can include text recognized in a file. Sensitive-content warnings can miss private information. Review filenames before sharing them. **Categories only** avoids copying screenshot headings.

Exported CSV reports contain paths in plain text in the location you choose. The Explorer shortcut, if enabled, adds a folder command to the current user's registry. Disable it under **Advanced → Automation** before moving or deleting the app.

## Remove local data

Forget label corrections in **Advanced → Naming** and remove saved presets in **Advanced → Presets**. To remove all local records, first finish any needed undo operations, close the app and remove the local data folder listed above. This removes your undo history. It does not reverse previous file changes or remove exported reports.

Never post private screenshots, personal paths, history files or full reports in public issues. Use synthetic examples.
