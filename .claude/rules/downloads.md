---
paths:
  - "src/VibeCast/Downloads/**"
  - "src/VibeCast/Retention/**"
  - "src/VibeCast/Episodes/EpisodeStateService.cs"
  - "src/VibeCast/Data/Feed.cs"
---

# Downloads, retention and played episodes

Everything here is RSS only. YouTube is never downloaded, so nothing is on disk to delete.

## Auto-download

- Refresh, subscribe and `StartupDownloadSweep` all queue through
  `AutoDownloadGate.SelectForDownload`. Don't queue automatic downloads any other way.
- It skips episodes that keep-last-N would delete once they land. Without that, every launch
  re-downloads what the cleanup removed. Keep its order the same as `RetentionService`'s: newest
  first by publish date.
- Downloads the user starts (Download, Play, Unarchive) bypass the gate and work for any episode.
- An episode that ages past the cutoff before it downloads stays undownloaded; nothing purges it.
- An unknown publish date counts as today.
- The two per-feed limits behave differently:

| Column | `null` means | Changing the global setting |
|---|---|---|
| `AutoDownloadMaxAgeDays` | no limit | affects new feeds only (copied at subscribe) |
| `KeepLastCount` | follow the global value (`0` = keep all) | applies from the next cleanup |

## Downloading

- Always request the original enclosure URL, never a saved redirect target: tracking redirectors
  sign short-lived URLs, so a resume has to go through them again.
- If a resume gets `200` instead of `206`, restart from zero.
- There is no overall HTTP timeout, because a large file can outlast any fixed limit. A connect
  timeout, a per-read stall timeout and a length check guard the stream instead.
- A failed or short download keeps its `.partial` for the next resume.
- Saved files are named `yyyy-MM-dd-<title slug>-<episode id><ext>`. Unknown media types get `.bin`.

## Played and archived

- **Mark as played** deletes the file and archives the row. If the player has the file open, the
  flags still change now, and the retention sweep deletes the file later.
- **Unarchive** clears played and re-downloads only if the file is gone. If that download fails, the
  episode stays unarchived and shows "Download failed", so the user can retry. Don't roll it back.
- **Keep-last-N** limits files on disk per feed, never rows. It runs per feed after a refresh and
  for all feeds at shutdown, and also retries deferred deletions.
