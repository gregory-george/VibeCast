---
paths:
  - "src/VibeCast/Data/**"
---

# Database

- **Migrations** apply automatically at startup, right after a once-per-day backup of
  `podcasts.db` and `config.json` to `backups/` (last 10 of each). `AppDbContextFactory` exists
  only for the `dotnet ef` CLI.
- **WAL mode** allows many readers but one writer. `Default Timeout=30` in the connection string
  makes a busy writer wait instead of throwing. Shutdown checkpoints the WAL.
- **New timestamp property:** add `.HasConversion(utcDateTimeConverter)` in `AppDbContext`, because
  SQLite drops `DateTime.Kind`. Aggregates such as `Max` bypass the converter, so re-stamp their
  results with `DateTime.SpecifyKind`.
- **Enums** (`FeedType`, `EventKind`) are stored by name. Add members freely, but never rename one.

## Episode flags

- `IsPlayed` and `IsArchived` move together today but are separate on purpose; keep both.
- "New" isn't stored. It means none of the flags are set.
- `IsDownloaded` can outlive the file, because deleting a locked file is deferred. Check the disk
  when it matters.
- `IsWatched` means played to the end. It doesn't imply `IsPlayed`.

## Feed columns

- `Slug` names the feed's folder under `downloads/`. It is set once at subscribe and never changes.
- `AccentColor` is `null` until the browser has sampled the cover; new artwork resets it.
