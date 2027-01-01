#!/usr/bin/env python3
"""The same dither, pixelate and CRT look as the Unity shader, for any picture or GIF. No Unity needed.

    pip install numpy pillow
    python retro_filters.py screenshot.png out.png --pixel 4
    python retro_filters.py clip.gif out.gif --pixel 2 --levels 8
    python retro_filters.py screenshot.png out.png --no-crt

--pixel is the size of one art pixel in your picture. Art drawn at 32 px and shown at 128 px: --pixel 4.
MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.
"""
import argparse

import numpy as np
from PIL import Image, ImageSequence


def bayer8():
    """The 8x8 Bayer matrix, 0 to 63/64, worked out from the bits of x and y."""
    y, x = np.mgrid[:8, :8]
    value = np.zeros((8, 8), int)
    for i in range(3):
        bx, by = (x >> i) & 1, (y >> i) & 1
        value |= (((bx ^ by) << 1) | by) << (2 * (2 - i))
    return value / 64


def dither(rgb, pixel=4, levels=16, strength=.8):
    """rgb: floats from 0 to 1, in sRGB. That is how picture files store colour, so nothing to convert."""
    h, w = rgb.shape[:2]
    y, x = (np.arange(n) // pixel % 8 for n in (h, w))
    threshold = (bayer8()[y][:, x] - .5) * strength
    steps = max(2, levels) - 1
    return np.clip(np.floor(rgb * steps + .5 + threshold[..., None]) / steps, 0, 1)


def pixelate(rgb, pixel=4):
    h, w = rgb.shape[:2]
    y, x = (np.minimum(np.arange(n) // pixel * pixel + pixel // 2, n - 1) for n in (h, w))
    return rgb[y][:, x]


def crt(rgb, pixel=4, scanlines=.12, mask=.06, bow=(.045, .015), edge=.9):
    """The shader works in linear light, so this does too."""
    h, w = rgb.shape[:2]
    light = np.where(rgb <= .04045, rgb / 12.92, ((rgb + .055) / 1.055) ** 2.4)
    v, u = (np.mgrid[:h, :w] + .5) / np.array([h, w])[:, None, None]
    cu, cv = u - .5, v - .5
    bend = cu * cu + cv * cv
    bu, bv = u + cu * bend * bow[0], v + cv * bend * bow[1]
    light = light[np.clip((bv * h).astype(int), 0, h - 1), np.clip((bu * w).astype(int), 0, w - 1)]

    past = np.maximum.reduce([-bu, bu - 1, -bv, bv - 1])
    light = light * (1 - np.clip(past * 200, 0, 1) * edge)[..., None]
    spacing = pixel * np.ceil(3 / pixel)
    wave = .5 + .5 * np.cos(v * h / spacing * 2 * np.pi)
    line = 1 - scanlines * wave
    own = np.arange(w)[:, None] % 3 == np.arange(3)
    stripes = np.where(own, 1 + mask, 1 - mask / 2)

    # Fade only the extra light near white. The lines and stripes keep their contrast.
    gain = 1 / (1 - scanlines / 2)
    peak = light.max(axis=-1, keepdims=True)
    boost = gain + (1 - gain) * np.clip((peak - .5) * 2, 0, 1)
    light = np.clip(light * boost * line[..., None] * stripes, 0, 1)
    return np.where(light <= .0031308, light * 12.92, 1.055 * light ** (1 / 2.4) - .055)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('source')
    p.add_argument('target')
    p.add_argument('--pixel', type=int, default=4, help='size of one art pixel in the picture (default 4)')
    p.add_argument('--levels', type=int, default=16, help='colour steps per channel (default 16)')
    p.add_argument('--strength', type=float, default=.8, help='dither strength, 0 to 1 (default 0.8)')
    p.add_argument('--scanlines', type=float, default=.12, help='0 to 0.5 (default 0.12)')
    p.add_argument('--mask', type=float, default=.06, help='colour stripes, 0 to 0.3 (default 0.06)')
    p.add_argument('--bow', type=float, nargs=2, default=(.045, .015), metavar=('SIDES', 'TOP'), help='(default 0.045 0.015)')
    p.add_argument('--pixelate', action='store_true', help='also snap the picture to the pixel grid')
    p.add_argument('--no-dither', action='store_true')
    p.add_argument('--no-crt', action='store_true')
    a = p.parse_args()

    def run(frame):
        rgb = np.asarray(frame.convert('RGB')) / 255
        if not a.no_dither: rgb = dither(rgb, a.pixel, a.levels, a.strength)
        if a.pixelate: rgb = pixelate(rgb, a.pixel)
        if not a.no_crt: rgb = crt(rgb, a.pixel, a.scanlines, a.mask, a.bow)
        return Image.fromarray(np.uint8(rgb * 255 + .5), 'RGB')

    with Image.open(a.source) as source:
        frames, times = [], []
        for frame in ImageSequence.Iterator(source):
            frames.append(run(frame))
            times.append(frame.info.get('duration', 100))
    if len(frames) > 1 and a.target.lower().endswith('.gif'):
        frames[0].save(a.target, save_all=True, append_images=frames[1:], duration=times, loop=0)
    else:
        frames[0].save(a.target)


if __name__ == '__main__':
    main()
