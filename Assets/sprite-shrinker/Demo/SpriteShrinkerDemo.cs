// Interactive demo scene for Sprite Shrinker (Assets/sprite-shrinker/shrink_sheet.py).
// Generates an original anti-aliased high-resolution mining bot sheet in code, runs
// SpriteShrinker live, compares High-Res / Nearest / Smooth / Sprite Shrinker side by side,
// and displays live diagnostics. Optional: drop your own readable Texture2D into customSourceSheet.
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CrtGlow.Demos
{
    [ExecuteAlways]
    public class SpriteShrinkerDemo : MonoBehaviour
    {
        private const int UiLayer = 5;
        private const int GenCols = 4;
        private const int GenRows = 3;
        private const int GenCellSize = 128;

        private enum SheetMode
        {
            CleanBot,
            FlawedBot,
            Custom
        }

        [Header("Cameras")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Camera uiCamera;

        [Header("Optional Custom Source Sheet (Read/Write Enabled)")]
        [SerializeField] private Texture2D customSourceSheet;
        [SerializeField] private int customColumns = 4;
        [SerializeField] private int customRows = 3;

        // Current options
        private SheetMode _sheetMode = SheetMode.CleanBot;
        private int _cellSize = 32;
        private int _compareRow; // 0 = South, 1 = East, 2 = North
        private bool _edgeLift = true;
        private bool _mirrorRow2 = true;
        private int _paletteIndex; // 0=Off, 1=16, 2=32
        private bool _previewRetroFilters;
        private bool _playing = true;
        private int _frameIndex;
        private float _fps = 7f;
        private float _frameTimer;
        private bool _panelExpanded = true;

        // Generated sources & result
        private Texture2D _cleanSource;
        private Texture2D _flawedSource;
        private Texture2D _activeSource;
        private SpriteShrinker.Result _result;

        // World stage & tracked objects
        private GameObject _stageRoot;
        private GameObject _uiRoot;
        private GameObject _controlBody;
        private Font _uiFont;
        private readonly List<UnityEngine.Object> _trackedAssets = new List<UnityEngine.Object>();
        private Sprite _whitePixelSprite;

        private SpriteRenderer _srcRenderer;
        private SpriteRenderer _nearRenderer;
        private SpriteRenderer _biRenderer;
        private SpriteRenderer _outRenderer;
        private SpriteRenderer _sheetPreviewRenderer;
        private readonly List<SpriteRenderer> _marchRenderers = new List<SpriteRenderer>();
        private readonly List<Text> _marchLabels = new List<Text>();

        // Cached animated sprites (rebuilt only when _result changes)
        private Sprite[] _srcRowSprites;
        private Sprite[] _nearRowSprites;
        private Sprite[] _biRowSprites;
        private Sprite[] _outRowSprites;
        private Sprite[,] _allRowSprites;
        private Sprite _fullSheetSprite;

        // HUD controls & screen-space labels
        private struct WorldLabel
        {
            public Text text;
            public Vector3 worldPos;
        }

        private readonly List<WorldLabel> _worldLabels = new List<WorldLabel>();
        private Text _infoText;
        private Text _diagnosticsText;
        private Text _hideLabel;
        private Text _sheetModeLabel;
        private Text _cellLabel;
        private Text _rowLabel;
        private Text _edgeLabel;
        private Text _mirrorLabel;
        private Text _paletteLabel;
        private Text _retroLabel;
        private Text _playLabel;
        private Text _fpsValue;
        private Slider _fpsSlider;
        private bool _syncingUi;

        // Safe reflection hooks into CrtGlow.RetroFilterFeature (no hard cross-folder dependency)
        private Type _retroType;
        private FieldInfo _ditherMutedField;
        private FieldInfo _pixelateMutedField;
        private FieldInfo _crtMutedField;
        private bool _savedRetroFlags;
        private bool _origDitherMuted;
        private bool _origPixelateMuted;
        private bool _origCrtMuted;

        private static readonly int[] PaletteOptions = { 0, 16, 32 };
        private static readonly int[] CellOptions = { 16, 24, 32, 48 };

        private void OnEnable()
        {
            EnsureCameras();
            BuildStage();
            RebuildSheet();
        }

        private void OnDisable()
        {
            DestroyAll();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            InitRetroReflection();
            BuildHud();
            SyncUiFromState();
            UpdateWorldLabels();
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;
            RestoreRetroFlags();
        }

        private void EnsureCameras()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null && uiCamera == null)
            {
                var stackField = mainCamera.GetComponent("UniversalAdditionalCameraData");
                if (stackField != null)
                {
                    var prop = stackField.GetType().GetProperty("cameraStack");
                    if (prop != null)
                    {
                        var list = prop.GetValue(stackField) as List<Camera>;
                        if (list != null && list.Count > 0) uiCamera = list[0];
                    }
                }
            }
        }

        private void InitRetroReflection()
        {
            _retroType = Type.GetType("CrtGlow.RetroFilterFeature, Assembly-CSharp");
            if (_retroType == null) return;

            const BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
            _ditherMutedField = _retroType.GetField("DitherMuted", flags);
            _pixelateMutedField = _retroType.GetField("PixelateMuted", flags);
            _crtMutedField = _retroType.GetField("CrtMuted", flags);

            if (_ditherMutedField != null && _pixelateMutedField != null && _crtMutedField != null)
            {
                _origDitherMuted = (bool)_ditherMutedField.GetValue(null);
                _origPixelateMuted = (bool)_pixelateMutedField.GetValue(null);
                _origCrtMuted = (bool)_crtMutedField.GetValue(null);
                _savedRetroFlags = true;
                ApplyRetroPreviewState();
            }
        }

        private void ApplyRetroPreviewState()
        {
            if (!_savedRetroFlags) return;
            bool muted = !_previewRetroFilters;
            _ditherMutedField.SetValue(null, muted);
            _pixelateMutedField.SetValue(null, true);
            _crtMutedField.SetValue(null, muted);
        }

        private void RestoreRetroFlags()
        {
            if (!_savedRetroFlags) return;
            _ditherMutedField.SetValue(null, _origDitherMuted);
            _pixelateMutedField.SetValue(null, _origPixelateMuted);
            _crtMutedField.SetValue(null, _origCrtMuted);
            _savedRetroFlags = false;
        }

        private void DestroyAll()
        {
            ClearCachedSprites();
            if (_result != null)
            {
                _result.Dispose();
                _result = null;
            }
            SafeDestroy(_cleanSource);
            _cleanSource = null;
            SafeDestroy(_flawedSource);
            _flawedSource = null;
            _activeSource = null;

            SafeDestroy(_stageRoot);
            _stageRoot = null;
            SafeDestroy(_uiRoot);
            _uiRoot = null;

            _marchRenderers.Clear();
            _marchLabels.Clear();
            _worldLabels.Clear();

            for (int i = _trackedAssets.Count - 1; i >= 0; i--)
            {
                SafeDestroy(_trackedAssets[i]);
            }
            _trackedAssets.Clear();
            _whitePixelSprite = null;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private readonly List<UnityEngine.Object> _spriteCache = new List<UnityEngine.Object>();

        private void ClearCachedSprites()
        {
            for (int i = _spriteCache.Count - 1; i >= 0; i--)
            {
                SafeDestroy(_spriteCache[i]);
            }
            _spriteCache.Clear();
            _srcRowSprites = null;
            _nearRowSprites = null;
            _biRowSprites = null;
            _outRowSprites = null;
            _allRowSprites = null;
            _fullSheetSprite = null;
        }

        private Sprite TrackSprite(Texture2D tex, Rect rect, float ppu)
        {
            var s = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            s.hideFlags = HideFlags.DontSave;
            _spriteCache.Add(s);
            return s;
        }

        // --- Stage Setup ---

        private void BuildStage()
        {
            SafeDestroy(_stageRoot);
            _marchRenderers.Clear();

            _stageRoot = new GameObject("_SpriteShrinkerStage") { hideFlags = HideFlags.DontSave };

            var whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave
            };
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
            _trackedAssets.Add(whiteTex);
            _whitePixelSprite = Sprite.Create(whiteTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            _whitePixelSprite.hideFlags = HideFlags.DontSave;
            _trackedAssets.Add(_whitePixelSprite);

            // Top row: 4 side-by-side comparison pedestals
            float[] px = { -3.75f, -1.25f, 1.25f, 3.75f };
            float py = 1.65f;
            const float boxSize = 2.15f;

            _srcRenderer = CreatePedestal("SrcPedestal", new Vector3(px[0], py, 0f), boxSize, new Color(0.18f, 0.16f, 0.15f));
            _nearRenderer = CreatePedestal("NearPedestal", new Vector3(px[1], py, 0f), boxSize, new Color(0.18f, 0.16f, 0.15f));
            _biRenderer = CreatePedestal("SmoothPedestal", new Vector3(px[2], py, 0f), boxSize, new Color(0.18f, 0.16f, 0.15f));
            _outRenderer = CreatePedestal("ShrinkerPedestal", new Vector3(px[3], py, 0f), boxSize, new Color(0.16f, 0.22f, 0.19f));

            // Horizontal reference ground line spanning the 4 pedestals to inspect foot alignment.
            CreateRect("GroundGuide", new Vector3(0f, py - 0.72f, 0f), new Vector2(9.75f, 0.025f), new Color(0.95f, 0.76f, 0.36f, 0.45f), 1);

            // Bottom-left: all rows marching together
            float marchY = -1.75f;
            for (int i = 0; i < 4; i++)
            {
                float mx = -4.2f + i * 1.48f;
                var mr = CreatePedestal("March_" + i, new Vector3(mx, marchY, 0f), 1.32f, new Color(0.18f, 0.16f, 0.15f));
                _marchRenderers.Add(mr);
            }
            CreateRect("MarchGround", new Vector3(-1.98f, marchY - 0.44f, 0f), new Vector2(5.78f, 0.02f), new Color(0.95f, 0.76f, 0.36f, 0.35f), 1);

            // Bottom-right: packed output sprite sheet preview
            CreateRect("SheetBorder", new Vector3(2.9f, marchY, 0f), new Vector2(3.38f, 2.86f), new Color(0.32f, 0.30f, 0.28f), -2);
            CreateRect("SheetBg", new Vector3(2.9f, marchY, 0f), new Vector2(3.26f, 2.74f), new Color(0.15f, 0.14f, 0.13f), -1);
            var sheetGo = new GameObject("SheetPreview") { hideFlags = HideFlags.DontSave };
            sheetGo.transform.SetParent(_stageRoot.transform, false);
            sheetGo.transform.position = new Vector3(2.9f, marchY, 0f);
            _sheetPreviewRenderer = sheetGo.AddComponent<SpriteRenderer>();
            _sheetPreviewRenderer.sortingOrder = 2;
        }

        private SpriteRenderer CreatePedestal(string name, Vector3 pos, float size, Color bgColor)
        {
            CreateRect(name + "_Border", pos, new Vector2(size + 0.10f, size + 0.10f), new Color(0.34f, 0.31f, 0.29f), -2);
            CreateRect(name + "_Bg", pos, new Vector2(size, size), bgColor, -1);

            var go = new GameObject(name + "_Sprite") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 2;
            return sr;
        }

        private void CreateRect(string name, Vector3 pos, Vector2 size, Color color, int sortOrder)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_stageRoot.transform, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whitePixelSprite;
            sr.color = color;
            sr.sortingOrder = sortOrder;
        }

        // --- Shrink & Sprite Slice ---

        private Texture2D GetActiveSource(out int cols, out int rows)
        {
            if (_sheetMode == SheetMode.Custom && customSourceSheet != null && customSourceSheet.isReadable)
            {
                cols = Mathf.Max(1, customColumns);
                rows = Mathf.Max(1, customRows);
                return customSourceSheet;
            }

            if (_sheetMode == SheetMode.FlawedBot)
            {
                if (_flawedSource == null) _flawedSource = GenerateBotSheet(true);
                cols = GenCols;
                rows = GenRows;
                return _flawedSource;
            }

            if (_cleanSource == null) _cleanSource = GenerateBotSheet(false);
            cols = GenCols;
            rows = GenRows;
            return _cleanSource;
        }

        private void RebuildSheet()
        {
            ClearCachedSprites();
            if (_result != null)
            {
                _result.Dispose();
                _result = null;
            }

            _activeSource = GetActiveSource(out int cols, out int rows);
            if (_compareRow >= rows) _compareRow = 0;

            var opts = new SpriteShrinker.Options
            {
                columns = cols,
                rows = rows,
                cell = _cellSize,
                width = Mathf.Max(8, _cellSize - 6),
                margin = Mathf.Max(2, _cellSize / 8),
                useEdgeTint = _edgeLift,
                edgeColour = new Color32(0x1E, 0x1F, 0x28, 0xFF),
                colourCount = PaletteOptions[_paletteIndex],
                mirrorRows = (_mirrorRow2 && rows >= 2) ? new[] { 2 } : new int[0],
                autoKey = true,
                tolerance = 60f
            };

            _result = SpriteShrinker.Process(_activeSource, opts);
            if (_result.sheet == null)
            {
                SyncDiagnostics();
                return;
            }

            // Slice animated comparison sprites for _compareRow
            int srcCellW = _activeSource.width / cols;
            int srcCellH = _activeSource.height / rows;
            float srcPpu = Mathf.Max(srcCellW, srcCellH) / 1.9f;
            float outPpu = _result.cell / 1.9f;

            _srcRowSprites = SliceRow(_result.cutSource, cols, rows, srcCellW, srcCellH, _compareRow, srcPpu);
            _nearRowSprites = SliceRow(_result.nearestSheet, cols, _result.rows, _result.cell, _result.cell, _compareRow, outPpu);
            _biRowSprites = SliceRow(_result.bilinearSheet, cols, _result.rows, _result.cell, _result.cell, _compareRow, outPpu);
            _outRowSprites = SliceRow(_result.sheet, cols, _result.rows, _result.cell, _result.cell, _compareRow, outPpu);

            // Slice all rows for bottom-left marching display
            float marchPpu = _result.cell / 1.15f;
            _allRowSprites = new Sprite[_result.rows, cols];
            for (int r = 0; r < _result.rows; r++)
            {
                var rowSet = SliceRow(_result.sheet, cols, _result.rows, _result.cell, _result.cell, r, marchPpu);
                for (int c = 0; c < cols; c++)
                {
                    _allRowSprites[r, c] = rowSet[c];
                }
            }

            // Full packed sheet sprite fitted inside the preview frame (3.1 x 2.6 units)
            float fitPpu = Mathf.Max(_result.sheet.width / 3.05f, _result.sheet.height / 2.55f);
            _fullSheetSprite = TrackSprite(_result.sheet, new Rect(0, 0, _result.sheet.width, _result.sheet.height), fitPpu);
            if (_sheetPreviewRenderer != null) _sheetPreviewRenderer.sprite = _fullSheetSprite;

            ApplyFrame();
            SyncDiagnostics();
        }

        private Sprite[] SliceRow(Texture2D tex, int cols, int totalRows, int cw, int ch, int topDownRow, float ppu)
        {
            var sprites = new Sprite[cols];
            if (tex == null) return sprites;
            // Convert top-down row index to Unity bottom-up Rect y.
            int unityY = (totalRows - 1 - topDownRow) * ch;
            for (int c = 0; c < cols; c++)
            {
                sprites[c] = TrackSprite(tex, new Rect(c * cw, unityY, cw, ch), ppu);
            }
            return sprites;
        }

        private void ApplyFrame()
        {
            if (_result == null || _result.sheet == null || _srcRowSprites == null || _srcRowSprites.Length == 0) return;

            int cols = _result.columns;
            int f = ((_frameIndex % cols) + cols) % cols;

            if (_srcRenderer != null) _srcRenderer.sprite = _srcRowSprites[f];
            if (_nearRenderer != null) _nearRenderer.sprite = _nearRowSprites[f];
            if (_biRenderer != null) _biRenderer.sprite = _biRowSprites[f];
            if (_outRenderer != null) _outRenderer.sprite = _outRowSprites[f];

            string[] dirNames = { "South", "East", "North", "West (Mir.)" };
            for (int i = 0; i < _marchRenderers.Count; i++)
            {
                var sr = _marchRenderers[i];
                if (i < _result.rows)
                {
                    sr.enabled = true;
                    sr.sprite = _allRowSprites[i, f];
                }
                else
                {
                    sr.enabled = false;
                }

                if (i < _marchLabels.Count)
                {
                    _marchLabels[i].text = i < _result.rows
                        ? (i < dirNames.Length ? dirNames[i] : "Row " + (i + 1))
                        : "";
                }
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) TogglePlay();
                if (kb.hKey.wasPressedThisFrame) TogglePanel();
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) StepFrame(1);
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) StepFrame(-1);
                if (kb.digit1Key.wasPressedThisFrame) SetCompareRow(0);
                if (kb.digit2Key.wasPressedThisFrame) SetCompareRow(1);
                if (kb.digit3Key.wasPressedThisFrame) SetCompareRow(2);
            }

            if (_playing && _result != null && _result.columns > 0)
            {
                _frameTimer += Time.deltaTime;
                float interval = 1f / Mathf.Max(1f, _fps);
                if (_frameTimer >= interval)
                {
                    _frameTimer -= interval;
                    _frameIndex = (_frameIndex + 1) % _result.columns;
                    ApplyFrame();
                }
            }

            UpdateWorldLabels();
        }

        // --- Controls ---

        private void CycleSheetMode()
        {
            if (_sheetMode == SheetMode.CleanBot) _sheetMode = SheetMode.FlawedBot;
            else if (_sheetMode == SheetMode.FlawedBot && customSourceSheet != null && customSourceSheet.isReadable) _sheetMode = SheetMode.Custom;
            else _sheetMode = SheetMode.CleanBot;
            RebuildSheet();
            SyncUiFromState();
        }

        private void CycleCellSize()
        {
            int idx = Array.IndexOf(CellOptions, _cellSize);
            _cellSize = CellOptions[(idx + 1) % CellOptions.Length];
            RebuildSheet();
            SyncUiFromState();
        }

        private void CycleCompareRow()
        {
            int maxRows = _result != null ? Mathf.Max(1, _result.sourceRows) : 3;
            _compareRow = (_compareRow + 1) % maxRows;
            RebuildSheet();
            SyncUiFromState();
        }

        private void SetCompareRow(int row)
        {
            int maxRows = _result != null ? Mathf.Max(1, _result.sourceRows) : 3;
            if (row < 0 || row >= maxRows) return;
            _compareRow = row;
            RebuildSheet();
            SyncUiFromState();
        }

        private void ToggleEdgeLift()
        {
            _edgeLift = !_edgeLift;
            RebuildSheet();
            SyncUiFromState();
        }

        private void ToggleMirror()
        {
            _mirrorRow2 = !_mirrorRow2;
            RebuildSheet();
            SyncUiFromState();
        }

        private void CyclePalette()
        {
            _paletteIndex = (_paletteIndex + 1) % PaletteOptions.Length;
            RebuildSheet();
            SyncUiFromState();
        }

        private void ToggleRetroPreview()
        {
            _previewRetroFilters = !_previewRetroFilters;
            ApplyRetroPreviewState();
            SyncUiFromState();
        }

        private void TogglePlay()
        {
            _playing = !_playing;
            SyncUiFromState();
        }

        private void StepFrame(int delta)
        {
            if (_result == null || _result.columns <= 0) return;
            _playing = false;
            _frameIndex = ((_frameIndex + delta) % _result.columns + _result.columns) % _result.columns;
            ApplyFrame();
            SyncUiFromState();
        }

        private void TogglePanel()
        {
            _panelExpanded = !_panelExpanded;
            if (_controlBody != null) _controlBody.SetActive(_panelExpanded);
            if (_hideLabel != null) _hideLabel.text = _panelExpanded ? "[H] Hide" : "[H] Show";
        }

        // --- Procedural High-Res Mining Bot Sheet (512x384, 4x3 cells of 128x128) ---

        private static Texture2D GenerateBotSheet(bool flawed)
        {
            const int w = GenCols * GenCellSize;
            const int h = GenRows * GenCellSize;
            var pixels = new Color32[w * h];
            // Solid magenta-chroma backdrop unused by the bot (auto-keyed from top-left pixel).
            Color32 bg = new Color32(0xE0, 0x52, 0xA8, 0xFF);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            for (int r = 0; r < GenRows; r++)
            {
                for (int c = 0; c < GenCols; c++)
                {
                    int ox = c * GenCellSize;
                    int oy = r * GenCellSize; // top-down cell origin

                    float shiftX = 0f;
                    float scale = 1f;
                    int poseFrame = c;

                    if (flawed)
                    {
                        // Deliberate AI-sheet flaws to trigger diagnostics:
                        if (r == 0) shiftX = (c - 1.5f) * 9f; // sideways slide
                        if (r == 1) scale = c == 0 ? 0.78f : (c == 2 ? 1.12f : 0.96f); // height/width jump
                        if (r == 2 && c == 3) poseFrame = 2; // duplicate frames 3 & 4
                    }

                    DrawBotCell(pixels, w, h, ox, oy, GenCellSize, r, poseFrame, shiftX, scale, bg);
                }
            }

            // Flip top-down -> Unity bottom-up
            var bottomUp = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Array.Copy(pixels, y * w, bottomUp, (h - 1 - y) * w, w);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            tex.SetPixels32(bottomUp);
            tex.Apply(false, false);
            return tex;
        }

        private static float SdRoundBox(Vector2 p, Vector2 b, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x) - b.x + r, Mathf.Abs(p.y) - b.y + r);
            float outside = Mathf.Sqrt(Mathf.Max(q.x, 0f) * Mathf.Max(q.x, 0f) + Mathf.Max(q.y, 0f) * Mathf.Max(q.y, 0f));
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            return outside + inside - r;
        }

        private static float SdCircle(Vector2 p, float r)
        {
            return p.magnitude - r;
        }

        private static void BlendShape(ref Color col, float sd, float outlineWidth, Color fill, Color outline)
        {
            // Smooth anti-aliased edge (just like an AI rasterized drawing).
            float outerAlpha = Mathf.Clamp01(0.5f - (sd - outlineWidth) / 1.4f);
            if (outerAlpha <= 0f) return;

            float fillAlpha = Mathf.Clamp01(0.5f - sd / 1.4f);
            Color shapeCol = Color.Lerp(outline, fill, fillAlpha);
            col = Color.Lerp(col, shapeCol, outerAlpha);
        }

        private static void DrawBotCell(Color32[] pixels, int sheetW, int sheetH, int ox, int oy, int size, int dir, int frame, float shiftX, float scale, Color32 bg)
        {
            // Phase for 4-frame walk cycle
            float angle = frame * (Mathf.PI * 0.5f);
            float bob = (frame == 1 || frame == 3) ? -4.5f : 0f;
            float legSwing = Mathf.Sin(angle) * 9f;
            float gearRot = frame * 0.55f;

            Color bgCol = bg;
            Color ink = new Color(0.05f, 0.05f, 0.07f, 1f); // near-black outline (showcases edge lift)
            Color bodyLight = new Color(0.95f, 0.96f, 0.98f, 1f);
            Color bodyShade = new Color(0.68f, 0.72f, 0.80f, 1f);
            Color treadDark = new Color(0.24f, 0.24f, 0.29f, 1f);
            Color treadMid = new Color(0.39f, 0.40f, 0.47f, 1f);
            Color domeBase = new Color(0.18f, 0.72f, 0.28f, 1f);
            Color domeBright = new Color(0.45f, 0.95f, 0.50f, 1f);
            Color orange = new Color(0.92f, 0.56f, 0.14f, 1f);
            Color orangeHi = new Color(1.0f, 0.80f, 0.34f, 1f);
            Color headlight = new Color(1.0f, 0.95f, 0.65f, 1f);

            float groundY = size - 16f;
            float cx = size * 0.5f + shiftX;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f - cx) / scale, (y + 0.5f - groundY) / scale);
                    Color c = bgCol;

                    if (dir == 1)
                    {
                        // EAST (Side profile facing right) — ideal for --mirror 2 -> West!
                        // Rear orange arm/exhaust
                        float armSd = SdRoundBox(p - new Vector2(-22f, -38f + bob + legSwing * 0.25f), new Vector2(10f, 14f), 4f);
                        BlendShape(ref c, armSd, 4.2f, orange, ink);

                        // Treads
                        float treadSd = SdRoundBox(p - new Vector2(0f, -18f), new Vector2(36f, 16f), 14f);
                        Color tFill = (p.y < -18f) ? treadMid : treadDark;
                        BlendShape(ref c, treadSd, 4.5f, tFill, ink);

                        // Animated tread wheel hubs
                        float hubA = SdCircle(p - new Vector2(-20f, -17f), 7f);
                        float hubB = SdCircle(p - new Vector2(20f, -17f), 7f);
                        float spoke = Mathf.Cos(Mathf.Atan2(p.y + 17f, p.x - 20f) * 4f + gearRot) > 0f ? 1f : 0f;
                        BlendShape(ref c, hubA, 3.2f, orange, ink);
                        BlendShape(ref c, hubB, 3.2f, Color.Lerp(orange, orangeHi, spoke), ink);

                        // Main armored hull
                        float bodySd = SdRoundBox(p - new Vector2(0f, -46f + bob), new Vector2(34f, 20f), 8f);
                        float shadeT = Mathf.Clamp01((p.y + 62f - bob) / 34f);
                        Color bFill = Color.Lerp(bodyLight, bodyShade, shadeT);
                        BlendShape(ref c, bodySd, 4.5f, bFill, ink);

                        // Orange side stripe
                        float stripeSd = SdRoundBox(p - new Vector2(4f, -45f + bob), new Vector2(19f, 5f), 2.5f);
                        BlendShape(ref c, stripeSd, 2.5f, orange, ink);

                        // Forward-facing green dome visor
                        float domeSd = SdRoundBox(p - new Vector2(8f, -72f + bob), new Vector2(22f, 13f), 9f);
                        float dHi = Mathf.Clamp01((-p.y - 69f + bob) / 14f);
                        BlendShape(ref c, domeSd, 4.2f, Color.Lerp(domeBase, domeBright, dHi), ink);

                        // Front headlight pointing right
                        float lampSd = SdRoundBox(p - new Vector2(33f, -48f + bob), new Vector2(6f, 7f), 3f);
                        BlendShape(ref c, lampSd, 3.0f, headlight, ink);

                        // Subtle bobbing orange front gear bump
                        float gearSd = SdCircle(p - new Vector2(24f, -17f + Mathf.Sin(angle) * 2.5f), 11f);
                        float tooth = Mathf.Cos(Mathf.Atan2(p.y + 17f - Mathf.Sin(angle) * 2.5f, p.x - 24f) * 6f + gearRot);
                        if (tooth > 0.1f) gearSd -= 2.5f;
                        BlendShape(ref c, gearSd, 3.0f, orangeHi, ink);
                    }
                    else
                    {
                        // SOUTH (dir==0, front) or NORTH (dir==2, back)
                        bool isFront = (dir == 0);

                        // Left & right animated treads
                        float leftOff = legSwing * 0.45f;
                        float rightOff = -legSwing * 0.45f;
                        float tLeftSd = SdRoundBox(p - new Vector2(-31f, -20f + leftOff * 0.35f), new Vector2(12f, 18f), 6f);
                        float tRightSd = SdRoundBox(p - new Vector2(31f, -20f + rightOff * 0.35f), new Vector2(12f, 18f), 6f);
                        BlendShape(ref c, tLeftSd, 4.2f, (p.y < -20f) ? treadMid : treadDark, ink);
                        BlendShape(ref c, tRightSd, 4.2f, (p.y < -20f) ? treadMid : treadDark, ink);

                        // Hull
                        float bodySd = SdRoundBox(p - new Vector2(0f, -46f + bob), new Vector2(32f, 22f), 9f);
                        float shadeT = Mathf.Clamp01((p.y + 64f - bob) / 38f);
                        Color bFill = Color.Lerp(bodyLight, bodyShade, shadeT);
                        BlendShape(ref c, bodySd, 4.5f, bFill, ink);

                        // Dome
                        float domeSd = SdRoundBox(p - new Vector2(0f, -73f + bob), new Vector2(23f, 13f), 10f);
                        float dHi = Mathf.Clamp01((-p.y - 70f + bob) / 14f);
                        BlendShape(ref c, domeSd, 4.2f, isFront ? Color.Lerp(domeBase, domeBright, dHi) : Color.Lerp(bodyLight, bodyShade, 0.25f + (1f - dHi) * 0.65f), ink);

                        if (isFront)
                        {
                            // Twin headlights + chest amber grille
                            float lLamp = SdCircle(p - new Vector2(-17f, -44f + bob), 6.5f);
                            float rLamp = SdCircle(p - new Vector2(17f, -44f + bob), 6.5f);
                            BlendShape(ref c, lLamp, 3.0f, headlight, ink);
                            BlendShape(ref c, rLamp, 3.0f, headlight, ink);

                            float badge = SdRoundBox(p - new Vector2(0f, -52f + bob), new Vector2(10f, 5f), 2f);
                            BlendShape(ref c, badge, 2.5f, orange, ink);
                        }
                        else
                        {
                            // Back battery pack + glowing green status strip + exhaust
                            float pack = SdRoundBox(p - new Vector2(0f, -46f + bob), new Vector2(20f, 14f), 4f);
                            BlendShape(ref c, pack, 3.5f, treadMid, ink);

                            float strip = SdRoundBox(p - new Vector2(0f, -50f + bob), new Vector2(11f, 3.5f), 1.5f);
                            BlendShape(ref c, strip, 2.0f, domeBright, ink);

                            float pipe = SdRoundBox(p - new Vector2(15f, -76f + bob), new Vector2(4.5f, 11f), 2f);
                            BlendShape(ref c, pipe, 3.0f, orange, ink);
                        }
                    }

                    pixels[(oy + y) * sheetW + (ox + x)] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255),
                        255);
                }
            }
        }

        // --- HUD Construction ---

        private Font GetFont()
        {
            if (_uiFont == null)
            {
                _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_uiFont == null) _uiFont = Font.CreateDynamicFontFromOSFont("Arial", 14);
            }
            return _uiFont;
        }

        private void BuildHud()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem") { hideFlags = HideFlags.DontSave };
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
                _trackedAssets.Add(es);
            }

            _uiRoot = new GameObject("_SpriteShrinkerCanvas")
            {
                hideFlags = HideFlags.DontSave,
                layer = UiLayer
            };

            var canvas = _uiRoot.AddComponent<Canvas>();
            if (uiCamera != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            canvas.sortingOrder = 100;

            var scaler = _uiRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            _uiRoot.AddComponent<GraphicRaycaster>();

            // Screen-projected labels above the 4 comparison pedestals and bottom sections
            AddWorldLabel("High-Res Source", new Vector3(-3.75f, 3.05f, 0f), 13, new Color(0.92f, 0.90f, 0.86f));
            AddWorldLabel("Nearest Neighbour", new Vector3(-1.25f, 3.05f, 0f), 13, new Color(0.92f, 0.84f, 0.72f));
            AddWorldLabel("Smooth Resize", new Vector3(1.25f, 3.05f, 0f), 13, new Color(0.84f, 0.86f, 0.92f));
            AddWorldLabel("Sprite Shrinker", new Vector3(3.75f, 3.05f, 0f), 13, new Color(0.55f, 0.95f, 0.70f));
            AddWorldLabel("All Rows Animated", new Vector3(-1.98f, -0.78f, 0f), 12, new Color(0.88f, 0.86f, 0.82f));
            AddWorldLabel("Output Sprite Sheet", new Vector3(2.90f, -0.08f, 0f), 12, new Color(0.88f, 0.86f, 0.82f));

            for (int i = 0; i < 4; i++)
            {
                float mx = -4.2f + i * 1.48f;
                var lbl = AddWorldLabel("", new Vector3(mx, -2.72f, 0f), 11, new Color(0.76f, 0.74f, 0.72f));
                _marchLabels.Add(lbl);
            }

            // Control panel (top-left)
            var panel = MakePanel("ControlPanel", _uiRoot.transform, new Color(0.09f, 0.08f, 0.08f, 0.88f));
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(12f, -12f);
            prt.sizeDelta = new Vector2(226f, 0f);

            var csf = panel.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 7, 7);
            vlg.spacing = 5f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            var header = MakeRow(panel.transform, 22f, 4f);
            var title = MakeText("Title", header.transform, "SPRITE SHRINKER", 13, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.86f, 0.65f));
            AddLayoutElement(title.gameObject, 120f, 22f, 1f);
            MakeButton("HideBtn", header.transform, "[H] Hide", 58f, 20f, TogglePanel, out _hideLabel);

            _controlBody = MakeUiObject("ControlBody", panel.transform);
            var bodyVlg = _controlBody.AddComponent<VerticalLayoutGroup>();
            bodyVlg.spacing = 5f;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;

            MakeButton("SheetModeBtn", _controlBody.transform, "Sheet: Clean Bot", 0f, 23f, CycleSheetMode, out _sheetModeLabel, 1f);

            var row1 = MakeRow(_controlBody.transform, 23f, 4f);
            MakeButton("CellBtn", row1.transform, "Cell: 32", 0f, 23f, CycleCellSize, out _cellLabel, 1f);
            MakeButton("RowBtn", row1.transform, "Row: South", 0f, 23f, CycleCompareRow, out _rowLabel, 1f);

            var row2 = MakeRow(_controlBody.transform, 23f, 4f);
            MakeButton("EdgeBtn", row2.transform, "Edge: ON", 0f, 23f, ToggleEdgeLift, out _edgeLabel, 1f);
            MakeButton("MirrorBtn", row2.transform, "Mirror 2: ON", 0f, 23f, ToggleMirror, out _mirrorLabel, 1f);

            MakeButton("PaletteBtn", _controlBody.transform, "Palette: Off", 0f, 23f, CyclePalette, out _paletteLabel, 1f);
            MakeButton("RetroBtn", _controlBody.transform, "Retro Filters: OFF", 0f, 23f, ToggleRetroPreview, out _retroLabel, 1f);

            var playRow = MakeRow(_controlBody.transform, 23f, 4f);
            MakeButton("PrevBtn", playRow.transform, "<", 28f, 23f, () => StepFrame(-1), out _, 0f);
            MakeButton("PlayBtn", playRow.transform, "Pause", 0f, 23f, TogglePlay, out _playLabel, 1f);
            MakeButton("NextBtn", playRow.transform, ">", 28f, 23f, () => StepFrame(1), out _, 0f);

            AddSliderRow(_controlBody.transform, "FPS", 1f, 15f, true, out _fpsSlider, out _fpsValue, v =>
            {
                if (_syncingUi) return;
                _fps = v;
                _fpsValue.text = Mathf.RoundToInt(v).ToString();
            });

            // Diagnostics panel (top-right)
            var diag = MakePanel("DiagnosticsPanel", _uiRoot.transform, new Color(0.09f, 0.08f, 0.08f, 0.88f));
            var drt = diag.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(1f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(1f, 1f);
            drt.anchoredPosition = new Vector2(-12f, -12f);
            drt.sizeDelta = new Vector2(236f, 0f);

            var dcsf = diag.AddComponent<ContentSizeFitter>();
            dcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var dvlg = diag.AddComponent<VerticalLayoutGroup>();
            dvlg.padding = new RectOffset(8, 8, 7, 7);
            dvlg.spacing = 4f;
            dvlg.childForceExpandWidth = true;
            dvlg.childForceExpandHeight = false;
            dvlg.childControlWidth = true;
            dvlg.childControlHeight = true;

            var dTitle = MakeText("DiagTitle", diag.transform, "DIAGNOSTICS", 12, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.86f, 0.65f));
            AddLayoutElement(dTitle.gameObject, 0f, 18f, 1f);

            _infoText = MakeText("InfoText", diag.transform, "", 11, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.86f, 0.88f, 0.92f));
            AddLayoutElement(_infoText.gameObject, 0f, 70f, 1f);

            _diagnosticsText = MakeText("WarningsText", diag.transform, "", 11, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.55f, 0.95f, 0.65f));
            AddLayoutElement(_diagnosticsText.gameObject, 0f, 96f, 1f);

            // Footer hint
            var footer = MakePanel("FooterHint", _uiRoot.transform, new Color(0.06f, 0.06f, 0.06f, 0.78f));
            var frt = footer.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.5f, 0f);
            frt.anchorMax = new Vector2(0.5f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 10f);
            frt.sizeDelta = new Vector2(490f, 24f);
            var hint = MakeText("Hint", footer.transform, "Space: Play/Pause   |   Left/Right: Step Frame   |   1-3: Row   |   H: Panel", 11, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.86f, 0.86f, 0.86f));
            StretchFull(hint.GetComponent<RectTransform>());

            SyncDiagnostics();
        }

        private Text AddWorldLabel(string text, Vector3 worldPos, int fontSize, Color color)
        {
            var t = MakeText("WorldLbl_" + text, _uiRoot.transform, text, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, color);
            var rt = t.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 24f);
            _worldLabels.Add(new WorldLabel { text = t, worldPos = worldPos });
            return t;
        }

        private void UpdateWorldLabels()
        {
            if (mainCamera == null || _uiRoot == null) return;
            var canvasRt = _uiRoot.GetComponent<RectTransform>();
            var canvas = _uiRoot.GetComponent<Canvas>();
            Camera eventCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            for (int i = 0; i < _worldLabels.Count; i++)
            {
                var wl = _worldLabels[i];
                if (wl.text == null) continue;
                Vector3 sp = mainCamera.WorldToScreenPoint(wl.worldPos);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, eventCam, out Vector2 lp))
                {
                    wl.text.rectTransform.anchoredPosition = lp;
                }
            }
        }

        private void SyncUiFromState()
        {
            if (_sheetModeLabel == null) return;
            _syncingUi = true;

            _sheetModeLabel.text = _sheetMode == SheetMode.CleanBot
                ? "Sheet: Clean Bot"
                : (_sheetMode == SheetMode.FlawedBot ? "Sheet: Flawed Bot" : "Sheet: Custom");

            _cellLabel.text = "Cell: " + _cellSize;
            string[] dirNames = { "South", "East", "North" };
            _rowLabel.text = _compareRow < dirNames.Length ? "Row: " + dirNames[_compareRow] : "Row: " + (_compareRow + 1);
            _edgeLabel.text = _edgeLift ? "Edge: ON" : "Edge: OFF";
            _mirrorLabel.text = _mirrorRow2 ? "Mirror 2: ON" : "Mirror 2: OFF";

            int pal = PaletteOptions[_paletteIndex];
            _paletteLabel.text = pal == 0 ? "Palette: Off" : "Palette: " + pal + " colours";
            _retroLabel.text = _previewRetroFilters ? "Retro Filters: ON" : "Retro Filters: OFF";
            _playLabel.text = _playing ? "Pause" : "Play";

            if (_fpsSlider != null)
            {
                _fpsSlider.value = _fps;
                _fpsValue.text = Mathf.RoundToInt(_fps).ToString();
            }

            _syncingUi = false;
            SyncDiagnostics();
        }

        private void SyncDiagnostics()
        {
            if (_infoText == null || _diagnosticsText == null) return;
            if (_result == null || _result.sheet == null)
            {
                _infoText.text = "No output sheet.";
                _diagnosticsText.color = new Color(1f, 0.65f, 0.35f);
                _diagnosticsText.text = _result != null && _result.warnings.Count > 0
                    ? string.Join("\n", _result.warnings)
                    : "";
                return;
            }

            var lines = new List<string>
            {
                "Out: " + _result.sheet.width + "x" + _result.sheet.height + " (" + _result.columns + "x" + _result.rows + " of " + _result.cell + ")",
                "Scale: " + _result.scale.ToString("0.000")
            };

            for (int r = 0; r < _result.movementPercents.Count; r++)
            {
                var moves = _result.movementPercents[r];
                if (moves.Length == 0) continue;
                var pcts = new string[moves.Length];
                for (int i = 0; i < moves.Length; i++) pcts[i] = moves[i].ToString("0") + "%";
                lines.Add("R" + (r + 1) + " move: " + string.Join(", ", pcts));
            }
            _infoText.text = string.Join("\n", lines);

            if (_result.warnings.Count == 0)
            {
                _diagnosticsText.color = new Color(0.50f, 0.94f, 0.64f);
                _diagnosticsText.text = "No issues found.";
            }
            else
            {
                _diagnosticsText.color = new Color(1.0f, 0.72f, 0.36f);
                _diagnosticsText.text = string.Join("\n", _result.warnings);
            }
        }

        // --- Minimal uGUI Factories (all objects forced to layer 5 / UI) ---

        private static GameObject MakeUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform))
            {
                hideFlags = HideFlags.DontSave,
                layer = UiLayer
            };
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject MakePanel(string name, Transform parent, Color bg)
        {
            var go = MakeUiObject(name, parent);
            var img = go.AddComponent<Image>();
            img.color = bg;
            return go;
        }

        private static GameObject MakeRow(Transform parent, float height, float spacing)
        {
            var go = MakeUiObject("Row", parent);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            AddLayoutElement(go, 0f, height, 0f);
            return go;
        }

        private Text MakeText(string name, Transform parent, string text, int size, FontStyle style, TextAnchor align, Color color)
        {
            var go = MakeUiObject(name, parent);
            var t = go.AddComponent<Text>();
            t.font = GetFont();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Button MakeButton(string name, Transform parent, string label, float minWidth, float height, UnityEngine.Events.UnityAction onClick, out Text labelText, float flexWidth = 0f)
        {
            var go = MakeUiObject(name, parent);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.24f, 0.22f, 0.20f, 1f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.35f, 0.31f, 0.27f, 1f);
            colors.pressedColor = new Color(0.16f, 0.14f, 0.13f, 1f);
            btn.colors = colors;

            labelText = MakeText("Label", go.transform, label, 11, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.94f, 0.92f, 0.89f));
            StretchFull(labelText.GetComponent<RectTransform>());
            AddLayoutElement(go, minWidth, height, flexWidth);
            return btn;
        }

        private void AddSliderRow(Transform parent, string label, float min, float max, bool whole, out Slider slider, out Text valueText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = MakeRow(parent, 18f, 6f);
            var lbl = MakeText(label + "_Lbl", row.transform, label, 11, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.86f, 0.84f, 0.80f));
            AddLayoutElement(lbl.gameObject, 34f, 18f, 0f);

            var sliderGo = MakeUiObject(label + "_Slider", row.transform);
            AddLayoutElement(sliderGo, 90f, 18f, 1f);

            var bg = MakePanel("Background", sliderGo.transform, new Color(0.18f, 0.17f, 0.16f, 1f));
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.30f);
            bgRt.anchorMax = new Vector2(1f, 0.70f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            var fillArea = MakeUiObject("Fill Area", sliderGo.transform);
            var faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.30f);
            faRt.anchorMax = new Vector2(1f, 0.70f);
            faRt.offsetMin = new Vector2(2f, 0f);
            faRt.offsetMax = new Vector2(-2f, 0f);

            var fill = MakePanel("Fill", fillArea.transform, new Color(0.45f, 0.85f, 0.56f, 1f));
            StretchFull(fill.GetComponent<RectTransform>());

            var handleArea = MakeUiObject("Handle Slide Area", sliderGo.transform);
            StretchFull(handleArea.GetComponent<RectTransform>());

            var handle = MakePanel("Handle", handleArea.transform, new Color(0.95f, 0.94f, 0.90f, 1f));
            handle.GetComponent<RectTransform>().sizeDelta = new Vector2(10f, 14f);

            slider = sliderGo.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.onValueChanged.AddListener(onChanged);

            valueText = MakeText(label + "_Val", row.transform, "", 11, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.65f, 0.95f, 0.72f));
            AddLayoutElement(valueText.gameObject, 26f, 18f, 0f);
        }

        private static void AddLayoutElement(GameObject go, float minWidth, float prefHeight, float flexWidth)
        {
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = minWidth;
            le.preferredWidth = minWidth > 0f ? minWidth : -1f;
            le.preferredHeight = prefHeight;
            le.minHeight = prefHeight;
            le.flexibleWidth = flexWidth;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
