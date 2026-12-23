---
paths:
  - "src/VibeCast/Components/**"
  - "src/VibeCast/wwwroot/**"
  - "src/VibeCast/Episodes/**"
---

# UI

## Structure

- `MainLayout` holds `Sidebar`, the page and `NowPlaying`. The sidebar and player are separate
  interactive roots that survive navigation. The error page uses `BareLayout`, because their
  database reads could fail for the same reason the page is showing.
- `LibrarySelection` (scoped) carries the selected feed between `Sidebar` and `Home`.
- **Live updates:** `Home` reloads on `FeedRefreshNotifier`. `Sidebar` also reloads on
  `EventLogNotifier.Recorded`, since every action that changes a count writes an Event Log entry.
  Debounce these handlers; refreshes and bulk actions arrive in bursts.

## Styling

- Colors are `light-dark()` tokens at the top of `app.css`. Use a token for anything that differs
  between themes. `[data-theme]` only flips `color-scheme`; "System" leaves it unset.
- Size pages with `@container page` (`.shell-content`), not media queries: the room they get depends
  on the sidebar.
- `AppConfig.SidebarExpanded` is `true`, `false`, or `null` to follow the window. The server can't
  know the window width, so both chevrons are rendered and CSS shows the right one.

## Feed accent colors

- Covers are untrusted images, so the browser samples them (`coverAccent.js`, called by `Sidebar`)
  and the server never decodes them.
- Put a feed's color in a style only through `AccentColor.ToStyle`, which validates it and keeps
  dark text on it readable.
- For accent-colored text or thin marks on the page background, use
  `light-dark(var(--feed-accent-deep), var(--feed-accent))`.

## Episode list

- Each row shows one status, picked by `EpisodeStatus`, not a set of badges.
- **Filters** (`EpisodeFilters`, saved in `AppConfig`): checked boxes are ORed within a group and
  groups are ANDed. "In progress only" is the one that restricts. Preset chips replace the whole
  filter set. The title search isn't saved.
- **Downloaded / Not downloaded** follow the file on disk, not just the flag.
- A **Short** is a YouTube video of 5 minutes or less. Everything else, podcasts included, is a
  Long.
- "Mark all as played" acts on the whole feed, so offer it only when no filter or search hides
  episodes.
