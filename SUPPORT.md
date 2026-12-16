# Help with Convergence File Organizer

[Download the latest EXE](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest/download/ConvergenceFileOrganizer.exe) · [User guide](docs/guide.md) · [Privacy](PRIVACY.md)

## Get started

Download **ConvergenceFileOrganizer.exe** under [Releases](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest). The source archives are for building the app. Put the EXE in a folder where you plan to keep it and open it. The model is already inside.

The **Runs on this device** button in the lower right shows the version and credits. The tested desktop configuration is Windows 11 x64 with .NET Framework 4.8.1. This release is unsigned. If Windows warns you about the file, check the [source and checksum](docs/windows.md#verify-a-download). A matching checksum confirms that the bytes match the published copy. It cannot prove who signed a file. Follow your device's security policy.

## Common questions

| What happened? | What to try |
| --- | --- |
| The app suggested a broad label or a name like `Capture 081232.png`. | Use **Smart labels** and inspect **Needs review** or **Time fallback** in Preview. The app can use visible headings. If none are readable, edit the name in the list. |
| The date looks wrong. | Hover over the dimensions in Preview or look at **Date source** in the CSV. Without capture metadata or a recognizable date in the filename, the app uses the last modification date. |
| Some files are missing. | Check the selected mode, **Include subfolders**, exclusions, age and new-file filters. Make cloud placeholders available locally. Review the report for skipped paths. |
| A document kept its original name. | **Clean names** only adjusts spacing. Choose **Read document** for content labels. It checks the first PDF page, supported DOCX text and plain text. [Reading limits](docs/guide.md#search-and-folder-statistics) |
| I only want to sort my Downloads folder. | Turn off **Auto name**, turn on **Organize by** and select **Category**. Preview a few loose files first. Keep applications and project folders together. |
| My checkboxes reset when I closed the app. | Use **Advanced → Presets** to save a setup. Load that preset for the next run. |
| Files on a network drive cannot be recycled. | Recycling requires a local fixed drive. If Windows denies access, check the original path and the Recycle Bin before trying again. |
| I moved a folder and the app cannot undo the run. | Undo checks the current file and the original destination. Undo newer changes first. It skips changed files and occupied destinations. Keep your original backup. |

## Recover a file

1. Stop any running batch or folder watcher.
2. For a rename or move, open **History**. Select the run, review the paths and choose **Undo selected** or **Undo run**.
3. For a recycled duplicate or empty folder, open the Windows **Recycle Bin**, check the original location and choose **Restore**. The app does not empty the bin.

## Update or remove the app

Close the app before replacing the EXE. If you use the optional Explorer shortcut, remove it in **Advanced → Automation** before changing the EXE location. Save the new EXE in its permanent location before adding the shortcut again.

To uninstall, remove that shortcut if enabled, close the app and remove the EXE. [Local records](PRIVACY.md#remove-local-data) stay with the Windows account. Removing those records also removes saved undo history.

## Report a problem

[Open a bug report](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/issues/new?template=bug.yml) or [suggest a feature](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/issues/new?template=feature.yml). Include the app version, Windows version, selected options, and steps using invented examples. Keep real screenshots, folder paths and CSV reports private. For security concerns, see [Security](SECURITY.md).
