#ifndef KLEOS_STYLIZED_INPUT_INCLUDED
#define KLEOS_STYLIZED_INPUT_INCLUDED

// Material properties of KLEOS/Stylized Lit. One constant buffer for every pass (SRP Batcher compatible); the
// property names match URP Lit's, so a material switched from Lit keeps its colour, texture and glow.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    float4 _BaseMap_TexelSize;
    half4 _BaseColor;
    half4 _SpecColor;
    half4 _EmissionColor;
    half _Cutoff;
    half _Smoothness;
    half _Metallic;
    half _Paint;
    half _Rim;
    half _Wind;
    half _TopLight;
    half _Surface;
    float _WorldTile;
    half _WorldStrength;
CBUFFER_END

// Painted surface pattern (stone blocks, plaster, tiles, thatch) mapped in world space from three sides, so
// stretched boxes never smear it. Neutral grey around 0.5: it multiplies the colour by twice its value.
TEXTURE2D(_WorldMap);
SAMPLER(sampler_WorldMap);

half3 KleosWorldPattern(float3 positionWS, half3 normalWS)
{
    float3 p = positionWS / max(_WorldTile, 0.05);
    half3 w = pow(abs(normalWS), 6.0h);
    w /= max(w.x + w.y + w.z, 1e-4h);
    half3 x = SAMPLE_TEXTURE2D(_WorldMap, sampler_WorldMap, p.zy).rgb;
    half3 y = SAMPLE_TEXTURE2D(_WorldMap, sampler_WorldMap, p.xz).rgb;
    half3 z = SAMPLE_TEXTURE2D(_WorldMap, sampler_WorldMap, p.xy).rgb;
    return x * w.x + y * w.y + z * w.z;
}

// Set once a frame by AtmosphereDirector (looks only).
half4 _KleosShadowTint;     // rgb: colour multiplied into shadowed light, a: how much
half4 _KleosRimColor;       // rgb: rim light colour (sky), a: global strength
float4 _KleosWind;          // xy: direction, z: strength, w: time
half _KleosPaintScale;      // world size of the painterly colour drift

// Gentle sway for leaves, scaled by `height` (vertex alpha: 0 trunk, 1 leaf tips).
float3 KleosWindOffset(float3 positionWS, float height, half amount)
{
    float t = _KleosWind.w;
    float phase = dot(positionWS.xz, float2(0.11, 0.07));
    float sway = sin(t * 1.3 + phase) * 0.6 + sin(t * 2.7 + phase * 1.7) * 0.25 + sin(t * 5.1 + phase * 3.1) * 0.08;
    float2 dir = _KleosWind.xy;
    float strength = _KleosWind.z * amount * saturate(height);
    return float3(dir.x, 0, dir.y) * sway * strength + float3(0, -abs(sway) * strength * 0.15, 0);
}

#endif
