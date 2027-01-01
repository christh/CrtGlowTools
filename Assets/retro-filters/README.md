# Retro filters

![Off, dither, dither and CRT](images/side-by-side.png)

Three full-screen filters for 2D games. Use one, or all of them.

- **Dither** limits the picture to a few colour steps and mixes them with an 8x8 Bayer pattern. Soft lights and glows start to look like pixel art.
- **Pixelate** snaps everything to the art's pixel grid, including particles and rotated sprites.
- **CRT** adds scanlines, faint colour stripes and a slight bend.

![Close up](images/close-up.png)

## Unity

For Unity 6 with URP and Render Graph. Made with Unity 6000.6 and URP 17.6.

1. Copy the two files in `Unity` into your project.
2. Select your renderer asset (often `Renderer2D`). Choose **Add Renderer Feature > Retro Filter Feature**.
3. Set **Pixels Per Unit** to the value your sprites are imported with.

To switch a filter from a menu or a key:

```csharp
CrtGlow.RetroFilterFeature.CrtMuted = true;
```

Please give players a way to turn the filters off. Scanlines and dither can be hard on the eyes.

### Demo scene

Open `Assets/retro-filters/Demo/RetroFiltersDemo.unity` and press Play. It uses original procedural pixel art, a moving camera to show world-locked dithering, rotating gears to show pixelate grid-snapping, and an overlay UI camera to compare `Cover UI` on and off.

## Python

For screenshots, GIFs or trying out settings. No Unity needed.

```
pip install numpy pillow
python retro_filters.py screenshot.png out.png --pixel 4
```

`--pixel` is the size of one art pixel in your picture. Run it with `--help` for the other settings.

## Four things worth knowing

**The pattern has to move with the world.** Tie the dither to the screen and it crawls over your art whenever the camera moves. This one uses the camera's position, so every dot stays on the same art pixel.

**Count the colour steps in sRGB.** In linear light, 16 even steps leave almost none for the shadows. Our dark caves turned into black and grey dots.

**Run once per camera stack.** With a separate UI camera, URP's own full-screen feature runs again on the finished picture. You get twice the bend, and scanlines on scanlines.

**Keep the brightness.** Each colour stripe gains what the other two lose. The filter puts back the light the scanlines take away. Only that extra light fades near white, so you can still see the lines and stripes in bright areas. Each scanline spans at least three screen pixels when you zoom out.
