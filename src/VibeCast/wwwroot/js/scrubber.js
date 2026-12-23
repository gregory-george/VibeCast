import * as youtube from './youtubePlayer.js';

// The now-playing position bar: a range input (dragging, keyboard, screen readers) over an
// SVG line whose played part is a wave while playing and settles flat when paused. It polls
// the player and draws entirely in the browser, so a ticking clock costs no server round
// trips. The container element belongs to NowPlaying.razor, which renders it empty; its
// contents belong to this module.

const SVG_NS = 'http://www.w3.org/2000/svg';
const TICK_MS = 250;
const WAVELENGTH = 18;
const AMPLITUDE = 5;
const MID_Y = 12;
// Half the range input's thumb: the line's ends sit under the thumb's center.
const INSET = 8;
// A YouTube seek takes a moment to show in getCurrentTime(); don't jump back meanwhile.
const SEEK_SETTLE_MS = 700;

let detachCurrent = null;

// mediaEl is the <audio>/<video> element, or null for the YouTube player.
export function attach(container, mediaEl) {
    detach();

    const source = mediaEl
        ? {
            time: () => mediaEl.currentTime || 0,
            duration: () => (isFinite(mediaEl.duration) ? mediaEl.duration : 0),
            playing: () => !mediaEl.paused && !mediaEl.ended,
            seek: (seconds) => { mediaEl.currentTime = seconds; },
        }
        : {
            time: youtube.getCurrentTime,
            duration: youtube.getDuration,
            playing: youtube.isPlaying,
            seek: youtube.seekTo,
        };

    const view = build(container);
    let dragging = false;
    let usingPointer = false;
    let settleUntil = 0;
    let width = 0;

    const draw = (seconds) => {
        const duration = source.duration();
        const shown = Math.min(seconds, duration || seconds);
        view.elapsed.textContent = clock(shown);
        view.remaining.textContent = duration ? `−${clock(duration - shown)}` : '';
        view.input.max = String(Math.max(1, Math.floor(duration)));
        view.input.disabled = !duration;
        if (!dragging) {
            view.input.value = String(Math.floor(shown));
        }
        view.input.setAttribute('aria-valuetext', `${clock(shown)} of ${clock(duration)}`);

        const x = duration ? (shown / duration) * width : 0;
        view.clip.setAttribute('width', String(x));
        view.rest.setAttribute('d', `M${x} ${MID_Y}H${width}`);
    };

    const tick = () => {
        if (!container.isConnected) {
            detach();
            return;
        }
        view.root.classList.toggle('playing', source.playing());
        if (!dragging && performance.now() > settleUntil) {
            draw(source.time());
        }
    };

    const resize = new ResizeObserver(() => {
        width = Math.max(0, view.track.clientWidth - 2 * INSET);
        view.wave.setAttribute('d', wavePath(width));
        tick();
    });

    view.input.addEventListener('input', () => {
        dragging = true;
        draw(Number(view.input.value));
    });
    view.input.addEventListener('change', () => {
        dragging = false;
        settleUntil = performance.now() + SEEK_SETTLE_MS;
        source.seek(Number(view.input.value));
        // Keep the arrow keys on "skip" (nowPlayingUi.js, which leaves a focused input
        // alone) after a mouse seek. Someone who tabbed here keeps the focus.
        if (usingPointer) {
            usingPointer = false;
            view.input.blur();
        }
    });
    view.input.addEventListener('pointerdown', () => { usingPointer = true; });

    resize.observe(view.track);
    const timer = setInterval(tick, TICK_MS);

    detachCurrent = () => {
        clearInterval(timer);
        resize.disconnect();
        container.replaceChildren();
    };
}

export function detach() {
    detachCurrent?.();
    detachCurrent = null;
}

function build(container) {
    const root = element('div', 'scrubber');
    const elapsed = element('span', 'scrubber-time');
    const remaining = element('span', 'scrubber-time');
    const track = element('div', 'scrubber-track');

    const svg = svgElement('svg', { 'aria-hidden': 'true' });
    const clipId = 'scrubber-played';
    const clipPath = svgElement('clipPath', { id: clipId });
    const clip = svgElement('rect', { x: 0, y: 0, height: 2 * MID_Y, width: 0 });
    clipPath.append(clip);
    const rest = svgElement('path', { class: 'scrubber-rest' });
    const played = svgElement('g', { 'clip-path': `url(#${clipId})` });
    const wave = svgElement('path', { class: 'scrubber-wave' });
    played.append(wave);
    svg.append(clipPath, rest, played);

    const input = element('input', 'scrubber-input');
    input.type = 'range';
    input.min = '0';
    input.step = '1';
    input.setAttribute('aria-label', 'Position in episode');

    track.append(svg, input);
    root.append(elapsed, track, remaining);
    container.replaceChildren(root);
    return { root, elapsed, remaining, track, clip, rest, wave, input };
}

// One wavelength longer than the track, so sliding it by one wavelength (the CSS
// animation) loops without a seam.
function wavePath(width) {
    const quarter = WAVELENGTH / 4;
    let path = `M${-WAVELENGTH} ${MID_Y}`;
    for (let x = -WAVELENGTH; x < width + WAVELENGTH; x += WAVELENGTH) {
        path += `q${quarter} ${-2 * AMPLITUDE} ${2 * quarter} 0t${2 * quarter} 0`;
    }
    return path;
}

function clock(seconds) {
    const total = Math.max(0, Math.floor(seconds || 0));
    const pad = (value) => String(value).padStart(2, '0');
    const hours = Math.floor(total / 3600);
    const minutes = Math.floor((total % 3600) / 60);
    return hours ? `${hours}:${pad(minutes)}:${pad(total % 60)}` : `${minutes}:${pad(total % 60)}`;
}

function element(tag, className) {
    const el = document.createElement(tag);
    el.className = className;
    return el;
}

function svgElement(tag, attributes) {
    const el = document.createElementNS(SVG_NS, tag);
    for (const [name, value] of Object.entries(attributes)) {
        el.setAttribute(name, String(value));
    }
    return el;
}
