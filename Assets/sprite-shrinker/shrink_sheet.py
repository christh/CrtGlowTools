#!/usr/bin/env python3
"""Turn a big drawing of a sprite sheet into a small, clean one, at the size your game uses.

    pip install numpy pillow
    python shrink_sheet.py robot.png robot-32.png --grid 4x3
    python shrink_sheet.py robot.png robot-32.png --grid 4x3 --cell 32 --width 26 --gif robot.gif
    python shrink_sheet.py robot.png robot-32.png --grid 4x3 --mirror 2 --edge 1e1f28

Every pose gets the same scale, and every row stands on one line, so nothing jumps or changes size.
It also measures each pose and says what looks wrong. Look at the GIF too: it can't judge the art.
MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.
"""
import argparse

import numpy as np
from PIL import Image, ImageFilter

SOLID = 96  # Fainter pixels than this still carry the colour of the background they were cut from.


def hex_colour(text):
    return np.array([int(text.lstrip('#')[i:i + 2], 16) for i in (0, 2, 4)], np.float32)


def cut_background(image, key, tolerance):
    """Make a plain background transparent. 'auto' takes the colour of the top left corner."""
    if key == 'none' or (key == 'auto' and image.getchannel('A').getextrema()[0] < SOLID):
        return image
    rgb = np.asarray(image.convert('RGB')).astype(np.float32)
    colour = rgb[0, 0] if key == 'auto' else hex_colour(key)
    solid = Image.fromarray(np.uint8(np.abs(rgb - colour).max(-1) > tolerance) * 255)
    # One pixel off the edge, where the sprite and the background are mixed.
    out = image.convert('RGB')
    out.putalpha(solid.filter(ImageFilter.MinFilter(3)))
    return out


def extent(pose):
    """Left, top, right and bottom of what is drawn, or None for an empty cell."""
    ys, xs = np.nonzero(np.asarray(pose)[..., 3] >= SOLID)
    return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1) if len(xs) else None


def shrink(pose, box, cell):
    """Average the colours, but count only what is solid. Then a hard edge, so there is no pale fringe."""
    a = np.asarray(pose).astype(np.float32)
    alpha = np.where(a[..., 3] >= SOLID, a[..., 3], 0) / 255
    planes = [a[..., c] * alpha for c in range(3)] + [alpha]
    small = [np.asarray(Image.fromarray(p).resize((cell, cell), Image.Resampling.BOX, box)) for p in planes]
    cover = small[3]
    out = np.zeros((cell, cell, 4), np.float32)
    out[..., :3] = np.stack(small[:3], -1) / np.maximum(cover, 1e-4)[..., None]
    out[..., 3] = 255
    out[cover < .5] = 0
    return out


def soften_edges(a, colour):
    """Black outlines become dark paint."""
    dark = np.clip((46 - a[..., :3] @ np.array([.299, .587, .114], np.float32)) / 46, 0, 1)[..., None]
    a[..., :3] += (np.maximum(a[..., :3], colour) - a[..., :3]) * dark * (a[..., 3:] > 0)
    return a


def limit_colours(sheet, count):
    """One palette for the whole sheet, so colours don't flicker between frames."""
    a = np.array(sheet)
    solid = a[..., 3] > 0
    a[solid, :3] = np.asarray(Image.fromarray(a[solid][None, :, :3]).quantize(count).convert('RGB'))[0]
    return Image.fromarray(a)


def build(source, columns, rows, cell=32, width=26, margin=4, edge=None):
    """The small sheet, the scale, and where the drawing sits in each big cell."""
    w, h = source.width // columns, source.height // rows
    poses = [[source.crop((c * w, r * h, (c + 1) * w, (r + 1) * h)) for c in range(columns)] for r in range(rows)]
    boxes = [[extent(p) for p in row] for row in poses]
    drawn = [b for row in boxes for b in row if b]
    if not drawn:
        raise SystemExit('Nothing to shrink: the sheet is empty. Check --key.')
    scale = width / max(b[2] - b[0] for b in drawn)
    side = cell / scale
    pad = int(side) + 1  # Room around the pose, so the window can reach past its cell.
    sheet = Image.new('RGBA', (cell * columns, cell * rows))
    for r in range(rows):
        ground = max([b[3] for b in boxes[r] if b], default=h)
        for c in range(columns):
            if not boxes[r][c]: continue
            pose = Image.new('RGBA', (w + 2 * pad, h + 2 * pad))
            pose.paste(poses[r][c], (pad, pad))
            left, top = pad + w / 2 - side / 2, pad + ground - (cell - margin) / scale
            small = shrink(pose, (left, top, left + side, top + side), cell)
            if edge is not None: small = soften_edges(small, edge)
            sheet.paste(Image.fromarray(np.uint8(np.clip(small, 0, 255))), (c * cell, r * cell))
    return sheet, scale, boxes, (w, h)


