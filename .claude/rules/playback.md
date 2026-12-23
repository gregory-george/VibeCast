---
paths:
  - "src/VibeCast/Playback/**"
  - "src/VibeCast/Episodes/EpisodeStateService.cs"
  - "src/VibeCast/Components/Layout/NowPlaying.razor*"
  - "src/VibeCast/wwwroot/js/{audioPlayer,youtubePlayer,scrubber,nowPlayingUi}.js"
---

# Playback and the player bar

## Starting playback

- Playing an undownloaded RSS episode queues the download and starts when the file is ready. If the
  download fails or is canceled, clear the pending state and show the error, so the "plays when
  ready" banner never waits forever.
- `AutoMarkOnCompletion` fires at the end of playback, never on open: marking played deletes the
  file being played.
- To play or pause the episode already loaded, call `PlaybackService.RequestToggle()`; playing it
  again does nothing. Only the player sets `IsPlaying`.
- "Open in external app" hands Windows the local file, or the plain `watch?v=` URL for YouTube.

## Resume position

- Saves are keyed to the episode loaded in the player (JS events carry its id), never to
  `PlaybackService.Current`, which switches before the new player has loaded.
- Positions save on pause, on stop or switch (`OnPlaybackChanged`, before the render removes the
  old player), and every few seconds while playing.
- Only unplayed episodes are saved. A reading of zero never overwrites a stored position.
- Reaching the end resets the position to 0 and sets `IsWatched`.
- A finished episode doesn't restart on Play. It loads at the end, paused
  (`PlaybackState.StartAtEnd`), and the JS players ignore Play until the user seeks back. YouTube's
  own replay button still works.

## Speed

- RSS offers 1.0–3.0 in 0.1 steps with pitch preserved.
- YouTube offers only the rates its player reports. Show those as they are rather than simulating
  finer steps. `DefaultPlaybackSpeed` snaps to the nearest one.

## Player bar

- It is a normal row at the bottom of the `MainLayout` shell, so it can't cover the page. Only
  theater mode is `position: fixed`.
- `NowPlaying` sits outside the router so that playback survives navigation.
- `scrubber.js` draws and updates the position bar in the browser. Its container belongs to that
  script: Blazor must never render children into it.
- In `NowPlaying`, call the player scripts through `TryInvokeVoidAsync`, `TryInvokeAsync` and
  `ImportAsync`. An unhandled script error ends the circuit, and playback control with it. A direct
  call needs its own catch for `JSException` as well as `JSDisconnectedException`.
- Audio uses our controls. `<video>` keeps the browser's, which are its only volume control.
