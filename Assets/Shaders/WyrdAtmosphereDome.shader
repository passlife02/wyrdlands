Shader "Wyrd/Atmosphere Dome"
{
    Properties
    {
        _TopColor ("Zenith blue", Color) = (0.16, 0.34, 0.52, 1)
        _MidColor ("Sky blue", Color) = (0.38, 0.58, 0.70, 1)
        _BottomColor ("Horizon haze", Color) = (0.78, 0.76, 0.66, 1)
        _CloudColor ("Cloud light", Color) = (0.88, 0.86, 0.80, 1)
        _SunColor ("Sun light", Color) = (1.0, 0.88, 0.68, 1)
        _SunDir ("To sun", Vector) = (0.3, 0.5, 0.6, 0)
        _CloudAmount ("Cloud cover", Range(0, 1)) = 0.58
        _Exposure ("Exposure", Range(0, 2)) = 1.05
        _CloudScale ("Cloud scale", Range(0.2, 2)) = 1.0
        _SunDisc ("Sun disc power", Range(100, 4000)) = 1000
        _WindDir ("Wind direction xz", Vector) = (0.72, 0.7, 0, 0)
        _WindStrength ("Wind speed", Range(0, 3)) = 1
        _Season ("Season 0 spring 1 summer 2 autumn 3 winter", Range(0, 3)) = 1
        _StarAmount ("Clear night stars", Range(0, 1)) = 0
        _MoonStrength ("Moon strength", Range(0, 1)) = 0
        _Aurora ("Aurora curtains", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull Front
            Fog { Mode Off }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            fixed4 _TopColor, _MidColor, _BottomColor, _CloudColor, _SunColor;
            float4 _SunDir;
            float _CloudAmount, _Exposure, _CloudScale, _SunDisc, _WindStrength, _Season, _StarAmount, _MoonStrength, _Aurora;
            float4 _WindDir;
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.x, p.y, p.x) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float noise21(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = hash21(i), b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float cloudFbm(float2 p)
            {
                float s = 0.0, a = 0.52;
                float2 q = p;
                for (int k = 0; k < 4; k++)
                {
                    s += a * noise21(q);
                    float2 n = float2(q.x * 1.59 - q.y * 1.18, q.x * 1.18 + q.y * 1.59) + float2(3.7, 2.1);
                    q = n * 1.045 + float2(11.3, 5.9);
                    a *= 0.5;
                }
                return s / 0.975;
            }
            float cloudField(float2 p, float t)
            {
                float2 wd = normalize(_WindDir.xz + float2(.0001, .0001));
                float2 drift = wd * t * 15.0 * _WindStrength;
                float2 wind = drift * 0.00052;
                float2 q = p * 0.00060 * _CloudScale + wind * 0.46;
                float2 warp = float2(cloudFbm(q + float2(1.7, 9.2)), cloudFbm(q + float2(8.3, 2.8) + t * 0.002)) - 0.5;
                float2 pp = p * 0.00088 * _CloudScale + wind + warp * 0.62;
                float base = cloudFbm(pp);
                float detail = cloudFbm(pp * 3.31 + float2(4.1, 1.9) + wind * 1.5);
                return base * 0.76 + detail * 0.24;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.wpos - _WorldSpaceCameraPos);
                float3 sd = normalize(_SunDir.xyz + float3(0.00001, 0.00001, 0.00001));
                float h = d.y;
                float sdot = saturate(dot(d, sd));
                float t = _Time.y;
                float3 col = lerp(_MidColor.rgb, _TopColor.rgb, pow(saturate(h), 0.58));
                // Stars: sparse pin-points, magnitude variation and slow scintillation.
                float2 sp = d.xz / (max(h, .03) + .22) * 18.0;
                float2 cell = floor(sp); float2 sf = frac(sp) - .5;
                float seed = hash21(cell + float2(19.7, 5.3));
                float star = step(.963, hash21(cell + float2(1.31, 8.17))) * smoothstep(.085, .005, length(sf + (float2(seed, frac(seed*31.7))-.5)*.62));
                star *= (.62 + .38*sin(t*1.9 + seed*91.0)) * smoothstep(.03,.24,h) * _StarAmount;
                col += float3(.78,.86,1.0) * star * 1.45;
                // Moon: soft mottled disc and cold aureole, partly veiled by the cloud pass below.
                float3 md = normalize(float3(-sd.x*.64 + .21, .38, -sd.z*.64 - .08));
                float mdot = dot(d, md);
                float2 moonUv = (d.xz - md.xz) * 95.0;
                if (_MoonStrength > .001)
                {
                    float mare = .76 + .24*cloudFbm(moonUv*2.3 + 3.0);
                    float moonDisc = smoothstep(.99962,.99984,mdot) * _MoonStrength;
                    col += float3(.84,.90,1.0)*moonDisc*mare*1.15;
                    col += float3(.34,.46,.70)*_MoonStrength*(pow(saturate(mdot),420.0)*.24 + pow(saturate(mdot),42.0)*.085);
                }
                // Auroral oxygen curtains: wind-advected sheets with vertical ray structure.
                float2 ap = d.xz / (max(h,.035)+.20);
                if (_Aurora > .001)
                {
                    float ribbon = cloudFbm(float2(ap.x*.85 + t*.023*_WindStrength, ap.y*.23 + t*.012));
                    float curtain = cloudFbm(float2(ap.x*4.7 - t*.036, ap.y*1.35 + sin(ap.x*1.9+t*.03)*.8));
                    float ray = pow(saturate(curtain*1.35 - .18), 3.0);
                    float band = smoothstep(.40,.68,ribbon) * ray * smoothstep(.08,.27,h) * (1-smoothstep(.48,.82,h)) * _Aurora;
                    col += float3(.18,.82,.56)*band*.52 + float3(.42,.32,.78)*smoothstep(.50,.78,ribbon)*ray*.18*_Aurora;
                }
                float3 celestial = col - lerp(_MidColor.rgb, _TopColor.rgb, pow(saturate(h), 0.58));

                // Three-stop Rayleigh gradient, with an extra long warm band around a low sun.
                float up = saturate(h);
                col = lerp(_MidColor.rgb, _TopColor.rgb, pow(up, 0.58)) + celestial;
                float horizon = exp(-max(h, 0.0) * 6.8);
                float belowHorizon = saturate(-h * 22.0);
                col = lerp(col, _BottomColor.rgb, saturate(horizon * 0.88));
                float3 sunward = float3(0.82, 0.84, 0.90) * 0.58 + _SunColor.rgb * 0.42;
                float towardSun = pow(sdot, 3.0);
                col = lerp(col, sunward, horizon * towardSun * 0.72);

                // Sun disc is hidden behind thick cloud, while its aureole scatters through the edges.
                float cloudCover = saturate(_CloudAmount);
                float2 cam = _WorldSpaceCameraPos.xz;
                float elev = max(h, 0.0);
                float2 pLow = cam + d.xz * (1050.0 / (elev + 0.115));
                float shape = cloudField(pLow, t);
                float threshold = lerp(0.685, 0.315, cloudCover);
                float density = smoothstep(threshold, threshold + 0.125, shape);
                float body = saturate((shape - threshold) / 0.31);
                float horizonFade = smoothstep(0.006, 0.135, h);
                density *= horizonFade;

                float disc = pow(sdot, _SunDisc) * 1.8;
                float glow = pow(sdot, 12.0) * 0.18 + pow(sdot, 85.0) * 0.20 + pow(sdot, 380.0) * 0.16;
                col += _SunColor.rgb * glow;
                col += _SunColor.rgb * disc * (1.0 - density * 0.94);

                // Sun-facing rims: thin cloud edges transmit warm light, thick cores stay slate-blue.
                float3 shadowCloud = lerp(_TopColor.rgb * 0.50, _CloudColor.rgb * 0.36, 0.42);
                float3 litCloud = lerp(_CloudColor.rgb, _CloudColor.rgb * 1.12 + _SunColor.rgb * 0.14, towardSun);
                float lambert = lerp(0.46, 1.03, saturate(sdot * 0.58 + 0.46));
                float3 cloudShade = lerp(litCloud * lambert, shadowCloud, body * 0.48);
                float rim = pow(saturate(1.0 - body), 2.0) * (0.20 + pow(sdot, 4.0) * 0.82);
                cloudShade += _SunColor.rgb * rim * 0.48;
                cloudShade += _SunColor.rgb * pow(sdot, 20.0) * (1.0 - body * 0.72) * 0.24;
                col = lerp(col, cloudShade, density * 0.96);

                // High translucent cirrus streams over the cumulus deck.
                float2 pHigh = cam + d.xz * (2350.0 / (elev + 0.070));
                float wisp = cloudField(pHigh * 0.34 + float2(75.0, 19.0), t * 0.63 + 11.0);
                float wispMask = smoothstep(0.525, 0.705, wisp) * horizonFade * (0.20 + cloudCover * 0.22);
                // Seasonal architecture: spring broken stria, summer billowing towers, autumn long mare's tails, winter low stratus.
                float sw = _Season;
                float tower = smoothstep(.47,.73,cloudField(pLow*1.73+float2(2.3,7.1),t*.7));
                cloudShade = lerp(cloudShade, cloudShade*float3(1.07,1.02,.96)+float3(.055,.035,0)*towardSun, tower*.24*saturate(1-abs(sw-1.0)));
                wispMask *= lerp(.72,1.55,saturate(1-abs(sw-2.0)));
                density = lerp(density, max(density*.82, smoothstep(.31,.52,shape)*horizonFade*.8), saturate(1-abs(sw-3.0))*.42);
                float3 wispCol = lerp(_CloudColor.rgb * 0.92, _SunColor.rgb, towardSun * 0.26);
                col = lerp(col, wispCol, wispMask * (1.0 - density * 0.55));

                // Warm horizon light bleeding under the cloud deck.
                col += _SunColor.rgb * horizon * towardSun * 0.12;
                col = lerp(col, _BottomColor.rgb * 0.56, saturate(belowHorizon));
                col *= _Exposure;
                // Soft shoulder keeps bright silver rims luminous without clipped white holes.
                col = col / (1.0 + col * 0.16);
                return fixed4(max(col, float3(0.0, 0.0, 0.0)), 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
