Shader "ARFPS/RealisticForestGround"
{
    Properties
    {
        _GrassMap ("Clearing Grass Albedo", 2D) = "white" {}
        _GrassNormal ("Clearing Grass Normal", 2D) = "bump" {}
        _ForestMap ("Forest Floor Albedo", 2D) = "white" {}
        _ForestNormal ("Forest Floor Normal", 2D) = "bump" {}
        _TileScale ("UV Tile Scale", Float) = 26.0
        _DetailScale ("Macro Variation Scale", Float) = 3.5
        _SunDir ("Sun Direction", Vector) = (0.45, 0.54, 0.71, 0)
        _SunColor ("Sun Color", Color) = (1.0, 0.96, 0.86, 1)
        _AmbientSky ("Ambient Sky Color", Color) = (0.42, 0.55, 0.68, 1)
        _AmbientGround ("Ambient Ground Color", Color) = (0.16, 0.19, 0.13, 1)
        _FogColor ("Atmospheric Mist Color", Color) = (0.68, 0.79, 0.88, 1)
        _FogDensity ("Atmospheric Mist Density", Float) = 0.0082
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
            Name "ForestGroundForward"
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
            TEXTURE2D(_ForestMap);
            SAMPLER(sampler_ForestMap);
            TEXTURE2D(_ForestNormal);
            SAMPLER(sampler_ForestNormal);

            CBUFFER_START(UnityPerMaterial)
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

                // Sample both Poly Haven CC0 1K ground textures
                half3 grassCol = SAMPLE_TEXTURE2D(_GrassMap, sampler_GrassMap, tiledUV).rgb;
                half3 forestCol = SAMPLE_TEXTURE2D(_ForestMap, sampler_ForestMap, tiledUV * 0.85).rgb;

                // Subtle macro tint breaks up texture repetition across wide terrain
                half3 macroSample = SAMPLE_TEXTURE2D(_ForestMap, sampler_ForestMap, macroUV).rgb;
                half macroMod = lerp(0.84h, 1.14h, dot(macroSample, half3(0.3, 0.59, 0.11)));

                // Blend clearing grass -> mossy needle woodland floor via vertex color R
                half blend = saturate(IN.color.r);
                half3 albedo = lerp(grassCol, forestCol, blend) * macroMod;
                // Slightly darken wooded ridges & shaded canopy areas (vertex color G = AO)
                albedo *= lerp(0.55h, 1.05h, IN.color.g);

                // Unpack tangent-space normals and perturb terrain normal for realistic soil micro-relief
                half3 nGrass = UnpackNormal(SAMPLE_TEXTURE2D(_GrassNormal, sampler_GrassNormal, tiledUV));
                half3 nForest = UnpackNormal(SAMPLE_TEXTURE2D(_ForestNormal, sampler_ForestNormal, tiledUV * 0.85));
                half3 nDetail = normalize(lerp(nGrass, nForest, blend));

                float3 N = normalize(IN.normalWS + float3(nDetail.x * 0.45, 0.0, nDetail.y * 0.45));
                float3 L = normalize(_SunDir.xyz);

                half ndotl = saturate(dot(N, L));
                half3 diffuse = _SunColor.rgb * ndotl * 1.12h;
                half3 ambient = lerp(_AmbientGround.rgb, _AmbientSky.rgb, N.y * 0.5h + 0.5h) * 0.72h;

                half3 lit = albedo * (diffuse + ambient);

                // Smooth exponential-squared atmospheric haze matching RealisticForestSky horizon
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
