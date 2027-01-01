# Sprite shrinker

![AI drawing, nearest neighbour, smooth resize, this script](images/compare.png)

Image models draw "pixel art" at 1500 pixels wide. Games need it at 32. This script does the step in between, for a whole sheet at once.

![The result, moving](images/breaker.gif)

- Every pose gets the same scale, and every row stands on one line, so nothing hops about.
- Edges are hard, with no pale fringe from the old background.
- `--mirror 2` adds a flipped copy of row 2, so you only draw east and get west for free.
- `--edge 1e1f28` turns black outlines into dark paint.
- `--colours 32` gives the whole sheet one small palette.
- `--gif` saves a preview with every row moving.

## Use it

```
pip install numpy pillow
python shrink_sheet.py robot.png robot-32.png --grid 4x3 --gif robot.gif
```

`--grid 4x3` means 4 frames across and 3 directions down. Run it with `--help` for the rest.

If your picture has no transparency, the script removes the colour in the top left corner. Ask for a plain background in a colour your sprite doesn't use. White behind a white robot goes wrong.

## It also looks for mistakes

```
Check row 2: frames 1 and 2 look almost the same at this size
Check row 1: slides 3 pixels sideways
```

It warns about empty cells, poses that touch the edge of their cell, sprites that change size or slide, and frames that barely move once they're small. We had 11 robot sheets and threw out 9. The script warns about 6 of those 9, and about neither of the 2 we kept. The limits were set on those same robots, so yours may need different ones.

It can't tell you if the art is any good. Look at the GIF.

## Unity demo scene

Open `Assets/sprite-shrinker/Demo/SpriteShrinkerDemo.unity` and press Play. It runs a C# port of `shrink_sheet.py` on a procedural high-res robot sheet (with a **Flawed Bot** toggle to trigger the mistake detector), compares High-Res, Nearest Neighbour, Smooth Resize, and Sprite Shrinker side by side, and lets you drop in your own readable `Texture2D` via the Inspector.

## What to ask the image model for

What worked for us:

- Give it the grid, what each row and column shows, and one ground line for each row.
- Say how big the sprite will be in the game, and that the movement has to be clear at that size.
- Have it shrink each sheet and look at it before choosing, and write down why it rejects one.
- When one part is wrong, edit that sheet. Name the part, and say to leave everything else alone.
- For a second character, edit the best sheet of the first one. They match far better than two separate drawings.
