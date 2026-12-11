// KLEOS world shader (looks only). Soft two-band light, shadows tinted cool instead of black, ambient from the sky
// (RenderSettings, set by SkyVisuals), a faint sky rim light, a sun-bleached top face, and a painterly colour drift in
// world space so a big wall is never one flat colour. Property names match URP Lit (_BaseColor, _BaseMap,
// _EmissionColor, _Smoothness, _Metallic, _Cutoff), so materials switch over keeping their look settings.
Shader "KLEOS/Stylized Lit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness (highlight)", Range(0.0, 1.0)) = 0.2
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
        [NoScaleOffset] _EmissionMap("Emission Map", 2D) = "white" {}
        _Paint("Painterly drift", Range(0.0, 1.0)) = 0.5
        _Rim("Rim light", Range(0.0, 1.0)) = 0.5
        _TopLight("Sun-bleached tops", Range(0.0, 1.0)) = 0.5
        _Wind("Wind sway (leaves)", Range(0.0, 2.0)) = 0.0
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0.0
        [Toggle(_VERTEX_ALBEDO)] _VertexAlbedo("Colour from vertex colour (low-poly leaves)", Float) = 0.0
        [Toggle(_WORLD_MAP)] _UseWorldMap("Painted surface in world space", Float) = 0.0
        [NoScaleOffset] _WorldMap("Painted surface (grey 0.5 = no change)", 2D) = "grey" {}
        _WorldTile("Surface tile (m)", Float) = 2.0
        _WorldStrength("Surface strength", Range(0.0, 1.0)) = 1.0
        [HideInInspector] _Surface("__surface", Float) = 0.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "SimpleLit" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _VERTEX_ALBEDO
            #pragma shader_feature_local _WORLD_MAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "KleosStylizedInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 fogAndVertexLight : TEXCOORD3;
                half3 sh : TEXCOORD4;
                half4 color : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Cheap world-space value noise for the painterly drift.
            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(lerp(Hash13(i), Hash13(i + float3(1,0,0)), f.x), lerp(Hash13(i + float3(0,1,0)), Hash13(i + float3(1,1,0)), f.x), f.y);
                float b = lerp(lerp(Hash13(i + float3(0,0,1)), Hash13(i + float3(1,0,1)), f.x), lerp(Hash13(i + float3(0,1,1)), Hash13(i + float3(1,1,1)), f.x), f.y);
                return lerp(a, b, f.z);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Wind > 0.001)
                {
                    positionWS += KleosWindOffset(positionWS, input.color.a, _Wind);
                }

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                output.sh = SampleSH(output.normalWS);
                half3 vertexLight = 0;
                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    vertexLight = VertexLighting(positionWS, output.normalWS);
                #endif
                output.fogAndVertexLight = half4(ComputeFogFactor(output.positionCS.z), vertexLight);
                return output;
            }

            // Soft two-band diffuse: a smooth step around the terminator, never a hard cel line.
            half Band(half ndl)
            {
                return smoothstep(-0.05h, 0.35h, ndl) * 0.82h + saturate(ndl) * 0.18h;
            }

            half3 Shade(Light light, half3 normalWS, half3 viewWS, half3 albedo, half smoothness)
            {
                half ndl = dot(normalWS, light.direction);
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half lit = Band(ndl) * atten;
                half3 diffuse = albedo * light.color * lit;
                // A soft blob highlight for polished things (marble, metal, wet stone).
                half3 h = SafeNormalize(light.direction + viewWS);
                half spec = pow(saturate(dot(normalWS, h)), exp2(10.0h * smoothness + 1.0h));
                spec = smoothstep(0.45h, 0.75h, spec) * smoothness * smoothness;
                return diffuse + light.color * spec * atten * 0.6h;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half alpha = texel.a * _BaseColor.a;
                #ifdef _ALPHATEST_ON
                    clip(alpha - _Cutoff);
                #endif

                half3 normalWS = normalize(input.normalWS);
                half3 viewWS = SafeNormalize(GetWorldSpaceViewDir(input.positionWS));
                half3 albedo = texel.rgb * _BaseColor.rgb;
                #ifdef _VERTEX_ALBEDO
                    albedo *= input.color.rgb;
                #endif
                #ifdef _WORLD_MAP
                    albedo *= lerp(1.0h, KleosWorldPattern(input.positionWS, normalWS) * 2.0h, _WorldStrength);
                #endif

                // Painterly drift: big soft patches of lighter/darker and warmer/cooler colour.
                float scale = max(_KleosPaintScale, 0.5);
                float n1 = ValueNoise(input.positionWS / scale);
                float n2 = ValueNoise(input.positionWS / (scale * 0.28) + 17.0);
                half drift = (half)((n1 * 0.7 + n2 * 0.3) - 0.5) * _Paint;
                albedo *= 1.0h + drift * 0.35h;
                albedo = lerp(albedo, albedo * half3(1.06h, 1.0h, 0.9h), saturate(drift * 2.0h));
                albedo = lerp(albedo, albedo * half3(0.93h, 0.98h, 1.06h), saturate(-drift * 2.0h));
                // Sun-bleached tops: walkable faces read a touch lighter.
                albedo *= 1.0h + saturate(normalWS.y) * 0.09h * _TopLight;

                half4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewWS;
                inputData.shadowCoord = shadowCoord;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 shadowMask = half4(1, 1, 1, 1);
                AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData.normalizedScreenSpaceUV, 1.0h);

                Light mainLight = GetMainLight(shadowCoord, input.positionWS, shadowMask);
                half smoothness = _Smoothness;
                half3 color = Shade(mainLight, normalWS, viewWS, albedo, smoothness);

                // Ambient from the sky; in shadow it leans to the tint so shade keeps its colour.
                half sunShadow = 1.0h - Band(dot(normalWS, mainLight.direction)) * mainLight.shadowAttenuation;
                half3 ambient = input.sh * aoFactor.indirectAmbientOcclusion;
                ambient = lerp(ambient, ambient * _KleosShadowTint.rgb, sunShadow * _KleosShadowTint.a);
                color += albedo * ambient;

                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();
                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                        color += Shade(light, normalWS, viewWS, albedo, smoothness);
                    }
                    #endif
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                        color += Shade(light, normalWS, viewWS, albedo, smoothness);
                    LIGHT_LOOP_END
                #endif
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                    color += input.fogAndVertexLight.yzw * albedo;
                #endif

                // Rim from the sky: lifts silhouettes off dark backgrounds, strongest on the shaded side.
                half rim = pow(1.0h - saturate(dot(normalWS, viewWS)), 4.0h);
                color += _KleosRimColor.rgb * rim * _Rim * _KleosRimColor.a * (0.35h + 0.65h * sunShadow);

                color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, input.uv).rgb * _EmissionColor.rgb;
                color = MixFog(color, input.fogAndVertexLight.x);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "KleosStylizedInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "KleosStylizedInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "KleosStylizedInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/SimpleLitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Simple Lit"
}
