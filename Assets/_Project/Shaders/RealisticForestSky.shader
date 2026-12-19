Shader "ARFPS/RealisticForestSky"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color", Color) = (0.14, 0.37, 0.74, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.34, 0.60, 0.87, 1)
        _HorizonColor ("Horizon Haze Color", Color) = (0.76, 0.86, 0.94, 1)
        _GroundFogColor ("Lower Horizon Mist", Color) = (0.52, 0.63, 0.70, 1)
        _SunColor ("Sun Core & Glow Color", Color) = (1.0, 0.95, 0.82, 1)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.54, 0.71, 0)
        _CloudLightColor ("Cloud Sunlit Color", Color) = (1.0, 0.99, 0.97, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.56, 0.66, 0.78, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.2, 0.8)) = 0.48
        _CloudSpeed ("Cloud Drift Speed", Range(0.0, 0.02)) = 0.0022
        _CloudScale ("Cloud Scale", Range(0.4, 3.0)) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "Queue" = "Background"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Front
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "RealisticForestSkyPass"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundFogColor;
                half4 _SunColor;
                float4 _SunDir;
                half4 _CloudLightColor;
                half4 _CloudShadowColor;
                float _CloudCoverage;
                float _CloudSpeed;
                float _CloudScale;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            // Smooth hash + value noise for soft organic cumulus & cirrus clouds (fast on mobile GLES3)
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
                for (int i = 0; i < 4; i++)
                {
                    v += amp * vnoise(p);
                    p = mul(rot, p) * 2.07 + float2(13.7, 7.3);
                    amp *= 0.48;
                }
                return v;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirOS);
                float3 sunDir = normalize(_SunDir.xyz);

                // 1. 360-degree Atmospheric Rayleigh Sky Gradient (never shows a cutoff or void!)
                float y = dir.y;
                float upperT = saturate(y);
                half3 sky = lerp(_HorizonColor.rgb, _MidSkyColor.rgb, pow(upperT, 0.42));
                sky = lerp(sky, _ZenithColor.rgb, pow(upperT, 1.15));

                // Below horizon softly blends into misty woodland haze
                float lowerT = saturate(-y * 3.5);
                sky = lerp(sky, _GroundFogColor.rgb, lowerT);

                // 2. Realistic Solar Scattering Halo + Bright Sun Disc
                float sunDot = max(dot(dir, sunDir), 0.0);
                float mieWide = pow(sunDot, 6.0) * 0.22;
                float mieTight = pow(sunDot, 48.0) * 0.45;
                float sunDisc = smoothstep(0.9985, 0.9996, sunDot) * 1.4;
                sky += _SunColor.rgb * (mieWide + mieTight + sunDisc) * smoothstep(-0.08, 0.12, y);

                // 3. Soft Layered Clouds drifting VERY slowly across the curved sky vault
                if (y > 0.015)
                {
                    // Perspective projection onto high-altitude curved cloud ceiling
                    float2 cloudUV = (dir.xz / (y + 0.18)) * _CloudScale;
                    float2 drift = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.37);

                    // Primary soft cumulus layer
                    float n1 = fbmClouds(cloudUV + drift);
                    // Secondary finer wispy detail drifting slightly slower
                    float n2 = fbmClouds(cloudUV * 2.15 - drift * 0.45 + float2(4.2, 9.1));
                    float density = n1 * 0.72 + n2 * 0.28;

                    float threshold = 1.0 - _CloudCoverage;
                    float cloudAlpha = smoothstep(threshold, threshold + 0.24, density);

                    // Self-shadowing: sample slightly toward sun direction for sunlit tops & shaded undersides
                    float2 sunOffset = sunDir.xz * 0.085;
                    float sunSample = fbmClouds(cloudUV + drift + sunOffset);
                    float litFactor = saturate(0.55 + (density - sunSample) * 2.6 + pow(sunDot, 4.0) * 0.35);

                    half3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLightColor.rgb, litFactor);
                    // Warm golden silver-lining when clouds pass near the sun
                    cloudCol += _SunColor.rgb * pow(sunDot, 12.0) * 0.32 * (1.0 - cloudAlpha * 0.5);

                    // Seamless fade into horizon atmospheric mist so clouds dissolve naturally at the treeline
                    float horizonFade = smoothstep(0.015, 0.24, y);
                    // Slight high-altitude cirrus wisps even when cumulus are light
                    float cirrus = smoothstep(0.58, 0.84, fbmClouds(cloudUV * 0.65 + drift * 0.55 + float2(19.1, 3.4))) * 0.20;

                    float finalCloudAlpha = saturate(max(cloudAlpha * 0.88, cirrus) * horizonFade);
                    // Blend cloud into horizon color slightly at far distance for aerial perspective
                    cloudCol = lerp(_HorizonColor.rgb, cloudCol, lerp(0.55, 1.0, horizonFade));
                    sky = lerp(sky, cloudCol, finalCloudAlpha);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
