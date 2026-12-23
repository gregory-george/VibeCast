// Picks the color a cover is "about": the hue with the most vivid pixels, averaged. Runs
// here rather than on the server because cover art is untrusted and the browser already
// decodes it in its sandbox. The server re-parses the result and fixes its contrast
// (Feeds/AccentColor).

const SAMPLE_SIZE = 64;
const HUE_BUCKETS = 24;
// Share of the cover the winning hue must fill (weighted by vividness) to count as its color.
const MIN_SHARE = 0.015;

// Returns "#rrggbb", '' when the cover has no real color, or null when it couldn't be read.
export async function sample(url) {
    try {
        // Revalidate: the URL stays the same when a feed's artwork changes.
        const response = await fetch(url, { cache: 'no-cache' });
        if (!response.ok) {
            return null;
        }
        const bitmap = await createImageBitmap(await response.blob(), {
            resizeWidth: SAMPLE_SIZE,
            resizeHeight: SAMPLE_SIZE,
            resizeQuality: 'medium',
        });
        const canvas = document.createElement('canvas');
        canvas.width = SAMPLE_SIZE;
        canvas.height = SAMPLE_SIZE;
        const context = canvas.getContext('2d', { willReadFrequently: true });
        context.drawImage(bitmap, 0, 0);
        bitmap.close();
        return pick(context.getImageData(0, 0, SAMPLE_SIZE, SAMPLE_SIZE).data);
    } catch {
        return null;
    }
}

function pick(pixels) {
    const buckets = Array.from({ length: HUE_BUCKETS }, () => ({ weight: 0, r: 0, g: 0, b: 0 }));

    for (let i = 0; i < pixels.length; i += 4) {
        const [r, g, b, alpha] = [pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]];
        const max = Math.max(r, g, b);
        const chroma = max - Math.min(r, g, b);
        // Skip see-through, near-black and gray pixels: their hue is noise.
        if (alpha < 128 || max < 40 || chroma < 32) {
            continue;
        }

        const sector = max === r ? ((g - b) / chroma + 6) % 6
            : max === g ? (b - r) / chroma + 2
            : (r - g) / chroma + 4;
        // Squared, so a small bright mark can outweigh a large muddy background.
        const weight = (chroma / 255) ** 2;
        const bucket = buckets[Math.floor((sector / 6) * HUE_BUCKETS) % HUE_BUCKETS];
        bucket.weight += weight;
        bucket.r += r * weight;
        bucket.g += g * weight;
        bucket.b += b * weight;
    }

    // Neighbors count half, so a color that straddles two buckets isn't split into losers.
    const scored = buckets.map((bucket, i) => bucket.weight
        + 0.5 * (buckets[(i + 1) % HUE_BUCKETS].weight + buckets[(i + HUE_BUCKETS - 1) % HUE_BUCKETS].weight));
    const best = buckets[scored.indexOf(Math.max(...scored))];
    if (best.weight === 0 || best.weight / (SAMPLE_SIZE * SAMPLE_SIZE) < MIN_SHARE) {
        return '';
    }

    const hex = (sum) => Math.round(sum / best.weight).toString(16).padStart(2, '0');
    return `#${hex(best.r)}${hex(best.g)}${hex(best.b)}`;
}
