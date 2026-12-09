using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VibeCast.Data;

namespace VibeCast.EventLog;

/// <summary>
/// Process-wide signal that event-log entries were written, so open Event Log pages can
/// reload. Implemented as a SaveChanges interceptor on the pooled context factory rather
/// than an explicit call at each recording site: the entries are written by many services
/// (state changes, refresh, downloads, retention, the Feeds page), and the interceptor
/// fires only once the save that inserted them has committed, never for a failed one.
/// </summary>
internal sealed class EventLogNotifier : SaveChangesInterceptor
{
    private static readonly object Pending = new();

    // Contexts whose in-flight save is inserting entries. Keyed weakly because pooled
    // contexts are reused; every save outcome removes its context again.
    private readonly ConditionalWeakTable<DbContext, object> pendingSaves = [];

    /// <summary>
    /// Raised after a save that inserted at least one entry. Fires on the saving thread --
    /// subscribers marshal to their own context (Blazor: InvokeAsync).
    /// </summary>
    public event Action? Recorded;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        TrackIfAddingEntries(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        TrackIfAddingEntries(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        RaiseIfTracked(eventData.Context);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        RaiseIfTracked(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Forget(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Forget(eventData.Context);
        return Task.CompletedTask;
    }

    public override void SaveChangesCanceled(DbContextEventData eventData) => Forget(eventData.Context);

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        Forget(eventData.Context);
        return Task.CompletedTask;
    }

    private void TrackIfAddingEntries(DbContext? context)
    {
        if (context is not null &&
            context.ChangeTracker.Entries<EventLogEntry>().Any(e => e.State == EntityState.Added))
        {
            pendingSaves.AddOrUpdate(context, Pending);
        }
    }

    private void RaiseIfTracked(DbContext? context)
    {
        if (context is not null && pendingSaves.Remove(context))
        {
            Recorded?.Invoke();
        }
    }

    private void Forget(DbContext? context)
    {
        if (context is not null)
        {
            pendingSaves.Remove(context);
        }
    }
}