def check(sheet, scale, boxes, size, cell):
    """What a script can see. Returns a list of sentences."""
    notes = []
    for r, row in enumerate(boxes):
        for c, b in enumerate(row):
            name = f'row {r + 1}, column {c + 1}'
            if not b:
                notes.append(f'{name}: empty')
            elif b[0] == 0 or b[1] == 0 or b[2] == size[0] or b[3] == size[1]:
                notes.append(f'{name}: touches the edge of its cell. Is the grid right?')
        known = [b for b in row if b]
        for word, low, high in (('width', 0, 2), ('height', 1, 3)):
            sizes = [(b[high] - b[low]) * scale for b in known]
            if sizes and max(sizes) - min(sizes) > max(2, .12 * max(sizes)):
                notes.append(f'row {r + 1}: the {word} changes from {min(sizes):.0f} to {max(sizes):.0f} pixels')
        middles = [((b[0] + b[2]) / 2 - size[0] / 2) * scale for b in known]
        if middles and max(middles) - min(middles) > 2:
            notes.append(f'row {r + 1}: slides {max(middles) - min(middles):.0f} pixels sideways')
    return notes


def movement(sheet, rows, columns, cell):
    """How much of the sprite changes from each frame to the next, in percent, at the final size."""
    a = np.asarray(sheet).astype(int)
    out = []
    for r in range(rows):
        frames = [a[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] for c in range(columns)]
        out.append([100 * (np.abs(p - q).max(-1) > 40).sum() / max(1, ((p[..., 3] > 0) | (q[..., 3] > 0)).sum())
                    for p, q in zip(frames, frames[1:])])
    return out


def save_gif(sheet, path, rows, columns, cell, fps, zoom, colour):
    frames = []
    for c in range(columns):
        frame = Image.new('RGBA', (cell * rows, cell), tuple(int(v) for v in colour) + (255,))
        for r in range(rows):
            frame.alpha_composite(sheet.crop((c * cell, r * cell, (c + 1) * cell, (r + 1) * cell)), (r * cell, 0))
        frames.append(frame.convert('RGB').resize((frame.width * zoom, frame.height * zoom), Image.Resampling.NEAREST))
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=round(1000 / fps), loop=0)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('source')
    p.add_argument('target')
    p.add_argument('--grid', required=True, metavar='COLUMNSxROWS', help='columns are frames, rows are directions: 4x3')
    p.add_argument('--cell', type=int, default=32, help='size of one small cell (default 32)')
    p.add_argument('--width', type=int, help='width of the widest pose in pixels (default: the cell minus 6)')
    p.add_argument('--margin', type=int, default=4, help='empty pixels under the feet (default 4)')
    p.add_argument('--mirror', type=int, nargs='*', default=[], metavar='ROW', help='add a flipped copy of these rows at the bottom')
    p.add_argument('--edge', type=hex_colour, metavar='RRGGBB', help='lift black outlines to this dark colour')
    p.add_argument('--colours', type=int, metavar='N', help='use at most N colours, up to 256')
    p.add_argument('--key', default='auto', metavar='RRGGBB', help='background to remove if the picture has no transparency (default: the corner). Or: none')
    p.add_argument('--tolerance', type=float, default=60, help='how far a colour may be from the background (default 60)')
    p.add_argument('--gif', help='also save a preview with every row moving')
    p.add_argument('--fps', type=float, default=7)
    p.add_argument('--zoom', type=int, default=4, help='size of the preview (default 4)')
    p.add_argument('--ground', type=hex_colour, default=hex_colour('3a3430'), metavar='RRGGBB', help='background of the preview')
    a = p.parse_args()
    columns, rows = (int(n) for n in a.grid.lower().split('x'))
    if any(not 1 <= r <= rows for r in a.mirror): p.error('--mirror needs row numbers from the grid, starting at 1')

    with Image.open(a.source) as image:
        source = cut_background(image.convert('RGBA'), a.key, a.tolerance)
    if source.width % columns or source.height % rows:
        print(f'Note: {source.width}x{source.height} does not divide evenly by {a.grid}')
    sheet, scale, boxes, size = build(source, columns, rows, a.cell, a.width or a.cell - 6, a.margin, a.edge)
    if a.colours: sheet = limit_colours(sheet, a.colours)

    for note in check(sheet, scale, boxes, size, a.cell): print('Check', note)
    for r, row in enumerate(movement(sheet, rows, columns, a.cell)):
        if row: print(f'Row {r + 1} changes by', ', '.join(f'{v:.0f}%' for v in row), 'from frame to frame')
        for c, v in enumerate(row):
            if v < 5: print(f'Check row {r + 1}: frames {c + 1} and {c + 2} look almost the same at this size')

    if a.mirror:
        taller = Image.new('RGBA', (sheet.width, sheet.height + a.cell * len(a.mirror)))
        taller.paste(sheet, (0, 0))
        for i, r in enumerate(a.mirror):
            for c in range(columns):
                pose = sheet.crop((c * a.cell, (r - 1) * a.cell, (c + 1) * a.cell, r * a.cell))
                taller.paste(pose.transpose(Image.Transpose.FLIP_LEFT_RIGHT), (c * a.cell, (rows + i) * a.cell))
        sheet, rows = taller, rows + len(a.mirror)
    sheet.save(a.target)
    print(f'{a.target}: {sheet.width}x{sheet.height}, {columns}x{rows} cells of {a.cell}')
    if a.gif: save_gif(sheet, a.gif, rows, columns, a.cell, a.fps, a.zoom, a.ground)


if __name__ == '__main__':
    main()
