// Pure C# implementation of shrink_sheet.py for live in-Unity preview and comparison.
// Matches the algorithm of Assets/sprite-shrinker/shrink_sheet.py (top-down coordinates internally).
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CrtGlow.Demos
{
    internal static class SpriteShrinker
    {
        public const int SolidThreshold = 96;

        public sealed class Options
        {
            public int columns = 4;
            public int rows = 3;
            public int cell = 32;
            public int width = 26;
            public int margin = 4;
            public bool useEdgeTint = true;
            public Color32 edgeColour = new Color32(0x1E, 0x1F, 0x28, 0xFF);
            public int colourCount; // 0 = disabled, otherwise 2..256
            public int[] mirrorRows = { 2 }; // 1-based row indices
            public bool autoKey = true;
            public Color32 keyColour = new Color32(0xE0, 0x52, 0xA8, 0xFF);
            public float tolerance = 60f;
        }

        public sealed class Result : IDisposable
        {
            public Texture2D sheet;
            public Texture2D nearestSheet;
            public Texture2D bilinearSheet;
            public Texture2D cutSource;
            public int columns;
            public int rows;
            public int sourceRows;
            public int cell;
            public float scale;
            public readonly List<string> warnings = new List<string>();
            public readonly List<float[]> movementPercents = new List<float[]>();

            public void Dispose()
            {
                DestroyTex(ref sheet);
                DestroyTex(ref nearestSheet);
                DestroyTex(ref bilinearSheet);
                DestroyTex(ref cutSource);
            }

            private static void DestroyTex(ref Texture2D tex)
            {
                if (tex == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(tex);
                else UnityEngine.Object.DestroyImmediate(tex);
                tex = null;
            }
        }

        private struct IntBox
        {
            public bool valid;
            public int x0, y0, x1, y1; // exclusive x1, y1 in cell-local top-down coords
        }

        private struct Buffer2D
        {
            public int w, h;
            public Color32[] px; // top-down row-major: index = y * w + x
        }

        public static Result Process(Texture2D source, Options options)
        {
            var result = new Result();
            if (source == null)
            {
                result.warnings.Add("No source texture assigned.");
                return result;
            }

            int cols = Mathf.Max(1, options.columns);
            int rows = Mathf.Max(1, options.rows);
            int cell = Mathf.Clamp(options.cell, 8, 128);
            int targetWidth = options.width > 0 ? Mathf.Min(options.width, cell) : Mathf.Max(1, cell - 6);
            int margin = Mathf.Clamp(options.margin, 0, cell / 2);

            Buffer2D raw = ReadTopDown(source);
            if (raw.w % cols != 0 || raw.h % rows != 0)
            {
                result.warnings.Add("Note: " + raw.w + "x" + raw.h + " does not divide evenly by " + cols + "x" + rows + ".");
            }

            Buffer2D cut = CutBackground(raw, options);
            int cellW = raw.w / cols;
            int cellH = raw.h / rows;

            var boxes = new IntBox[rows, cols];
            int maxDrawnW = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    IntBox b = FindExtent(cut, c * cellW, r * cellH, cellW, cellH);
                    boxes[r, c] = b;
                    if (b.valid)
                    {
                        int bw = b.x1 - b.x0;
                        if (bw > maxDrawnW) maxDrawnW = bw;
                    }
                }
            }

            if (maxDrawnW == 0)
            {
                result.warnings.Add("Nothing to shrink: the sheet is empty. Check key colour.");
                result.cutSource = WriteTopDown(cut, FilterMode.Bilinear);
                return result;
            }

            float scale = targetWidth / (float)maxDrawnW;
            float side = cell / scale;

            Buffer2D outBuf = NewBuffer(cell * cols, cell * rows);
            Buffer2D nearBuf = NewBuffer(cell * cols, cell * rows);
            Buffer2D biBuf = NewBuffer(cell * cols, cell * rows);

            for (int r = 0; r < rows; r++)
            {
                int ground = cellH;
                bool anyValid = false;
                for (int c = 0; c < cols; c++)
                {
                    if (!boxes[r, c].valid) continue;
                    if (!anyValid || boxes[r, c].y1 > ground)
                    {
                        ground = boxes[r, c].y1;
                        anyValid = true;
                    }
                }

                for (int c = 0; c < cols; c++)
                {
                    // Naive nearest & smooth comparisons operate directly on each raw cell.
                    ResampleNearestCell(cut, c * cellW, r * cellH, cellW, cellH, nearBuf, c * cell, r * cell, cell);
                    ResampleBilinearCell(raw, cut, c * cellW, r * cellH, cellW, cellH, biBuf, c * cell, r * cell, cell);

                    if (!boxes[r, c].valid) continue;

                    float left = cellW * 0.5f - side * 0.5f;
                    float top = ground - (cell - margin) / scale;
                    ShrinkCell(cut, c * cellW, r * cellH, cellW, cellH, left, top, side, outBuf, c * cell, r * cell, cell, options);
                }
            }

            if (options.colourCount >= 2)
            {
                LimitColours(outBuf, Mathf.Min(options.colourCount, 256));
            }

            // Diagnostics matching shrink_sheet.py check() and movement()
            CollectWarnings(boxes, rows, cols, cellW, cellH, scale, result.warnings);
            CollectMovement(outBuf, rows, cols, cell, result.movementPercents, result.warnings);

            // Append mirrored rows
            var validMirrors = new List<int>();
            if (options.mirrorRows != null)
            {
                for (int i = 0; i < options.mirrorRows.Length; i++)
                {
                    int mr = options.mirrorRows[i];
                    if (mr >= 1 && mr <= rows) validMirrors.Add(mr);
                }
            }

            int finalRows = rows;
            if (validMirrors.Count > 0)
            {
                outBuf = AppendMirroredRows(outBuf, cols, rows, cell, validMirrors);
                nearBuf = AppendMirroredRows(nearBuf, cols, rows, cell, validMirrors);
                biBuf = AppendMirroredRows(biBuf, cols, rows, cell, validMirrors);
                finalRows = rows + validMirrors.Count;
            }

            result.sheet = WriteTopDown(outBuf, FilterMode.Point);
            result.nearestSheet = WriteTopDown(nearBuf, FilterMode.Point);
            result.bilinearSheet = WriteTopDown(biBuf, FilterMode.Bilinear);
            result.cutSource = WriteTopDown(cut, FilterMode.Bilinear);
            result.columns = cols;
            result.rows = finalRows;
            result.sourceRows = rows;
            result.cell = cell;
            result.scale = scale;
            return result;
        }

        private static Buffer2D NewBuffer(int w, int h)
        {
            return new Buffer2D { w = w, h = h, px = new Color32[w * h] };
        }

        private static Buffer2D ReadTopDown(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            Color32[] bottomUp = tex.GetPixels32();
            var topDown = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int srcRow = (h - 1 - y) * w;
                int dstRow = y * w;
                Array.Copy(bottomUp, srcRow, topDown, dstRow, w);
            }
            return new Buffer2D { w = w, h = h, px = topDown };
        }

        private static Texture2D WriteTopDown(Buffer2D buf, FilterMode filter)
        {
            var bottomUp = new Color32[buf.w * buf.h];
            for (int y = 0; y < buf.h; y++)
            {
                int srcRow = y * buf.w;
                int dstRow = (buf.h - 1 - y) * buf.w;
                Array.Copy(buf.px, srcRow, bottomUp, dstRow, buf.w);
            }

            var tex = new Texture2D(buf.w, buf.h, TextureFormat.RGBA32, false)
            {
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixels32(bottomUp);
            tex.Apply(false, false);
            return tex;
        }

        private static Buffer2D CutBackground(Buffer2D src, Options opts)
        {
            int w = src.w;
            int h = src.h;
            bool hasAlpha = false;
            for (int i = 0; i < src.px.Length; i++)
            {
                if (src.px[i].a < SolidThreshold)
                {
                    hasAlpha = true;
                    break;
                }
            }

            if (opts.autoKey && hasAlpha)
            {
                var copy = new Color32[src.px.Length];
                Array.Copy(src.px, copy, src.px.Length);
                return new Buffer2D { w = w, h = h, px = copy };
            }

            Color32 key = opts.autoKey ? src.px[0] : opts.keyColour;
            float tol = opts.tolerance;
            var mask = new bool[w * h];
            for (int i = 0; i < src.px.Length; i++)
            {
                Color32 p = src.px[i];
                float diff = Mathf.Max(
                    Mathf.Abs(p.r - key.r),
                    Mathf.Max(Mathf.Abs(p.g - key.g), Mathf.Abs(p.b - key.b)));
                mask[i] = diff > tol;
            }

            // 3x3 min filter removes 1px mixed edge fringe.
            var outPx = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool solid = true;
                    for (int dy = -1; dy <= 1 && solid; dy++)
                    {
                        int ny = Mathf.Clamp(y + dy, 0, h - 1);
                        int row = ny * w;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = Mathf.Clamp(x + dx, 0, w - 1);
                            if (!mask[row + nx])
                            {
                                solid = false;
                                break;
                            }
                        }
                    }

                    Color32 p = src.px[y * w + x];
                    outPx[y * w + x] = new Color32(p.r, p.g, p.b, solid ? (byte)255 : (byte)0);
                }
            }

            return new Buffer2D { w = w, h = h, px = outPx };
        }

        private static IntBox FindExtent(Buffer2D buf, int ox, int oy, int cw, int ch)
        {
            int minX = cw, minY = ch, maxX = -1, maxY = -1;
            for (int y = 0; y < ch; y++)
            {
                int row = (oy + y) * buf.w + ox;
                for (int x = 0; x < cw; x++)
                {
                    if (buf.px[row + x].a >= SolidThreshold)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX) return default;
            return new IntBox { valid = true, x0 = minX, y0 = minY, x1 = maxX + 1, y1 = maxY + 1 };
        }

        private static void ShrinkCell(
            Buffer2D cut, int ox, int oy, int cw, int ch,
            float left, float top, float side,
            Buffer2D dst, int dx0, int dy0, int cell,
            Options opts)
        {
            float step = side / cell;
            for (int ty = 0; ty < cell; ty++)
            {
                float sy0 = top + ty * step;
                float sy1 = sy0 + step;
                int iy0 = Mathf.Max(0, Mathf.FloorToInt(sy0));
                int iy1 = Mathf.Min(ch - 1, Mathf.FloorToInt(sy1 - 1e-5f));

                for (int tx = 0; tx < cell; tx++)
                {
                    float sx0 = left + tx * step;
                    float sx1 = sx0 + step;
                    int ix0 = Mathf.Max(0, Mathf.FloorToInt(sx0));
                    int ix1 = Mathf.Min(cw - 1, Mathf.FloorToInt(sx1 - 1e-5f));

                    float area = step * step;
                    float sumR = 0f, sumG = 0f, sumB = 0f, sumA = 0f;

                    for (int sy = iy0; sy <= iy1; sy++)
                    {
                        float wy = Mathf.Min(sy1, sy + 1f) - Mathf.Max(sy0, sy);
                        if (wy <= 0f) continue;
                        int row = (oy + sy) * cut.w + ox;

                        for (int sx = ix0; sx <= ix1; sx++)
                        {
                            float wx = Mathf.Min(sx1, sx + 1f) - Mathf.Max(sx0, sx);
                            if (wx <= 0f) continue;

                            Color32 p = cut.px[row + sx];
                            if (p.a < SolidThreshold) continue;

                            float w = wx * wy;
                            float a = (p.a / 255f) * w;
                            sumR += p.r * a;
                            sumG += p.g * a;
                            sumB += p.b * a;
                            sumA += a;
                        }
                    }

                    float cover = sumA / area;
                    if (cover < 0.5f)
                    {
                        dst.px[(dy0 + ty) * dst.w + (dx0 + tx)] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float inv = 1f / Mathf.Max(sumA, 1e-4f);
                    float r = sumR * inv;
                    float g = sumG * inv;
                    float b = sumB * inv;

                    if (opts.useEdgeTint)
                    {
                        float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                        float dark = Mathf.Clamp01((46f - lum) / 46f);
                        r += (Mathf.Max(r, opts.edgeColour.r) - r) * dark;
                        g += (Mathf.Max(g, opts.edgeColour.g) - g) * dark;
                        b += (Mathf.Max(b, opts.edgeColour.b) - b) * dark;
                    }

                    dst.px[(dy0 + ty) * dst.w + (dx0 + tx)] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                        255);
                }
            }
        }

        private static void ResampleNearestCell(
            Buffer2D cut, int ox, int oy, int cw, int ch,
            Buffer2D dst, int dx0, int dy0, int cell)
        {
            for (int ty = 0; ty < cell; ty++)
            {
                int sy = Mathf.Clamp(Mathf.FloorToInt((ty + 0.5f) * ch / cell), 0, ch - 1);
                int srcRow = (oy + sy) * cut.w + ox;
                int dstRow = (dy0 + ty) * dst.w + dx0;
                for (int tx = 0; tx < cell; tx++)
                {
                    int sx = Mathf.Clamp(Mathf.FloorToInt((tx + 0.5f) * cw / cell), 0, cw - 1);
                    dst.px[dstRow + tx] = cut.px[srcRow + sx];
                }
            }
        }

        private static void ResampleBilinearCell(
            Buffer2D raw, Buffer2D cut, int ox, int oy, int cw, int ch,
            Buffer2D dst, int dx0, int dy0, int cell)
        {
            // Area average using raw RGB with un-thresholded soft alpha so blur & pale fringe are clearly visible.
            float stepX = cw / (float)cell;
            float stepY = ch / (float)cell;
            for (int ty = 0; ty < cell; ty++)
            {
                float sy0 = ty * stepY;
                float sy1 = sy0 + stepY;
                int iy0 = Mathf.Max(0, Mathf.FloorToInt(sy0));
                int iy1 = Mathf.Min(ch - 1, Mathf.FloorToInt(sy1 - 1e-5f));
                for (int tx = 0; tx < cell; tx++)
                {
                    float sx0 = tx * stepX;
                    float sx1 = sx0 + stepX;
                    int ix0 = Mathf.Max(0, Mathf.FloorToInt(sx0));
                    int ix1 = Mathf.Min(cw - 1, Mathf.FloorToInt(sx1 - 1e-5f));

                    float sr = 0f, sg = 0f, sb = 0f, sa = 0f, sw = 0f;
                    for (int sy = iy0; sy <= iy1; sy++)
                    {
                        float wy = Mathf.Min(sy1, sy + 1f) - Mathf.Max(sy0, sy);
                        int rRow = (oy + sy) * raw.w + ox;
                        int cRow = (oy + sy) * cut.w + ox;
                        for (int sx = ix0; sx <= ix1; sx++)
                        {
                            float wx = Mathf.Min(sx1, sx + 1f) - Mathf.Max(sx0, sx);
                            float w = wx * wy;
                            Color32 rp = raw.px[rRow + sx];
                            Color32 cp = cut.px[cRow + sx];
                            sr += rp.r * w;
                            sg += rp.g * w;
                            sb += rp.b * w;
                            sa += cp.a * w;
                            sw += w;
                        }
                    }

                    if (sw <= 1e-5f) continue;
                    dst.px[(dy0 + ty) * dst.w + (dx0 + tx)] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(sr / sw), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(sg / sw), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(sb / sw), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(sa / sw), 0, 255));
                }
            }
        }

        private static Buffer2D AppendMirroredRows(Buffer2D buf, int cols, int rows, int cell, List<int> mirrorRows)
        {
            var outBuf = NewBuffer(buf.w, (rows + mirrorRows.Count) * cell);
            Array.Copy(buf.px, outBuf.px, buf.px.Length);

            for (int i = 0; i < mirrorRows.Count; i++)
            {
                int srcR = mirrorRows[i] - 1;
                int dstR = rows + i;
                for (int c = 0; c < cols; c++)
                {
                    for (int y = 0; y < cell; y++)
                    {
                        int srcRow = (srcR * cell + y) * buf.w + c * cell;
                        int dstRow = (dstR * cell + y) * outBuf.w + c * cell;
                        for (int x = 0; x < cell; x++)
                        {
                            outBuf.px[dstRow + x] = buf.px[srcRow + (cell - 1 - x)];
                        }
                    }
                }
            }
            return outBuf;
        }

        private static void CollectWarnings(IntBox[,] boxes, int rows, int cols, int cellW, int cellH, float scale, List<string> warnings)
        {
            for (int r = 0; r < rows; r++)
            {
                int validCount = 0;
                float minW = float.MaxValue, maxW = 0f;
                float minH = float.MaxValue, maxH = 0f;
                float minMid = float.MaxValue, maxMid = float.MinValue;

                for (int c = 0; c < cols; c++)
                {
                    IntBox b = boxes[r, c];
                    string name = "row " + (r + 1) + ", column " + (c + 1);
                    if (!b.valid)
                    {
                        warnings.Add("Check " + name + ": empty");
                        continue;
                    }
                    if (b.x0 == 0 || b.y0 == 0 || b.x1 == cellW || b.y1 == cellH)
                    {
                        warnings.Add("Check " + name + ": touches the edge of its cell. Is the grid right?");
                    }

                    validCount++;
                    float bw = (b.x1 - b.x0) * scale;
                    float bh = (b.y1 - b.y0) * scale;
                    float mid = ((b.x0 + b.x1) * 0.5f - cellW * 0.5f) * scale;

                    if (bw < minW) minW = bw;
                    if (bw > maxW) maxW = bw;
                    if (bh < minH) minH = bh;
                    if (bh > maxH) maxH = bh;
                    if (mid < minMid) minMid = mid;
                    if (mid > maxMid) maxMid = mid;
                }

                if (validCount > 0)
                {
                    if (maxW - minW > Mathf.Max(2f, 0.12f * maxW))
                    {
                        warnings.Add("Check row " + (r + 1) + ": the width changes from " + minW.ToString("0") + " to " + maxW.ToString("0") + " pixels");
                    }
                    if (maxH - minH > Mathf.Max(2f, 0.12f * maxH))
                    {
                        warnings.Add("Check row " + (r + 1) + ": the height changes from " + minH.ToString("0") + " to " + maxH.ToString("0") + " pixels");
                    }
                    if (maxMid - minMid > 2f)
                    {
                        warnings.Add("Check row " + (r + 1) + ": slides " + (maxMid - minMid).ToString("0") + " pixels sideways");
                    }
                }
            }
        }

        private static void CollectMovement(Buffer2D sheet, int rows, int cols, int cell, List<float[]> movementPercents, List<string> warnings)
        {
            for (int r = 0; r < rows; r++)
            {
                if (cols <= 1)
                {
                    movementPercents.Add(new float[0]);
                    continue;
                }

                var rowMoves = new float[cols - 1];
                for (int c = 0; c < cols - 1; c++)
                {
                    int changed = 0;
                    int occupied = 0;
                    for (int y = 0; y < cell; y++)
                    {
                        int baseRow = (r * cell + y) * sheet.w;
                        for (int x = 0; x < cell; x++)
                        {
                            Color32 p = sheet.px[baseRow + c * cell + x];
                            Color32 q = sheet.px[baseRow + (c + 1) * cell + x];
                            if (p.a > 0 || q.a > 0)
                            {
                                occupied++;
                                int maxDiff = Mathf.Max(
                                    Mathf.Max(Mathf.Abs(p.r - q.r), Mathf.Abs(p.g - q.g)),
                                    Mathf.Max(Mathf.Abs(p.b - q.b), Mathf.Abs(p.a - q.a)));
                                if (maxDiff > 40) changed++;
                            }
                        }
                    }

                    float pct = 100f * changed / Mathf.Max(1, occupied);
                    rowMoves[c] = pct;
                    if (pct < 5f)
                    {
                        warnings.Add("Check row " + (r + 1) + ": frames " + (c + 1) + " and " + (c + 2) + " look almost the same at this size");
                    }
                }
                movementPercents.Add(rowMoves);
            }
        }

        // --- Median-Cut Palette Quantization ---

        private sealed class ColourBucket
        {
            public List<int> indices;
            public int minR, maxR, minG, maxG, minB, maxB;

            public void ComputeBounds(Color32[] px)
            {
                minR = minG = minB = 255;
                maxR = maxG = maxB = 0;
                for (int i = 0; i < indices.Count; i++)
                {
                    Color32 c = px[indices[i]];
                    if (c.r < minR) minR = c.r;
                    if (c.r > maxR) maxR = c.r;
                    if (c.g < minG) minG = c.g;
                    if (c.g > maxG) maxG = c.g;
                    if (c.b < minB) minB = c.b;
                    if (c.b > maxB) maxB = c.b;
                }
            }

            public int LargestRange()
            {
                return Mathf.Max(maxR - minR, Mathf.Max(maxG - minG, maxB - minB));
            }

            public int LargestChannel()
            {
                int rr = maxR - minR;
                int rg = maxG - minG;
                int rb = maxB - minB;
                if (rr >= rg && rr >= rb) return 0;
                if (rg >= rb) return 1;
                return 2;
            }
        }

        private static void LimitColours(Buffer2D buf, int count)
        {
            var solid = new List<int>(buf.px.Length / 2);
            for (int i = 0; i < buf.px.Length; i++)
            {
                if (buf.px[i].a > 0) solid.Add(i);
            }
            if (solid.Count == 0) return;

            var initial = new ColourBucket { indices = solid };
            initial.ComputeBounds(buf.px);
            var buckets = new List<ColourBucket> { initial };

            while (buckets.Count < count)
            {
                int splitIdx = -1;
                int bestScore = 0;
                for (int i = 0; i < buckets.Count; i++)
                {
                    var b = buckets[i];
                    if (b.indices.Count <= 1) continue;
                    int range = b.LargestRange();
                    if (range > bestScore)
                    {
                        bestScore = range;
                        splitIdx = i;
                    }
                }
                if (splitIdx < 0) break;

                var chosen = buckets[splitIdx];
                buckets.RemoveAt(splitIdx);
                int ch = chosen.LargestChannel();
                chosen.indices.Sort((a, b) =>
                {
                    Color32 ca = buf.px[a];
                    Color32 cb = buf.px[b];
                    if (ch == 0) return ca.r.CompareTo(cb.r);
                    if (ch == 1) return ca.g.CompareTo(cb.g);
                    return ca.b.CompareTo(cb.b);
                });

                int mid = chosen.indices.Count / 2;
                var left = new ColourBucket { indices = chosen.indices.GetRange(0, mid) };
                var right = new ColourBucket { indices = chosen.indices.GetRange(mid, chosen.indices.Count - mid) };
                left.ComputeBounds(buf.px);
                right.ComputeBounds(buf.px);
                buckets.Add(left);
                buckets.Add(right);
            }

            for (int i = 0; i < buckets.Count; i++)
            {
                var b = buckets[i];
                long sr = 0, sg = 0, sb = 0;
                for (int j = 0; j < b.indices.Count; j++)
                {
                    Color32 c = buf.px[b.indices[j]];
                    sr += c.r;
                    sg += c.g;
                    sb += c.b;
                }
                int n = Mathf.Max(1, b.indices.Count);
                var avg = new Color32((byte)(sr / n), (byte)(sg / n), (byte)(sb / n), 255);
                for (int j = 0; j < b.indices.Count; j++)
                {
                    buf.px[b.indices[j]] = avg;
                }
            }
        }
    }
}
