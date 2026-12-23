---
paths:
  - "src/VibeCast/Program.cs"
  - "src/VibeCast/AppHost/**"
  - "src/VibeCast/Shutdown/**"
  - "src/VibeCast/Logging/**"
---

# Hosting, launch and shutdown

## Threads

- `Program.Main` owns the main STA thread and runs the WinForms message loop for the tray icon.
  `HostRunner` runs the `IHost` on a background thread.
- Stopping is bridged both ways. When the host ends, cleanly or not, it posts `ExitThread()` to
  the UI thread; tray **Quit** calls `StopApplication()`.
- The tray icon and message boxes need the STA thread, so post them through the WinForms
  `SynchronizationContext`. An icon created on the host thread silently never shows.

## Port and single instance

- The default port is `5123`, falling back to the next free one. After binding, the live port is
  written to `run.lock` (this run) and `config.json` (preference for the next run).
- A second launch takes the port from `run.lock`, never from the default, and checks that
  something is listening before it opens a browser: a crashed run leaves the file behind. If
  nothing answers, it exits, because the first instance opens its own tab once bound.
- The mutex is per login session (no `Global\` prefix) and held until the process ends.

## Launch

- The order is: back up, bind the port, migrate, write `run.lock`, open the browser.
- Two jobs then run without blocking the UI: a refresh of all feeds if `RefreshOnOpen`, and a sweep
  (`StartupDownloadSweep`) that re-queues RSS downloads missing from disk, by the same rules as
  ingest (see `downloads.md`).
- The offer to create a desktop shortcut appears once ever, on the first run.
- `PreferredPort`, `TrayEnabled`, `GraceWindowSeconds` and `ConcurrentDownloadLimit` are read once
  at startup. `AutoRefreshIntervalMinutes` is re-read before every wait.
- There is no console, so `logs/` is the only diagnostic trail.

## Shutdown: finish, then exit

- The app stops itself only when there are zero circuits **and** zero active downloads after the
  grace window.
- `ShutdownCoordinatorService` runs only when a circuit or download changes. Nothing guards the
  time before the first browser connects: a startup download that reports progress early can start
  the countdown.
- Circuits are counted on connection up/down, not opened/closed, because a circuit outlives a
  dropped connection.
- `WaitForShutdownAsync` throws if a `BackgroundService` faulted (new in .NET 11). `HostRunner`
  catches and logs it so the retention, WAL checkpoint and `run.lock` cleanup still run.
- Tray **Quit** asks first if a download is running, then cancels it. A watchdog hard-exits only
  if graceful shutdown hangs.
