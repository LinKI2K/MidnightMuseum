// MidnightMuseum - Procedural Van Gogh "Starry Night" skybox (URP 14)
// Painterly blue vortices are fully procedural; stars & crescent moon use
// self-generated impasto brush sprites (Assets/Rendering/Toon/Textures/).
Shader "MidnightMuseum/MM_StarryNightSkybox"
{
    Properties
    {
        _DeepBlue ("Deep Ultramarine", Color) = (0.047, 0.090, 0.188, 1)
        _MidBlue ("Cobalt Blue", Color) = (0.118, 0.227, 0.408, 1)
        _StrokeBlue ("Brush Highlight Blue", Color) = (0.243, 0.420, 0.659, 1)
        _StarGold ("Star Tint", Color) = (1.0, 0.965, 0.88, 1)
        _MoonGold ("Moon Tint", Color) = (1.0, 0.985, 0.92, 1)
        _HorizonColor ("Horizon Deep", Color) = (0.039, 0.067, 0.145, 1)
        _StarTex ("Painterly Star Sprite", 2D) = "black" {}
        _MoonTex ("Painterly Crescent Moon Sprite", 2D) = "black" {}
        _Brightness ("Brightness", Range(0.2, 2.0)) = 0.85
        _SwirlStrength ("Swirl Strength", Range(0.0, 2.0)) = 0.85
        _StrokeScale ("Brush Stroke Scale", Range(8.0, 60.0)) = 26.0
        _StrokeContrast ("Brush Contrast", Range(0.5, 3.0)) = 1.35
        _StarIntensity ("Star / Moon Intensity", Range(0.0, 3.0)) = 1.0
        _StarSpriteScale ("Star Sprite Angular Size", Range(0.02, 0.25)) = 0.095
        _MoonSpriteScale ("Moon Sprite Angular Size", Range(0.05, 0.50)) = 0.205
        _MoonIntensity ("Moon Intensity", Range(0.0, 3.0)) = 1.30
        _MoonSpin ("Moon Brush Rotation (deg)", Range(-180.0, 180.0)) = 18.0
        _SkyRotation ("Sky Yaw (deg)", Range(-180.0, 180.0)) = 0.0
        _DriftSpeed ("Flow Drift Speed", Range(0.0, 0.2)) = 0.008
        _TwinkleSpeed ("Star Breath Speed", Range(0.0, 2.0)) = 0.35
        _TwinkleAmount ("Star Breath Amount", Range(0.0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Back
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_StarTex); SAMPLER(sampler_StarTex);
            TEXTURE2D(_MoonTex); SAMPLER(sampler_MoonTex);

            float4 _DeepBlue;
            float4 _MidBlue;
            float4 _StrokeBlue;
            float4 _StarGold;
            float4 _MoonGold;
            float4 _HorizonColor;
            float _Brightness;
            float _SwirlStrength;
            float _StrokeScale;
            float _StrokeContrast;
            float _StarIntensity;
            float _StarSpriteScale;
            float _MoonSpriteScale;
            float _MoonIntensity;
            float _MoonSpin;
            float _SkyRotation;
            float _DriftSpeed;
            float _TwinkleSpeed;
            float _TwinkleAmount;

            struct Attributes
            {
                float4 vertex : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.vertex.xyz);
                o.dir = normalize(v.vertex.xyz);
                return o;
            }

            float hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash31(i + float3(0, 0, 0));
                float n100 = hash31(i + float3(1, 0, 0));
                float n010 = hash31(i + float3(0, 1, 0));
                float n110 = hash31(i + float3(1, 1, 0));
                float n001 = hash31(i + float3(0, 0, 1));
                float n101 = hash31(i + float3(1, 0, 1));
                float n011 = hash31(i + float3(0, 1, 1));
                float n111 = hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            float fbm3(float3 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += a * noise3(p);
                    p = p * 2.02 + float3(11.3, 7.1, 3.7);
                    a *= 0.5;
                }
                return v;
            }

            float3 swirlAround(float3 d, float3 axis, float angle)
            {
                float c = cos(angle);
                float s = sin(angle);
                return normalize(d * c + cross(axis, d) * s + axis * dot(axis, d) * (1.0 - c));
            }

            // Project direction d onto the tangent plane of center, rotate the
            // brush sprite and sample it without stretching.
            float3 sampleBrushSprite(float3 d, float3 center, float halfAng, float rotDeg, TEXTURE2D_PARAM(tex, smp))
            {
                float3 c = normalize(center);
                float cosLimit = cos(min(halfAng * 1.42, 1.45));
                if (dot(d, c) < cosLimit)
                    return 0.0;

                float3 up = abs(c.y) < 0.985 ? float3(0.0, 1.0, 0.0) : float3(1.0, 0.0, 0.0);
                float3 right = normalize(cross(up, c));
                float3 fwd = cross(c, right);
                float2 local = float2(dot(d, right), dot(d, fwd));

                float r = rotDeg * 0.0174532925;
                float cr = cos(r), sr = sin(r);
                local = float2(local.x * cr - local.y * sr, local.x * sr + local.y * cr);

                float2 uv = local / (2.0 * halfAng) + 0.5;
                if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0)
                    return 0.0;
                return SAMPLE_TEXTURE2D(tex, smp, uv).rgb;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _DriftSpeed;
                float yaw = _SkyRotation * 0.0174532925;
                float cy = cos(yaw);
                float sy = sin(yaw);
                float3 d = normalize(i.dir);
                d = float3(d.x * cy - d.z * sy, d.y, d.x * sy + d.z * cy);

                // Three painterly vortices (main one near zenith so it reads through the skylight)
                float3 v1 = normalize(float3(0.15, 0.92, -0.35));
                float3 v2 = normalize(float3(-0.55, 0.72, 0.42));
                float3 v3 = normalize(float3(0.72, 0.55, 0.42));

                float3 w = d;
                w = swirlAround(w, v1, _SwirlStrength * 1.25 / (0.30 + 6.0 * (1.0 - dot(d, v1))));
                w = swirlAround(w, v2, _SwirlStrength * 0.85 / (0.35 + 7.0 * (1.0 - dot(d, v2))));
                w = swirlAround(w, v3, _SwirlStrength * 0.65 / (0.40 + 8.0 * (1.0 - dot(d, v3))));

                float3 q = w * 4.5 + float3(0.0, 0.0, t);
                float3 warp = float3(fbm3(q), fbm3(q + 17.3), fbm3(q + 43.7)) - 0.5;
                w = normalize(w + warp * (0.28 * _SwirlStrength));

                // Flow-aligned broken brush strokes (anisotropic bands + grain)
                float flowN = fbm3(w * 6.0 + float3(t, 0.0, 0.0));
                float3 sp = w * _StrokeScale;
                float band = sin((sp.x * 0.65 + sp.y * 0.95 + sp.z * 0.35) * 1.7 + flowN * 9.0);
                float grain = fbm3(sp * 0.55 + warp * 3.0);
                float stroke = smoothstep(-0.25, 0.55, band * 0.55 + (grain - 0.5) * 1.4 * _StrokeContrast);

                // Soft three-tone blue field (NPR-friendly, no harsh banding)
                float cloud = fbm3(w * 3.4 + warp * 1.2 + float3(0.0, t * 0.6, 0.0));
                float baseMix = smoothstep(0.28, 0.72, cloud);
                float3 col = lerp(_DeepBlue.rgb, _MidBlue.rgb, baseMix);
                col = lerp(col, _StrokeBlue.rgb, stroke * smoothstep(0.35, 0.80, cloud) * 0.75);

                // Spiral ribbons around the primary vortex
                float spiral = sin(24.0 * (1.0 - dot(d, v1)) + 3.0 * fbm3(w * 5.0));
                float ribbon = smoothstep(0.55, 0.90, spiral) * smoothstep(0.65, 0.98, dot(d, v1)) * 0.45;
                col = lerp(col, _StrokeBlue.rgb, ribbon);

                // 24 impasto brush stars, varied scale / angle / brightness
                float3 stars[24] =
                {
                    float3( 0.28, 0.86,  0.42),
                    float3(-0.34, 0.78,  0.52),
                    float3( 0.72, 0.62,  0.30),
                    float3(-0.78, 0.56, -0.28),
                    float3( 0.12, 0.95, -0.28),
                    float3(-0.16, 0.66, -0.73),
                    float3( 0.84, 0.44, -0.32),
                    float3(-0.52, 0.82, -0.22),
                    float3( 0.42, 0.70,  0.58),
                    float3(-0.08, 0.90,  0.43),
                    float3( 0.56, 0.80,  0.22),
                    float3(-0.64, 0.68,  0.36),
                    float3( 0.22, 0.60, -0.77),
                    float3(-0.24, 0.94,  0.24),
                    float3( 0.90, 0.30,  0.32),
                    float3(-0.88, 0.38,  0.28),
                    float3( 0.06, 0.75,  0.66),
                    float3(-0.44, 0.50, -0.74),
                    float3( 0.66, 0.72, -0.21),
                    float3(-0.70, 0.62, -0.36),
                    float3( 0.32, 0.91,  0.26),
                    float3(-0.12, 0.58,  0.81),
                    float3( 0.48, 0.48,  0.73),
                    float3(-0.36, 0.87, -0.33)
                };
                float3 starAccum = 0.0;
                [unroll]
                for (int s = 0; s < 24; s++)
                {
                    float3 sd = stars[s];
                    float sizeVar = lerp(0.58, 1.32, hash31(sd * 13.7));
                    float rotVar = (hash31(sd * 29.3) - 0.5) * 170.0;
                    float brightVar = lerp(0.62, 1.18, hash31(sd * 7.1));
                    float breath = 1.0 + _TwinkleAmount * sin(_Time.y * _TwinkleSpeed + s * 1.7);
                    starAccum += sampleBrushSprite(d, sd, _StarSpriteScale * sizeVar, rotVar, TEXTURE2D_ARGS(_StarTex, sampler_StarTex))
                               * brightVar * breath;
                }
                col += _StarGold.rgb * starAccum * _StarIntensity * 0.92;

                // Crescent moon: two offset brush layers for thicker impasto presence,
                // plus a very subtle warm core lift (no smooth concentric rings).
                float3 moonDir = normalize(float3(0.30, 0.94, 0.16));
                float3 moonA = sampleBrushSprite(d, moonDir, _MoonSpriteScale, _MoonSpin, TEXTURE2D_ARGS(_MoonTex, sampler_MoonTex));
                float3 moonB = sampleBrushSprite(d, moonDir, _MoonSpriteScale * 1.28, _MoonSpin + 32.0, TEXTURE2D_ARGS(_MoonTex, sampler_MoonTex));
                float mAng = acos(clamp(dot(d, moonDir), -1.0, 1.0));
                float moonCoreLift = (1.0 - smoothstep(0.0, 0.17, mAng)) * 0.16;
                col += _MoonGold.rgb * (moonA * 1.35 + moonB * 0.35 + moonCoreLift) * _StarIntensity * _MoonIntensity;

                // Darken toward the horizon so ground reflections stay grounded
                float horizon = smoothstep(-0.18, 0.12, d.y);
                col = lerp(_HorizonColor.rgb * 0.85, col, horizon);

                return half4(col * _Brightness, 1.0);
            }
            ENDHLSL
        }
    }
}
