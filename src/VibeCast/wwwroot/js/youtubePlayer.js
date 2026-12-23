let player = null;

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

export async function init(elementId, videoId, startSeconds, dotNetRef, captionsEnabled, episodeId) {
    await ensureApiLoaded();
    if (player) {
        player.destroy();
        player = null;
    }

    return new Promise((resolve, reject) => {
        try {
            player = new YT.Player(elementId, {
                videoId: videoId,
                height: '100%',
                width: '100%',
                playerVars: { autoplay: 1, start: Math.floor(startSeconds || 0), cc_load_policy: captionsEnabled ? 1 : 0, fs: 0, disablekb: 1 },
                events: {
                    onReady: () => resolve(),
                    onError: (e) => console.error('[vibecast-yt] player error', e.data),
                    // Pass the episode id and position with the event (see audioPlayer.js).
                    onStateChange: (e) => dotNetRef.invokeMethodAsync('OnYouTubeStateChange', episodeId, e.data, e.target.getCurrentTime() || 0),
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
    if (player) {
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
    if (player) {
        player.seekTo(seconds, true);
    }
}

// 0 once the video has ended (YT.PlayerState.ENDED), mirroring audioPlayer.js.
export function getResumePosition() {
    if (!player) {
        return 0;
    }
    return player.getPlayerState() === 0 ? 0 : (player.getCurrentTime() || 0);
}
