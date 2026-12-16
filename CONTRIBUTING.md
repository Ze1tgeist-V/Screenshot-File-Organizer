# Contributing

Use [GitHub Issues](https://github.com/Ze1tgeist-V/Screenshot-File-Organizer/issues/new/choose) for reproducible bugs and feature ideas. Describe the task, the result you expected and what happened instead. Use made-up filenames and text.

For code changes, follow the [Windows build instructions](docs/windows.md) and keep the existing Framework compiler compatible. Include a regression test for changes to file operations. New cleanup paths must protect the keeper, require confirmation and fail safely when recycling is unavailable.

Use generated fixtures for tests. Check compact layouts, keyboard access and the default checkbox states for interface changes. Keep local paths, model checkpoints, working files, reports and build outputs out of commits. See [Security](SECURITY.md) for private reports.
