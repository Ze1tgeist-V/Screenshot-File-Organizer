# Release verification

[Current release](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/latest) · [Run the tests](windows.md#run-tests) · [Help and recovery](../SUPPORT.md)

## Version 3.0.3

The [Windows release](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/tag/v3.0.3) uses **Screenshot File Organizer** in the window title, the About panel and the Windows file properties. The executable is `ScreenshotFileOrganizer.exe`. [Verify its SHA-256](windows.md#verify-a-download) with the checksum from the same release.

Versions 3.0.1 and 3.0.2 now use the same download filename. Their executable bytes and hashes are unchanged, so those builds still show the original name inside the app.

## Version 3.0.2

The [Windows download](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/tag/v3.0.2) is unsigned. Its size is 8,573,440 bytes and its SHA-256 is `58650d00c63e890c6d5ae67e42c29dc7aeafea222744cc3cfe5ee9f6ef071f7d`. The full suite passed 245 checks on a Windows Server 2022 runner. The interface tests covered OCR and PE-Core naming, file moves, undo, sensitive file selection, duplicate review, and folder watching.

The Windows build runs [file and naming checks](../tests/Tests.cs), [interface checks](../tests/Preview.cs) and the Recycle Bin test on generated files. The interface checks cover the pin, startup, bulk selection and duplicate comparison. They measure controls before and after switching tabs at six sizes between 530 × 395 and 1280 × 960. These are logical window sizes. The smallest layout scrolls vertically.

The [release checks](../.github/workflows/verify.yml) download the published EXE and verify its version and SHA-256. The [package scanner](../tests/InspectPackage.ps1) checks for common credentials, email addresses and personal paths, then compares the embedded models and notices with the repository files. It cannot detect every form of sensitive data. Git history and contributor details require separate review.

## Version 3.0.1

December 16, 2026

| Check | Result |
| --- | --- |
| Windows release | The release workflow built the Windows EXE and published the EXE and checksum. |
| Download | A separate Windows job downloaded both assets and checked the SHA-256, product, company, file version and assembly version. |
| Desktop checks | All 218 core checks passed on a local Windows 11 x64 build of the tagged source. The separate interface suite passed, including Preview, Apply, Undo, CSV, duplicate review and Watch. |
| Recycling and restoration | A Windows Server 2022 runner found the disposable copy in the Windows Recycle Bin, restored it and verified that it matched the untouched original. It also recycled and restored an empty folder. |
| Windows refusal | In a restricted local environment, Windows denied the recycle operation. Both test files stayed in place. |

The published `ScreenshotFileOrganizer.exe` is 8,570,880 bytes. Its SHA-256 is `24113d3bfe8b975a7ece6d37fb229e288ff4889275f319c3e4f6935990e7cabb`. This checksum applies only to the [published 3.0.1 asset](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/releases/download/v3.0.1/ScreenshotFileOrganizer.exe). The file is unsigned.

The runner verified the downloaded release without launching it. The functional tests compiled the application code in separate test harnesses. The [restoration test](../tests/RecycleTest.cs) exercises the same recycling code shipped in the release. The app itself leaves restoration to Windows.

## File safety

The highest risk was a file changing between verification and recycling. Cleanup now keeps the keeper open against writes and deletion, keeps a read handle on the copy and rechecks the selected path’s file identity after Windows prepares the recycle operation. Replaced, edited, protected and hard-linked candidates are skipped. Windows still uses a path-based Shell item. Pause other tools that move files in these folders during cleanup. Unconfirmed results are reported separately.

A second issue involved interruption between a move and its history entry. The app now flushes a protected record before moving a file. It stops if it cannot write the record, checks unfinished entries on reload and skips damaged lines. Watch waits for shutdown and remembers paths that were temporarily protected.

The installed Explorer command is optional and per user. Testing did not install or remove a shortcut on the development computer.

## Selection and recognition

The highest priority functional issue was the age filter. Recent files could appear in duplicate matches even when excluded from normal organization. The duplicate scan and cleanup now check the minimum age.

Similar images have a separate manual selection. A copy related to a group of identical files can be compared against its protected keeper. Swapping the keeper clears dependent selections. An extra local contrast check reduces false matches between screenshots of different apps with the same layout. On a test set of five different screens, an exact copy and an annotated copy, the annotated image was the only visual variant grouped with the original.

During a direct run, recognized sensitive changes open Preview with those entries unchecked. Watch skips them. The date, preserve-name and correction settings have repeat-run checks. Search and document reading are local. Accuracy depends on readable text and on installed Windows components.

## Test coverage

The test suite covers naming, OCR, vision, conflicts, exclusions, undo, recovery records, known and new arrivals, duplicate selection, changed copies and missing keepers. Hidden Windows interface tests cover startup, tabs, compact and large windows, previews, CSV, reports, undo, comparison, search, settings, preset round trips and live Watch. The app was tested with generated fixtures.

The Windows Shell can refuse recycling, for example on a restricted PC. The app reports failures or unconfirmed results and has no permanent deletion fallback. Check both locations before retrying.
