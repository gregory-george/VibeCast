---
paths:
  - "src/VibeCast/Feeds/**"
  - "src/VibeCast/Opml/**"
---

# Feeds, refresh and YouTube

## Refresh

- **Metadata updates** reach only unplayed, unarchived episodes still in the feed, and only with
  values the feed supplies. Never blank stored data, and never re-stamp a missing date as today.
- **Pinned fields:** a downloaded episode keeps the enclosure URL and media type of the file on
  disk. While a `.partial` exists, title, date and enclosure are held too, because the file name is
  built from them and the resume would be orphaned.
- **Concurrency** is capped at 4 feeds because SQLite has one writer.
- **Retries** cover transient failures only (timeout, 408, 429, 5xx, transport). The final error is
  stored in `LastRefreshError` and shown on the Feeds page. Cancellation is never recorded as a
  feed failure.
- **Paused feeds** are skipped by every refresh and never auto-download. Pausing leaves episodes,
  files and retention alone.
- `FeedRefreshNotifier` is a singleton because `FeedRefreshService` is scoped. It tells open pages
  about new episodes and new artwork.

## Subscribing

- **RSS:** only the newest `InitialActiveEpisodeCount` episodes stay active. Older ones are stored
  as played and archived, so a deep back catalog doesn't flood the disk on day one.
- **YouTube** skips that step: its feeds return only about 15 items.
- OPML import goes through the normal add-feed path, so duplicate checks and defaults apply.

## De-dup key

`DedupKeyComputer` sets `DedupKey` once at ingest; a unique index covers `(FeedId, DedupKey)`.

- RSS: `guid:` → `url:` (query and fragment stripped) → `hash:` (title and date), first available.
- YouTube: `yt:<video id>`.

Changing how a key is computed makes the next refresh add every episode in the feed again.

## Parsing and HTTP

- Parse from the raw bytes, so the XML declaration's encoding is honored.
- Artwork is capped at 5 MB. Its extension comes from the `Content-Type`, or from the file's
  signature when that header is missing or unknown. Anything else is rejected.
- Outbound requests send a desktop-browser User-Agent (`HostRunner`), because some hosts and
  YouTube pages block the default one.

## YouTube

- There is no API key. `/@handle`, `/c/` and `/user/` URLs are resolved to a `UC…` id by scraping
  the page. Keep `/channel/UC…` and `videos.xml` URLs working without a scrape, as the fallback for
  when scraping breaks.
- Adding a feed takes a full http(s) URL. A bare `@handle` or `UC…` id is rejected.
- **Exclude Shorts** swaps `channel_id=UC…` for `playlist_id=UULF…`. It doesn't apply to user
  playlists (`PL…`).
- The feed has no duration or channel artwork. Durations come from the watch page
  (`YouTubeDurationService`) and covers from the page's `og:image`.
- **Premieres:** the watch page reports a length of `0` before airing. Store `null`, not zero, and
  set `ScheduledStartUtc`; later refreshes fill in the real length. Don't skip these at ingest,
  since one can leave the ~15-item feed before it airs and could never be recovered.
