Shader "Wyrd/Tree Painted"
{
    Properties
    {
        _MainTex ("Leaf and bark atlas", 2D) = "white" {}
        _Tint ("Painted leaf colour", Color) = (1,1,1,1)
        _Emission ("Leaf translucency", Color) = (0,0,0,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.28
        _PaintAll ("Paint entire leaf texture", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff addshadow fullforwardshadows
        #pragma multi_compile_instancing
        #pragma target 3.5
        #include "UnityCG.cginc"
        sampler2D _MainTex;
        fixed4 _Tint;
        fixed4 _Emission;
        half _PaintAll;
        struct Input { float2 uv_MainTex; };
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            half lum = dot(t.rgb, half3(0.30, 0.59, 0.11));
            half leaf = smoothstep(0.005, 0.095, t.g - t.r);
            leaf = saturate(leaf + _PaintAll);
            half light = saturate((lum - lerp(0.035, 0.008, _PaintAll)) * lerp(2.25, 6.2, _PaintAll));
            fixed3 pigment = _Tint.rgb * lerp(lerp(0.34, 0.48, _PaintAll), 1.12, light);
            pigment += fixed3(0.035, 0.025, 0.018) * light;
            o.Albedo = lerp(t.rgb, pigment, leaf);
            o.Emission = _Emission.rgb * leaf * (0.25 + 0.75 * light);
            o.Metallic = 0.0;
            o.Smoothness = lerp(0.12, 0.24, leaf);
            o.Occlusion = 1.0;
            o.Alpha = t.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
