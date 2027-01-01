// Procedural original pixel-art and glow textures for the RetroFiltersDemo scene.
// Uses a single shared 16-colour palette and consistent top-left lighting across all sprites.
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

using System.Collections.Generic;
using UnityEngine;

namespace CrtGlow.Demos
{
    internal static class RetroDemoArt
    {
        public const float PixelsPerUnit = 32f;

        /// <summary>Single master 16-colour palette shared across the entire RetroFiltersDemo scene.</summary>
        public static class Palette
        {
            public static readonly Color32 Ink = Hex(0x141016);       // 0  Outlines, deep cracks, soft shadows, clear colour
            public static readonly Color32 FloorDark = Hex(0x1D1820); // 1  Quiet dark cavern floor base, deep shadow pockets
            public static readonly Color32 FloorMid = Hex(0x28212A);  // 2  Subtle floor grain, dark iron/rock underside
            public static readonly Color32 SlateDark = Hex(0x3B3544); // 3  Shaded bottom-right metal, rock shadow, dark treads
            public static readonly Color32 SlateMid = Hex(0x5A586B);  // 4  Mid metal, boulders, mid treads, floor stones
            public static readonly Color32 SlateHi = Hex(0x8D91A6);   // 5  Lit top-left steel/rock bevel, rover hull shadow
            public static readonly Color32 Silver = Hex(0xD4DBE6);    // 6  Bright top-left metal specular edge, rover hull
            public static readonly Color32 UmberDark = Hex(0x4D2E25); // 7  Shaded bottom-right wood/bronze/brass
            public static readonly Color32 RustMid = Hex(0x8C4F32);   // 8  Mid wood planks, mid bronze gear
            public static readonly Color32 Amber = Hex(0xD98A32);     // 9  Lit wood bevel, hazard stripes, lantern outer, warm glow
            public static readonly Color32 Gold = Hex(0xF5C754);      // 10 Bright bronze/brass highlight, lantern mid, warm embers
            public static readonly Color32 Cream = Hex(0xFFF4C4);     // 11 Hot core (flame, headlight, LED core, glints)
            public static readonly Color32 TealDark = Hex(0x1B5E73);  // 12 Bottom-right crystal/viewport/visor shadow
            public static readonly Color32 CyanMid = Hex(0x37B6CC);   // 13 Mid crystal/viewport, cool glow & motes
            public static readonly Color32 CyanHi = Hex(0x9CF5FF);    // 14 Bright top-left crystal facet, viewport/visor glint
            public static readonly Color32 Emerald = Hex(0x4CD97B);   // 15 Rover visor main dome
        }

        public static Color PaletteColor(Color32 c, float alpha = 1f)
        {
            return new Color(c.r / 255f, c.g / 255f, c.b / 255f, alpha);
        }

