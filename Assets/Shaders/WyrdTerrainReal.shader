Shader "Wyrd/Terrain Real"
{
    Properties
    {
        _Tint ("World tint", Color) = (1,1,1,1)
        _GroundTex ("Organic surface scan", 2D) = "white" {}
        _NormalTex ("Forest floor normal", 2D) = "bump" {}
        _SnowTex ("Snow albedo", 2D) = "white" {}
        _CliffTex ("Weathered rock triplanar", 2D) = "gray" {}
        _RockTint ("Stone overlay", Color) = (0.56,0.54,0.50,1)
        _RockStrength ("Rock on slopes", Range(0,1)) = 0.72
        _Smoothness ("Gloss", Range(0,1)) = 0.09
        _DetailStrength ("Ground detail contrast", Range(0,2)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        #include "UnityCG.cginc"
        #include "ThirdParty/WyrdNoTile.cginc"
        sampler2D _GroundTex, _NormalTex, _SnowTex;
        fixed4 _Tint, _RockTint;
        half _RockStrength, _Smoothness, _DetailStrength;
        struct Input { float3 wpos; fixed4 vcol; float4 extra; float3 worldNormal; };
        float hash21(float2 p) { p = frac(p * float2(127.1, 311.7)); p += dot(p, p + 34.56); return frac(p.x * p.y); }
        float noise(float2 p)
        {
            float2 i = floor(p), f = frac(p); f = f*f*(3.0-2.0*f);
            return lerp(lerp(hash21(i), hash21(i+float2(1,0)), f.x), lerp(hash21(i+float2(0,1)), hash21(i+float2(1,1)), f.x), f.y);
        }
        float softNoise(float2 p) { return noise(p)*.55 + noise(p*2.07+3.2)*.28 + noise(p*4.13+8.1)*.17; }
        // Height-blend kernel from TerrainHeightBlend-Shader (MIT, Jens Neitzel).
        half blendByHeight(half texture1height, half texture2height, half control1height, half control2height, half overlapDepth, out half textureHeightOut, out half controlHeightOut)
        {
            half texture1heightPrefilter = texture1height * sign(control1height);
            half texture2heightPrefilter = texture2height * sign(control2height);
            half height1 = texture1heightPrefilter + control1height;
            half height2 = texture2heightPrefilter + control2height;
            half blendFactor = (clamp(((height1 - height2) / overlapDepth), -1, 1) + 1) / 2;
            textureHeightOut = max(0, texture1heightPrefilter - max(0, control2height-control1height)) * blendFactor + max(0, texture2heightPrefilter - max(0, control1height-control2height)) * (1 - blendFactor);
            controlHeightOut = control1height + control2height;
            return blendFactor;
        }
        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            o.wpos = wp; o.vcol = v.color; o.extra = v.texcoord1;
        }
        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.wpos; float2 xz = p.xz;
            // Per-pixel budget: one lattice for macro variation (was three nested octaves).
            float patch = noise(xz*.11+8.4);
            float macro = patch;
            // Geographic biome membership derived from world position: same six centres as the continent generator.
            float2 q = xz / 2048.0;
            float2 cs0 = float2(.035,-.015), cs1 = float2(.395,.015), cs2 = float2(-.035,-.415), cs3 = float2(.185,.385), cs4 = float2(-.395,-.125), cs5 = float2(-.285,.335);
            float d0=dot(q-cs0,q-cs0)+.00002, d1=dot(q-cs1,q-cs1)+.00002, d2=dot(q-cs2,q-cs2)+.00002, d3=dot(q-cs3,q-cs3)+.00002, d4=dot(q-cs4,q-cs4)+.00002, d5=dot(q-cs5,q-cs5)+.00002;
            float a0=1.0/(d0*sqrt(max(d0,1e-8))), a1=1.0/(d1*sqrt(max(d1,1e-8))), a2=1.0/(d2*sqrt(max(d2,1e-8))), a3=1.0/(d3*sqrt(max(d3,1e-8))), a4=1.0/(d4*sqrt(max(d4,1e-8))), a5=1.0/(d5*sqrt(max(d5,1e-8)));
            float asum=max(1e-12,a0+a1+a2+a3+a4+a5); float w0=a0/asum,w1=a1/asum,w2=a2/asum,w3=a3/asum,w4=a4/asum,w5=a5/asum;
            float sigma = max(max(max(w0,w1),max(w2,w3)),max(w4,w5));
            // Photographic forest soil scan, sampled at three scales with different rotations.
            // Texture repetition breaker adapted from jensnt/TerrainHeightBlend-Shader (MIT),
            // after Inigo Quilez. Four offset/rotated tiles are blended with mip-correct derivatives.
            NoTileUVs nt = textureNoTileCalcUVs(xz*.074);
            fixed3 s0 = textureNoTile(_GroundTex, nt).rgb;
            fixed3 s1 = tex2D(_GroundTex, float2(xz.x*.819-xz.y*.574, xz.x*.574+xz.y*.819)*.045+3.7).rgb;
            fixed3 s2 = tex2D(_GroundTex, xz*.263+11.2).rgb;
            fixed3 scan = (s0*.56+s1*.29+s2*.15);
            // Temperate forest floor: dark damp loam with irregular moss cushions, not a green carpet.
            float mossField = noise(xz*.34+float2(4.7,1.9))*.66 + noise(xz*.73+float2(1.3,8.2))*.34;
            float moss = smoothstep(.31,.56,mossField)*.94 + smoothstep(.50,.78,patch)*.13;
            fixed3 loam = scan*float3(.63,.51,.345);
            fixed3 mossy = scan*float3(.245,.64,.16)*1.34;
            // Height-aware seam: dark organic matter settles into the low pores of the soil scan.
            half soilH = dot(scan, half3(.299,.587,.114));
            half mossH = saturate(noise(xz*1.37+7.1)*.72 + (1.0-soilH)*.48);
            half mossCtl = saturate(moss)*.90;
            half hOut, cOut;
            half mossMix = blendByHeight(soilH, mossH, 1.0-mossCtl, mossCtl, .24, hOut, cOut);
            fixed3 c0 = lerp(loam,mossy,saturate(mossMix));
            fixed3 c1 = scan*float3(1.04,.79,.45);
            fixed3 c2 = scan*float3(.33,.49,.39);
            fixed3 c3 = scan*float3(.64,.77,.96);
            fixed3 c4 = scan*float3(1.26,1.02,.61);
            fixed3 ash = scan*float3(.56,.535,.54);
            fixed3 c5 = lerp(ash,scan*float3(.74,.42,.25),smoothstep(.56,.80,patch)*.30);
            fixed3 earth = c0*w0+c1*w1+c2*w2+c3*w3+c4*w4+c5*w5;
            // Low temperate sun: keep the floor damp and chromatic instead of milky grey.
            earth *= lerp(.98,1.17,smoothstep(.30,.72,mossField)*w0);
            earth *= lerp(.92,1.16,macro)*lerp(.95,1.09,patch)*_Tint.rgb;
            half greenLife = saturate(mossMix + w2*.22 + w4*.12);
            half grey = dot(earth, half3(.30,.59,.11));
            earth = lerp(earth, lerp(half3(grey,grey,grey), earth, 1.22), greenLife*.55);
            earth *= lerp(.90,1.13,_DetailStrength);
            half frost = max(saturate((IN.vcol.a-.61)*4.6), saturate((w3-.56)*8.0));
            fixed3 col = earth;
            // Frost is spatially coherent: don't pay for snow textures and noise on temperate pixels.
            if (frost > .002)
            {
                fixed3 snowTex = tex2D(_SnowTex, xz*.063+float2(.13,.37)).rgb;
                fixed3 snow = snowTex*float3(.76,.80,.86)*(.84+.08*noise(xz*1.9));
                col = lerp(col,snow,frost);
            }
            half wet = saturate(IN.extra.w + w2*.30 + w0*.06);
            col *= lerp(1.0,.88,wet*(1-frost)*.62);
            col = lerp(col,col*float3(.74,.86,.82),w2*.18);
            col = lerp(col,col*float3(1.04,.96,.84),w1*.12);
            // Dry, bright alpine grass and snow reflect more sky; the deeper peat stays dark and damp.
            col *= 1.0 - frost*.04;
            o.Albedo = saturate(col);
            o.Normal = UnpackNormal(tex2D(_NormalTex,xz*.18));
            o.Emission = IN.extra.rgb*(.42+.08*sin(_Time.y*.8+p.x*.07+p.z*.11));
            o.Metallic = 0.0;
            o.Smoothness = saturate(w2*(.12+wet*.20)+w0*.07+w1*.045+w3*.065+w4*.035+w5*.04+wet*.035+frost*.06);
            o.Occlusion = 1.0;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
