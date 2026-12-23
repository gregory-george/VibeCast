// Enhanced navigation swaps the page inside .shell-content but keeps the element, and only
// resets the window's scroll. Start each new page at the top of its own scroller.
let lastPath = location.pathname;

Blazor.addEventListener('enhancedload', () => {
    if (location.pathname === lastPath) {
        return;
    }
    lastPath = location.pathname;
    if (!location.hash) {
        document.querySelector('.shell-content')?.scrollTo(0, 0);
    }
});

// In a narrow window the library stacks the open episode above the list, so picking one
// further down would otherwise change something off screen. Side by side, the panes scroll
// themselves and this has nothing to move.
document.addEventListener('click', (e) => {
    if (e.target.closest?.('.episode-row, .more-card')) {
        document.querySelector('.shell-content')?.scrollTo(0, 0);
    }
});
