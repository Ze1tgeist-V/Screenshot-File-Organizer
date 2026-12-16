# User guide

[Home](../README.md) · [Model details](models.md) · [Build and tests](windows.md)

Open the executable, choose a mode, then use the suggested folder, browse, paste a path or drop a folder. Only Auto name starts checked. Include subfolders, Include date and Organize by start unchecked. The app remembers each mode's settings until you close it.

The Convergence logo appears while the window opens. [Preview the animation](images/startup.gif). Clicking the logo dismisses the loading card. If Windows animations are off, the logo and loading dots stay still. PE-Core starts only when an image scan needs it.

### Suggested folders

| Mode | Starting folder |
| --- | --- |
| Screenshots | The Windows Screenshots folder, usually inside Pictures. |
| Downloads | The Windows Downloads folder, usually inside your user profile. |
| Documents | The Windows Documents folder. |

Windows supplies these paths for the signed-in account, including locations it has redirected. If a folder is missing, choose **Browse** or paste the location. If a game or capture tool saves images elsewhere, choose its folder. Opening a folder through the optional Explorer shortcut uses that folder instead.

### Window controls

The window opens pinned above other apps. Click the upright pin in the top left to unpin the window for this session. The pin tilts when off. Click it again to keep the window on top. Drag the edges or maximize to enlarge the controls. On a short display, the header folds into the title bar. If the controls still do not fit, scroll down to reach Run.

## Modes

- Screenshots uses local recognition for supported images. The Smart labels option proposes short names such as Discord Voice Settings, Steam Elden Ring or Tabby Cat. Duplicate names receive a number such as Tabby Cat (2).png.
- Downloads sorts recognized mixed files into categories such as Documents, Images, Archives, Installers, Audio, Video, Design, Models and Fonts. It skips unsupported extensions, temporary files and common unfinished downloads. Run this on loose files. Moving a program, archive part, or linked file away from its companions may disrupt how they work.
- Documents includes recognized document extensions. Choose Read document for names such as Acme Labs Invoice. Choose Content to group invoices, receipts, contracts, statements and other recognized document types.

Downloads and Documents start with Clean names. It replaces underscores, repeated whitespace and %20 with spaces. To sort files without changing their names, turn off Auto name and check Organize by. In these modes date grouping and timestamps use the last modified time. Size bands switch at 1 MiB and 5 MiB.

## Find duplicates

This tool scans all file types in your chosen folders. It works even when both main actions are off. Auto name and Organize by have no effect here. Subfolders, extension and folder exclusions, and the minimum file age still apply.

1. Choose Find duplicates to see identical copies and possible visual matches. The app compares file contents using SHA-256. The size estimate counts extra identical copies only.
2. Compare the paths, dates, sizes and previews. For similar images, Highlight differences draws changed areas in pink. Preview images have reduced resolution. Use Show to locate an original in Explorer.
3. Each group protects a keeper. Swap keeper changes it and clears that group’s selections. When a similar image shares a keeper with an identical group, change the keeper in the identical group.
4. Select exact copies checks the extra identical files across all groups. Similar images always require a manual selection. Review list lets you remove files from your selection.
5. Recycle selected requires confirmation. The app checks both files again and asks Windows to recycle the selected copies on a local fixed disk. There is no permanent deletion option. Check the cleanup report for skipped or unconfirmed items.

<p align="center"><img src="images/duplicates.png" width="560" alt="A pair of identical screenshots with the original protected and the extra copy selected for recycling"></p>

In the next image, the pink line under **Voice & Video** marks an annotation in the second copy. The app leaves both versions unselected because the image contents differ.

<p align="center"><img src="images/differences.png" width="560" alt="Two similar screenshots with a small annotation highlighted and zero files selected for recycling"></p>

