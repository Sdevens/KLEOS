// KLEOS grass and wildflowers (terrain detail meshes, looks only). Blades sway in the shared wind (vertex alpha:
// 0 at the root, 1 at the tip); their colour follows the same lush-to-dry map as the painted terrain so grass and
// ground agree; tips catch the light. With _VERTEX_ALBEDO the vertex colour is the colour (flower heads).
Shader "KLEOS/Grass"
{
    Properties
    {
        _KLush("Lush", Color) = (0.553, 0.690, 0.353, 1)
        _KDry("Dry", Color) = (0.761, 0.714, 0.416, 1)
        _RootDark("Root darkening", Range(0, 1)) = 0.45
        _Sway("Sway", Range(0, 3)) = 1.2
        [Toggle(_VERTEX_ALBEDO)] _VertexAlbedo("Colour from vertex colour", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+50" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _VERTEX_ALBEDO
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _KLush, _KDry;
                half _RootDark, _Sway;
            CBUFFER_END

            float4 _KleosWind;
            half4 _KleosShadowTint;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : TEXCOORD1;
                half3 tint : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half RegionWeight(float angle, float centre, float width)
            {
                float d = abs(fmod(angle - centre + 540.0, 360.0) - 180.0);
                return saturate(1.0 - d / width);
            }

            // Same dryness as KLEOS/Terrain (keep the two in step).
            half Dryness(float3 p)
            {
                float macro = Noise(p.xz / 70.0) * 0.6 + Noise(p.xz / 23.0) * 0.4;
                float angle = degrees(atan2(p.x, p.z));
                angle = angle < 0 ? angle + 360.0 : angle;
                half d = macro * 0.55 - 0.15 + RegionWeight(angle, 138.0, 45.0) * 0.55 + RegionWeight(angle, 45.0, 40.0) * 0.45
                       + RegionWeight(angle, 315.0, 45.0) * 0.2 - RegionWeight(angle, 211.0, 40.0) * 0.25 + saturate((p.y - 15.0) / 40.0) * 0.2;
                return saturate(d);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float t = _KleosWind.w;
                float phase = dot(p.xz, float2(0.21, 0.17));
                float gust = Noise(p.xz * 0.04 - _KleosWind.xy * t * 0.6);
                float sway = (sin(t * 2.1 + phase) * 0.35 + sin(t * 3.7 + phase * 1.9) * 0.15 + gust * 0.9) * _KleosWind.z * _Sway;
                float h = input.color.a;
                // Blades right in front of the camera shrink away so they never fill the screen.
                float near = saturate((distance(root, _WorldSpaceCameraPos) - 1.2) / 2.8);
                p = lerp(root + (p - root) * float3(1, 0, 1), p, near);
                p.xz += _KleosWind.xy * sway * h * h * 0.6;
                p.y -= abs(sway) * h * h * 0.08;
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.color = input.color;
                half variety = Hash(root.xz) * 0.25 - 0.12;
                o.tint = lerp(_KLush.rgb, _KDry.rgb, saturate(Dryness(root) + variety)) * (1.0 + variety * 0.5);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half h = i.color.a;
                #ifdef _VERTEX_ALBEDO
                    half3 albedo = i.color.rgb;
                #else
                    half3 albedo = i.tint * lerp(1.0 - _RootDark, 1.0, h) * 0.92;
                #endif
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 up = half3(0, 1, 0);
                half lit = (0.55 + 0.45 * saturate(dot(up, sun.direction))) * sun.shadowAttenuation;
                half3 ambient = SampleSH(up);
                ambient = lerp(ambient, ambient * _KleosShadowTint.rgb, (1.0 - sun.shadowAttenuation) * _KleosShadowTint.a);
                half3 color = albedo * (ambient + sun.color * lit);
                // Light through the tips when the sun is low behind them.
                half3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                half through = pow(saturate(dot(-view, sun.direction)), 3.0) * h * sun.shadowAttenuation;
                color += albedo * sun.color * through * 0.6;
                color = MixFog(color, i.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _KleosWind;
            CBUFFER_START(UnityPerMaterial)
                half4 _KLush, _KDry;
                half _RootDark, _Sway;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float near = saturate((distance(root, _WorldSpaceCameraPos) - 1.2) / 2.8);
                p = lerp(root + (p - root) * float3(1, 0, 1), p, near);
                float sway = sin(_KleosWind.w * 2.1 + dot(p.xz, float2(0.21, 0.17))) * 0.35 * _KleosWind.z * _Sway;
                p.xz += _KleosWind.xy * sway * input.color.a * input.color.a * 0.6;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
