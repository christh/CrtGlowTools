// Interactive demo scene controller for CrtGlow.RetroFilterFeature.
// Builds an original procedural 2D cavern scene with smooth glows, rotating pixel gear,
// patrolling rover, and a live HUD on an overlay UI camera.
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CrtGlow.Demos
{
    [ExecuteAlways]
    public class RetroFiltersDemo : MonoBehaviour
    {
        private const int UiLayer = 5;

        [SerializeField] private Camera mainCamera;
        [SerializeField] private Camera uiCamera;
        [SerializeField] private bool autoPanCamera = true;
        [SerializeField] private float panSpeed = 0.45f;
        [SerializeField] private float panRadiusX = 2.0f;
        [SerializeField] private float panRadiusY = 1.0f;

        private readonly List<Object> _trackedAssets = new List<Object>();
        private GameObject _worldRoot;
        private GameObject _uiRoot;
        private GameObject _panelBody;
        private Font _uiFont;

        // Animated scene references
        private SpriteRenderer _lanternGlowA;
        private SpriteRenderer _lanternGlowB;
        private SpriteRenderer _crystalGlowA;
        private SpriteRenderer _crystalGlowB;
        private SpriteRenderer _generatorGlow;
        private SpriteRenderer _generatorLed;
        private SpriteRenderer _roverRenderer;
        private Transform _roverShadow;
        private Sprite[] _roverFramesRight;
        private Sprite[] _roverFramesLeft;
        private Transform _gearTransform;
        private Transform _secondGearTransform;

        private struct Ember
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public float Phase;
            public float Speed;
            public float AmplitudeX;
            public float Height;
            public Color BaseColor;
        }

        private readonly List<Ember> _embers = new List<Ember>();

        // Live feature reference & snapshot for clean restoration on exit
        private RetroFilterFeature _feature;
        private bool _hasSnapshot;
        private float _origPpu;
        private bool _origDitherOn;
        private int _origDitherLevels;
        private float _origDitherStrength;
        private bool _origPixelate;
        private bool _origCrtOn;
        private float _origScanlines;
        private float _origMask;
        private float _origBowSides;
        private float _origBowTop;
        private float _origEdgeDarken;
        private bool _origCoverUi;
        private bool _origDitherMuted;
        private bool _origPixelateMuted;
        private bool _origCrtMuted;

        // Demo runtime state
        private float _animTime;
        private float _panTime;
        private Vector3 _camBasePos;
        private float _baseBowSides = 0.045f;
        private float _baseBowTop = 0.015f;
        private bool _panelExpanded = true;
        private bool _syncingUi;

        // HUD controls
        private Text _modeBadge;
        private Text _toggleDitherLabel;
        private Text _togglePixelateLabel;
        private Text _toggleCrtLabel;
        private Text _toggleCoverUiLabel;
        private Text _togglePanLabel;
        private Text _hideBtnLabel;

        private Slider _levelsSlider;
        private Text _levelsValue;
        private Slider _strengthSlider;
        private Text _strengthValue;
        private Slider _scanlinesSlider;
        private Text _scanlinesValue;
        private Slider _maskSlider;
        private Text _maskValue;
        private Slider _bowSlider;
        private Text _bowValue;
        private Slider _edgeSlider;
        private Text _edgeValue;

        private void OnEnable()
        {
            EnsureCameras();
            BuildWorld();
        }

        private void OnDisable()
        {
            DestroySceneObjects();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;

            if (mainCamera != null)
            {
                _camBasePos = new Vector3(0f, 0f, mainCamera.transform.position.z);
            }

            AcquireFeatureAndSnapshot();
            BuildHud();
            SyncUiFromState();
        }

        private void OnDestroy()
        {
            if (!Application.isPlaying) return;
            RestoreFeatureSnapshot();
        }

        private void EnsureCameras()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null && uiCamera == null)
            {
                var data = mainCamera.GetComponent<UniversalAdditionalCameraData>();
                if (data != null && data.cameraStack != null && data.cameraStack.Count > 0)
                {
                    uiCamera = data.cameraStack[0];
                }
            }
        }

        private void AcquireFeatureAndSnapshot()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null)
            {
                var renderers = pipeline.rendererDataList;
                for (int i = 0; i < renderers.Length; i++)
                {
                    var rd = renderers[i];
                    if (rd != null && rd.TryGetRendererFeature<RetroFilterFeature>(out var found))
                    {
                        _feature = found;
                        break;
                    }
                }
            }

            _origDitherMuted = RetroFilterFeature.DitherMuted;
            _origPixelateMuted = RetroFilterFeature.PixelateMuted;
            _origCrtMuted = RetroFilterFeature.CrtMuted;

            if (_feature != null)
            {
                _origPpu = _feature.pixelsPerUnit;
                _origDitherOn = _feature.dither.on;
                _origDitherLevels = _feature.dither.levels;
                _origDitherStrength = _feature.dither.strength;
                _origPixelate = _feature.pixelate;
                _origCrtOn = _feature.crt.on;
                _origScanlines = _feature.crt.scanlines;
                _origMask = _feature.crt.mask;
                _origBowSides = _feature.crt.bowSides;
                _origBowTop = _feature.crt.bowTop;
                _origEdgeDarken = _feature.crt.edgeDarken;
                _origCoverUi = _feature.crt.coverUi;

                _baseBowSides = _origBowSides > 0.001f ? _origBowSides : 0.045f;
                _baseBowTop = _origBowTop > 0.001f ? _origBowTop : 0.015f;

                _feature.pixelsPerUnit = RetroDemoArt.PixelsPerUnit;
                _feature.dither.on = true;
                _feature.pixelate = false;
                _feature.crt.on = true;
            }

            // Default showcase preset: Dither + CRT
            RetroFilterFeature.DitherMuted = false;
            RetroFilterFeature.PixelateMuted = true;
            RetroFilterFeature.CrtMuted = false;
            _hasSnapshot = true;
        }

        private void RestoreFeatureSnapshot()
        {
            if (!_hasSnapshot) return;

            RetroFilterFeature.DitherMuted = _origDitherMuted;
            RetroFilterFeature.PixelateMuted = _origPixelateMuted;
            RetroFilterFeature.CrtMuted = _origCrtMuted;

            if (_feature != null)
            {
                _feature.pixelsPerUnit = _origPpu;
                _feature.dither.on = _origDitherOn;
                _feature.dither.levels = _origDitherLevels;
                _feature.dither.strength = _origDitherStrength;
                _feature.pixelate = _origPixelate;
                _feature.crt.on = _origCrtOn;
                _feature.crt.scanlines = _origScanlines;
                _feature.crt.mask = _origMask;
                _feature.crt.bowSides = _origBowSides;
                _feature.crt.bowTop = _origBowTop;
                _feature.crt.edgeDarken = _origEdgeDarken;
                _feature.crt.coverUi = _origCoverUi;
            }

            _hasSnapshot = false;
        }

        private void DestroySceneObjects()
        {
            _embers.Clear();
            _lanternGlowA = null;
            _lanternGlowB = null;
            _crystalGlowA = null;
            _crystalGlowB = null;
            _generatorGlow = null;
            _generatorLed = null;
            _roverRenderer = null;
            _roverShadow = null;
            _roverFramesRight = null;
            _roverFramesLeft = null;
            _gearTransform = null;
            _secondGearTransform = null;

            SafeDestroy(_worldRoot);
            _worldRoot = null;
            SafeDestroy(_uiRoot);
            _uiRoot = null;

            for (int i = _trackedAssets.Count - 1; i >= 0; i--)
            {
                SafeDestroy(_trackedAssets[i]);
            }
            _trackedAssets.Clear();
        }

        private static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void BuildWorld()
        {
            DestroySceneObjects();

            _worldRoot = new GameObject("_RetroDemoWorld")
            {
                hideFlags = HideFlags.DontSave
            };

            var floorTiles = RetroDemoArt.CreateCavernTiles(_trackedAssets);
            var groundDecals = RetroDemoArt.CreateGroundDecalSprites(_trackedAssets);
            var shadowSprite = RetroDemoArt.CreateSoftShadow(_trackedAssets);
            var lanternSprite = RetroDemoArt.CreateLanternPost(_trackedAssets);
            var crystalSprite = RetroDemoArt.CreateCrystalCluster(_trackedAssets);
            var generatorSprite = RetroDemoArt.CreateGeneratorUnit(_trackedAssets);
            var ledSprite = RetroDemoArt.CreateLedSprite(_trackedAssets);
            _roverFramesRight = RetroDemoArt.CreateRoverFrames(_trackedAssets, true);
            _roverFramesLeft = RetroDemoArt.CreateRoverFrames(_trackedAssets, false);
            var gearSprite = RetroDemoArt.CreateSpinningGear(_trackedAssets);
            var boulderSprite = RetroDemoArt.CreateBoulder(_trackedAssets);
            var largeBoulderSprite = RetroDemoArt.CreateLargeBoulder(_trackedAssets);
            var crateSprite = RetroDemoArt.CreateCrate(_trackedAssets);
            var glowSprite = RetroDemoArt.CreateSoftGlow(_trackedAssets);

            // Tile quiet dark cavern ground across a large area using 4 distinct un-flipped variants.
            const int tilesX = 16;
            const int tilesY = 10;
            const float tileSize = 2f;
            var floorParent = CreateChild("Floor", Vector3.zero, _worldRoot.transform);
            for (int ty = -tilesY / 2; ty <= tilesY / 2; ty++)
            {
                for (int tx = -tilesX / 2; tx <= tilesX / 2; tx++)
                {
                    int hash = Mathf.Abs(tx * 73856093 ^ ty * 19349663);
                    int variant = hash % floorTiles.Length;
                    CreateSprite(
                        "Tile_" + tx + "_" + ty,
                        floorTiles[variant],
                        new Vector3(tx * tileSize, ty * tileSize, 0f),
                        -10,
                        Color.white,
                        floorParent.transform);
                }
            }

            // Scatter sparse stone/crack decals across tile seams to break up grid regularity.
            var decalParent = CreateChild("GroundDecals", Vector3.zero, _worldRoot.transform);
            Vector2[] decalPositions =
            {
                new Vector2(-5.8f, 1.3f), new Vector2(-4.4f, 0.2f), new Vector2(-3.1f, 2.7f),
                new Vector2(-1.7f, 1.2f), new Vector2(-1.2f, -2.9f), new Vector2(-0.2f, -0.9f),
                new Vector2(0.8f, -2.3f), new Vector2(1.4f, 0.9f), new Vector2(2.1f, 2.8f),
                new Vector2(3.1f, 0.4f), new Vector2(3.9f, -1.6f), new Vector2(5.2f, 1.1f),
                new Vector2(5.8f, -2.2f), new Vector2(-6.1f, -1.7f), new Vector2(-2.9f, -2.8f),
                new Vector2(0.5f, 3.1f), new Vector2(4.9f, 2.9f), new Vector2(2.6f, -3.2f)
            };
            for (int i = 0; i < decalPositions.Length; i++)
            {
                CreateSprite(
                    "Decal_" + i,
                    groundDecals[i % groundDecals.Length],
                    new Vector3(decalPositions[i].x, decalPositions[i].y, 0f),
                    -8,
                    Color.white,
                    decalParent.transform);
            }

            // Subtle dark vignette washes strictly using Palette.Ink.
            var shadows = CreateChild("ShadowGradients", Vector3.zero, _worldRoot.transform);
            Color inkWashA = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Ink, 0.62f);
            Color inkWashB = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Ink, 0.70f);
            CreateGlow("CornerShadowTL", glowSprite, new Vector3(-7.5f, 4.5f, 0f), 11f, inkWashA, -5, shadows.transform);
            CreateGlow("CornerShadowTR", glowSprite, new Vector3(7.5f, 4.5f, 0f), 11f, inkWashA, -5, shadows.transform);
            CreateGlow("CornerShadowBL", glowSprite, new Vector3(-7.5f, -4.5f, 0f), 11f, inkWashB, -5, shadows.transform);
            CreateGlow("CornerShadowBR", glowSprite, new Vector3(7.5f, -4.5f, 0f), 11f, inkWashB, -5, shadows.transform);

            // Props (all 1:1 pixel scale with soft drop shadows offset down-right from top-left light)
            var props = CreateChild("Props", Vector3.zero, _worldRoot.transform);
            var propShadows = CreateChild("PropShadows", Vector3.zero, _worldRoot.transform);

            Vector3 bL = new Vector3(-4.2f, -2.0f, 0f);
            Vector3 bR = new Vector3(4.3f, 1.9f, 0f);
            Vector3 bTL = new Vector3(-5.1f, 2.3f, 0f);
            Vector3 bBR = new Vector3(3.6f, -2.5f, 0f);
            Vector3 c1 = new Vector3(1.65f, -0.35f, 0f);
            Vector3 c2 = new Vector3(2.35f, -0.65f, 0f);

            CreateShadow("BoulderShadow_L", shadowSprite, bL, new Vector2(0.86f, 0.34f), 0.56f, propShadows.transform);
            CreateSprite("Boulder_L", boulderSprite, bL, 2, Color.white, props.transform);
            CreateShadow("BoulderShadow_R", shadowSprite, bR, new Vector2(1.12f, 0.40f), 0.58f, propShadows.transform);
            CreateSprite("Boulder_R", largeBoulderSprite, bR, 2, Color.white, props.transform);
            CreateShadow("BoulderShadow_TL", shadowSprite, bTL, new Vector2(1.12f, 0.40f), 0.56f, propShadows.transform);
            CreateSprite("Boulder_TL", largeBoulderSprite, bTL, 1, Color.white, props.transform);
            CreateShadow("BoulderShadow_BR", shadowSprite, bBR, new Vector2(0.86f, 0.34f), 0.56f, propShadows.transform);
            CreateSprite("Boulder_BR", boulderSprite, bBR, 1, Color.white, props.transform);

            CreateShadow("CrateShadow_1", shadowSprite, c1, new Vector2(0.88f, 0.34f), 0.58f, propShadows.transform);
            CreateSprite("Crate_1", crateSprite, c1, 5, Color.white, props.transform);
            CreateShadow("CrateShadow_2", shadowSprite, c2, new Vector2(0.88f, 0.34f), 0.58f, propShadows.transform);
            CreateSprite("Crate_2", crateSprite, c2, 6, Color.white, props.transform);

            // Lantern posts with layered warm palette glows
            Vector3 lanternL = new Vector3(-2.6f, 0.35f, 0f);
            Vector3 lanternR = new Vector3(4.6f, -0.8f, 0f);
            CreateShadow("LanternShadow_Left", shadowSprite, lanternL, new Vector2(0.76f, 0.30f), 0.55f, propShadows.transform);
            CreateSprite("Lantern_Left", lanternSprite, lanternL, 6, Color.white, props.transform);
            _lanternGlowA = CreateGlow("LanternGlow_Left", glowSprite, new Vector3(-2.6f, 1.35f, 0f), 6.2f, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Amber, 0.56f), 12, props.transform);

            CreateShadow("LanternShadow_Right", shadowSprite, lanternR, new Vector2(0.76f, 0.30f), 0.55f, propShadows.transform);
            CreateSprite("Lantern_Right", lanternSprite, lanternR, 6, Color.white, props.transform);
            _lanternGlowB = CreateGlow("LanternGlow_Right", glowSprite, new Vector3(4.6f, 0.2f, 0f), 5.6f, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Amber, 0.50f), 12, props.transform);

            // Crystal clusters with cool palette cyan glow halos
            Vector3 crystalL = new Vector3(-3.8f, -1.1f, 0f);
            Vector3 crystalTR = new Vector3(2.6f, 1.9f, 0f);
            CreateShadow("CrystalShadow_Left", shadowSprite, crystalL, new Vector2(0.95f, 0.36f), 0.54f, propShadows.transform);
            CreateSprite("Crystals_Left", crystalSprite, crystalL, 4, Color.white, props.transform);
            _crystalGlowA = CreateGlow("CrystalGlow_Left", glowSprite, new Vector3(-3.8f, -0.85f, 0f), 4.6f, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.44f), 11, props.transform);

            CreateShadow("CrystalShadow_TopRight", shadowSprite, crystalTR, new Vector2(0.95f, 0.36f), 0.54f, propShadows.transform);
            CreateSprite("Crystals_TopRight", crystalSprite, crystalTR, 4, Color.white, props.transform);
            _crystalGlowB = CreateGlow("CrystalGlow_TopRight", glowSprite, new Vector3(2.6f, 2.1f, 0f), 4.4f, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.40f), 11, props.transform);

            // Generator unit in the center with blinking LED & ambient cyan glow
            Vector3 genPos = new Vector3(0.25f, 0.0f, 0f);
            CreateShadow("GeneratorShadow", shadowSprite, genPos, new Vector2(1.70f, 0.55f), 0.65f, propShadows.transform);
            CreateSprite("Generator", generatorSprite, genPos, 6, Color.white, props.transform);
            _generatorLed = CreateSprite("GeneratorLED", ledSprite, new Vector3(-0.05f, 0.82f, 0f), 8, Color.white, props.transform);
            _generatorGlow = CreateGlow("GeneratorGlow", glowSprite, new Vector3(0.18f, 0.42f, 0f), 5.0f, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.34f), 11, props.transform);

            // Rotating gears (stationary soft drop shadows stay aligned to top-left light)
            Vector3 gearPos = new Vector3(0.18f, 1.95f, 0f);
            Vector3 smallGearPos = new Vector3(1.12f, 1.42f, 0f);
            CreateShadow("GearShadow_Main", shadowSprite, gearPos + new Vector3(0.06f, -0.06f, 0f), new Vector2(1.30f, 1.15f), 0.45f, propShadows.transform);
            var gearObj = CreateSprite("RotatingGear_Main", gearSprite, gearPos, 7, Color.white, props.transform);
            _gearTransform = gearObj.transform;

            CreateShadow("GearShadow_Small", shadowSprite, smallGearPos + new Vector3(0.05f, -0.05f, 0f), new Vector2(0.95f, 0.85f), 0.40f, propShadows.transform);
            var smallGearObj = CreateSprite("RotatingGear_Small", gearSprite, smallGearPos, 7, Color.white, props.transform);
            _secondGearTransform = smallGearObj.transform;

            // Patrolling rover bot with moving soft shadow underneath
            Vector3 roverStart = new Vector3(-1.0f, -1.55f, 0f);
            _roverShadow = CreateShadow("RoverShadow", shadowSprite, roverStart, new Vector2(1.10f, 0.38f), 0.60f, propShadows.transform).transform;
            _roverRenderer = CreateSprite("PatrolRover", _roverFramesRight[0], roverStart, 8, Color.white, props.transform);

            // Floating glowing ember motes strictly using palette colours
            var emberParent = CreateChild("Embers", Vector3.zero, _worldRoot.transform);
            Color warmEmber = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Gold, 0.88f);
            Color coolMote = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanHi, 0.82f);
            for (int i = 0; i < 16; i++)
            {
                bool isWarm = (i % 2) == 0;
                Vector3 origin = isWarm
                    ? new Vector3(i < 8 ? -2.6f : 4.6f, i < 8 ? 1.1f : 0.0f, 0f)
                    : new Vector3(i < 8 ? -3.8f : 0.25f, i < 8 ? -0.9f : 0.45f, 0f);
                origin.x += ((i * 37) % 10 - 5) * 0.14f;
                origin.y += ((i * 53) % 10 - 5) * 0.08f;

                var sr = CreateGlow("Ember_" + i, glowSprite, origin, isWarm ? 0.55f : 0.48f, isWarm ? warmEmber : coolMote, 14, emberParent.transform);
                _embers.Add(new Ember
                {
                    Transform = sr.transform,
                    Renderer = sr,
                    Origin = origin,
                    Phase = i * 1.17f,
                    Speed = 0.55f + (i % 4) * 0.16f,
                    AmplitudeX = 0.35f + (i % 3) * 0.18f,
                    Height = 1.6f + (i % 3) * 0.55f,
                    BaseColor = isWarm ? warmEmber : coolMote
                });
            }
        }

        private static GameObject CreateChild(string name, Vector3 pos, Transform parent)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go;
        }

        private static SpriteRenderer CreateSprite(string name, Sprite sprite, Vector3 pos, int sortOrder, Color tint, Transform parent)
        {
            var go = CreateChild(name, pos, parent);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingOrder = sortOrder;
            return sr;
        }

        private static SpriteRenderer CreateShadow(string name, Sprite shadowSprite, Vector3 propPos, Vector2 scale, float alpha, Transform parent)
        {
            // Offset slightly down-right away from the top-left light source.
            Vector3 shadowPos = new Vector3(propPos.x + 0.12f * scale.x, propPos.y - 0.05f, 0f);
            var sr = CreateSprite(name, shadowSprite, shadowPos, -2, RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Ink, alpha), parent);
            sr.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            return sr;
        }

        private static SpriteRenderer CreateGlow(string name, Sprite sprite, Vector3 pos, float scale, Color tint, int sortOrder, Transform parent)
        {
            var sr = CreateSprite(name, sprite, pos, sortOrder, tint, parent);
            sr.transform.localScale = new Vector3(scale, scale, 1f);
            return sr;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;
            _animTime += dt;
            HandleInput(dt);
            AnimateScene();
        }

        private void HandleInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ToggleDither();
                if (kb.digit2Key.wasPressedThisFrame) TogglePixelate();
                if (kb.digit3Key.wasPressedThisFrame) ToggleCrt();
                if (kb.digit4Key.wasPressedThisFrame) ApplyPreset(true, true, true);
                if (kb.uKey.wasPressedThisFrame) ToggleCoverUi();
                if (kb.spaceKey.wasPressedThisFrame) ToggleAutoPan();
                if (kb.hKey.wasPressedThisFrame) TogglePanel();

                Vector2 move = Vector2.zero;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;

                if (move.sqrMagnitude > 0.001f)
                {
                    if (autoPanCamera)
                    {
                        autoPanCamera = false;
                        SyncUiFromState();
                    }
                    _camBasePos += (Vector3)(move.normalized * (3.2f * dt));
                    _camBasePos.x = Mathf.Clamp(_camBasePos.x, -4.5f, 4.5f);
                    _camBasePos.y = Mathf.Clamp(_camBasePos.y, -2.5f, 2.5f);
                }

                if (mainCamera != null && mainCamera.orthographic)
                {
                    float zoomDelta = 0f;
                    if (kb.qKey.isPressed) zoomDelta -= 3.2f * dt;
                    if (kb.eKey.isPressed) zoomDelta += 3.2f * dt;
                    if (Mathf.Abs(zoomDelta) > 0.0001f)
                    {
                        mainCamera.orthographicSize = Mathf.Clamp(mainCamera.orthographicSize + zoomDelta, 2.5f, 8.0f);
                    }
                }
            }

            if (mouse != null && mainCamera != null && mainCamera.orthographic)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    float step = scroll > 0f ? -0.45f : 0.45f;
                    mainCamera.orthographicSize = Mathf.Clamp(mainCamera.orthographicSize + step, 2.5f, 8.0f);
                }
            }

            if (mainCamera != null)
            {
                if (autoPanCamera)
                {
                    _panTime += dt * panSpeed;
                    float px = Mathf.Sin(_panTime) * panRadiusX;
                    float py = Mathf.Sin(_panTime * 0.7f + 0.6f) * panRadiusY;
                    mainCamera.transform.position = new Vector3(px, py, _camBasePos.z);
                }
                else
                {
                    mainCamera.transform.position = _camBasePos;
                }
            }
        }

        private void AnimateScene()
        {
            float flickerA = 1f + Mathf.Sin(_animTime * 7.3f) * 0.06f + Mathf.Sin(_animTime * 13.1f) * 0.04f;
            float flickerB = 1f + Mathf.Sin(_animTime * 6.1f + 1.5f) * 0.06f + Mathf.Sin(_animTime * 11.7f) * 0.035f;
            if (_lanternGlowA != null)
            {
                _lanternGlowA.transform.localScale = Vector3.one * (6.2f * flickerA);
                _lanternGlowA.color = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Amber, 0.54f + (flickerA - 1f) * 0.7f);
            }
            if (_lanternGlowB != null)
            {
                _lanternGlowB.transform.localScale = Vector3.one * (5.6f * flickerB);
                _lanternGlowB.color = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.Amber, 0.48f + (flickerB - 1f) * 0.7f);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(_animTime * 2.1f);
            if (_crystalGlowA != null)
            {
                _crystalGlowA.transform.localScale = Vector3.one * (4.4f + pulse * 0.55f);
                _crystalGlowA.color = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.36f + pulse * 0.14f);
            }
            if (_crystalGlowB != null)
            {
                _crystalGlowB.transform.localScale = Vector3.one * (4.2f + (1f - pulse) * 0.5f);
                _crystalGlowB.color = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.32f + (1f - pulse) * 0.14f);
            }

            if (_generatorGlow != null)
            {
                float gen = 0.5f + 0.5f * Mathf.Sin(_animTime * 3.4f);
                _generatorGlow.color = RetroDemoArt.PaletteColor(RetroDemoArt.Palette.CyanMid, 0.26f + gen * 0.14f);
            }
            if (_generatorLed != null)
            {
                bool on = Mathf.Repeat(_animTime * 1.6f, 1f) < 0.55f;
                _generatorLed.color = on ? Color.white : RetroDemoArt.PaletteColor(RetroDemoArt.Palette.UmberDark, 0.9f);
            }

            if (_gearTransform != null)
            {
                _gearTransform.rotation = Quaternion.Euler(0f, 0f, _animTime * 28f);
            }
            if (_secondGearTransform != null)
            {
                _secondGearTransform.rotation = Quaternion.Euler(0f, 0f, -_animTime * 42f + 12f);
            }

            if (_roverRenderer != null && _roverFramesRight != null && _roverFramesLeft != null)
            {
                float walk = Mathf.Sin(_animTime * 0.65f);
                float dir = Mathf.Cos(_animTime * 0.65f);
                Vector3 roverPos = new Vector3(walk * 2.4f, -1.55f, 0f);
                _roverRenderer.transform.position = roverPos;
                if (_roverShadow != null)
                {
                    _roverShadow.position = new Vector3(roverPos.x + 0.13f, roverPos.y - 0.05f, 0f);
                }
                _roverRenderer.flipX = false;
                int frame = Mathf.FloorToInt(_animTime * 7f) & 1;
                _roverRenderer.sprite = dir >= 0f ? _roverFramesRight[frame] : _roverFramesLeft[frame];
            }

            for (int i = 0; i < _embers.Count; i++)
            {
                var e = _embers[i];
                if (e.Transform == null) continue;
                float cycle = Mathf.Repeat(_animTime * e.Speed * 0.32f + e.Phase, 1f);
                float x = e.Origin.x + Mathf.Sin(_animTime * e.Speed + e.Phase) * e.AmplitudeX;
                float y = e.Origin.y + cycle * e.Height;
                e.Transform.position = new Vector3(x, y, 0f);
                float alpha = Mathf.Sin(cycle * Mathf.PI);
                e.Renderer.color = new Color(e.BaseColor.r, e.BaseColor.g, e.BaseColor.b, e.BaseColor.a * alpha);
            }
        }

        // --- Filter Controls ---

        private bool IsDitherActive => !RetroFilterFeature.DitherMuted && (_feature == null || _feature.dither.on);
        private bool IsPixelateActive => !RetroFilterFeature.PixelateMuted && (_feature == null || _feature.pixelate);
        private bool IsCrtActive => !RetroFilterFeature.CrtMuted && (_feature == null || _feature.crt.on);

        private void ApplyPreset(bool ditherOn, bool pixelateOn, bool crtOn)
        {
            RetroFilterFeature.DitherMuted = !ditherOn;
            RetroFilterFeature.PixelateMuted = !pixelateOn;
            RetroFilterFeature.CrtMuted = !crtOn;
            if (_feature != null)
            {
                _feature.dither.on = ditherOn;
                _feature.pixelate = pixelateOn;
                _feature.crt.on = crtOn;
            }
            SyncUiFromState();
        }

        private void ToggleDither()
        {
            bool next = !IsDitherActive;
            RetroFilterFeature.DitherMuted = !next;
            if (_feature != null) _feature.dither.on = next;
            SyncUiFromState();
        }

        private void TogglePixelate()
        {
            bool next = !IsPixelateActive;
            RetroFilterFeature.PixelateMuted = !next;
            if (_feature != null) _feature.pixelate = next;
            SyncUiFromState();
        }

        private void ToggleCrt()
        {
            bool next = !IsCrtActive;
            RetroFilterFeature.CrtMuted = !next;
            if (_feature != null) _feature.crt.on = next;
            SyncUiFromState();
        }

        private void ToggleCoverUi()
        {
            if (_feature == null) return;
            _feature.crt.coverUi = !_feature.crt.coverUi;
            SyncUiFromState();
        }

        private void ToggleAutoPan()
        {
            autoPanCamera = !autoPanCamera;
            if (!autoPanCamera && mainCamera != null)
            {
                _camBasePos = mainCamera.transform.position;
            }
            SyncUiFromState();
        }

        private void TogglePanel()
        {
            _panelExpanded = !_panelExpanded;
            if (_panelBody != null) _panelBody.SetActive(_panelExpanded);
            if (_hideBtnLabel != null) _hideBtnLabel.text = _panelExpanded ? "[H] Hide" : "[H] Show";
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

            _uiRoot = new GameObject("_RetroDemoCanvas")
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

            // Control panel anchored top-left
            var panel = MakePanel("ControlPanel", _uiRoot.transform, new Color(0.08f, 0.08f, 0.11f, 0.86f));
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            prt.anchoredPosition = new Vector2(16f, -16f);
            prt.sizeDelta = new Vector2(304f, 0f);

            var csf = panel.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var vlg = panel.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.spacing = 6f;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            // Header row
            var headerRow = MakeRow(panel.transform, 24f, 6f);
            var title = MakeText("Title", headerRow.transform, "RETRO FILTERS", 14, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.95f, 0.86f, 0.65f));
            AddLayoutElement(title.gameObject, 120f, 24f, 1f);

            _modeBadge = MakeText("ModeBadge", headerRow.transform, "DITHER + CRT", 11, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.45f, 0.90f, 1.0f));
            AddLayoutElement(_modeBadge.gameObject, 95f, 24f, 0f);

            var hideBtn = MakeButton("HideBtn", headerRow.transform, "[H] Hide", 60f, 22f, TogglePanel, out _hideBtnLabel);
            SetButtonColor(hideBtn, new Color(0.22f, 0.24f, 0.30f, 1f));

            // Collapsible body
            _panelBody = MakeUiObject("PanelBody", panel.transform);
            var bodyLayout = _panelBody.AddComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 6f;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;

            // Presets row
            var presetRow = MakeRow(_panelBody.transform, 24f, 4f);
            MakeButton("PresetOff", presetRow.transform, "Off", 0f, 24f, () => ApplyPreset(false, false, false), out _, 1f);
            MakeButton("PresetDither", presetRow.transform, "Dither", 0f, 24f, () => ApplyPreset(true, false, false), out _, 1f);
            MakeButton("PresetDitherCrt", presetRow.transform, "D+CRT", 0f, 24f, () => ApplyPreset(true, false, true), out _, 1f);
            MakeButton("PresetAll", presetRow.transform, "All", 0f, 24f, () => ApplyPreset(true, true, true), out _, 1f);

            // Toggle buttons row 1
            var toggleRow1 = MakeRow(_panelBody.transform, 24f, 4f);
            MakeButton("TogDither", toggleRow1.transform, "[1] Dither", 0f, 24f, ToggleDither, out _toggleDitherLabel, 1f);
            MakeButton("TogPixelate", toggleRow1.transform, "[2] Pixelate", 0f, 24f, TogglePixelate, out _togglePixelateLabel, 1f);
            MakeButton("TogCrt", toggleRow1.transform, "[3] CRT", 0f, 24f, ToggleCrt, out _toggleCrtLabel, 1f);

            // Toggle buttons row 2
            var toggleRow2 = MakeRow(_panelBody.transform, 24f, 4f);
            MakeButton("TogCoverUi", toggleRow2.transform, "[U] Cover UI", 0f, 24f, ToggleCoverUi, out _toggleCoverUiLabel, 1f);
            MakeButton("TogPan", toggleRow2.transform, "[Space] Pan", 0f, 24f, ToggleAutoPan, out _togglePanLabel, 1f);

            if (_feature != null)
            {
                AddSliderRow(_panelBody.transform, "Dither Levels", 2f, 64f, true, out _levelsSlider, out _levelsValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.dither.levels = Mathf.RoundToInt(v);
                    _levelsValue.text = _feature.dither.levels.ToString();
                });

                AddSliderRow(_panelBody.transform, "Dither Strength", 0f, 1f, false, out _strengthSlider, out _strengthValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.dither.strength = v;
                    _strengthValue.text = v.ToString("0.00");
                });

                AddSliderRow(_panelBody.transform, "CRT Scanlines", 0f, 0.5f, false, out _scanlinesSlider, out _scanlinesValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.crt.scanlines = v;
                    _scanlinesValue.text = v.ToString("0.00");
                });

                AddSliderRow(_panelBody.transform, "CRT Mask", 0f, 0.3f, false, out _maskSlider, out _maskValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.crt.mask = v;
                    _maskValue.text = v.ToString("0.00");
                });

                AddSliderRow(_panelBody.transform, "CRT Bow", 0f, 2f, false, out _bowSlider, out _bowValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.crt.bowSides = _baseBowSides * v;
                    _feature.crt.bowTop = _baseBowTop * v;
                    _bowValue.text = v.ToString("0.00") + "x";
                });

                AddSliderRow(_panelBody.transform, "Edge Darken", 0f, 1f, false, out _edgeSlider, out _edgeValue, v =>
                {
                    if (_syncingUi || _feature == null) return;
                    _feature.crt.edgeDarken = v;
                    _edgeValue.text = v.ToString("0.00");
                });
            }
            else
            {
                var warn = MakeText(
                    "MissingFeatureNote",
                    _panelBody.transform,
                    "Add Retro Filter Feature to your active URP Renderer asset to enable sliders.",
                    11,
                    FontStyle.Italic,
                    TextAnchor.MiddleLeft,
                    new Color(1.0f, 0.72f, 0.38f));
                AddLayoutElement(warn.gameObject, 0f, 34f, 1f);
            }

            // Footer hint strip
            var footer = MakePanel("FooterHint", _uiRoot.transform, new Color(0.06f, 0.06f, 0.09f, 0.75f));
            var frt = footer.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.5f, 0f);
            frt.anchorMax = new Vector2(0.5f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = new Vector2(0f, 12f);
            frt.sizeDelta = new Vector2(610f, 26f);

            var hintText = MakeText(
                "HintText",
                footer.transform,
                "WASD / Arrows: Pan   |   Q / E or Scroll: Zoom   |   1-4: Filters   |   U: Cover UI   |   Space: Auto Pan   |   H: Panel",
                11,
                FontStyle.Normal,
                TextAnchor.MiddleCenter,
                new Color(0.86f, 0.86f, 0.90f));
            StretchFull(hintText.GetComponent<RectTransform>());
        }

        private void SyncUiFromState()
        {
            if (_modeBadge == null) return;
            _syncingUi = true;

            bool d = IsDitherActive;
            bool p = IsPixelateActive;
            bool c = IsCrtActive;

            var parts = new List<string>();
            if (d) parts.Add("DITHER");
            if (p) parts.Add("PIXEL");
            if (c) parts.Add("CRT");
            _modeBadge.text = parts.Count == 0 ? "OFF" : string.Join(" + ", parts);

            if (_toggleDitherLabel != null) _toggleDitherLabel.text = d ? "[1] Dither: ON" : "[1] Dither: OFF";
            if (_togglePixelateLabel != null) _togglePixelateLabel.text = p ? "[2] Pixel: ON" : "[2] Pixel: OFF";
            if (_toggleCrtLabel != null) _toggleCrtLabel.text = c ? "[3] CRT: ON" : "[3] CRT: OFF";
            if (_toggleCoverUiLabel != null)
            {
                bool cover = _feature != null && _feature.crt.coverUi;
                _toggleCoverUiLabel.text = cover ? "[U] Cover UI: ON" : "[U] Cover UI: OFF";
            }
            if (_togglePanLabel != null) _togglePanLabel.text = autoPanCamera ? "[Space] Pan: ON" : "[Space] Pan: OFF";

            if (_feature != null && _levelsSlider != null)
            {
                _levelsSlider.value = _feature.dither.levels;
                _levelsValue.text = _feature.dither.levels.ToString();

                _strengthSlider.value = _feature.dither.strength;
                _strengthValue.text = _feature.dither.strength.ToString("0.00");

                _scanlinesSlider.value = _feature.crt.scanlines;
                _scanlinesValue.text = _feature.crt.scanlines.ToString("0.00");

                _maskSlider.value = _feature.crt.mask;
                _maskValue.text = _feature.crt.mask.ToString("0.00");

                float bowRatio = _baseBowSides > 0.0001f ? _feature.crt.bowSides / _baseBowSides : 0f;
                _bowSlider.value = Mathf.Clamp(bowRatio, 0f, 2f);
                _bowValue.text = _bowSlider.value.ToString("0.00") + "x";

                _edgeSlider.value = _feature.crt.edgeDarken;
                _edgeValue.text = _feature.crt.edgeDarken.ToString("0.00");
            }

            _syncingUi = false;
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
            img.color = new Color(0.19f, 0.22f, 0.28f, 1f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.28f, 0.34f, 0.44f, 1f);
            colors.pressedColor = new Color(0.14f, 0.16f, 0.22f, 1f);
            btn.colors = colors;

            labelText = MakeText("Label", go.transform, label, 11, FontStyle.Normal, TextAnchor.MiddleCenter, new Color(0.93f, 0.94f, 0.97f));
            StretchFull(labelText.GetComponent<RectTransform>());
            AddLayoutElement(go, minWidth, height, flexWidth);
            return btn;
        }

        private static void SetButtonColor(Button btn, Color color)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null) img.color = color;
        }

        private void AddSliderRow(Transform parent, string label, float min, float max, bool whole, out Slider slider, out Text valueText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = MakeRow(parent, 18f, 6f);
            var lbl = MakeText(label + "_Lbl", row.transform, label, 11, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.84f, 0.86f, 0.92f));
            AddLayoutElement(lbl.gameObject, 92f, 18f, 0f);

            var sliderGo = MakeUiObject(label + "_Slider", row.transform);
            AddLayoutElement(sliderGo, 100f, 18f, 1f);

            var bg = MakePanel("Background", sliderGo.transform, new Color(0.16f, 0.18f, 0.24f, 1f));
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

            var fill = MakePanel("Fill", fillArea.transform, new Color(0.32f, 0.76f, 0.92f, 1f));
            StretchFull(fill.GetComponent<RectTransform>());

            var handleArea = MakeUiObject("Handle Slide Area", sliderGo.transform);
            StretchFull(handleArea.GetComponent<RectTransform>());

            var handle = MakePanel("Handle", handleArea.transform, new Color(0.95f, 0.96f, 0.99f, 1f));
            var hRt = handle.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(10f, 14f);

            slider = sliderGo.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.onValueChanged.AddListener(onChanged);

            valueText = MakeText(label + "_Val", row.transform, "", 11, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.60f, 0.90f, 1.0f));
            AddLayoutElement(valueText.gameObject, 40f, 18f, 0f);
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
