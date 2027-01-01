# CRT Glow tools

Small tools from the making of [Oreia](https://store.steampowered.com/app/5134160/Oreia/?utm_source=github&utm_campaign=tools), a mining roguelite. Free to use in anything, under the MIT license. The pictures show art from Oreia and aren't part of it.

| Tool | What it does |
|---|---|
| [retro-filters](Assets/retro-filters) | Dither, pixelate and CRT filters for pixel art. For Unity 6 (URP), and a Python version for any picture |
| [sprite-shrinker](Assets/sprite-shrinker) | Turns a big AI drawing of a sprite sheet into small, clean sprites, and points out frames that don't work. Python |

Open the project in Unity 6 to try the interactive demo scenes:

- `Assets/retro-filters/Demo/RetroFiltersDemo.unity` — procedural 2D cavern scene with live dither, pixelate, CRT, and camera-stack UI controls.
- `Assets/sprite-shrinker/Demo/SpriteShrinkerDemo.unity` — live side-by-side comparison and mistake-detector diagnostics using a procedural high-res sprite sheet (or drop in your own readable sheet).

Found a bug, or made something with it? Open an issue. I'd like to see it.

Some of this code was written with the help of Claude.
