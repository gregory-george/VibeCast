---
paths:
  - "src/VibeCast/EventLog/**"
  - "src/VibeCast/Data/Event*.cs"
  - "src/VibeCast/Components/Pages/{EventLog,Feeds}.razor"
  - "src/VibeCast/Episodes/EpisodeStateService.cs"
  - "src/VibeCast/Downloads/EpisodeDownloader.cs"
  - "src/VibeCast/Feeds/{FeedRefreshService,FeedSubscriptionService}.cs"
  - "src/VibeCast/Retention/RetentionService.cs"
---

# Event Log

## Writing entries

- The service that makes a change adds the entry (`EventLogEntry.ForEpisode` or `ForFeed`) in the
  **same `SaveChanges`**. Two exceptions:
  - New episodes and new feeds need their ids first, so their entries take a second save.
  - A failed download logs on a fresh context, so it can't carry over a half-failed save.
- Log only real changes: re-marking an archived episode writes nothing.
- Not logged: the individual episodes of a first subscribe (the "Feed added" entry has the counts),
  canceled downloads, failed refreshes (see `Feed.LastRefreshError`), metadata updates and settings
  changes.

## Keeping history

- Entries outlive their feed or episode. Titles are copied in, and `FeedId` / `EpisodeId` have no
  foreign key. Don't add one.
- Entries are kept forever.

## Reading

- `EventLogNotifier` is a `SaveChanges` interceptor that raises `Recorded` once new entries are
  committed. A new write site needs nothing extra to appear live.
- Ranges are whole local calendar days that include today, except "Yesterday", which is that day
  alone.
