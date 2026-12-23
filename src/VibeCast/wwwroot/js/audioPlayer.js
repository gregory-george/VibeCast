// The episode id travels with each event (stamped by setSource) so a pause that
// fires late -- e.g. the element being removed when switching to a YouTube
// episode -- is saved against the episode it was actually playing.
function episodeIdOf(mediaEl) {
    return Number(mediaEl.dataset.episodeId) || 0;
}

// A finished episode stays at its end: play() on an ended element would start it over, so
// the element carries a "finished" mark that blocks playing until something seeks back.
function isFinished(mediaEl) {
    return mediaEl.dataset.finished === '1';
}

function setFinished(mediaEl, finished) {
    mediaEl.dataset.finished = finished ? '1' : '';
}

function seekToEnd(mediaEl) {
    if (isFinite(mediaEl.duration)) {
        mediaEl.currentTime = mediaEl.duration;
    }
}

export function init(mediaEl, dotNetRef) {
    // init runs on every episode load, but the element is reused between RSS
    // episodes; only wire the listeners once per element.
    if (mediaEl.dataset.vcInit) {
        return;
    }
    mediaEl.dataset.vcInit = '1';
    mediaEl.addEventListener('ended', () => {
        // Seeking to the end of an already finished episode fires 'ended' too; it only
        // counts as finishing once.
        if (isFinished(mediaEl)) {
            return;
        }
        setFinished(mediaEl, true);
        dotNetRef.invokeMethodAsync('OnEnded', episodeIdOf(mediaEl));
    });
    mediaEl.addEventListener('loadedmetadata', () => {
        if (isFinished(mediaEl)) {
            seekToEnd(mediaEl);
        }
    });
    mediaEl.addEventListener('seeking', () => {
        // Seeking back makes it playable again. The browser's own jump to the start when a
        // finished element is played also lands here, but with the element already unpaused.
        if (mediaEl.paused && mediaEl.currentTime < mediaEl.duration) {
            setFinished(mediaEl, false);
        }
    });
    mediaEl.addEventListener('play', () => {
        // Played from the browser's video controls or a media key, not through play() below.
        if (isFinished(mediaEl)) {
            mediaEl.pause();
            seekToEnd(mediaEl);
            return;
        }
        dotNetRef.invokeMethodAsync('OnPlayStateChanged', true);
    });
    mediaEl.addEventListener('pause', () => {
        dotNetRef.invokeMethodAsync('OnPlayStateChanged', false);
        // A pause at the very end is followed by 'ended', which resets the position.
        if (!mediaEl.ended && !isFinished(mediaEl)) {
            dotNetRef.invokeMethodAsync('OnPaused', episodeIdOf(mediaEl), mediaEl.currentTime || 0);
        }
    });
}

// The browser rejects a pending play() promise when a new load is started
// before it resolves (rapid episode switches, re-render). That AbortError is
// expected and harmless, but if it propagates back across JSInterop it becomes
// an unhandled JSException that tears down the Blazor circuit. Swallow it here.
function safePlay(mediaEl) {
    return mediaEl.play().catch(err => {
        if (err && err.name === 'AbortError') {
            return;
        }
        throw err;
    });
}

// startAtEnd: a finished episode is loaded at its end, not playing.
export function setSource(mediaEl, src, startSeconds, episodeId, startAtEnd) {
    mediaEl.dataset.episodeId = String(episodeId);
    setFinished(mediaEl, startAtEnd);
    mediaEl.src = src;
    if (startAtEnd) {
        return; // 'loadedmetadata' seeks to the end once the length is known
    }
    mediaEl.currentTime = startSeconds || 0;
    return safePlay(mediaEl);
}

export function play(mediaEl) {
    if (isFinished(mediaEl)) {
        return;
    }
    return safePlay(mediaEl);
}

export function pause(mediaEl) {
    mediaEl.pause();
}

export function seek(mediaEl, seconds) {
    mediaEl.currentTime = seconds;
}

export function setRate(mediaEl, rate) {
    mediaEl.playbackRate = rate;
    mediaEl.preservesPitch = true;
}

export function setVolume(mediaEl, volume) {
    mediaEl.volume = volume;
}

export function getCurrentTime(mediaEl) {
    return mediaEl.currentTime || 0;
}

export function getDuration(mediaEl) {
    return isFinite(mediaEl.duration) ? mediaEl.duration : 0;
}

// Position worth resuming from: 0 once the episode has finished, so sitting on the
// end frame (or closing the player there) doesn't store "resume at the end".
export function getResumePosition(mediaEl) {
    return mediaEl.ended || isFinished(mediaEl) ? 0 : (mediaEl.currentTime || 0);
}
