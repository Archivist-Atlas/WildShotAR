Shader "ARFPS/RealisticLakeWater"
{
    Properties
    {
        _ShallowColor ("Shallow Translucent Water", Color) = (0.16, 0.34, 0.30, 1)
        _DeepColor ("Deep Pond Water", Color) = (0.06, 0.17, 0.23, 1)
        _ShoreReflectColor ("Shoreline Trees Reflection", Color) = (0.11, 0.19, 0.12, 1)
        _FoamColor ("Subtle Shoreline Ripple Foam", Color) = (0.86, 0.92, 0.94, 1)
        _ZenithColor ("Reflected Sky Zenith", Color) = (0.14, 0.37, 0.74, 1)
        _MidSkyColor ("Reflected Sky Mid", Color) = (0.34, 0.60, 0.87, 1)
        _HorizonColor ("Reflected Horizon Haze", Color) = (0.76, 0.86, 0.94, 1)
        _SunColor ("Sun Glitter Color", Color) = (1.0, 0.95, 0.82, 1)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.54, 0.71, 0)
        _CloudLightColor ("Reflected Cloud Light", Color) = (1.0, 0.99, 0.97, 1)
        _CloudShadowColor ("Reflected Cloud Shadow", Color) = (0.58, 0.68, 0.80, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.2, 0.8)) = 0.48
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.02)) = 0.0022
        _CloudScale ("Cloud Scale", Range(0.4, 3.0)) = 1.15
        _WaveScale ("Ripple Scale", Float) = 0.38
        _WaveSpeed ("Ripple Speed", Float) = 0.42
        _NormalStrength ("Ripple Normal Strength", Range(0.05, 0.6)) = 0.24
        _FogColor ("Atmospheric Mist Color", Color) = (0.72, 0.82, 0.90, 1)
        _FogDensity ("Atmospheric Mist Density", Float) = 0.0068
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        Pass
        {
            Name "RealisticLakeWaterPass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR; // R = normalized pond depth (0 = shore, 1 = deep 3m+), G = distance from bank
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _ShoreReflectColor;
                half4 _FoamColor;
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _SunColor;
                float4 _SunDir;
                half4 _CloudLightColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
                float _CloudScale;
                float _WaveScale;
                float _WaveSpeed;
                float _NormalStrength;
                half4 _FogColor;
                float _FogDensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);

                // Gentle physical wind-wave vertical undulation (damped to 0 right at the shore!)
                float depthMask = saturate(IN.color.r * 2.5);
                float t = _Time.y * _WaveSpeed;
                float swell = (sin(posWS.x * 0.45 + posWS.z * 0.35 + t * 1.6) +
                               cos(posWS.x * 0.28 - posWS.z * 0.52 + t * 1.25)) * 0.018 * depthMask;
                posWS.y += swell;

                OUT.positionWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.color = IN.color;
                return OUT;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbmClouds(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 3; i++)
                {
                    v += amp * vnoise(p);
                    p = mul(rot, p) * 2.07 + float2(13.7, 7.3);
                    amp *= 0.48;
                }
                return v;
            }

            // Multi-octave organic wind ripples height field for analytical water normal
            float waveHeight(float2 p, float t)
            {
                float h = 0.0;
                h += vnoise(p * 1.00 + float2(t * 0.48,  t * 0.26)) * 0.46;
                h += vnoise(p * 2.15 + float2(-t * 0.36, t * 0.54)) * 0.28;
                h += vnoise(p * 4.40 + float2(t * 0.68, -t * 0.42)) * 0.16;
                h += vnoise(p * 8.60 + float2(-t * 0.82, -t * 0.58)) * 0.10;
                return h;
            }

            // Analytical reflection of our exact 360° RealisticForestSky + drifting clouds!
            half3 sampleReflectedSky(float3 reflDir, float3 sunDir)
            {
                float y = max(reflDir.y, 0.001);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(y, 0.42));
                sky = lerp(sky, _ZenithColor.rgb, pow(y, 1.15));

                float sunDot = max(dot(reflDir, sunDir), 0.0);
                sky += _SunColor.rgb * (pow(sunDot, 6.0) * 0.22 + pow(sunDot, 42.0) * 0.45);

                // Reflected drifting clouds (same _CloudSpeed so reflections match overhead clouds!)
                float2 cloudUV = (reflDir.xz / (y + 0.18)) * _CloudScale;
                float2 drift = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.37);
                float density = fbmClouds(cloudUV + drift);
                float threshold = 1.0 - _CloudCoverage;
                float cloudAlpha = smoothstep(threshold, threshold + 0.24, density) * smoothstep(0.02, 0.24, y);
                half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, saturate(0.60 + pow(sunDot, 4.0) * 0.35));
                sky = lerp(sky, cloudCol, cloudAlpha * 0.82);

                // Subtle dark wooded shoreline reflection near low reflection grazing angles
                float treeBand = 1.0 - smoothstep(0.02, 0.15, y);
                sky = lerp(sky, _ShoreReflectColor.rgb, treeBand * 0.52);
                return sky;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 posWS = IN.positionWS;
                float3 V = normalize(_WorldSpaceCameraPos - posWS);
                float3 sunDir = normalize(_SunDir.xyz);
                float dist = length(_WorldSpaceCameraPos - posWS);

                // 1. Multi-layer Animated Wave Normal via central finite differences
                float t = _Time.y * _WaveSpeed;
                float2 wp = posWS.xz * _WaveScale;
                float eps = 0.08;
                float hC = waveHeight(wp, t);
                float hX = waveHeight(wp + float2(eps, 0.0), t);
                float hZ = waveHeight(wp + float2(0.0, eps), t);

                // Distance damping keeps far horizon water silky instead of aliasing
                float distFade = 1.0 / (1.0 + dist * 0.018);
                float nStr = _NormalStrength * lerp(0.45, 1.15, distFade);
                float3 N = normalize(float3((hC - hX) / eps * nStr, 1.0, (hC - hZ) / eps * nStr));

                // 2. Depth-based Water Absorption (translucent shallow olive-teal -> rich deep pond slate)
                float depth = saturate(IN.color.r);
                half3 waterBody = lerp(_ShallowColor.rgb, _DeepColor.rgb, pow(depth, 0.65));
                // Subtle sunlit subsurface scatter tint inside shallow water
                float sunBack = pow(saturate(dot(-V, sunDir)), 3.0);
                waterBody += half3(0.06, 0.14, 0.10) * (1.0 - depth) * (0.4 + sunBack * 0.6);

                // 3. Physically-Based Schlick Fresnel Sky & Cloud Reflection!
                float ndotv = saturate(dot(N, V));
                float fresnel = saturate(0.04 + 0.94 * pow(1.0 - ndotv, 4.2));
                float3 R = reflect(-V, N);
                half3 reflectedSky = sampleReflectedSky(R, sunDir);

                half3 color = lerp(waterBody, reflectedSky, fresnel);

                // 4. Sparkling Dual-Lobe Sun Glitter Path dancing across the ripples!
                float3 H = normalize(sunDir + V);
                float ndoth = saturate(dot(N, H));
                float sparkleTight = pow(ndoth, 420.0) * 3.4;
                float sparkleMid = pow(ndoth, 56.0) * 0.32;
                color += _SunColor.rgb * (sparkleTight + sparkleMid) * smoothstep(0.02, 0.15, depth);

                // 5. Delicate animated shoreline ripple foam ring right where water meets shore/reeds
                float shoreEdge = 1.0 - smoothstep(0.0, 0.11, depth);
                float shoreRipple = smoothstep(0.48, 0.85, sin(depth * 42.0 - _Time.y * 2.4 + hC * 5.0) * 0.5 + 0.5);
                color = lerp(color, _FoamColor.rgb, shoreEdge * shoreRipple * 0.42);

                // 6. Smooth Exponential Atmospheric Mist matching Sky Horizon
                float fogFactor = 1.0 - exp(-pow(dist * _FogDensity, 2.0));
                color = lerp(color, _FogColor.rgb, saturate(fogFactor * 0.92));

                // Translucent at very shallow shore edge (<0.3m), solid reflective water in pond interior
                half alpha = saturate(lerp(0.28, 0.98, smoothstep(0.0, 0.24, depth)) + fresnel * 0.45);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
