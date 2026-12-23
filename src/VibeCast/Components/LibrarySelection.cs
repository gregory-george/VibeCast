namespace VibeCast.Components;

/// <summary>
/// Scoped per circuit: which feed the library is showing. The sidebar (in the layout, on
/// every page) and the library page are separate interactive roots, so they share the
/// selection through this rather than through parameters. It outlives navigation, so
/// coming back from Settings returns to the same feed.
/// </summary>
internal sealed class LibrarySelection
{
    /// <summary>The selected feed, or null for "All feeds".</summary>
    public int? FeedId { get; private set; }

    public string? FeedTitle { get; private set; }

    /// <summary>Raised after a different feed (or "All feeds") is selected.</summary>
    public event Action? Changed;

    /// <summary>Raised after the sidebar stored accent colors sampled from new cover art.</summary>
    public event Action? AccentsUpdated;

    public void Select(int? feedId, string? feedTitle)
    {
        if (FeedId == feedId)
        {
            return;
        }

        FeedId = feedId;
        FeedTitle = feedTitle;
        Changed?.Invoke();
    }

    public void NotifyAccentsUpdated() => AccentsUpdated?.Invoke();
}
