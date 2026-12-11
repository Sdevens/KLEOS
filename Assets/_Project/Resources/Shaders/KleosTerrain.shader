// KLEOS painted terrain (looks only). Uses the island's four paint layers (Grass, Rock, Sand, Road in the control
// map) but draws its own painted textures: meadow grass that dries toward golden in the fields and on sunny slopes,
// earth paths, sand, and limestone rock that takes over steep slopes by itself, mapped from three sides so 100 m cliffs
// never stretch, with horizontal strata. Lighting matches KLEOS/Stylized Lit (soft bands, tinted shadows, fog).
// The vertex stage, shadows and depth are URP's own terrain passes, so terrain instancing keeps working.
Shader "KLEOS/Terrain"
{
    Properties
    {
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes Map (RGB)", 2D) = "white" {}

        _KGrass("Painted grass", 2D) = "white" {}
        _KDirt("Painted earth", 2D) = "white" {}
        _KRock("Painted rock", 2D) = "white" {}
        _KSand("Painted sand", 2D) = "white" {}
        _KLush("Lush grass colour", Color) = (0.553, 0.690, 0.353, 1)
        _KDry("Dry grass colour", Color) = (0.761, 0.714, 0.416, 1)
        _KTileGrass("Grass tile (m)", Float) = 7
        _KTileRock("Rock tile (m)", Float) = 19
        _KCliffSlope("Slope where rock starts", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags { "Queue" = "Geometry-100" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "TerrainCompatible" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SplatmapVert
            #pragma fragment KleosTerrainFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap

            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"

            TEXTURE2D(_KGrass); SAMPLER(sampler_KGrass);
            TEXTURE2D(_KDirt);
            TEXTURE2D(_KRock);
            TEXTURE2D(_KSand);
            half4 _KLush, _KDry;
            float _KTileGrass, _KTileRock, _KCliffSlope;
            half4 _KleosShadowTint;
            half4 _KleosRimColor;

            float KHash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float KNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(KHash(i), KHash(i + float2(1, 0)), f.x), lerp(KHash(i + float2(0, 1)), KHash(i + float2(1, 1)), f.x), f.y);
            }

            half3 Sample(TEXTURE2D_PARAM(tex, samp), float2 uv)
            {
                return SAMPLE_TEXTURE2D(tex, samp, uv).rgb;
            }

            // Rock seen from three sides, weighted by the normal (no stretching on cliffs).
            half3 Triplanar(TEXTURE2D_PARAM(tex, samp), float3 p, half3 n, float tile)
            {
                half3 w = pow(abs(n), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                return Sample(tex, samp, p.zy / tile) * w.x + Sample(tex, samp, p.xz / tile) * w.y + Sample(tex, samp, p.xy / tile) * w.z;
            }

            // Each town's land has its own colour (ART_DIRECTION.md): angles are degrees from north, clockwise.
            half RegionWeight(float angle, float centre, float width)
            {
                float d = abs(fmod(angle - centre + 540.0, 360.0) - 180.0);
                return saturate(1.0 - d / width);
            }

            half Band(half ndl)
            {
                return smoothstep(-0.05h, 0.35h, ndl) * 0.82h + saturate(ndl) * 0.18h;
            }

            half4 KleosTerrainFrag(Varyings IN) : SV_Target
            {
                #ifdef _ALPHATEST_ON
                    ClipHoles(IN.uvMainAndLM.xy);
                #endif
                float3 p = IN.positionWS;
                half3 n = normalize(IN.normal.xyz);
                half4 control = SAMPLE_TEXTURE2D(_Control, sampler_Control, IN.uvMainAndLM.xy);
                control /= max(dot(control, 1.0h), 1e-3h);

                // Big soft patches across the land.
                float macro = KNoise(p.xz / 70.0) * 0.6 + KNoise(p.xz / 23.0) * 0.4;
                float angle = degrees(atan2(p.x, p.z));
                angle = angle < 0 ? angle + 360.0 : angle;
                float radius = length(p.xz);
                half fields = RegionWeight(angle, 138.0, 45.0);   // Sitaria: golden
                half forge = RegionWeight(angle, 45.0, 40.0);     // Kaminos: dry and ashy
                half sanctuary = RegionWeight(angle, 211.0, 40.0);// Phoibeion: green and silvery
                half market = RegionWeight(angle, 315.0, 45.0);   // Triodos: dusty
                half south = saturate(-n.z * 1.5);                // sunny south slopes dry out
                half dryness = saturate(macro * 0.55 - 0.15 + fields * 0.55 + forge * 0.45 + market * 0.2 - sanctuary * 0.25 + south * 0.25 + saturate((p.y - 15.0) / 40.0) * 0.2);
                if (radius < 405.0) dryness = saturate(dryness + 0.25); // dusty city

                half3 grassTex = Sample(_KGrass, sampler_KGrass, p.xz / _KTileGrass);
                half3 grass = grassTex * lerp(_KLush.rgb, _KDry.rgb, dryness) * 1.65;
                grass = lerp(grass, grass * half3(0.82, 0.8, 0.78), forge * 0.35);
                half3 dirt = Sample(_KDirt, sampler_KGrass, p.xz / 6.0);
                half3 sand = Sample(_KSand, sampler_KGrass, p.xz / 9.0);
                half3 rock = Triplanar(_KRock, sampler_KGrass, p, n, _KTileRock);
                // Limestone strata on cliffs.
                float strata = sin(p.y * 0.9 + KNoise(p.xz / 9.0) * 4.0);
                rock *= 1.0 + strata * 0.07 * saturate(1.0 - n.y * 1.5);
                rock = lerp(rock, rock * half3(0.85, 0.82, 0.78), saturate(-p.y / 60.0)); // darker toward the sea

                // Steep ground turns to rock whatever the paint says; dirt shows where grass meets rock.
                half steep = smoothstep(_KCliffSlope, _KCliffSlope + 0.15, 1.0 - n.y);
                half rockW = saturate(control.g + steep);
                half grassW = control.r * (1.0 - steep);
                half sandW = control.b * (1.0 - steep * 0.7);
                half roadW = control.a * (1.0 - steep);
                half edge = saturate(rockW * grassW * 4.0);
                // Crisper, painted transitions: the brighter texture wins where weights are close.
                grassW *= 1.0 + (grassTex.g - 0.5) * 0.6;
                half total = max(grassW + rockW + sandW + roadW + edge, 1e-3);
                half3 albedo = (grass * grassW + rock * rockW + sand * sandW + dirt * roadW + dirt * edge) / total;
                albedo *= 1.0 + (KNoise(p.xz / 4.0) - 0.5) * 0.08;

                // Light, as KLEOS/Stylized Lit.
                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light sun = GetMainLight(shadowCoord, p, half4(1, 1, 1, 1));
                half lit = Band(dot(n, sun.direction)) * sun.shadowAttenuation;
                half3 color = albedo * sun.color * lit;
                half3 ambient = SampleSH(n);
                float2 screenUv = GetNormalizedScreenSpaceUV(IN.clipPos);
                AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(screenUv, 1.0h);
                ambient *= ao.indirectAmbientOcclusion;
                ambient = lerp(ambient, ambient * _KleosShadowTint.rgb, (1.0h - lit) * _KleosShadowTint.a);
                color += albedo * ambient;

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = p;
                    inputData.normalizedScreenSpaceUV = screenUv;
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        Light light = GetAdditionalLight(lightIndex, p, half4(1, 1, 1, 1));
                        color += albedo * light.color * Band(dot(n, light.direction)) * light.distanceAttenuation * light.shadowAttenuation;
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, p, half4(1, 1, 1, 1));
                        color += albedo * light.color * Band(dot(n, light.direction)) * light.distanceAttenuation * light.shadowAttenuation;
                    LIGHT_LOOP_END
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    half fog = IN.fogFactorAndVertexLight.x;
                    color += IN.fogFactorAndVertexLight.yzw * albedo;
                #else
                    half fog = IN.fogFactor;
                #endif
                color = MixFog(color, fog);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalOnlyVertex
            #pragma fragment DepthNormalOnlyFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    Dependency "AddPassShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)"
    Dependency "BaseMapShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader" = "Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
