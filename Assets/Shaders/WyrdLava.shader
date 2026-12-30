Shader "Wyrd/Molten Heart"
{
    Properties
    {
        _CrustColor ("Cooled crust", Color) = (0.05, 0.014, 0.012, 1)
        _EmberColor ("Ember orange", Color) = (0.82, 0.105, 0.018, 1)
        _HotColor ("White-hot gold", Color) = (1.0, 0.34, 0.055, 1)
        _FlowSpeed ("Flow speed", Float) = 0.55
        _Intensity ("Emission power", Range(0, 6)) = 2.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+11" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0
        #include "UnityCG.cginc"
        fixed4 _CrustColor, _EmberColor, _HotColor;
        half _FlowSpeed, _Intensity;
        struct Input { float3 wpos; };
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
        }
        half fbm2(float2 p, float t)
        {
            float a = sin(p.x * 1.13 + t * 0.9 + sin(p.y * 0.87 - t * 0.5) * 1.8);
            float b = sin(p.y * 1.47 - t * 0.7 + sin(p.x * 0.93 + t * 0.4) * 1.5);
            float c = sin((p.x + p.y) * 0.64 + t * 0.5);
            return saturate((a * 0.42 + b * 0.38 + c * 0.20) * 0.65 + 0.5);
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float t = _Time.y * _FlowSpeed;
            float2 p = IN.wpos.xz * 0.085;
            half n = fbm2(p, t);
            half n2 = fbm2(p * 2.4 + float2(3.1, 8.7), t * 1.45 + 2.0);
            half heat = saturate(n * 0.72 + n2 * 0.40);
            half cracks = pow(saturate(1.0 - abs(n2 * 2.0 - 1.0)), 4.0);
            fixed3 col = lerp(_CrustColor.rgb, _EmberColor.rgb, smoothstep(0.26, 0.70, heat));
            col = lerp(col, _HotColor.rgb, saturate(cracks * 0.55 + smoothstep(0.72, 0.94, heat)));
            half pulse = 0.86 + 0.14 * sin(_Time.y * 1.25 + p.x * 3.1);
            o.Albedo = col * 0.24;
            o.Emission = col * _Intensity * pulse;
            o.Smoothness = 0.24;
            o.Metallic = 0.0;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