Restore recycled files through the Windows Recycle Bin. Disk space is recovered when the files leave the bin. History handles renames and moves only. Avoid concurrent changes by sync tools during cleanup. Similarity matching can miss related images and can flag different screens with similar layouts. A second scan after removing identical copies may reveal more possible matches. [Help with recovery](../SUPPORT.md#recover-a-file)

## Search and folder statistics

Search & stats lists all supported local items by size and estimates space in duplicate copies. Search uses filenames, image text and the readable portions of supported documents. Filter by Sensitive to review possible private data. Include subfolders to find empty folders. The app checks that selected child folders are still empty before recycling them. It never selects the root for cleanup.

Search text exists in memory during the session. PDF recognition renders the first page and uses Windows OCR. DOCX recognition reads up to 120 paragraphs and skips large XML parts. PDF and DOCX inputs over 64 MiB are skipped for content reading. Plain text, Markdown, CSV, TSV and logs use their first 32,768 characters. Recognition uses English rules and can miss sensitive text or confuse a heading or payment date with the issuer or issue date. When Include date is on, the first recognized document date is preferred to the last modification date. Use Preview to check the result.

## Advanced

- Folders adds more roots. With Include subfolders, choose separate trees. Ignore entries are exact folder names, filenames, paths or extensions separated by semicolons. Only process new or changed files remembers the resulting paths, sizes and modification dates for runs with this option enabled. Age uses the last modification time. Set the number of days to zero to turn a limit off. Archive groups older files by month within their existing parent folder.
- Naming can keep meaningful names, include the original stem, choose spaces, underscores or hyphens and place a short or full date before or after a label. Remember label corrections records short edits applied in Preview. A future screenshot needs a matching label and a similar visual fingerprint. The model weights stay unchanged. Forget corrections clears this memory.
- Rules check the original filename, extension, readable text, size or age. The first match can skip a file, set a label or choose a destination folder. Rule destinations override archive and grouping. Rules can act even with the main checkboxes off.
- Presets save the current folders and options under a name. Select Use preset to load one. Use settings applies the current changes for this session. Back discards draft edits.
- Automation can watch selected folders while the app is open. It ignores existing paths on startup and checks new arrivals every five seconds. A new file needs two stable observations and an exclusive read check. Watching never recycles anything. Stop watching or close the app to end it. Add shortcut is optional and affects only this Windows account. Remove the shortcut before moving the EXE. If you upgrade from an earlier filename, choose **Remove shortcut** and then **Add shortcut** to point File Explorer to the new EXE.

Screenshot grouping includes recognized content, known app and game names in headings, and stacks in fixed ten-minute time intervals. Unknown headings go into Other. Preview filters include Needs review for broad guesses and Sensitive for recognized private content. Run opens Preview if it detects sensitive changes. Sensitive entries start unchecked in Preview and require individual selection. Watch skips those changes. These checks apply when the selected method reads contents.

## Include subfolders

By default the app checks files directly in the selected folder. Check Include subfolders above the folder path to scan every level underneath it. Each tab has its own setting. Preview shows the folder underneath each nested file's name, so you can tell apart files with identical names. Hover there to see the full path and file details.

Auto name alone renames files where they are. With Organize by enabled, the app creates groups inside each file's own folder. For example, a PDF in Work becomes Work\PDFs\Report.pdf in Documents mode with Category selected. Another run leaves a file in a matching group there. No folders are flattened. The app collects the file list before it starts applying changes.

The scan skips linked, hidden, system, offline and dot-prefixed subfolders. An inaccessible subfolder does not stop the scan of other folders. If folders were skipped, Save CSV lists their paths and the reasons. The folder count includes the selected folder.

## Screenshot names and dates

The Smart labels option combines image recognition with visible app names, screen headings and sometimes the open file in an editor. It limits generated descriptions to four words. Sensitive text filters can miss private details. Review proposed filenames before sharing. Choose Categories only to use fixed labels without copying headings or filenames from the image.

With Smart labels or Categories only selected, check Include date to append YY-MM-DD before the extension. For example, Discord Voice Settings 26-12-16.png means December 16, 2026. Duplicate numbers come before the date. The option starts off. Date and time is a separate naming style that always includes the full date and time.

The app uses capture metadata first, then a recognizable date in the filename, then the last modified date. If a filename contains only a date, the clock comes from the last modified time. Modified dates can differ from the original capture dates. Two-digit years, including old prefixes like 261216, are interpreted as 1980 through 2079. Hover over an image's dimensions in Preview or check Date source in the CSV to see where the date came from.

When closely ranked choices describe the same subject, the app can select a broader name like Landscape. For readable text without a known topic it can use Text. If there is too little evidence for a subject, it proposes a 24-hour name such as Capture 081232.png or Capture 081232 26-12-16.png. Choose Time fallback in Preview to inspect these suggestions.

To update names from a previous version, choose the parent folder and check Include subfolders if images are already sorted. Leave Organize by off to rename files in place. Check Include date if wanted and use Preview. Leave All files selected to include existing labels. To limit changes to standard capture names, choose Screenshot names and click Select only these. That filter matches common numbered or dated names starting with Screenshot, Screen Shot, Screen Capture or Snip. It checks the current filename and has no access to prior run history.

## Preview and undo

Run applies changes immediately. Preview lets you review destinations, edit filename stems and exclude individual files. Its filter changes only the visible list. Select only these limits the selection to the displayed group. Apply changes shows the total number selected across groups. The app never replaces a file at the destination.

Stop ends the batch after the current file. Stopping the scan leaves all files untouched. Use Undo from the report or open History after a restart. Select one or more files with Ctrl, or choose Undo run. Undo leaves empty directories in place and skips occupied destinations and files that fail the identity checks. Undo more recent moves first. Save CSV writes a new report with original and current paths. Keep it private if filenames are sensitive.

The app saves history, presets, learned corrections and incremental scan records in %LOCALAPPDATA%\Convergence Development\Organizer. Windows protects the records for your account. History includes file paths, timestamps and fingerprints. Deleting these records removes your ability to undo those runs. The EXE is portable. Its local history stays with the Windows account.

Hidden, protected, read-only, linked and offline placeholder files are skipped. Keep files local. Paths of 260 characters or more may be skipped. Screenshots mode uses Windows decoders and skips images over 256 MiB or 90 megapixels. PNG, JPEG, BMP, TIFF, GIF, WebP, HEIC, AVIF and JXR support depends on installed codecs. An image extension alone does not prove a file is a screenshot.

The app checks size and modification time before a move or undo. It also compares SHA-256 up to 64 MiB. For larger files, it checks the volume, file ID and creation time if Windows provides a file ID, otherwise SHA-256. These checks are safeguards against accidental changes, not a backup.

## Local recognition

The executable embeds Meta PE-Core-T16-384 with quantized weights, 225 visual choices including an unknown category, Windows OCR integration and a small layout classifier. Smart labels, Categories only and visual grouping can load the model. Windows ML runs on the CPU. The session closes at the end of each scan, including a stopped scan. No model service, separate weights, Python, network connection, background watcher or GPU is needed. Only clicking the company logo opens the website.

Text hints and distinctive layout matches can override the visual guess. The model does not generate arbitrary captions. Incorrect suggestions remain possible. Use Preview before changing important files. If the Windows ML session fails, the app reports that it is using fallback labels. Windows OCR availability depends on the language packs and Windows version. The text rules use English. The unsigned executable was tested on Windows 11 x64 with .NET Framework 4.8.1.

For model credits and the Apache License 2.0, click Runs on this device. See the [model notice](../model/NOTICE.txt) and [license](../model/LICENSE.PE.txt).
