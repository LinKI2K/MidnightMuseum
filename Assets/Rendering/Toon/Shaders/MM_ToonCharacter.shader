// MidnightMuseum - P0/P1 NPR Toon Character & Props
// 架构修正版（v2）：手写 HLSL，完全接管光照，不经过 UniversalFragmentPBR，
// 避免 Lit Target 二次叠加 PBR 漫反射；L 直接取 GetMainLight().direction（指向光源），
// 修正 Shader Graph "Main Light Direction" 节点方向相反的问题。
Shader "MidnightMuseum/Toon/Character"
{
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _BaseMap("Base Map", 2D) = "white" {}
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionStrength("Emission Strength", Float) = 0

        _ToonCutoff("Toon Cutoff", Range(0, 1)) = 0.50
        _BandSoftness("Band Softness", Range(0.005, 0.15)) = 0.04
        _ShadowsFloor("Shadows Floor", Range(0.1, 0.6)) = 0.32
        _ExtraBandThickness("Extra Band Thickness", Range(0, 0.35)) = 0.18
        _ShadowTintColor("Shadow Tint Color", Color) = (0.141, 0.196, 0.290, 1)
        _AmbientMix("Ambient Mix", Range(0, 1)) = 0.5
        _MainLightTint("Main Light Tint", Color) = (1, 0.957, 0.878, 1)

        _SpecularColor("Specular Color", Color) = (1, 0.914, 0.769, 1)
        _SpecularStrength("Specular Strength", Range(0, 1)) = 0.35
        _SpecularPower("Specular Power", Range(8, 128)) = 48
        _SpecCutoff("Spec Cutoff", Range(0, 1)) = 0.5
        _StrokesSize("Strokes Size", Range(0.01, 0.3)) = 0.06
        _StrokesAngle("Strokes Angle", Range(0, 180)) = 35
        _SpecularNoiseSize("Specular Noise Size", Range(0.02, 0.4)) = 0.09

        _RimColor("Rim Color", Color) = (1, 0.914, 0.769, 1)
        _RimStrength("Rim Strength", Range(0, 1)) = 0.35
        _RimPower("Rim Power", Range(1, 8)) = 4
        _StrongRimStrength("Strong Rim Strength", Range(0, 1.5)) = 0.25

        _AdditionalLightCutoff("Additional Light Cutoff", Range(0, 1)) = 0.55
        _AdditionalLightStrength("Additional Light Strength", Range(0, 1)) = 0.5

        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1
        _Cull("Cull", Float) = 2
        _QueueOffset("Queue Offset", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // ------------------------------------------------------------------
        // 1. ForwardLit：全部光照手工计算，无 PBR 叠加
        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull[_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            // 材质关键字（Editor 脚本按预设启用/关闭）
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local _ _BANDS3
            #pragma shader_feature_local _ _SPECMODE_B

            // URP 管线关键字
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ DEBUG_DISPLAY

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // Shadows.hlsl 使用 LerpWhiteTo，定义在 CommonMaterial.hlsl（LitInput.hlsl 默认引入）
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _Cutoff;
                float4 _EmissionColor;
                float  _EmissionStrength;

                float  _ToonCutoff;
                float  _BandSoftness;
                float  _ShadowsFloor;
                float  _ExtraBandThickness;
                float4 _ShadowTintColor;
                float  _AmbientMix;
                float4 _MainLightTint;

                float4 _SpecularColor;
                float  _SpecularStrength;
                float  _SpecularPower;
                float  _SpecCutoff;
                float  _StrokesSize;
                float  _StrokesAngle;
                float  _SpecularNoiseSize;

                float4 _RimColor;
                float  _RimStrength;
                float  _RimPower;
                float  _StrongRimStrength;

                float  _AdditionalLightCutoff;
                float  _AdditionalLightStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 positionOS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD4;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS   = normInputs.normalWS;
                output.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    output.shadowCoord = TransformWorldToShadowCoord(posInputs.positionWS);
                #endif
                return output;
            }

            // 轻量程序化值噪声（无贴图，打破笔触条带均匀感 / 生成斑块高光）
            float MM_Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float MM_ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = MM_Hash21(i);
                float b = MM_Hash21(i + float2(1.0, 0.0));
                float c = MM_Hash21(i + float2(0.0, 1.0));
                float d = MM_Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 N = NormalizeNormalPerPixel(input.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 positionWS = input.positionWS;

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
                #else
                    float4 shadowCoord = float4(0.0, 0.0, 0.0, 0.0);
                #endif

                // 关键修正：GetMainLight().direction 已是指向光源的单位向量（与 SG 节点相反）
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float shadowAtten = mainLight.shadowAttenuation;

                // ---- B-2 柔和色带 + Shadows Floor ----
                float halfLambert = saturate(dot(N, L) * 0.5 + 0.5);
                float lit = halfLambert * shadowAtten;
                float band1 = smoothstep(_ToonCutoff - _BandSoftness, _ToonCutoff + _BandSoftness, lit);
                float bandRaw = band1;
                #if defined(_BANDS3)
                    float cutoffMid = _ToonCutoff - _ExtraBandThickness;
                    float band2 = smoothstep(cutoffMid - _BandSoftness, cutoffMid + _BandSoftness, lit);
                    bandRaw = band1 * 0.5 + band2 * 0.5;
                #endif
                float band = lerp(_ShadowsFloor, 1.0, bandRaw);

                // 环境色：有 LightProbeGroup 时自动采探针 SH，无探针时退化为 RenderSettings.ambientLight 的 SH
                float3 ambientSH = SampleSH(N);
                float  ambientLen = length(ambientSH);
                float3 ambientNormalized = ambientSH / max(ambientLen, 1e-4);
                float3 envTint = _ShadowTintColor.rgb;
                if (ambientLen > 0.01)
                    envTint = lerp(_ShadowTintColor.rgb, saturate(ambientNormalized), _AmbientMix);

                float3 shadowCol = _BaseColor.rgb * envTint;
                // 主光色随月光/断电强度变化，但不将亮部压死
                float3 mainTint = _MainLightTint.rgb * (0.5 + 0.5 * saturate(mainLight.color.rgb));
                float3 litCol = _BaseColor.rgb * mainTint;
                float3 color = lerp(shadowCol, litCol, band);

                // ---- B-3 / B-4 高光：A 笔触条带 / B 噪点斑块 ----
                float3 specColor = float3(0, 0, 0);
                if (_SpecularStrength > 0.001)
                {
                    float3 H = normalize(L + V);
                    float specBase = pow(saturate(dot(N, H)), _SpecularPower);
                    float specMask = smoothstep(_SpecCutoff - 0.05, _SpecCutoff + 0.05, specBase * shadowAtten);

                    #if defined(_SPECMODE_B)
                        float patch = MM_ValueNoise(input.positionOS.xz / max(_SpecularNoiseSize, 0.001));
                        float specB = specMask * smoothstep(0.45, 0.6, patch);
                        float midBand = smoothstep(
                            _SpecCutoff - _ExtraBandThickness - 0.05,
                            _SpecCutoff - _ExtraBandThickness + 0.05,
                            specBase * shadowAtten);
                        specColor = _SpecularColor.rgb * (specB + midBand * 0.35) * _SpecularStrength;
                    #else
                        float rad = _StrokesAngle * 0.0174532925;
                        float2 p = input.positionOS.xz;
                        p = float2(p.x * cos(rad) - p.y * sin(rad), p.x * sin(rad) + p.y * cos(rad));
                        float stroke = sin((p.x + p.y) / max(_StrokesSize, 0.001) * 6.2831853);
                        float strokeMask = smoothstep(0.1, 0.5, stroke);
                        float strokeNoise = MM_ValueNoise(p / max(_StrokesSize, 0.001) * 0.7);
                        float specA = specMask * strokeMask * lerp(0.7, 1.0, strokeNoise);
                        specColor = _SpecularColor.rgb * specA * _SpecularStrength;
                    #endif
                }

                // ---- B-5 受光面边缘光 ----
                float fresnel = pow(1.0 - saturate(dot(N, V)), _RimPower);
                float litSide = smoothstep(0.0, 0.3, dot(N, L));
                float lookFade = 1.0 - pow(saturate(dot(-V, L)), 2.0);
                float rimBase = fresnel * litSide * lookFade * _RimStrength;
                float horizontal = 1.0 - abs(N.y);
                float rimStrong = fresnel * litSide * lookFade * _StrongRimStrength * horizontal;
                float3 rimColor = _RimColor.rgb * (rimBase + rimStrong);

                // ---- B-6 附加光节流：只取每对象可见光表中贡献最大的一盏 ----
                float3 addTerm = float3(0, 0, 0);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint addCount = GetAdditionalLightsCount();
                    float best = 0.0;
                    float3 bestColor = float3(0, 0, 0);
                    float bestAtten = 0.0;
                    float3 addDir = float3(0, 1, 0);
                    for (uint i = 0u; i < addCount; ++i)
                    {
                        Light l = GetAdditionalLight(i, positionWS);
                        float atten = l.distanceAttenuation * l.shadowAttenuation;
                        float score = dot(l.color, float3(0.299, 0.587, 0.114)) * atten;
                        if (score > best)
                        {
                            best = score;
                            bestColor = saturate(l.color);
                            bestAtten = atten;
                            addDir = l.direction;
                        }
                    }
                    if (best > 0.001)
                    {
                        float ndl2 = saturate(dot(N, addDir));
                        float addBand = smoothstep(
                            _AdditionalLightCutoff - 0.05,
                            _AdditionalLightCutoff + 0.05,
                            ndl2 * bestAtten);
                        addTerm = _BaseColor.rgb * bestColor * addBand * _AdditionalLightStrength;
                    }
                #endif

                // ---- B-7 合成输出（绝不经过 UniversalFragmentPBR） ----
                float3 finalColor = color + specColor + rimColor + addTerm
                                  + _EmissionColor.rgb * _EmissionStrength;
                finalColor = MixFog(finalColor, input.fogFactor);
                return half4(finalColor, 1.0);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 2. ShadowCaster：复用 URP 官方 Pass，保证展品/道具正常投射阴影
        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _Cutoff;
            CBUFFER_END

            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // 3. DepthNormals：必须提供，否则屏幕空间描边拿不到法线纹理
        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull[_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float  _Cutoff;
            CBUFFER_END

            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
