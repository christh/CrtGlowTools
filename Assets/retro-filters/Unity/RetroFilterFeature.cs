// Dither, pixelate and CRT for pixel art in Unity's URP (Unity 6, Render Graph).
// Add it to your renderer: Renderer asset > Add Renderer Feature > Retro Filter Feature.
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace CrtGlow
{
    public class RetroFilterFeature : ScriptableRendererFeature
    {
        [Serializable]
        public class DitherSettings
        {
            public bool on = true;
            [Tooltip("Colour steps per channel. Lower looks older.")]
            [Range(2, 64)] public int levels = 16;
            [Range(0, 1)] public float strength = 0.8f;
        }

        [Serializable]
        public class CrtSettings
        {
            public bool on = true;
            [Range(0, 0.5f)] public float scanlines = 0.12f;
            [Tooltip("Red, green and blue stripes.")]
            [Range(0, 0.3f)] public float mask = 0.06f;
            [Tooltip("How far the left and right edges bend.")]
            [Range(0, 0.2f)] public float bowSides = 0.045f;
            [Tooltip("How far the top and bottom edges bend.")]
            [Range(0, 0.2f)] public float bowTop = 0.015f;
            [Range(0, 1)] public float edgeDarken = 0.9f;
            [Tooltip("Bend the UI along with the game. Your UI canvas has to be Screen Space - Camera, on an overlay " +
                     "camera in the same stack that uses this renderer. Off: the UI stays flat and sharp on top.")]
            public bool coverUi;
        }

        [Tooltip("The Pixels Per Unit your sprites are imported with.")]
        [Min(1)] public float pixelsPerUnit = 32;

        public DitherSettings dither = new();

        [Tooltip("Snap everything to the art's pixel grid. Useful when particles or rotated sprites break the look.")]
        public bool pixelate;

        public CrtSettings crt = new();

        [Tooltip("Filled in by itself. Saved here so that Unity includes the shader in your builds.")]
        [SerializeField] private Shader shader;

        /// <summary>For a settings menu or a hotkey. Nothing is saved, and the renderer asset doesn't change.</summary>
        public static bool DitherMuted, PixelateMuted, CrtMuted;

        private const int Dither = 0, Pixelate = 1, Crt = 2;
        private static readonly int Levels = Shader.PropertyToID("_Levels");
        private static readonly int DitherStrength = Shader.PropertyToID("_DitherStrength");
        private static readonly int Scanlines = Shader.PropertyToID("_Scanlines");
        private static readonly int Mask = Shader.PropertyToID("_Mask");
        private static readonly int Bow = Shader.PropertyToID("_Bow");
        private static readonly int EdgeDarken = Shader.PropertyToID("_EdgeDarken");

        private Material _material;
        private FilterPass _pass;
        private Vector4 _grid;

        public override void Create()
        {
            if (shader == null)
            {
                shader = Shader.Find("Hidden/CRT Glow/Retro Filters");
                if (shader == null) return;
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(this);
#endif
            }

            CoreUtils.Destroy(_material);
            _material = CoreUtils.CreateEngineMaterial(shader);
            _pass = new FilterPass(_material)
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing,
                // The screen itself can't be read, so ask for a texture in between.
                requiresIntermediateTexture = true
            };
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(_material);

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var data = renderingData.cameraData;
            if (_material == null || data.cameraType != CameraType.Game) return;

            // URP calls this for every camera in a stack. Without these checks an overlay UI camera would
            // filter the finished picture a second time: twice the bend, and scanlines on scanlines.
            var isBase = data.renderType == CameraRenderType.Base;
            var isLast = data.resolveFinalTarget;

            // The grid always comes from the base camera. The UI camera doesn't move with the world.
            if (isBase) _grid = GridFor(data.camera);

            _pass.Filters.Clear();
            if (isBase && dither.on && !DitherMuted) _pass.Filters.Add(Dither);
            if (isBase && pixelate && !PixelateMuted) _pass.Filters.Add(Pixelate);
            if ((crt.coverUi ? isLast : isBase) && crt.on && !CrtMuted) _pass.Filters.Add(Crt);
            if (_pass.Filters.Count == 0) return;

            _material.SetFloat(Levels, dither.levels);
            _material.SetFloat(DitherStrength, dither.strength);
            _material.SetFloat(Scanlines, crt.scanlines);
            _material.SetFloat(Mask, crt.mask);
            _material.SetVector(Bow, new Vector4(crt.bowSides, crt.bowTop));
            _material.SetFloat(EdgeDarken, crt.edgeDarken);
            _pass.Grid = _grid;
            renderer.EnqueuePass(_pass);
        }

        /// <summary>How many art pixels this camera shows, and how far it sits between two of them.</summary>
        private Vector4 GridFor(Camera camera)
        {
            // A perspective camera has no fixed pixel size. Three screen pixels is a fair stand-in.
            var rows = camera.orthographic ? 2 * camera.orthographicSize * pixelsPerUnit : camera.pixelHeight / 3f;

            // More rows than the screen has would only shimmer.
            rows = Mathf.Clamp(rows, 1, camera.pixelHeight);
            var columns = Mathf.Clamp(rows * camera.aspect, 1, camera.pixelWidth);
            if (!camera.orthographic) return new Vector4(columns, rows);

            var at = camera.transform.position * pixelsPerUnit;
            return new Vector4(columns, rows, at.x - Mathf.Floor(at.x), at.y - Mathf.Floor(at.y));
        }

        private class FilterPass : ScriptableRenderPass
        {
            private static readonly int RetroGrid = Shader.PropertyToID("_RetroGrid");

            public readonly List<int> Filters = new();
            public Vector4 Grid;

            private readonly Material _material;
            private readonly MaterialPropertyBlock _block = new();

            public FilterPass(Material material) => _material = material;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;

                var screen = resources.activeColorTexture;
                var copy = graph.GetTextureDesc(screen);
                copy.name = "_RetroFilterCopy";
                copy.clearBuffer = false;
                _block.SetVector(RetroGrid, Grid);

                // Copy the picture, then draw it back through the filter. The next filter reads the result.
                foreach (var filter in Filters)
                {
                    var source = graph.CreateTexture(copy);
                    graph.AddBlitPass(screen, source, Vector2.one, Vector2.zero, passName: "Retro Filter Copy");
                    var blit = new RenderGraphUtils.BlitMaterialParameters(source, screen, _material, filter)
                    {
                        propertyBlock = _block
                    };
                    graph.AddBlitPass(blit, "Retro Filter");
                }
            }
        }
    }
}
