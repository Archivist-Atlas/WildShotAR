Shader "ARFPS/RealisticFieldsGround"
{
    Properties
    {
        _GrassMap ("Sunlit Meadow Albedo", 2D) = "white" {}
        _GrassNormal ("Sunlit Meadow Normal", 2D) = "bump" {}
        _WheatGroundMap ("Golden Wheatfield Ground", 2D) = "white" {}
        _WheatGroundNormal ("Golden Wheatfield Normal", 2D) = "bump" {}
        _DirtRoadMap ("Dirt Lane Albedo", 2D) = "white" {}
        _DirtRoadNormal ("Dirt Lane Normal", 2D) = "bump" {}
        _WheatTint ("Golden Wheat Ground Tint", Color) = (1.18, 0.96, 0.54, 1)
        _TileScale ("UV Tile Scale", Float) = 30.0
        _DetailScale ("Macro Variation Scale", Float) = 3.2
        _SunDir ("Sun Direction", Vector) = (0.45, 0.54, 0.71, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.96, 0.85, 1)
        _AmbientSky ("Ambient Sky Color", Color) = (0.46, 0.62, 0.80, 1)
        _AmbientGround ("Ambient Ground Color", Color) = (0.24, 0.23, 0.14, 1)
        _FogColor ("Atmospheric Mist Color", Color) = (0.72, 0.82, 0.90, 1)
        _FogDensity ("Atmospheric Mist Density", Float) = 0.0068
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "FieldsGroundForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            TEXTURE2D(_GrassMap);
            SAMPLER(sampler_GrassMap);
            TEXTURE2D(_GrassNormal);
            SAMPLER(sampler_GrassNormal);
            TEXTURE2D(_WheatGroundMap);
            SAMPLER(sampler_WheatGroundMap);
            TEXTURE2D(_WheatGroundNormal);
            SAMPLER(sampler_WheatGroundNormal);
            TEXTURE2D(_DirtRoadMap);
            SAMPLER(sampler_DirtRoadMap);
            TEXTURE2D(_DirtRoadNormal);
            SAMPLER(sampler_DirtRoadNormal);

            CBUFFER_START(UnityPerMaterial)
                half4 _WheatTint;
                float _TileScale;
                float _DetailScale;
                float4 _SunDir;
                half4 _SunColor;
                half4 _AmbientSky;
                half4 _AmbientGround;
                half4 _FogColor;
                float _FogDensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 tiledUV = IN.uv * _TileScale;
                float2 macroUV = IN.uv * _DetailScale;

                half3 grassCol = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, tiledUV).rgb * half3(1.06h, 1.10h, 0.88h);
                half3 wheatCol = SAMPLE_TEXTURE2D(_WheatGroundMap, sampler_WheatGroundMap, tiledUV * 0.92).rgb * _WheatTint.rgb;
                half3 dirtCol = SAMPLE_TEXTURE2D(_DirtRoadMap, sampler_DirtRoadMap, tiledUV * 1.15).rgb * half3(1.12h, 1.02h, 0.88h);

                half3 macroSample = SAMPLE_TEXTURE2D(_WheatGroundMap, sampler_WheatGroundMap, macroUV).rgb;
                half macroMod = lerp(0.88h, 1.12h, dot(macroSample, half3(0.3, 0.59, 0.11)));

                // Vertex color: R = golden wheat field, G = rustic dirt country lane, B = shadow/AO
                half wWheat = saturate(IN.color.r);
                half wDirt = saturate(IN.color.g);

                half3 albedo = lerp(grassCol, wheatCol, wWheat);
                albedo = lerp(albedo, dirtCol, wDirt) * macroMod;
                albedo *= lerp(0.68h, 1.04h, IN.color.b);

                half3 nGrass = UnpackNormal(SAMPLE_TEXTURE2D(_GrassNormal, sampler_GrassNormal, tiledUV));
                half3 nWheat = UnpackNormal(SAMPLE_TEXTURE2D(_WheatGroundNormal, sampler_WheatGroundNormal, tiledUV * 0.92));
                half3 nDirt = UnpackNormal(SAMPLE_TEXTURE2D(_DirtRoadNormal, sampler_DirtRoadNormal, tiledUV * 1.15));

                half3 nMix = lerp(nGrass, nWheat, wWheat);
                nMix = normalize(lerp(nMix, nDirt, wDirt));

                float3 N = normalize(IN.normalWS + float3(nMix.x * 0.40, 0.0, nMix.y * 0.40));
                float3 L = normalize(_SunDir.xyz);

                half ndotl = saturate(dot(N, L));
                half3 diffuse = _SunColor.rgb * ndotl * 1.18h;
                half3 ambient = lerp(_AmbientGround.rgb, _AmbientSky.rgb, N.y * 0.5h + 0.5h) * 0.78h;

                half3 lit = albedo * (diffuse + ambient);

                float dist = length(_WorldSpaceCameraPos - IN.positionWS);
                float fogFactor = 1.0 - exp(-pow(dist * _FogDensity, 2.0));
                half3 finalCol = lerp(lit, _FogColor.rgb, saturate(fogFactor * 0.92));

                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
