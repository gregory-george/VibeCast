let player = null;

// A finished video stays at its end: playVideo() would start it over, so our own controls
// don't call it until something seeks back. YouTube's own replay button still works.
let finished = false;

function ensureApiLoaded() {
    return new Promise(resolve => {
        if (window.YT && window.YT.Player) {
            resolve();
            return;
        }
        const existing = window.onYouTubeIframeAPIReady;
        window.onYouTubeIframeAPIReady = () => {
            if (existing) {
                existing();
            }
            resolve();
        };
        if (!document.getElementById('youtube-iframe-api')) {
            const tag = document.createElement('script');
            tag.id = 'youtube-iframe-api';
            tag.src = 'https://www.youtube.com/iframe_api';
            document.body.appendChild(tag);
        }
    });
}

export async function init(elementId, videoId, startSeconds, dotNetRef, captionsEnabled, episodeId, startAtEnd) {
    await ensureApiLoaded();
    if (player) {
        player.destroy();
        player = null;
    }
    finished = startAtEnd;

    return new Promise((resolve, reject) => {
        try {
            player = new YT.Player(elementId, {
                videoId: videoId,
                height: '100%',
                width: '100%',
                playerVars: { autoplay: startAtEnd ? 0 : 1, start: Math.floor(startSeconds || 0), cc_load_policy: captionsEnabled ? 1 : 0, fs: 0, disablekb: 1 },
                events: {
                    onReady: () => resolve(),
                    onError: (e) => console.error('[vibecast-yt] player error', e.data),
                    // Pass the episode id and position with the event (see audioPlayer.js).
                    onStateChange: (e) => {
                        if (e.data === YT.PlayerState.ENDED) {
                            finished = true;
                        } else if (e.data === YT.PlayerState.PLAYING) {
                            finished = false;
                        }
                        dotNetRef.invokeMethodAsync('OnYouTubeStateChange', episodeId, e.data, e.target.getCurrentTime() || 0);
                    },
                },
            });
        } catch (e) {
            reject(e);
        }
    });
}

export function setCaptionsEnabled(enabled) {
    if (!player) {
        return;
    }
    if (enabled) {
        player.loadModule('captions');
    } else {
        player.unloadModule('captions');
    }
}

export function play() {
    if (player && !finished) {
        player.playVideo();
    }
}

export function pause() {
    if (player) {
        player.pauseVideo();
    }
}

// The player object exists before its API methods do (they arrive with onReady), and the
// position bar polls from the start.
export function getCurrentTime() {
    // A video loaded as finished is only cued, so the player itself still reports 0.
    if (finished) {
        return getDuration();
    }
    return player?.getCurrentTime?.() ?? 0;
}

export function isPlaying() {
    return player?.getPlayerState?.() === 1;
}

export function setPlaybackRate(rate) {
    if (player) {
        player.setPlaybackRate(rate);
    }
}

export function getAvailablePlaybackRates() {
    return player ? player.getAvailablePlaybackRates() : [1];
}

export function getDuration() {
    return player?.getDuration?.() ?? 0;
}

export function seekTo(seconds) {
    // Seeking an ended video plays it, so skipping forward at the end would start it over.
    if (finished && seconds >= Math.floor(getDuration())) {
        return;
    }
    if (player) {
        finished = false;
        player.seekTo(seconds, true);
    }
}

// 0 once the video has ended (YT.PlayerState.ENDED), mirroring audioPlayer.js.
export function getResumePosition() {
    if (!player) {
        return 0;
    }
    return finished || player.getPlayerState() === 0 ? 0 : (player.getCurrentTime() || 0);
}
