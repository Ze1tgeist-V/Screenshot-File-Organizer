<div align="center">
  <img src="docs/images/organizer.png" width="84" alt="">
  <h1>Screenshot File Organizer</h1>
  <p>Rename screenshots, sort downloads and documents, and find duplicate files on Windows.</p>
  <p><strong>Your files stay private. Everything runs locally on your PC.</strong><br>
  The organizer works without connecting to the internet. It never uploads your files or sends usage data.</p>
  <p>
    <a href="https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest/download/ScreenshotFileOrganizer.exe"><img src="docs/images/download-windows.svg" width="284" alt="Download Screenshot File Organizer for Windows (.exe)"></a><br>
    <sub>Portable EXE · <a href="#how-screenshots-get-their-names">Meta PE-Core Tiny included</a> · No installer or account required</sub>
  </p>
  <p><a href="#system-requirements">System requirements</a> · <a href="docs/guide.md">User guide</a> · <a href="PRIVACY.md">Privacy</a> · <a href="https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest">Release notes</a></p>
</div>

<p align="center"><img src="docs/images/home.png" width="520" alt="Screenshot File Organizer with the top-left pin on, Smart labels selected and Discord Voice Settings.png as the suggested name"></p>

## How screenshots get their names

With **Smart labels** on, the app uses a compact version of [Meta’s PE-Core Tiny](https://huggingface.co/facebook/PE-Core-T16-384) to match screenshots against 225 categories, including an “unknown” option. Windows text recognition reads visible titles and headings to make the names more specific.

For instance, a settings page might become `Discord Voice Settings.png`. If there’s too little detail, the app can use a time-based name. You can edit suggestions in **Preview**.

[Model details and sources](docs/models.md)

## System requirements

| Component | What to expect |
| --- | --- |
| Windows | [Tested on Windows 11 x64](docs/verification.md) with .NET Framework 4.8.1. |
| Hardware | Windows ML runs the model on your CPU during a scan. No dedicated graphics card is required. |
| Storage | About 8.6 MB for the portable EXE, including the model. Allow extra space for local history. |
| Text recognition | Windows OCR uses the languages installed on your PC. The naming rules work best with English text. |

The EXE is unsigned. [Verify your download](docs/windows.md#verify-a-download) before opening it.

## Get started

1. Choose **Screenshots**, **Downloads** or **Documents** and select a folder.
2. Select **Preview** to check names and destinations. Uncheck files you want to leave alone.
3. Select **Apply changes**. Use **History** to undo moves and renames.

**Run** applies changes immediately. To sort without renaming, turn off **Auto name** and choose **Organize by**.

[**Find duplicates**](docs/guide.md#find-duplicates) lets you compare copies side by side and choose which to keep. It asks for confirmation before sending anything to the Windows Recycle Bin.

---

<p align="center">
  <a href="SUPPORT.md">Get help</a> · <a href="https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/issues/new/choose">Report an issue</a> · <a href="docs/windows.md">Build from source</a><br>
  <a href="https://convergence-development.com/">Convergence Development</a> · <a href="LICENSE">Source code (Apache 2.0)</a> · <a href="RIGHTS.md">Branding and artwork</a> · <a href="THIRD_PARTY_NOTICES.md">Third-party notices</a>
</p>
