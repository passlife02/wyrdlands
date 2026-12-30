Shader "Wyrd/Terrain Painted"
{
    Properties
    {
        _Tint ("World tint", Color) = (1,1,1,1)
        _GrassTex ("Meadow grain", 2D) = "gray" {}
        _SnowTex ("Frost / sand grain", 2D) = "gray" {}
        _RockTex ("Rock grain", 2D) = "gray" {}
        _GroundScale ("Ground / rock / macro scales", Vector) = (0.105, 0.09, 0.17, 0.032)
        _RockTint ("Stone overlay", Color) = (0.62, 0.61, 0.58, 1)
        _RockStrength ("Rock on slopes", Range(0,1)) = 0.88
        _Smoothness ("Gloss", Range(0,1)) = 0.14
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        #include "UnityCG.cginc"

        sampler2D _GrassTex, _SnowTex, _RockTex;
        fixed4 _Tint, _RockTint;
        float4 _GroundScale;
        half _RockStrength, _Smoothness;

        struct Input { float3 wpos; fixed4 vcol; float4 extra; half slope; };

        float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float vnoise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(hash21(i), hash21(i + float2(1,0)), f.x), lerp(hash21(i + float2(0,1)), hash21(i + float2(1,1)), f.x), f.y);
        }
        float fbm(float2 p)
        {
            float s = .5 * vnoise(p); p = p * 2.03 + float2(3.1, 7.7);
            s += .25 * vnoise(p); p = p * 2.07 + float2(1.3, 5.1);
            s += .125 * vnoise(p); p = p * 2.11 + float2(8.2, 2.4);
            s += .0625 * vnoise(p);
            return s / .9375;
        }

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.wpos = wp; o.vcol = v.color; o.extra = v.texcoord1;
            o.slope = UnityObjectToWorldNormal(v.normal).y;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.wpos;
            float2 xz = p.xz;
            // Three measured grain tiles: pixel-scale leaf silhouettes, frost crystals and weathered stone.
            fixed3 gt = tex2D(_GrassTex, xz * .148 + p.yy * .037).rgb;
            fixed3 gt2 = tex2D(_GrassTex, float2(xz.x * .67 - xz.y * .54, xz.x * .54 + xz.y * .67) * .31 + p.yy * .075).rgb;
            fixed3 st = tex2D(_SnowTex, xz * .083 + p.yy * .026).rgb;
            fixed3 st2 = tex2D(_SnowTex, float2(xz.x * .64 + xz.y * .77, -xz.x * .77 + xz.y * .64) * .207).rgb;
            fixed3 rt = tex2D(_RockTex, float2(p.x * .65 + p.z * .38, p.z * .74 - p.x * .31) * .30 + p.yy * .13).rgb;
            fixed3 rt2 = tex2D(_RockTex, float2(p.x * .43 - p.z * .72, p.z * .43 + p.x * .72) * .47 + p.yy * .23).rgb;
            half gl = dot(gt, half3(.30, .59, .11)), gl2 = dot(gt2, half3(.30, .59, .11));
            half sl = dot(st, half3(.33, .34, .33)), sl2 = dot(st2, half3(.33, .34, .33));
            half rl = dot(rt, half3(.33, .34, .33)), rl2 = dot(rt2, half3(.33, .34, .33));
            // Uniform reference means keep regional palettes intact while exposing the blade patterns.
            half grassDetail = saturate((gl - .165) * 10.5) * .66 + saturate((gl2 - .16) * 10.0) * .34;
            half frostDetail = saturate((sl - .855) * 11.0) * .63 + saturate((sl2 - .86) * 13.0) * .37;
            half rockDetail = saturate((rl - .12) * 5.2) * .56 + saturate((rl2 - .11) * 6.0) * .44;

            fixed3 base = IN.vcol.rgb * _Tint.rgb;
            // Lift saturation so the six provinces read clearly under both sun and ambient skylight.
            half lumBase = dot(base, half3(.30, .59, .11));
            base = lerp(float3(lumBase, lumBase, lumBase), base, 1.14);
            base = max(base, 0.0);
            half frost = saturate(IN.vcol.a);
            half wet = saturate(IN.extra.w);

            float macro1 = fbm(xz * .016 + 3.7);
            float macro2 = fbm(xz * .067 + 9.1);
            half grassFac = lerp(.61, 1.43, grassDetail) * lerp(.84, 1.16, macro1);
            half frostFac = lerp(.74, 1.16, frostDetail) * lerp(.91, 1.08, macro1);
            fixed3 pigment = lerp(base * grassFac, base * frostFac, step(.72, frost));
            // Broad sun-bleached patches and moist hollows break up perfectly even vertex paint.
            half meadowLean = 1.0 - smoothstep(.45, .64, base.g - base.r);
            pigment *= 1.0 + (macro2 - .5) * (.12 + .12 * meadowLean);
            half damp = smoothstep(.44, .72, wet) * (1.0 - frost);
            pigment *= lerp(1.0, .72, damp);

            half steep = 1.0 - smoothstep(.38, .76, IN.slope);
            half3 cliff = lerp(base * .62, _RockTint.rgb * .78, .42);
            half strata = .72 + .28 * vnoise(float2((p.y + sin(p.x * .071 + p.z * .04) * 5.5) * .42, (p.x + p.z) * .027));
            cliff *= lerp(.56, 1.34, rockDetail) * strata;
            fixed3 col = lerp(pigment, cliff, saturate(steep * _RockStrength));

            // Heat lichen, moss speckle and crystal grit at close range.
            half grit = vnoise(xz * 4.7 + p.yy * 2.1);
            col *= .955 + .095 * grit;
            fixed3 emit = IN.extra.rgb * (.82 + .18 * sin(_Time.y * 1.4 + p.x * .07 + p.z * .11));
            col = saturate(col);

            o.Albedo = col;
            o.Emission = emit;
            o.Metallic = 0.0;
            o.Smoothness = saturate(lerp(_Smoothness, .42, damp * .65) * (1.0 - steep * .6));
            o.Occlusion = 1.0;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
