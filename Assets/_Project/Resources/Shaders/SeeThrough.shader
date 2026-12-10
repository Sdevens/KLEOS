// A flat see-through color drawn on top of everything (no depth test). Used for Artemis's mark: the marked
// target's outline shows through walls, to the caster only. Used by SurvivalGame.Magic.MagicVisuals.
Shader "KLEOS/See Through"
{
    Properties
    {
        _Color ("Color", Color) = (0.8,0.9,1,0.5)
    }

    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Lighting Off Cull Back ZTest Always ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float rim : TEXCOORD0;
            };

            uniform fixed4 _Color;

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                float3 view = normalize(ObjSpaceViewDir(v.vertex));
                o.rim = 1.0 - saturate(dot(view, normalize(v.normal)));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = _Color;
                col.a *= 0.35 + 0.65 * i.rim;
                return col;
            }
            ENDCG
        }
    }
}
