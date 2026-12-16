# Convergence File Organizer 3.0 review

December 16, 2026

## Standards

The highest risk was a file changing between verification and recycling. Cleanup now keeps the keeper open against writes and deletion, keeps a read handle on the copy and rechecks the selected path’s file identity after Windows prepares the recycle operation. Replaced, edited, protected and hard-linked candidates are skipped. Windows still uses a path-based Shell item. Pause other tools that move files in these folders during cleanup. Unconfirmed results are reported separately.

A second issue involved interruption between a move and its history entry. The app now flushes a protected record before moving a file. It stops if it cannot write the record, checks unfinished entries on reload and skips damaged lines. Watch waits for shutdown and remembers paths that were temporarily protected.

The installed Explorer command is optional and per user. Testing did not install or remove a shortcut on the development computer.

## Spec

The highest priority functional issue was the age filter. Recent files could appear in duplicate matches even when excluded from normal organization. The duplicate scan and cleanup now check the minimum age.

Similar images have a separate manual selection. A copy related to a group of identical files can be compared against its protected keeper. Swapping the keeper clears dependent selections. An extra local contrast check reduces false matches between screenshots of different apps with the same layout. On a test set of five different screens, an exact copy and an annotated copy, the annotated image was the only visual variant grouped with the original.

During a direct run, recognized sensitive changes open Preview with those entries unchecked. Watch skips them. The date, preserve-name and correction settings have repeat-run checks. Search and document reading are local. Accuracy depends on readable text and on installed Windows components.

## Verification

The test suite covers naming, OCR, vision, conflicts, exclusions, undo, recovery records, known and new arrivals, duplicate selection, changed copies and missing keepers. Hidden Windows interface tests cover startup, tabs, compact and large windows, previews, CSV, reports, undo, comparison, search, settings, preset round trips and live Watch. The app was tested with generated fixtures.

The separate native Recycle Bin test returned Windows access denied (0x80270021). Both test paths were still present before the harness cleaned up its own fixtures. A successful Windows recycle and subsequent manual restore remain unverified. Empty-folder recycling uses the same Windows operation. There is no permanent-delete fallback in the app. Verify native recycling in a normal Windows session before public distribution.
