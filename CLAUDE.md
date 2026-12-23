# VibeCast

Portable, single-folder podcast client for Windows x64: RSS/Atom feeds plus YouTube channels and
playlists. One self-contained .NET 10 `.exe` hosts a Blazor Server site on loopback Kestrel and a
WinForms tray icon. The browser only renders; UI state and logic live on the server. The app is
shipped and in daily use, so work here is maintenance.

## Area rules

Details live in `.claude/rules/`. Each file loads when you read matching source. When you plan or
answer without opening that source, read the rules file yourself.

| Working on | Rules file |
|---|---|
| Startup, port, tray, shutdown, logs | [hosting.md](.claude/rules/hosting.md) |
| Entities, migrations, SQLite | [data.md](.claude/rules/data.md) |
| Refresh, subscribe, de-dup, YouTube, OPML | [feeds.md](.claude/rules/feeds.md) |
| Downloads, retention, mark as played | [downloads.md](.claude/rules/downloads.md) |
| Player, resume position, speed | [playback.md](.claude/rules/playback.md) |
| Pages, styling, colors, episode filters | [ui.md](.claude/rules/ui.md) |
| Event Log entries and page | [event-log.md](.claude/rules/event-log.md) |
| Tests | [tests.md](.claude/rules/tests.md) |

When a change makes a rule here or there untrue, update the rule in the same change.

## Commands

Run from the repo root.

| Task | Command |
|---|---|
| Build and test | `dotnet test` |
| One test class | `dotnet test --filter-class "*EpisodeFiltersTests"` |
| Add a migration | `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/VibeCast` |
| Release build | `dotnet publish src/VibeCast/VibeCast.csproj -c Release -p:PublishProfile=win-x64-singlefile` |

## The live app

- The user's own copy runs from `\\Highlands\Applications\VibeCast`. That folder also holds their
  database, settings and downloads.
- **Before launching a test build**, run `Get-Process VibeCast`. All copies in a login session share
  one mutex, so a second one silently opens a tab on the running app and exits. Your test clicks
  would then change the user's real library. If a copy is running, ask the user to quit it.
- **`publish.ps1` deploys to that folder**, so run it only when asked to deploy. The app has to be
  closed first, because Windows locks a running `.exe`. The script ends with `pause`, which waits
  for a key. It may mirror `wwwroot/` but must never mirror or delete the folder root.

## Invariants

Breaking most of these gives no error at build time.

**Network**
- Kestrel binds `127.0.0.1`, never `0.0.0.0`. This keeps the app off the LAN and avoids a firewall
  prompt.
- No HTTPS, HSTS or redirection. `http://localhost` already counts as a secure context.

**Portability**
- The app folder is the whole app. Don't write to `%AppData%` or the registry.
- Take paths from `AppHost/AppPaths`. `Assembly.Location` is empty in a single-file build.
- Don't set `OutputType=WinExe`. It breaks the static web assets (`blazor.web.js` returns 404 and
  nothing is interactive). `FreeConsole()` hides the console instead.

**State**
- Settings: change the injected `AppConfig` and call `Save()`, which locks and writes atomically.
  Don't load a second copy or write `config.json` directly.
- Database: create a fresh context per unit of work from `IDbContextFactory<AppDbContext>`. UI
  circuits, refreshes and download workers all run at once, and a `DbContext` isn't thread-safe.
- Timestamps are UTC `DateTime` with a `Utc` suffix. Don't use `DateTimeOffset`: EF's SQLite
  provider can't sort by it.
- The database is the source of truth, not the feed. Refresh adds episodes and never removes them.
  Only deleting a feed removes rows, after the user confirms.

**Untrusted feeds**
- Store show notes raw and pass them through `ShowNotesSanitizer` on every render.
- Take a download's extension from its media type, never from the URL or a feed-supplied name.
  Otherwise a feed could place an `.exe` that the app later opens.
- Fetch feeds through `FeedFetcher`, which caps the size. Its plain `XDocument.Load` reads DTDs but
  resolves no external entities and caps expansion. Don't give it a reader that loosens either.

**Media**
- RSS episodes play only from a downloaded file.
- YouTube always streams and is never downloaded.

## Conventions

- Types are `internal sealed`. Tests have `InternalsVisibleTo`, so don't widen access for them.
- Services take dependencies through primary constructors. I/O is async end to end.
- An action worth finding later (played, downloaded, feed changed) writes an Event Log entry in the
  same save. The sidebar counts depend on it.

## Out of scope

Ask before building any of these: scheduled work while the app is closed, sync, feed logins,
podcast chapters, podcast directory search, native notifications, arm64, mobile.

[vibecast-requirements-and-build-plan.md](vibecast-requirements-and-build-plan.md) is the original
design, kept for its reasoning. Where it differs from the code or these rules, it is out of date.
