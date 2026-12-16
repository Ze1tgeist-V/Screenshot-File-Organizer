<div align="center">
  <img src="docs/images/organizer.png" width="108" alt="Peach folder with a framed landscape">
  <h1>Convergence File Organizer</h1>
  <p>Give screenshots short names, sort a messy Downloads folder and compare duplicate files on Windows.</p>
  <p><strong><a href="https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest/download/ConvergenceFileOrganizer.exe">Download for Windows</a></strong> · <a href="https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases">Releases and checksums</a> · <a href="docs/guide.md">User guide</a> · <a href="https://convergence-development.com/">Convergence Development</a></p>
  <p>Portable EXE · Offline recognition · No account or API key</p>
</div>

<p align="center"><img src="docs/images/home.png" width="700" alt="Screenshot Organizer showing Auto name enabled and Include date, Include subfolders and Organize by turned off"></p>

## First run

1. Download **ConvergenceFileOrganizer.exe** and open it. The EXE includes the recognition model.
2. Choose **Screenshots**, **Downloads** or **Documents**. Browse to a folder or drag it into the window.
3. Select **Preview**. Check the suggested names and destinations, edit a label or uncheck individual files.
4. Select **Apply changes**. Review the report, save a CSV or undo the run. **History** can restore individual changes after a restart.

**Run** applies changes directly. Try Preview on a few copies first. Only Auto name starts checked. Turn it off and select Organize by to sort files without changing their names.

Tested on Windows 11 x64 with .NET Framework 4.8.1. The portable binary is unsigned. Check the [release checksum](docs/windows.md#verify-a-download) before opening it. Windows text recognition depends on the languages installed on your PC.

## What can it organize?

| Choose | Example | Useful settings |
| --- | --- | --- |
| Screenshots | `Screenshot (12).png` → `Discord Voice Settings.png` | Read visible headings, use a broad category or include a date, such as `Discord Voice Settings 26-12-16.png`. Group by app, game, content, resolution or ten-minute window. |
| Downloads | `Trip_receipt.pdf` → `Documents\Trip receipt.pdf` | Clean filenames and group recognized files into folders such as Documents, Installers, Images or Archives. Unfinished downloads are skipped. |
| Documents | `Scan.pdf` → `Invoice\Acme Labs Invoice.pdf` | Choose Read document and group by Content. The app can recognize common document types in PDF first pages, DOCX files and text. |

Examples depend on the selected options and what the app can read. Use the **Needs review** and **Sensitive** filters to check guesses. Avoid moving installed applications, project dependencies or other files that must stay together.

## Find duplicates

Open **Find duplicates** independently of Run. Compare the filenames, locations, dimensions and sizes side by side. A protected keeper stays in each group. **Select exact copies** selects extra files with identical content. Visually similar images require individual selection. Use **Highlight differences** to see what changed and **Review list** to check the complete selection.

<p align="center"><img src="docs/images/duplicates.png" width="650" alt="Comparison of an original screenshot and an identical backup with only the backup selected for recycling"></p>

**Recycle selected** asks for confirmation. The app verifies the keeper and selected file again, then asks Windows to recycle the copy. There is no permanent deletion fallback. Recover recycled items through the Windows Recycle Bin.

> [!IMPORTANT]
> The test environment denied the native Recycle Bin operation. Both sample files remained present. Successful recycling and restoration still need verification on a standard Windows desktop. This also affects empty-folder cleanup. [Test results and limitations](docs/verification.md)

## Find a file or automate a routine

* **Search & stats** searches filenames and readable text, shows the largest files first, estimates duplicate bytes and lists empty subfolders when recursion is enabled.
* **Advanced → Folders** adds more roots, exclusions, age limits and monthly archives. Include subfolders preserves each file’s existing parent structure.
* **Advanced → Naming** can keep meaningful names, include the original filename, choose a separator or reuse short corrections from Preview.
* **Advanced → Rules** checks names, extensions, readable text, size or age. The first match wins. **Presets** save the setup.
* **Advanced → Automation** watches for new arrivals while the app stays open. It starts off and never recycles files. An optional File Explorer shortcut opens the selected folder.

## How recognition works

The app combines Windows OCR, title and filename rules, a small layout classifier and a quantized version of [Meta PE-Core-T16-384](https://huggingface.co/facebook/PE-Core-T16-384). It ranks a fixed vocabulary of visual labels. Specific names such as a game or an editor tab often come from text visible in the screenshot. A time-based name is the fallback when evidence is weak.

Recognition runs on the PC. No external AI service receives your files. History contains paths and fingerprints. Exported CSV files can reveal names and locations. [Privacy and local storage](PRIVACY.md) · [Models, attribution and source links](docs/models.md)

## Project links

[Build and test on Windows](docs/windows.md) · [Release history](CHANGELOG.md) · [Report a bug](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/issues/new/choose) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md)

Developed by [Convergence Development](https://convergence-development.com/). See [project rights](RIGHTS.md) and [third-party notices](THIRD_PARTY_NOTICES.md).