        private static Texture2D CreateTexture(int width, int height, FilterMode filter, TextureWrapMode wrap, List<Object> tracked)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = wrap,
                hideFlags = HideFlags.DontSave
            };
            tracked.Add(tex);
            return tex;
        }

        private static Sprite MakeSprite(Texture2D tex, Vector2 pivot, float ppu, List<Object> tracked)
        {
            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            tracked.Add(sprite);
            return sprite;
        }

        private static Color32 Hex(int rgb, byte a = 255)
        {
            return new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), a);
        }

        private static void FillAll(Color32[] px, Color32 c)
        {
            for (int i = 0; i < px.Length; i++) px[i] = c;
        }

        private static void FillRect(Color32[] px, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            int x1 = Mathf.Min(w, x0 + rw);
            int y1 = Mathf.Min(h, y0 + rh);
            for (int y = Mathf.Max(0, y0); y < y1; y++)
            {
                int row = y * w;
                for (int x = Mathf.Max(0, x0); x < x1; x++)
                {
                    px[row + x] = c;
                }
            }
        }

        private static void SetPx(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x < 0 || x >= w || y < 0 || y >= h) return;
            px[y * w + x] = c;
        }

        private static void FillEllipse(Color32[] px, int w, int h, float cx, float cy, float rx, float ry, Color32 c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - rx - 1));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + rx + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - ry - 1));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + ry + 1));
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y + 0.5f - cy) / ry;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        px[y * w + x] = c;
                    }
                }
            }
        }

        private static float Hash2D(int x, int y)
        {
            int n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647f;
        }

        private static void DrawFloorStone(Color32[] px, int w, int h, int x, int y, bool large)
        {
            // Lit from top-left (y increases upward in Unity texture coordinates).
            if (large)
            {
                SetPx(px, w, h, x + 1, y - 1, Palette.Ink);
                SetPx(px, w, h, x + 2, y - 1, Palette.Ink);
                SetPx(px, w, h, x + 3, y, Palette.Ink);
                SetPx(px, w, h, x, y, Palette.FloorMid);
                SetPx(px, w, h, x + 1, y, Palette.SlateDark);
                SetPx(px, w, h, x + 2, y, Palette.SlateDark);
                SetPx(px, w, h, x, y + 1, Palette.SlateMid);
                SetPx(px, w, h, x + 1, y + 1, Palette.SlateMid);
                SetPx(px, w, h, x + 2, y + 1, Palette.SlateDark);
            }
            else
            {
                SetPx(px, w, h, x + 1, y - 1, Palette.Ink);
                SetPx(px, w, h, x, y, Palette.SlateMid);
                SetPx(px, w, h, x + 1, y, Palette.SlateDark);
            }
        }

        private static void DrawCrack(Color32[] px, int w, int h, int[] xs, int[] ys)
        {
            for (int i = 0; i < xs.Length; i++)
            {
                // Subtle FloorMid catch-light along the lower-right lip facing the top-left light.
                SetPx(px, w, h, xs[i] + 1, ys[i] - 1, Palette.FloorMid);
            }
            for (int i = 0; i < xs.Length; i++)
            {
                SetPx(px, w, h, xs[i], ys[i], Palette.Ink);
            }
        }

        /// <summary>
        /// Four quiet, dark 64x64 cavern floor tile variants with sparse stones and hairline cracks.
        /// Never flip or rotate when tiling so the top-left lighting stays uniform.
        /// </summary>
        public static Sprite[] CreateCavernTiles(List<Object> tracked)
        {
            const int size = 64;
            var sprites = new Sprite[4];

            for (int v = 0; v < 4; v++)
            {
                var tex = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
                var px = new Color32[size * size];
                FillAll(px, Palette.FloorDark);

                // Quiet micro-mottling: low-density dust speckles & tiny flat patches.
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float h1 = Hash2D(x + v * 97, y + v * 53);
                        float h2 = Hash2D((x >> 1) + v * 31, (y >> 1) + v * 71);
                        if (h1 > 0.945f)
                        {
                            SetPx(px, size, size, x, y, Palette.FloorMid);
                        }
                        else if (h2 > 0.90f && h1 > 0.60f)
                        {
                            SetPx(px, size, size, x, y, Palette.FloorMid);
                        }
                    }
                }

                // Hand-placed sparse cracks & scattered stones per variant.
                switch (v)
                {
                    case 0:
                        DrawCrack(px, size, size,
                            new[] { 18, 19, 20, 21, 22, 23 },
                            new[] { 42, 41, 41, 40, 40, 39 });
                        DrawFloorStone(px, size, size, 45, 22, false);
                        DrawFloorStone(px, size, size, 12, 14, false);
                        break;

                    case 1:
                        DrawCrack(px, size, size,
                            new[] { 34, 35, 36, 36, 37, 38, 39, 36, 37 },
                            new[] { 20, 21, 21, 22, 23, 23, 24, 20, 19 });
                        DrawFloorStone(px, size, size, 16, 48, true);
                        DrawFloorStone(px, size, size, 49, 44, false);
                        break;

                    case 2:
                        DrawFloorStone(px, size, size, 24, 36, true);
                        DrawFloorStone(px, size, size, 42, 16, false);
                        DrawFloorStone(px, size, size, 46, 14, false);
                        DrawFloorStone(px, size, size, 14, 22, false);
                        break;

                    case 3:
                        DrawCrack(px, size, size,
                            new[] { 14, 15, 16, 17, 18, 19, 20 },
                            new[] { 28, 27, 26, 26, 25, 24, 24 });
                        DrawFloorStone(px, size, size, 40, 46, false);
                        DrawFloorStone(px, size, size, 28, 12, true);
                        break;
                }

                tex.SetPixels32(px);
                tex.Apply(false, false);
                sprites[v] = MakeSprite(tex, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);
            }

            return sprites;
        }

        /// <summary>Small 16x16 top-left lit floor stone and crack decals to break up tile seams.</summary>
        public static Sprite[] CreateGroundDecalSprites(List<Object> tracked)
        {
            const int size = 16;
            var sprites = new Sprite[3];

            // 0: small stone pair
            var t0 = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var p0 = new Color32[size * size];
            DrawFloorStone(p0, size, size, 4, 8, true);
            DrawFloorStone(p0, size, size, 10, 5, false);
            t0.SetPixels32(p0);
            t0.Apply(false, false);
            sprites[0] = MakeSprite(t0, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);

            // 1: short branching floor crack
            var t1 = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var p1 = new Color32[size * size];
            DrawCrack(p1, size, size,
                new[] { 3, 4, 5, 6, 7, 8, 9, 10, 7, 8 },
                new[] { 10, 9, 9, 8, 8, 7, 7, 6, 9, 10 });
            t1.SetPixels32(p1);
            t1.Apply(false, false);
            sprites[1] = MakeSprite(t1, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);

            // 2: tiny scattered pebbles
            var t2 = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var p2 = new Color32[size * size];
            DrawFloorStone(p2, size, size, 3, 9, false);
            DrawFloorStone(p2, size, size, 9, 10, false);
            DrawFloorStone(p2, size, size, 7, 4, false);
            t2.SetPixels32(p2);
            t2.Apply(false, false);
            sprites[2] = MakeSprite(t2, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);

            return sprites;
        }

        /// <summary>Soft elliptical ground shadow tinted with Palette.Ink and placed underneath props.</summary>
        public static Sprite CreateSoftShadow(List<Object> tracked)
        {
            const int size = 64;
            var tex = CreateTexture(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, tracked);
            var px = new Color32[size * size];
            float half = size * 0.5f;
            Color32 ink = Palette.Ink;

            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f)
                    {
                        px[y * size + x] = new Color32(ink.r, ink.g, ink.b, 0);
                        continue;
                    }
                    float falloff = Mathf.Exp(-d2 * 3.8f) * (1f - d2);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                    px[y * size + x] = new Color32(ink.r, ink.g, ink.b, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.5f), 64f, tracked);
        }

        public static Sprite CreateLanternPost(List<Object> tracked)
        {
            const int w = 32, h = 48;
            var tex = CreateTexture(w, h, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[w * h];

            // Stepped iron pedestal base (bright top-left, dark bottom-right)
            FillRect(px, w, h, 10, 3, 12, 5, Palette.Ink);
            FillRect(px, w, h, 11, 4, 10, 3, Palette.FloorMid);
            FillRect(px, w, h, 11, 5, 8, 2, Palette.SlateDark);
            FillRect(px, w, h, 11, 6, 6, 1, Palette.SlateHi);
            SetPx(px, w, h, 11, 6, Palette.Silver);

            FillRect(px, w, h, 12, 7, 8, 4, Palette.Ink);
            FillRect(px, w, h, 13, 8, 6, 2, Palette.SlateDark);
            FillRect(px, w, h, 13, 9, 5, 1, Palette.SlateMid);
            FillRect(px, w, h, 13, 9, 2, 1, Palette.Silver);

            // Pole
            FillRect(px, w, h, 14, 10, 4, 21, Palette.Ink);
            FillRect(px, w, h, 15, 10, 1, 20, Palette.SlateHi);
            FillRect(px, w, h, 16, 10, 1, 20, Palette.SlateDark);
            SetPx(px, w, h, 15, 29, Palette.Silver);

            // Brass collars
            FillRect(px, w, h, 13, 18, 2, 2, Palette.Gold);
            FillRect(px, w, h, 15, 18, 2, 2, Palette.Amber);
            FillRect(px, w, h, 17, 18, 2, 2, Palette.UmberDark);
            FillRect(px, w, h, 13, 28, 2, 2, Palette.Gold);
            FillRect(px, w, h, 15, 28, 2, 2, Palette.Amber);
            FillRect(px, w, h, 17, 28, 2, 2, Palette.UmberDark);

            // Lantern glass housing (core shifted slightly top-left)
            FillRect(px, w, h, 10, 30, 12, 12, Palette.Ink);
            FillRect(px, w, h, 11, 31, 10, 10, Palette.Amber);
            FillRect(px, w, h, 11, 33, 8, 8, Palette.Gold);
            FillRect(px, w, h, 12, 35, 5, 5, Palette.Cream);

            // Cage bars
            FillRect(px, w, h, 10, 30, 12, 2, Palette.FloorMid);
            FillRect(px, w, h, 10, 40, 12, 2, Palette.SlateDark);
            FillRect(px, w, h, 10, 41, 6, 1, Palette.SlateHi);
            FillRect(px, w, h, 12, 32, 1, 8, Palette.SlateDark);
            FillRect(px, w, h, 19, 32, 1, 8, Palette.FloorMid);

            // Cap & finial
            FillRect(px, w, h, 9, 42, 14, 2, Palette.Ink);
            FillRect(px, w, h, 10, 42, 7, 1, Palette.SlateHi);
            FillRect(px, w, h, 17, 42, 5, 1, Palette.SlateDark);
            FillRect(px, w, h, 12, 44, 8, 2, Palette.Ink);
            FillRect(px, w, h, 13, 44, 4, 1, Palette.Silver);
            FillRect(px, w, h, 17, 44, 2, 1, Palette.SlateMid);
            SetPx(px, w, h, 15, 46, Palette.Gold);
            SetPx(px, w, h, 16, 46, Palette.Amber);
            SetPx(px, w, h, 15, 47, Palette.Cream);
            SetPx(px, w, h, 16, 47, Palette.Gold);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.1f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateCrystalCluster(List<Object> tracked)
        {
            const int w = 32, h = 32;
            var tex = CreateTexture(w, h, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[w * h];

            void DrawShard(int cx, int baseY, int halfW, int height, int tilt)
            {
                for (int y = 0; y < height; y++)
                {
                    float t = y / (float)Mathf.Max(1, height - 1);
                    int hw = Mathf.RoundToInt(halfW * (t < 0.72f ? 1f : (1f - (t - 0.72f) / 0.28f)));
                    int center = cx + Mathf.RoundToInt(tilt * t);
                    for (int x = -hw - 1; x <= hw + 1; x++)
                    {
                        if (Mathf.Abs(x) == hw + 1 || y == height - 1)
                        {
                            SetPx(px, w, h, center + x, baseY + y, Palette.Ink);
                        }
                        else if (x < 0)
                        {
                            Color32 leftCol = (t > 0.62f && x == -1) ? Palette.Cream : Palette.CyanHi;
                            SetPx(px, w, h, center + x, baseY + y, leftCol);
                        }
                        else if (x == 0)
                        {
                            SetPx(px, w, h, center + x, baseY + y, t > 0.78f ? Palette.CyanHi : Palette.CyanMid);
                        }
                        else
                        {
                            SetPx(px, w, h, center + x, baseY + y, Palette.TealDark);
                        }
                    }
                }
            }

            DrawShard(10, 6, 3, 15, -3);
            DrawShard(22, 6, 3, 13, 3);
            DrawShard(16, 6, 4, 21, 0);

            // Base rock socket (top-left lit)
            FillEllipse(px, w, h, 16f, 6.5f, 9f, 4f, Palette.Ink);
            FillEllipse(px, w, h, 16f, 6.5f, 8f, 3f, Palette.FloorMid);
            FillEllipse(px, w, h, 15f, 7f, 6.8f, 2.2f, Palette.SlateDark);
            FillRect(px, w, h, 10, 7, 8, 2, Palette.SlateMid);
            FillRect(px, w, h, 10, 8, 5, 1, Palette.SlateHi);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.16f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateGeneratorUnit(List<Object> tracked)
        {
            const int w = 48, h = 48;
            var tex = CreateTexture(w, h, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[w * h];

            // Exhaust stack on right
            FillRect(px, w, h, 33, 28, 7, 17, Palette.Ink);
            FillRect(px, w, h, 34, 28, 2, 15, Palette.SlateHi);
            FillRect(px, w, h, 36, 28, 2, 15, Palette.SlateMid);
            FillRect(px, w, h, 38, 28, 1, 15, Palette.FloorMid);
            FillRect(px, w, h, 32, 43, 9, 3, Palette.Ink);
            FillRect(px, w, h, 33, 44, 5, 1, Palette.Silver);
            FillRect(px, w, h, 38, 44, 2, 1, Palette.SlateDark);

            // Main housing (bright top-left bevel, dark bottom-right shade)
            FillRect(px, w, h, 6, 5, 36, 26, Palette.Ink);
            FillRect(px, w, h, 7, 6, 34, 24, Palette.SlateMid);
            // Bottom & right dark faces
            FillRect(px, w, h, 7, 6, 34, 3, Palette.FloorMid);
            FillRect(px, w, h, 36, 6, 5, 24, Palette.SlateDark);
            FillRect(px, w, h, 39, 6, 2, 24, Palette.FloorMid);
            // Top & left bright bevel
            FillRect(px, w, h, 7, 27, 34, 3, Palette.SlateHi);
            FillRect(px, w, h, 7, 29, 31, 1, Palette.Silver);
            FillRect(px, w, h, 7, 9, 2, 20, Palette.SlateHi);
            FillRect(px, w, h, 7, 14, 1, 15, Palette.Silver);

            // Roof fan housing
            FillRect(px, w, h, 10, 31, 20, 6, Palette.Ink);
            FillRect(px, w, h, 11, 31, 18, 4, Palette.SlateDark);
            FillRect(px, w, h, 11, 34, 17, 2, Palette.SlateHi);
            FillRect(px, w, h, 11, 35, 14, 1, Palette.Silver);
            for (int x = 13; x <= 27; x += 3)
            {
                FillRect(px, w, h, x, 31, 1, 3, Palette.Ink);
            }

            // Hazard stripe trim at bottom (darker on right side)
            FillRect(px, w, h, 8, 7, 32, 5, Palette.Ink);
            for (int y = 7; y < 12; y++)
            {
                for (int x = 8; x < 40; x++)
                {
                    if (((x + y) / 4) % 2 == 0)
                    {
                        Color32 stripeCol = x < 18 && y >= 10
                            ? Palette.Gold
                            : (x < 33 ? Palette.Amber : Palette.UmberDark);
                        SetPx(px, w, h, x, y, stripeCol);
                    }
                }
            }

            // Energy core viewport (bright top-left glint, deep TealDark lower-right)
            FillRect(px, w, h, 13, 14, 16, 11, Palette.Ink);
            FillRect(px, w, h, 14, 15, 14, 9, Palette.TealDark);
            FillRect(px, w, h, 14, 17, 12, 7, Palette.CyanMid);
            FillRect(px, w, h, 15, 19, 8, 4, Palette.CyanHi);
            FillRect(px, w, h, 15, 21, 3, 2, Palette.Cream);

            // Side vent louvres (dark recess top-left, lit lip below)
            for (int vy = 15; vy <= 23; vy += 3)
            {
                FillRect(px, w, h, 31, vy, 7, 2, Palette.Ink);
                FillRect(px, w, h, 31, vy, 7, 1, Palette.SlateDark);
                FillRect(px, w, h, 31, vy + 2, 6, 1, Palette.SlateHi);
            }

            // Rivets lit according to side
            SetPx(px, w, h, 9, 26, Palette.Silver);
            SetPx(px, w, h, 38, 26, Palette.SlateMid);
            SetPx(px, w, h, 9, 13, Palette.SlateHi);
            SetPx(px, w, h, 38, 13, Palette.FloorMid);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.12f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateLedSprite(List<Object> tracked)
        {
            const int size = 8;
            var tex = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[size * size];
            FillRect(px, size, size, 1, 1, 6, 6, Palette.Amber);
            FillRect(px, size, size, 1, 2, 5, 5, Palette.Gold);
            FillRect(px, size, size, 2, 4, 3, 2, Palette.Cream);
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);
        }

        /// <summary>
        /// Generates both right-facing and left-facing rover frames separately so top-left
        /// highlights and bottom-right shadows never flip when the rover turns around.
        /// </summary>
        public static Sprite[] CreateRoverFrames(List<Object> tracked, bool facingRight)
        {
            var frames = new Sprite[2];
            for (int f = 0; f < 2; f++)
            {
                const int size = 32;
                var tex = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
                var px = new Color32[size * size];

                int bob = f == 0 ? 0 : 1;

                // Treads (top-left lit, bottom-right shaded)
                FillRect(px, size, size, 5, 4, 22, 8, Palette.Ink);
                FillRect(px, size, size, 6, 5, 20, 6, Palette.FloorMid);
                FillRect(px, size, size, 6, 7, 19, 4, Palette.SlateDark);
                FillRect(px, size, size, 6, 10, 17, 1, Palette.SlateMid);
                for (int x = 7 + f; x <= 23; x += 4)
                {
                    FillRect(px, size, size, x, 6, 2, 4, x < 16 ? Palette.SlateMid : Palette.FloorMid);
                }

                // Wheel hubs (left lit gold, right shaded amber/umber)
                FillRect(px, size, size, 7, 6, 4, 4, Palette.Ink);
                SetPx(px, size, size, 8, 8, Palette.Gold);
                SetPx(px, size, size, 9, 8, Palette.Amber);
                SetPx(px, size, size, 8, 7, Palette.Amber);
                SetPx(px, size, size, 9, 7, Palette.UmberDark);

                FillRect(px, size, size, 21, 6, 4, 4, Palette.Ink);
                SetPx(px, size, size, 22, 8, Palette.Gold);
                SetPx(px, size, size, 23, 8, Palette.Amber);
                SetPx(px, size, size, 22, 7, Palette.UmberDark);
                SetPx(px, size, size, 23, 7, Palette.UmberDark);

                // Chassis body (bright Silver top-left, SlateHi mid, SlateDark bottom-right)
                FillRect(px, size, size, 6, 11 + bob, 20, 10, Palette.Ink);
                FillRect(px, size, size, 7, 12 + bob, 18, 8, Palette.SlateHi);
                FillRect(px, size, size, 7, 12 + bob, 18, 2, Palette.SlateDark);
                FillRect(px, size, size, 22, 12 + bob, 3, 8, Palette.SlateDark);
                FillRect(px, size, size, 7, 18 + bob, 16, 2, Palette.Silver);
                FillRect(px, size, size, 7, 14 + bob, 2, 6, Palette.Silver);

                // Orange stripe shaded left-to-right
                FillRect(px, size, size, 11, 14 + bob, 4, 2, Palette.Gold);
                FillRect(px, size, size, 15, 14 + bob, 4, 2, Palette.Amber);
                FillRect(px, size, size, 19, 14 + bob, 2, 2, Palette.UmberDark);

                // Dome visor (Emerald body, CyanHi top-left glint, TealDark bottom-right shadow)
                FillRect(px, size, size, 9, 21 + bob, 14, 7, Palette.Ink);
                FillRect(px, size, size, 10, 22 + bob, 12, 5, Palette.TealDark);
                FillRect(px, size, size, 10, 23 + bob, 11, 4, Palette.Emerald);
                FillRect(px, size, size, 11, 25 + bob, 5, 2, Palette.CyanHi);
                SetPx(px, size, size, 11, 26 + bob, Palette.Cream);

                // Front headlight (swaps side without flipping lighting)
                int lampX = facingRight ? 24 : 6;
                FillRect(px, size, size, lampX, 15 + bob, 2, 3, Palette.Amber);
                SetPx(px, size, size, lampX, 17 + bob, Palette.Cream);
                SetPx(px, size, size, lampX + (facingRight ? 0 : 1), 16 + bob, Palette.Gold);

                tex.SetPixels32(px);
                tex.Apply(false, false);
                frames[f] = MakeSprite(tex, new Vector2(0.5f, 0.14f), PixelsPerUnit, tracked);
            }
            return frames;
        }

        public static Sprite CreateSpinningGear(List<Object> tracked)
        {
            const int size = 32;
            var tex = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[size * size];

            float cx = 16f, cy = 16f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Cos(ang * 8f) > 0.25f ? 3.5f : 0f;
                    float outer = 10.5f + tooth;

                    if (r > outer) continue;
                    if (r < 3.0f)
                    {
                        if (r >= 1.8f)
                        {
                            SetPx(px, size, size, x, y, Palette.Ink);
                        }
                        else
                        {
                            float hShade = -dx * 0.6f + dy * 0.8f;
                            SetPx(px, size, size, x, y, hShade > 0.55f ? Palette.CyanHi : (hShade > -0.45f ? Palette.CyanMid : Palette.TealDark));
                        }
                        continue;
                    }

                    // Cut 4 spokes
                    float spoke = Mathf.Abs(Mathf.Sin(ang * 2f));
                    if (r > 4.6f && r < 8.4f && spoke > 0.42f) continue;

                    if (r > outer - 1.2f || r < 4.0f)
                    {
                        SetPx(px, size, size, x, y, Palette.Ink);
                    }
                    else
                    {
                        float shade = (-dx * 0.6f + dy * 0.8f) / 14f;
                        Color32 gCol = shade > 0.32f
                            ? Palette.Gold
                            : (shade > 0.04f ? Palette.Amber : (shade > -0.26f ? Palette.RustMid : Palette.UmberDark));
                        SetPx(px, size, size, x, y, gCol);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.5f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateBoulder(List<Object> tracked)
        {
            const int w = 24, h = 24;
            var tex = CreateTexture(w, h, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[w * h];

            FillEllipse(px, w, h, 12f, 10f, 9f, 7f, Palette.Ink);
            FillEllipse(px, w, h, 12f, 10f, 8f, 6f, Palette.FloorMid);
            FillEllipse(px, w, h, 11.4f, 10.6f, 7.2f, 5.2f, Palette.SlateDark);
            FillEllipse(px, w, h, 10.6f, 11.6f, 5.6f, 3.8f, Palette.SlateMid);
            FillEllipse(px, w, h, 9.6f, 12.8f, 3.2f, 1.8f, Palette.SlateHi);
            SetPx(px, w, h, 8, 13, Palette.Silver);
            SetPx(px, w, h, 9, 13, Palette.Silver);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.18f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateLargeBoulder(List<Object> tracked)
        {
            const int w = 32, h = 24;
            var tex = CreateTexture(w, h, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[w * h];

            FillEllipse(px, w, h, 16f, 10f, 13f, 8f, Palette.Ink);
            FillEllipse(px, w, h, 16f, 10f, 12f, 7f, Palette.FloorMid);
            FillEllipse(px, w, h, 15.2f, 10.8f, 10.8f, 6.0f, Palette.SlateDark);
            FillEllipse(px, w, h, 14.0f, 12.0f, 8.2f, 4.4f, Palette.SlateMid);
            FillEllipse(px, w, h, 12.2f, 13.4f, 4.8f, 2.2f, Palette.SlateHi);
            FillRect(px, w, h, 10, 14, 3, 1, Palette.Silver);
            SetPx(px, w, h, 9, 13, Palette.Silver);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.16f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateCrate(List<Object> tracked)
        {
            const int size = 24;
            var tex = CreateTexture(size, size, FilterMode.Point, TextureWrapMode.Clamp, tracked);
            var px = new Color32[size * size];

            FillRect(px, size, size, 4, 4, 16, 16, Palette.Ink);
            FillRect(px, size, size, 5, 5, 14, 14, Palette.RustMid);
            // Dark bottom & right edges
            FillRect(px, size, size, 5, 5, 14, 2, Palette.UmberDark);
            FillRect(px, size, size, 17, 5, 2, 14, Palette.UmberDark);
            // Bright top & left wood bevel
            FillRect(px, size, size, 5, 17, 14, 2, Palette.Amber);
            FillRect(px, size, size, 5, 18, 11, 1, Palette.Gold);
            FillRect(px, size, size, 5, 7, 2, 11, Palette.Amber);

            // Cross slats & diagonal brace (top-left lit, bottom-right shaded)
            FillRect(px, size, size, 7, 11, 10, 2, Palette.UmberDark);
            FillRect(px, size, size, 7, 12, 8, 1, Palette.RustMid);
            for (int i = 0; i < 10; i++)
            {
                SetPx(px, size, size, 7 + i, 7 + i, Palette.UmberDark);
                SetPx(px, size, size, 7 + i, 8 + i, i < 6 ? Palette.Amber : Palette.RustMid);
            }

            // Corner iron straps lit by position
            FillRect(px, size, size, 5, 16, 3, 3, Palette.SlateHi);
            SetPx(px, size, size, 5, 18, Palette.Silver);
            FillRect(px, size, size, 16, 16, 3, 3, Palette.SlateMid);
            FillRect(px, size, size, 5, 5, 3, 3, Palette.SlateMid);
            FillRect(px, size, size, 16, 5, 3, 3, Palette.FloorMid);

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.16f), PixelsPerUnit, tracked);
        }

        public static Sprite CreateSoftGlow(List<Object> tracked)
        {
            const int size = 128;
            var tex = CreateTexture(size, size, FilterMode.Bilinear, TextureWrapMode.Clamp, tracked);
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f)
                    {
                        px[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }
                    float falloff = Mathf.Exp(-d2 * 4.2f) * (1f - d2);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(falloff * 255f), 0, 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return MakeSprite(tex, new Vector2(0.5f, 0.5f), 128f, tracked);
        }
    }
}
