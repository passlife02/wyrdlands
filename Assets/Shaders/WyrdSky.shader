Shader "Wyrd/Painted Sky"
{
    Properties
    {
        _TopColor ("Zenith", Color) = (0.20, 0.50, 0.82, 1)
        _MidColor ("Sky", Color) = (0.55, 0.80, 0.96, 1)
        _BottomColor ("Horizon wash", Color) = (1.0, 0.88, 0.70, 1)
        _CloudColor ("Cloud light", Color) = (1, 0.97, 0.90, 1)
        _SunColor ("Sun disc", Color) = (1, 0.95, 0.80, 1)
        _SunDir ("Sun direction (xyz)", Vector) = (0.3, 0.7, 0.6, 0)
        _CloudAmount ("Cloud cover", Range(0, 1)) = 0.4
        _Exposure ("Exposure", Range(0, 2)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _TopColor, _MidColor, _BottomColor, _CloudColor, _SunColor, _SunDir;
            float _CloudAmount, _Exposure;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float noise21(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float fbm4(float2 p)
            {
                float s = 0.0;
                s += 0.50 * noise21(p); p = p * 2.07 + float2(4.7, 2.3);
                s += 0.25 * noise21(p); p = p * 2.07 + float2(1.9, 6.1);
                s += 0.125 * noise21(p); p = p * 2.07 + float2(7.3, 0.8);
                s += 0.0625 * noise21(p);
                return s;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 raw = i.dir;
                float3 d = normalize(raw + float3(0.00001, 0.00002, 0.00003));
                float h = d.y;
                float3 col = lerp(_MidColor.rgb, _TopColor.rgb, smoothstep(-0.02, 0.78, h));
                col = lerp(col, _BottomColor.rgb, smoothstep(0.22, -0.07, h));
                float3 sd = normalize(_SunDir.xyz + float3(0.00001, 0.00002, 0.00003));
                float sdot = saturate(dot(d, sd));
                float disc = pow(max(sdot, 0.0001), 420.0) * 2.2;
                float halo = pow(max(sdot, 0.0001), 24.0) * 0.30;
                col += _SunColor.rgb * (disc + halo);
                // Painted cirrus ribbons, with a gentle drift in the flow direction.
                float2 cp = d.xz / (abs(d.y) + 0.38);
                float2 flow = float2(_Time.y * 0.008, _Time.y * 0.003);
                float n = fbm4(cp * float2(0.92, 2.1) + flow);
                float fine = fbm4(cp * float2(2.2, 4.6) + flow * 1.5 + float2(3.1, 1.7));
                float field = n * 0.72 + fine * 0.28;
                float cover = smoothstep(0.44, 0.68, field);
                float horizonFade = smoothstep(-0.015, 0.18, h);
                float3 cloudCol = lerp(_CloudColor.rgb * 0.72, _CloudColor.rgb * 1.04, saturate(fine * 1.4 + sdot * 0.35));
                col = lerp(col, cloudCol, saturate(cover * horizonFade * _CloudAmount));
                col = lerp(col, _BottomColor.rgb * 0.58, smoothstep(0.02, -0.34, h));
                col = max(col, float3(0.0, 0.0, 0.0));
                return fixed4(saturate(col * _Exposure), 1.0);
            }
            ENDCG
        }
    }
    Fallback "Skybox/Procedural"
}
