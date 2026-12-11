// KLEOS painted sky (looks only). Every colour and direction is set each frame by SkyVisuals from the sky clock:
// a three-colour gradient, a warm glow on the horizon under the sun, the sun disc with a soft halo, the moon with a
// glow, stars and a faint milky band at night, and two layers of soft stylized clouds that drift with the wind and
// close into an overcast in a storm.
Shader "KLEOS/Sky"
{
    Properties
    {
        _SkyZenith("Zenith", Color) = (0.37, 0.62, 0.85, 1)
        _SkyHorizon("Horizon", Color) = (0.91, 0.93, 0.86, 1)
        _SkyGround("Below horizon", Color) = (0.55, 0.6, 0.62, 1)
        _HorizonGlow("Horizon glow under the sun", Color) = (1, 0.7, 0.4, 0)
        _SunDir("Sun direction", Vector) = (0, 1, 0, 0)
        _SunColor("Sun colour", Color) = (1, 0.95, 0.85, 1)
        _SunSize("Sun size", Float) = 0.035
        _MoonDir("Moon direction", Vector) = (0, -1, 0, 0)
        _MoonColor("Moon colour", Color) = (0.8, 0.88, 1, 0)
        _StarStrength("Stars", Range(0, 1)) = 0
        _CloudCover("Cloud cover", Range(0, 1)) = 0.45
        _CloudLit("Cloud lit colour", Color) = (1, 0.98, 0.95, 1)
        _CloudShade("Cloud shade colour", Color) = (0.65, 0.7, 0.82, 1)
        _CloudOffset("Cloud drift", Vector) = (0, 0, 0, 0)
        _Exposure("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _SkyZenith, _SkyHorizon, _SkyGround, _HorizonGlow, _SunColor, _MoonColor, _CloudLit, _CloudShade;
            float4 _SunDir, _MoonDir, _CloudOffset;
            float _SunSize, _StarStrength, _CloudCover, _Exposure;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += Noise(p) * a;
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            // Stars on a grid of directions; each cell may hold one star that twinkles a little.
            float Stars(float3 dir)
            {
                float3 d = dir * 220.0;
                float3 cell = floor(d);
                float3 f = frac(d) - 0.5;
                float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float star = h > 0.985 ? 1.0 : 0.0;
                float size = lerp(0.18, 0.32, frac(h * 91.7));
                float twinkle = 0.75 + 0.25 * sin(_Time.y * (1.5 + frac(h * 13.1) * 3.0) + h * 40.0);
                return star * smoothstep(size, 0.0, length(f)) * twinkle * lerp(0.5, 1.6, frac(h * 7.3));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.dir);
                float up = dir.y;
                float3 sunDir = normalize(_SunDir.xyz);
                float3 moonDir = normalize(_MoonDir.xyz);

                // Gradient: horizon band widens near the ground, zenith above.
                float t = saturate(pow(saturate(up), 0.45));
                half3 sky = lerp(_SkyHorizon.rgb, _SkyZenith.rgb, t);
                sky = lerp(sky, _SkyGround.rgb, saturate(-up * 4.0));

                // Warm horizon glow under the sun (sunrise and sunset paint this side of the sky).
                float sunSide = saturate(dot(normalize(float3(dir.x, 0, dir.z)), normalize(float3(sunDir.x, 0.0001, sunDir.z))) * 0.5 + 0.5);
                float glowBand = exp(-abs(up - 0.02) * 6.0);
                sky += _HorizonGlow.rgb * _HorizonGlow.a * pow(sunSide, 3.0) * glowBand;

                // Night: stars and a faint milky band across the sky.
                if (_StarStrength > 0.001 && up > -0.05)
                {
                    float fade = saturate(up * 6.0);
                    float band = exp(-pow(dot(dir, normalize(float3(0.55, 0.35, -0.75))) * 3.2, 2.0));
                    float milky = band * (Fbm(dir.xz * 6.0 / (abs(up) + 0.4) + 3.0) * 0.8 + 0.2);
                    sky += half3(0.55, 0.6, 0.85) * milky * 0.18 * _StarStrength * fade;
                    sky += half3(1.0, 0.97, 0.9) * Stars(dir) * _StarStrength * fade;
                }

                // Sun: a crisp disc in a soft halo.
                float sunDot = dot(dir, sunDir);
                float sunAngle = acos(clamp(sunDot, -1.0, 1.0));
                float disc = smoothstep(_SunSize, _SunSize * 0.82, sunAngle);
                float halo = pow(saturate(sunDot), 64.0) * 0.6 + pow(saturate(sunDot), 8.0) * 0.18;
                float sunVisible = saturate(sunDir.y * 12.0 + 0.6);
                sky += _SunColor.rgb * (disc * 6.0 + halo) * sunVisible;

                // Moon: a pale disc with a cool glow.
                float moonDot = dot(dir, moonDir);
                float moonAngle = acos(clamp(moonDot, -1.0, 1.0));
                float moonDisc = smoothstep(0.03, 0.026, moonAngle);
                float moonGlow = pow(saturate(moonDot), 90.0) * 0.5 + pow(saturate(moonDot), 12.0) * 0.08;
                // A soft crater pattern so it reads as the moon, not a second sun.
                float2 moonUv = float2(dot(dir - moonDir, normalize(cross(moonDir, float3(0, 1, 0.001)))), dir.y - moonDir.y) * 40.0;
                float craters = 0.82 + 0.18 * Noise(moonUv * 2.0 + 5.0);
                sky += _MoonColor.rgb * _MoonColor.a * (moonDisc * craters * 2.2 + moonGlow);

                // Clouds: two layers on a dome, soft-edged blobs lit from the sun's side.
                if (up > -0.02)
                {
                    float2 uv = dir.xz / (up + 0.12);
                    float cover = _CloudCover;
                    float n1 = Fbm(uv * 0.55 + _CloudOffset.xy);
                    float n2 = Fbm(uv * 1.3 + _CloudOffset.zw + 7.0);
                    float shape = n1 * 0.7 + n2 * 0.3;
                    float threshold = lerp(0.72, 0.18, cover);
                    float cloud = smoothstep(threshold, threshold + 0.16, shape);
                    float thick = smoothstep(threshold, threshold + 0.45, shape);
                    float lightSide = saturate(dot(normalize(float3(dir.x, 0, dir.z)), normalize(float3(sunDir.x, 0.0001, sunDir.z))) * 0.5 + 0.5);
                    half3 cloudColor = lerp(_CloudLit.rgb, _CloudShade.rgb, saturate(thick * 0.85 - lightSide * 0.25));
                    // Silver lining toward the sun.
                    cloudColor += _SunColor.rgb * pow(saturate(sunDot), 12.0) * (1.0 - thick) * 0.6 * sunVisible;
                    float horizonFade = saturate(up * 5.0);
                    sky = lerp(sky, cloudColor, cloud * horizonFade * 0.95);
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
}
