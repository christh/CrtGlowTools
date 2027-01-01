// Three full-screen filters for pixel art in Unity's URP: ordered dither, pixelate and CRT.
// Drawn by RetroFilterFeature.cs, which also sets _RetroGrid for each camera.
// MIT License, see LICENSE. Part of CrtGlowTools, by CRT Glow Studios.

Shader "Hidden/CRT Glow/Retro Filters"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // xy: how many art pixels fit on the screen. zw: how far the camera sits between two art pixels.
        // That offset keeps the pattern fixed to the world, so it doesn't crawl over the art when the camera moves.
        float4 _RetroGrid;

        float2 ArtPixel(float2 uv) { return floor(uv * _RetroGrid.xy + _RetroGrid.zw); }

        // The 8x8 Bayer matrix, worked out from the bits of the position. 0 to 63/64.
        float Bayer8(float2 cell)
        {
            uint2 p = (uint2)(int2)cell & 7;
            uint value = 0;
            for (uint i = 0; i < 3; i++)
            {
                uint x = (p.x >> i) & 1, y = (p.y >> i) & 1;
                value |= (((x ^ y) << 1) | y) << (2 * (2 - i));
            }
            return value / 64.0;
        }
        ENDHLSL

        Pass // 0
        {
            Name "Dither"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float _Levels, _DitherStrength;

            float4 Frag(Varyings input) : SV_Target
            {
                float4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
                float3 c = saturate(colour.rgb);

                // Count the steps in sRGB. Even steps in linear light turn dark scenes into black and grey noise.
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c = LinearToSRGB(c);
                #endif
                float steps = max(2.0, _Levels) - 1.0;
                float threshold = (Bayer8(ArtPixel(input.texcoord)) - 0.5) * _DitherStrength;
                c = saturate(floor(c * steps + 0.5 + threshold) / steps);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                c = SRGBToLinear(c);
                #endif

                return float4(c, colour.a);
            }
            ENDHLSL
        }

        Pass // 1
        {
            Name "Pixelate"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                float2 middle = (ArtPixel(input.texcoord) + 0.5 - _RetroGrid.zw) / _RetroGrid.xy;
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, middle);
            }
            ENDHLSL
        }

        Pass // 2
        {
            Name "CRT"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float _Scanlines, _Mask, _EdgeDarken;
            float4 _Bow;

            float4 Frag(Varyings input) : SV_Target
            {
                // Bend the sides and the top by different amounts, like a real tube in a wide frame.
                float2 centred = input.texcoord - 0.5;
                float2 uv = input.texcoord + centred * dot(centred, centred) * _Bow.xy;
                float4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, saturate(uv));

                // Past the edge of the picture: dark glass, not a smear of the last pixel.
                float2 past = max(-uv, uv - 1.0);
                colour.rgb *= 1.0 - saturate(max(past.x, past.y) * 200.0) * _EdgeDarken;

                // Group whole rows of art until each wave has at least three screen pixels.
                float rowHeight = _ScreenParams.y / _RetroGrid.y;
                float spacing = rowHeight * ceil(3.0 / rowHeight);
                float wave = 0.5 + 0.5 * cos(input.texcoord.y * _ScreenParams.y / spacing * 6.2831853);
                float lineFactor = 1.0 - _Scanlines * wave;

                // Red, green and blue stripes. Each gains what the other two lose, so the picture keeps its brightness.
                float stripe = fmod(floor(input.texcoord.x * _ScreenParams.x), 3.0);
                float3 own = float3(stripe < 0.5, stripe > 0.5 && stripe < 1.5, stripe > 1.5);
                float3 stripes = lerp(1.0 - _Mask * 0.5, 1.0 + _Mask, own);

                // The wave averages half strength. Fade the extra light toward white
                // while keeping the lines and stripes at full strength.
                float gain = 1.0 / (1.0 - 0.5 * _Scanlines);
                float peak = max(colour.r, max(colour.g, colour.b));
                float boost = lerp(gain, 1.0, saturate((peak - 0.5) * 2.0));
                colour.rgb = colour.rgb * boost * lineFactor * stripes;

                return colour;
            }
            ENDHLSL
        }
    }
}
