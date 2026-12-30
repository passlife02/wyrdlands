Shader "Wyrd/Glimmer"
{
    Properties
    {
        _Color ("Star fire", Color) = (2.0, 1.55, 0.72, 1)
        _Fade ("Fade", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+30" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            half _Fade;
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                return fixed4(i.color.rgb * i.color.a * _Color.rgb * _Fade, 1);
            }
            ENDCG
        }
    }
}
