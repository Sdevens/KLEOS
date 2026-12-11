// KLEOS stylized sea (looks only). Three rolling waves move the surface; colour goes from turquoise in the shallows to
// deep blue (read from the depth behind the water), white foam rings the beach and cliff feet and breaks on crests,
// the sky colour is reflected at grazing angles and the sun or moon glitters on the waves.
Shader "KLEOS/Ocean"
{
    Properties
    {
        _Shallow("Shallow", Color) = (0.30, 0.81, 0.75, 1)
        _Mid("Mid", Color) = (0.17, 0.55, 0.70, 1)
        _Deep("Deep", Color) = (0.09, 0.25, 0.44, 1)
        _Foam("Foam", Color) = (0.96, 0.98, 1, 1)
        _DepthScale("Depth to deep (m)", Float) = 14
        _FoamWidth("Shore foam width (m)", Float) = 2.2
        _WaveHeight("Wave height", Float) = 0.55
        _WaveLength("Wave length", Float) = 38
        _WaveSpeed("Wave speed", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On
        Cull Back

        Pass
        {
            Name "Ocean"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Mid, _Deep, _Foam;
                float _DepthScale, _FoamWidth, _WaveHeight, _WaveLength, _WaveSpeed;
            CBUFFER_END

            half4 _KleosHorizonColor;   // set by SkyVisuals
            half4 _KleosZenithColor;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float crest : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            // One Gerstner wave: moves the point and adds to the normal.
            void Wave(float2 dir, float length, float steep, float speed, float3 p, inout float3 offset, inout float3 tangent, inout float3 binormal)
            {
                float k = 6.2831853 / length;
                float c = sqrt(9.8 / k) * speed;
                float2 d = normalize(dir);
                float f = k * (dot(d, p.xz) - c * _Time.y * _WaveSpeed);
                float a = steep / k;
                offset += float3(d.x * a * cos(f), a * sin(f), d.y * a * cos(f));
                tangent += float3(-d.x * d.x * steep * sin(f), d.x * steep * cos(f), -d.x * d.y * steep * sin(f));
                binormal += float3(-d.x * d.y * steep * sin(f), d.y * steep * cos(f), -d.y * d.y * steep * sin(f));
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset = 0;
                float3 tangent = float3(1, 0, 0);
                float3 binormal = float3(0, 0, 1);
                float h = _WaveHeight;
                float L = _WaveLength;
                Wave(float2(1, 0.3), L, 0.10 * h, 1.0, p, offset, tangent, binormal);
                Wave(float2(-0.4, 1), L * 0.61, 0.08 * h, 1.1, p, offset, tangent, binormal);
                Wave(float2(0.7, -0.8), L * 0.33, 0.06 * h, 0.9, p, offset, tangent, binormal);
                p += offset;
                o.positionWS = p;
                o.normalWS = normalize(cross(binormal, tangent));
                o.positionCS = TransformWorldToHClip(p);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.crest = saturate(offset.y / max(h * 0.8, 0.01));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash12(float2 p)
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
                return lerp(lerp(Hash12(i), Hash12(i + float2(1, 0)), f.x), lerp(Hash12(i + float2(0, 1)), Hash12(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 screenUv = i.screenPos.xy / i.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUv), _ZBufferParams);
                float waterDepth = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depth = max(sceneDepth - waterDepth, 0.0);

                // Small ripples on top of the big waves.
                float2 rippleUv = i.positionWS.xz * 0.35;
                float r1 = Noise(rippleUv + _Time.y * 0.35);
                float r2 = Noise(rippleUv * 1.9 - _Time.y * 0.28 + 11.0);
                float3 normal = normalize(i.normalWS + float3(r1 - 0.5, 0, r2 - 0.5) * 0.25);

                float3 view = SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
                float depth01 = saturate(depth / _DepthScale);
                half3 water = lerp(_Shallow.rgb, _Mid.rgb, saturate(depth01 * 2.0));
                water = lerp(water, _Deep.rgb, saturate(depth01 * 1.6 - 0.6));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(normal, sun.direction) * 0.5 + 0.5);
                half3 ambient = SampleSH(normal);
                water *= ambient * 0.9 + sun.color * ndl * 0.55 * sun.shadowAttenuation;

                // Sky reflection at grazing angles.
                half fresnel = pow(1.0 - saturate(dot(normal, view)), 4.0);
                water = lerp(water, lerp(_KleosHorizonColor.rgb, _KleosZenithColor.rgb, 0.3), fresnel * 0.55);

                // Sun or moon glitter.
                float3 h = SafeNormalize(sun.direction + view);
                float glint = pow(saturate(dot(normal, h)), 380.0);
                glint = smoothstep(0.2, 0.6, glint) * (0.6 + 0.4 * Noise(i.positionWS.xz * 3.0 + _Time.y * 2.0));
                water += sun.color * glint * 2.5 * sun.shadowAttenuation;

                // Foam: a ring at the shore that breathes in and out, and broken crests.
                float shore = 1.0 - saturate(depth / _FoamWidth);
                float pulse = 0.55 + 0.45 * sin(_Time.y * 1.4 - depth * 2.2);
                float breakup = Noise(i.positionWS.xz * 0.9 + _Time.y * 0.4);
                float foamEdge = 0.35 + (1.0 - shore) * 0.6;
                float foam = smoothstep(foamEdge, foamEdge + 0.08, breakup * shore * 1.6 * pulse + shore * 0.45);
                foam = max(foam, smoothstep(0.82, 0.92, i.crest) * smoothstep(0.62, 0.72, breakup) * 0.6);
                water = lerp(water, _Foam.rgb * (ambient + sun.color * 0.6), saturate(foam) * 0.9);

                half alpha = saturate(0.55 + depth01 * 0.45 + foam);
                water = MixFog(water, i.fog);
                return half4(water, alpha);
            }
            ENDHLSL
        }
    }
}
