Shader "Wyrd/Weather Mote"
{
    Properties
    {
        _MainTex ("Mote / cloud sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Emission ("Unlit boost", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off Lighting Off Fog { Mode Off }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color; float _Emission;
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            v2f vert(appdata_full v)
            {
                v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=TRANSFORM_TEX(v.texcoord,_MainTex); o.color=v.color; return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                fixed4 t=tex2D(_MainTex,i.uv)*_Color*i.color;
                t.rgb*=_Emission;
                return t;
            }
            ENDCG
        }
    }
    Fallback Off
}
