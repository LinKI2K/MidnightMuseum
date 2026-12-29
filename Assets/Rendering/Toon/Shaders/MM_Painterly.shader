// MidnightMuseum - Painterly Fullscreen Post Pass
// Pass 0: Kuwahara 5x5 油画化
// Pass 1: 软二分色块 + 阴影偏色（修复 v1 暗部除零放大与伪软量化）
// Pass 2: Depth + Normal Roberts Cross 描边（修复 v1 使用不存在的 _BlitTexture_TexelSize）
// include 顺序：URP Core.hlsl -> Blit.hlsl
Shader "Hidden/MidnightMuseum/Painterly"
{
    Properties
    {
        _LineThickness("Line Thickness", Float) = 1.8
        _DepthFalloff("Depth Falloff", Float) = 45
        _DepthThreshold("Depth Threshold", Float) = 0.02
        _NormalThreshold("Normal Threshold", Float) = 0.9
        _UseNormals("Use Normals", Float) = 1
        _LineColor("Line Color", Color) = (0.165, 0.137, 0.125, 0.85)
        _KuwaharaRadius("Kuwahara Radius", Float) = 2
        _PosterizeLevels("Posterize Levels", Float) = 8
        _PosterizeAmount("Posterize Amount", Float) = 0.25
        _ShadowTint("Shadow Tint", Color) = (0.141, 0.196, 0.290, 1)
        _ShadowTintAmount("Shadow Tint Amount", Float) = 0.2
        _MM_TexelSize("Texel Size (xy=1/wh)", Vector) = (0.00078125, 0.00138889, 1280, 720)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        // URP Core.hlsl 必须先于 Blit.hlsl：TEXTURE2D_X / SAMPLE_TEXTURE2D_X 定义在此
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        TEXTURE2D_X(_CameraDepthTexture);
        SAMPLER(sampler_CameraDepthTexture);
        TEXTURE2D_X(_CameraNormalsTexture);
        SAMPLER(sampler_CameraNormalsTexture);

        float _LineThickness;
        float _DepthFalloff;
        float _DepthThreshold;
        float _NormalThreshold;
        float _UseNormals;
        float4 _LineColor;
        float _KuwaharaRadius;
        float _PosterizeLevels;
        float _PosterizeAmount;
        float4 _ShadowTint;
        float _ShadowTintAmount;
        float4 _MM_TexelSize; // 由 MM_PainterlyFeature 按当前相机 RT 尺寸设置

        // Blitter.BlitCameraTexture 的 material 重载不设置 _BlitTextureSize，必须自行传入
        float2 MM_Texel() { return _MM_TexelSize.xy; }
        ENDHLSL

        // ------------------------------------------------------------------
        // Pass 0: Kuwahara（4 象限 3x3，取方差最小象限均值）
        // ------------------------------------------------------------------
        Pass
        {
            Name "Kuwahara"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragKuwahara

            half4 FragKuwahara(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float2 t = MM_Texel() * max(_KuwaharaRadius, 1.0);
                float3 m[4] = { float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0) };
                float3 s[4] = { float3(0,0,0), float3(0,0,0), float3(0,0,0), float3(0,0,0) };
                const float2 dirs[4] = { float2(-1, -1), float2(1, -1), float2(-1, 1), float2(1, 1) };

                [unroll] for (int q = 0; q < 4; q++)
                {
                    [unroll] for (int x = 0; x <= 2; x++)
                    {
                        [unroll] for (int y = 0; y <= 2; y++)
                        {
                            float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp,
                                        uv + float2(x, y) * dirs[q] * t).rgb;
                            m[q] += c;
                            s[q] += c * c;
                        }
                    }
                    m[q] /= 9.0;
                    s[q] = s[q] / 9.0 - m[q] * m[q];
                }

                float best = 1e9;
                float3 col = m[0];
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float var = dot(s[k], float3(0.299, 0.587, 0.114));
                    if (var < best) { best = var; col = m[k]; }
                }
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Pass 1: 软二分色块 + 阴影偏色
        // ------------------------------------------------------------------
        Pass
        {
            Name "Posterize"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragPosterize

            half4 FragPosterize(Varyings i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, i.texcoord).rgb;
                float lum = dot(c, float3(0.299, 0.587, 0.114));
                float steps = max(_PosterizeLevels, 2.0);

                // 真正的软量化：桶边界用 smoothstep 过渡，不再整体抬亮半格
                float scaled = saturate(lum) * steps;
                float softFrac = smoothstep(0.30, 0.70, frac(scaled));
                float qlum = (floor(scaled) + softFrac) / steps;
                float3 poster = c * (qlum / max(lum, 0.02)); // 暗部保护，避免除零放大
                c = lerp(c, poster, _PosterizeAmount);

                float dark = 1.0 - smoothstep(0.05, 0.35, lum);
                c = lerp(c, c * _ShadowTint.rgb * 2.0, dark * _ShadowTintAmount);
                return half4(c, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Pass 2: Depth (+ Normal) Roberts Cross 描边，远景淡化
        // ------------------------------------------------------------------
        Pass
        {
            Name "Outline"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOutline

            half4 FragOutline(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                float2 t = MM_Texel() * max(_LineThickness, 0.5);
                float2 uvA = uv + float2(-t.x, -t.y), uvB = uv + float2(t.x, t.y);
                float2 uvC = uv + float2(t.x, -t.y), uvD = uv + float2(-t.x, t.y);

                float dA = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvA).r;
                float dB = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvB).r;
                float dC = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvC).r;
                float dD = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uvD).r;
                float eA = LinearEyeDepth(dA, _ZBufferParams), eB = LinearEyeDepth(dB, _ZBufferParams);
                float eC = LinearEyeDepth(dC, _ZBufferParams), eD = LinearEyeDepth(dD, _ZBufferParams);
                float e0 = LinearEyeDepth(SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uv).r, _ZBufferParams);

                float depthEdge = (abs(eA - eB) + abs(eC - eD)) / max(e0, 1e-3);
                depthEdge = smoothstep(_DepthThreshold, _DepthThreshold * 2.0, depthEdge);

                float normalEdge = 0.0;
                if (_UseNormals > 0.5)
                {
                    float3 nA = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvA).rgb;
                    float3 nB = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvB).rgb;
                    float3 nC = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvC).rgb;
                    float3 nD = SAMPLE_TEXTURE2D_X(_CameraNormalsTexture, sampler_CameraNormalsTexture, uvD).rgb;
                    float3 dn1 = nB - nA, dn2 = nD - nC;
                    normalEdge = sqrt(dot(dn1, dn1) + dot(dn2, dn2));
                    normalEdge = smoothstep(_NormalThreshold, _NormalThreshold * 1.6, normalEdge);
                }

                float edge = saturate(max(depthEdge, normalEdge * 0.8));
                float fade = 1.0 - smoothstep(_DepthFalloff * 0.5, _DepthFalloff, e0);
                float3 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
                return half4(lerp(scene, _LineColor.rgb, edge * fade * _LineColor.a), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
