# Windows builds and tests

[Home](../README.md) · [Recognition sources](models.md) · [Verification results](verification.md)

## Verify a download

Download **ScreenshotFileOrganizer.exe** and **SHA256SUMS.txt** from the [same release](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases). In PowerShell, open the folder containing both files and run

```powershell
$expected = ((Get-Content .\SHA256SUMS.txt -Raw).Trim() -split '\s+')[0]
$actual = (Get-FileHash .\ScreenshotFileOrganizer.exe -Algorithm SHA256).Hash
if ($actual -ne $expected) { throw 'Checksum mismatch. Do not open this copy.' }
"SHA-256 matches the release."
```

The checksum verifies a match to the published file. This executable is unsigned. A locally rebuilt executable can have a different hash.

## Build from source

Use Windows x64 and 64-bit PowerShell. The tested configuration used .NET Framework 4.8.1, WPF and Windows SDK 10.0.19041. The build uses Framework csc.exe and the newest available Windows SDK metadata, falling back to Windows system metadata when needed. Use a folder where you can also write to its parent.

```powershell
git clone https://github.com/Ze1tgeist-V/Screenshot-File-Organizer.git
Set-Location Screenshot-File-Organizer
.\build.ps1
```

The build writes **..\bin\ScreenshotFileOrganizer.exe**. GitHub lists the file as **Screenshot File Organizer.exe**. Keep the executable in its intended location before adding the optional Explorer shortcut.

The build checks both bundled model hashes, renders the Windows icon at nine sizes, compiles the C# sources and embeds the XAML, models, vocabulary and notices. Python and model downloads are only necessary for [regenerating weights](models.md).

## Run tests

| Command | What it does |
| --- | --- |
| `.\build.ps1 -Test` | Runs the core suite on disposable files. Requires Windows ML, English OCR, stable file IDs and Windows PDF support. |
| `.\build.ps1 -QuickTest` | Checks dates, labels, folders, duplicates, file replacement, undo and privacy flags without requiring OCR. |
| `.\build.ps1 -Gallery` | Checks the pin and title bar across window sizes and renders the home and comparison screens with generated fixtures. Also exercises startup while the main dispatcher is busy and renders the loading card with and without motion. |
| `.\build.ps1 -Preview` | Exercises a hidden Windows desktop interface. Renders PNG previews to the sibling bin folder and runs a short folder-watching test. |
| `.\build.ps1 -RecycleTest` | Optional integration test. Creates its own pair of text files and asks Windows to recycle the copy only. A successful local run leaves a disposable sample in the Recycle Bin. Only on a GitHub-hosted runner does this test also restore its sample and test an empty folder. |

Before publishing a new version, run both main suites and inspect the application at small and large sizes. Use the optional integration test on a local fixed disk. Verify the protected original and test Windows restoration separately on disposable files. Keep generated screenshots containing real paths out of public issues and commits.

The [Release checks workflow](../.github/workflows/verify.yml) can also be run manually. It downloads the latest published EXE and checksum into a temporary folder, then checks their integrity and version metadata without starting the EXE. [InspectPackage.ps1](../tests/InspectPackage.ps1) scans binary strings for common credential patterns, personal paths, email addresses and debug paths. It compares embedded model and notice bytes with the source files. Run these checks from a matching source revision using PowerShell 7. A pattern scan can miss secrets. Review Git author addresses and screenshots separately before publication. A separate Windows job tests recycling and restoration on disposable samples.

## Source map

| Area | Files |
| --- | --- |
| Window and interaction | [Startup.cs](../Startup.cs), [Main.xaml](../Main.xaml), [Program.cs](../Program.cs), [Tools.cs](../Tools.cs), [Advanced.cs](../Advanced.cs) |
| Discovery and file changes | [FolderScan.cs](../FolderScan.cs), [Profiles.cs](../Profiles.cs), [Batch.cs](../Batch.cs), [Options.cs](../Options.cs) |
| Duplicate checks and search | [LibraryScan.cs](../LibraryScan.cs), [Compare.cs](../Compare.cs), [Search.cs](../Search.cs), [Recycle.cs](../Recycle.cs) |
| Local state and automation | [Local.cs](../Local.cs), [Automation.cs](../Automation.cs) |
| Recognition | [Models and references](models.md) |

## Maintainer release process

The [Windows workflow](../.github/workflows/windows.yml) builds pull requests with read-only permissions. It tests naming and file handling, renders the interface with generated examples, and checks the Windows Recycle Bin on a disposable runner. A manual run performs these checks without publishing. On the original repository, a push to main changing `docs/releases/version.txt` prepares a new GitHub release. Update the assembly versions, manifest, About screen, release notes, changelog and version file together. Keep the asset name constant so the website can use the [latest release URL](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases).

To correct the latest release description, edit the matching Markdown file in `docs/releases` on main. The [notes workflow](../.github/workflows/notes.yml) skips new versions and leaves tags and binaries alone. If the text on GitHub was edited separately, reconcile that difference before syncing.

The workflow uses [GitHub CLI](https://cli.github.com/manual/gh_release_create) and its temporary repository token. It needs permission to write release assets. Run `-Test` and `-Preview` for the full recognition and interface suites. If automation is unavailable, build locally, produce the checksum, and upload both files to a release tagged with the version. Use a new tag for each published build.
