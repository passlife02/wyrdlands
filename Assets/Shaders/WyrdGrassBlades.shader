Shader "Wyrd/Grass Blades"
{
    Properties
    {
        _RootColor ("Root colour", Color) = (0.08, 0.20, 0.07, 1)
        _TipColor ("Tip colour", Color) = (0.48, 0.76, 0.28, 1)
        _SunTint ("Sun tint", Color) = (0.95, 0.88, 0.55, 1)
        _Wind ("Wind strength", Float) = 0.085
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+2" "IgnoreProjector"="True" }
        Cull Off
        LOD 100
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _RootColor, _TipColor, _SunTint;
            float _Wind;
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                float t = v.uv.y;
                float phase = _Time.y * 1.45 + world.x * .13 + world.z * .17;
                float breath = sin(phase) * .65 + sin(phase * .47 + world.x * .031 + 1.7) * .35;
                float sway = breath * t * t * _Wind * (0.5 + 0.5 * saturate(v.color.r));
                world.x += sway + sin(phase * .63 + 2.0) * t * t * _Wind * .28;
                world.z += sway * .56;
                o.pos = mul(UNITY_MATRIX_VP, world);
                o.uv = v.uv;
                o.color = v.color;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float t = saturate(i.uv.y);
                fixed3 col = lerp(_RootColor.rgb, _TipColor.rgb, smoothstep(.05, .96, t));
                // Warm edge light on the blade tip; per-blade vertex brightness prevents a flat lawn.
                half bladeVar = 0.76 + 0.42 * i.color.r;
                col *= bladeVar;
                col = lerp(col, _SunTint.rgb, saturate((t - .62) * .52) * .25);
                fixed4 outCol = fixed4(col, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }
    }
    FallBack Off
}
