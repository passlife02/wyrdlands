Shader "Wyrd/Living Water"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.012, 0.045, 0.048, 1)
        _ShallowColor ("Shallow scatter", Color) = (0.065, 0.185, 0.155, 1)
        _FoamColor ("Foam", Color) = (0.76, 0.82, 0.77, 1)
        _FoamStrength ("Foam strength", Range(0, 2)) = 0.55
        _WaveScale ("Wind-wave scale", Float) = 0.22
        _FlowSpeed ("Flow speed", Float) = 0.7
        _Smoothness ("Micro-roughness control", Range(0, 1)) = 0.84
        _Emission ("Self glow", Range(0, 1)) = 0.0
        _SkyTopColor ("Sky reflection zenith", Color) = (0.16, 0.34, 0.52, 1)
        _SkyHorizonColor ("Sky reflection horizon", Color) = (0.78, 0.76, 0.66, 1)
        _FogColor ("Distance haze", Color) = (0.62, 0.66, 0.66, 1)
        _FogDensity ("Distance haze density", Float) = 0.0025
        _SunDir ("Sun direction xyz", Vector) = (0.3, 0.5, 0.6, 0)
        _SunColor ("Sun reflection tint", Color) = (1.0, 0.88, 0.68, 1)
        _NormalStrength ("Sea state / wave slope", Range(0, 1)) = 0.16
        _WindDir ("Wind direction xz", Vector) = (0.7, 0.7, 0, 0)
        _Clarity ("Optical clarity metres", Range(0.5, 30)) = 8.0
        _ScumAmount ("Duckweed and algae cover", Range(0, 1)) = 0.0
        _ScumColor ("Algae colour", Color) = (0.21, 0.32, 0.095, 1)
        _WaveHeight ("Geometric wind waves", Range(0, 1)) = 0.14
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"
            fixed4 _DeepColor, _ShallowColor, _FoamColor, _SkyTopColor, _SkyHorizonColor, _FogColor, _SunColor, _ScumColor;
            float _FoamStrength, _WaveScale, _FlowSpeed, _Smoothness, _Emission, _FogDensity, _NormalStrength, _Clarity, _ScumAmount, _WaveHeight;
            float4 _SunDir, _WindDir;
            struct v2f { float4 pos : SV_POSITION; float3 wpos : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                float2 wind = normalize(_WindDir.xz + float2(.0001,.0001));
                wp.y += (sin(dot(wp.xz, wind)*.37 + _Time.y*1.05) + .45*sin(dot(wp.xz, float2(-wind.y,wind.x))*.71 - _Time.y*.79)) * _WaveHeight * .55;
                o.wpos = wp; o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                return o;
            }
            float hash21(float2 p) { p = frac(p * float2(127.1,311.7)); p += dot(p,p+34.56); return frac(p.x*p.y); }
            float vnoise(float2 p)
            {
                float2 i=floor(p), f=frac(p); f=f*f*(3.0-2.0*f);
                return lerp(lerp(hash21(i),hash21(i+float2(1,0)),f.x),lerp(hash21(i+float2(0,1)),hash21(i+float2(1,1)),f.x),f.y);
            }
            float fbm(float2 p)
            {
                float s=.52*vnoise(p); p=p*2.03+float2(3.1,7.7); s+=.26*vnoise(p); p=p*2.07+float2(1.3,5.1);
                s+=.13*vnoise(p); p=p*2.11+float2(8.2,2.4); s+=.065*vnoise(p); s+=.025*vnoise(p*2.1); return s;
            }
            float seaHeight(float2 p, float t)
            {
                float2 w = normalize(_WindDir.xz + float2(.0001,.0001));
                float warp = vnoise(p*1.7 + float2(t*.19, -t*.13));
                float h = sin(dot(p,w)*1.9 - t*1.7 + warp*2.4)*.32;
                h += sin(dot(p, float2(-w.y,w.x))*4.6 + t*2.2 + vnoise(p*2.3+4.0)*1.4)*.20;
                h += (vnoise(p*3.7 + float2(t*.32,t*.12))-.5)*.7;
                h += (vnoise(p*8.3 - float2(t*.39,-t*.27))-.5)*.34;
                return h;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y*_FlowSpeed;
                float dist = distance(_WorldSpaceCameraPos.xyz,i.wpos);
                // Calm wave slopes up close, flattening the high-frequency detail with distance to avoid moire.
                float strength = _NormalStrength * lerp(.12, .035, saturate(dist / 400.0));
                float2 p = i.wpos.xz*_WaveScale;
                float e=.075;
                float h0=seaHeight(p,t), hx=seaHeight(p+float2(e,0),t), hz=seaHeight(p+float2(0,e),t);
                float2 slope=float2(hx-h0,hz-h0)/e*strength;
                float2 q=i.wpos.xz*1.9 + normalize(_WindDir.xz+float2(.0001,.0001))*t*.8;
                float2 micro=float2(vnoise(q+float2(.17,0))-vnoise(q),vnoise(q+float2(0,.17))-vnoise(q))*strength*.35;
                float3 n=normalize(float3(-slope.x-micro.x,1.0,-slope.y-micro.y));
                float3 V=normalize(_WorldSpaceCameraPos.xyz-i.wpos);
                float ndv=saturate(dot(n,V));
                float fresnel=.025+.975*pow(1.0-ndv,5.0);
                float3 R=reflect(-V,n);
                float3 skyRefl=lerp(_SkyHorizonColor.rgb,_SkyTopColor.rgb,pow(saturate(R.y),.5));
                // Water column: deep pigment with a moving band of upwelled light in the wave faces.
                float sunUp=saturate(_SunDir.y);
                float crest=saturate(h0*.36+.5);
                float3 body=lerp(_DeepColor.rgb,_ShallowColor.rgb,saturate(.24+.21*crest+.16*vnoise(i.wpos.xz*.45+t*.06)));
                body*=.62+.38*sunUp;
                // Duckweed and algae mats: organic connected islands drifting with the wind, not regular stripes.
                float2 w2=normalize(_WindDir.xz+float2(.0001,.0001));
                float2 drift=w2*t*.22;
                float2 bp=(i.wpos.xz+drift)*1.03;
                float scumField=fbm(bp+5.0)*.62+fbm(bp*2.31+2.2)*.38;
                float scumBreak=smoothstep(.61,.71,scumField);
                float scum=saturate(scumBreak*_ScumAmount*1.55)*saturate(.45+crest*.55);
                float3 scumLit=_ScumColor.rgb*(.62+.55*crest)*(.78+.32*sunUp);
                body=lerp(body,scumLit,scum);
                float3 col=lerp(body,skyRefl*.72,saturate(fresnel*(1.0-scum*.9)));
                // Warm sun glints, kept in a tight lobe so the surface never turns into a white mirror sheet.
                float3 sunDir=normalize(_SunDir.xyz+float3(.0001,.0001,.0001));
                float3 H=normalize(sunDir+V);
                float nh=saturate(dot(n,H));
                float spec=(pow(nh,720.0)*.70+pow(nh,220.0)*.14)*(.4+.5*_Smoothness)*sunUp*(1.0-scum);
                col+=_SunColor.rgb*spec;
                // Subtle foam only along wind-blown mats and steep crests.
                float lace=smoothstep(.62,.77,fbm(i.wpos.xz*3.1+drift*.8));
                float foam=scum* (1.0-smoothstep(.41,.64,scumField))*lace*_FoamStrength*.26 + smoothstep(.65,.86,h0*.5+.5)*lace*_FoamStrength*.15;
                col=lerp(col,_FoamColor.rgb*.82,saturate(foam));
                float haze=saturate(1.0-exp(-pow(max(0.0,dist-35.0)*_FogDensity*.68,2.0)));
                col=lerp(col,_FogColor.rgb,haze*.82);
                col+=_DeepColor.rgb*_Emission;
                return fixed4(col,1.0);
            }
            ENDCG
        }
    }
    FallBack "Unlit/Color"
}
