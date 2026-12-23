---
paths:
  - "tests/**"
---

# Tests

- `global.json` opts into Microsoft.Testing.Platform, which xUnit v4 needs on the .NET 10 SDK and
  later. Filter with `--filter-class` or `--filter-method`. For a report use `--report-xunit-trx`,
  since VSTest's `--logger` fails.
- Keep `RuntimeIdentifier=win-x64` in the test project. Without it, the test host can't load the
  app assembly.
- For database tests use `TestDbContextFactory` (SQLite in memory), and for HTTP use
  `StubHttpMessageHandler`. Both are in `TestSupport.cs`.
- No real waiting: retrying code takes its delay as a parameter, as `FeedRefreshService` does.
- `xUnit1051` (pass the ambient cancellation token) is suppressed on purpose.
