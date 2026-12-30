Shader "Wyrd/Grass Real"
{
    Properties
    {
        _MainTex ("Blade Albedo (RGBA)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _RootShade ("Root Shade", Color) = (0.42,0.47,0.35,1)
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.32
        _Wind ("Wind Strength", Range(0,0.5)) = 0.09
        _Translucency ("Backlight", Range(0,0.5)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        LOD 200
        CGPROGRAM
        #pragma surface surf WyrdGrass alphatest:_Cutoff addshadow vertex:vert
        #pragma multi_compile_instancing
        #pragma target 3.0
        sampler2D _MainTex;
        fixed4 _Color;
        fixed4 _RootShade;
        half _Wind;
        half _Translucency;
        struct Input { float2 uv_MainTex; float4 screenPos; float eyeDepth; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            UNITY_SETUP_INSTANCE_ID(v);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float t = _Time.y;
            float gust = sin(t * 1.13 + wp.x * .23 + wp.z * .19) + .42 * sin(t * 2.31 + wp.x * .61 + wp.z * .44);
            float bend = saturate(v.texcoord.y) * saturate(v.texcoord.y);
            v.vertex.x += gust * _Wind * bend;
            v.vertex.z += cos(t * .87 + wp.x * .15) * _Wind * .45 * bend;
        }
        void surf(Input IN, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            float lift = saturate(IN.uv_MainTex.y);
            c.rgb *= lerp(_RootShade.rgb, fixed3(1.08,1.04,0.93), smoothstep(.03,.82,lift));
            o.Albedo = c.rgb;
            o.Alpha = c.a;
            o.Normal = half3(0,0,1);
        }
        half4 LightingWyrdGrass(SurfaceOutput s, half3 lightDir, half3 viewDir, half atten)
        {
            half ndl = saturate(dot(s.Normal, lightDir));
            half wrap = saturate(ndl * .82 + .18);
            fixed3 ambient = ShadeSH9(half4(0,1,0,1));
            half4 c;
            c.rgb = s.Albedo * (_LightColor0.rgb * wrap * atten + ambient * .62);
            c.rgb += s.Albedo * _LightColor0.rgb * (1 - saturate(abs(dot(s.Normal, viewDir)))) * _Translucency * atten;
            c.a = s.Alpha;
            return c;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/Diffuse"
}
