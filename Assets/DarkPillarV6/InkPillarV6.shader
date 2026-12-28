// Dreamwalker / Ink Pillar v6 (chosen options 1C 2B 3C 4A):
//   1C  a slow breathing swell runs along the pillar; its speed and wavelength keep drifting
//   2B  black body, dark-green brush streams
//   3C  continuous brush streams that curl into Starry-Night spirals (no blocks, no seams)
//   4A  ink tongues lick out where the ink reaches the edge (Ink Tongue v6 shader)
// The mesh comes from DarkPillarV6Visual.cs (a plain heptagon tube); this shader shapes, twists and paints it.
// Same maths as the web page. Untested in Unity (written 2026-12-14).
Shader "Dreamwalker/Ink Pillar v6"
{
    Properties
    {
        [HideInInspector] uTime ("Time (set by script)", Float) = 0
        [HideInInspector] uRoar ("Roar 0..1 (set by script)", Float) = 0
        [HideInInspector] uRoarT ("Seconds since roar (set by script)", Float) = 99
        [HideInInspector] uRoarS ("Roar start along pillar (set by script)", Float) = 2
        [HideInInspector] uRate ("Twist rad per metre (set by script)", Float) = 0.1
        [HideInInspector] uPh ("Random phases (set by script)", Vector) = (1.3,4.1,0.7,2.2)
        [HideInInspector] uFront ("Growth front (set by script)", Float) = 4
        [HideInInspector] uLen ("Full length (set by script)", Float) = 4
        [HideInInspector] uDone ("Done 0/1 (set by script)", Float) = 1
        [HideInInspector] uR0 ("Corner radius at root (set by script)", Float) = 0.33
        _RimDir   ("Second light direction (world)", Vector) = (0.69,0.23,-0.69,0)
        _RimColor ("Second light colour", Color) = (0.55,0.75,1,1)
        [HideInInspector] _Lick ("unused here", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            Name "InkBody"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "InkPillarV6Common.hlsl"
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 nWS:TEXCOORD0; float3 posWS:TEXCOORD1; float2 q:TEXCOORD2; float s:TEXCOORD3; float fog:TEXCOORD4; };
            Varyings vert(Attributes v)
            {
                float s = v.positionOS.z;
                float sd = min(s, uFront);
                float k = shapeAt(s, uTime);
                float a = tw(sd); float c = cos(a), sn = sin(a);
                float2 xy = v.positionOS.xy * k; xy = float2(c*xy.x - sn*xy.y, sn*xy.x + c*xy.y);
                float2 nxy = float2(c*v.normalOS.x - sn*v.normalOS.y, sn*v.normalOS.x + c*v.normalOS.y);
                Varyings o;
                o.posWS = TransformObjectToWorld(float3(xy, sd));
                o.nWS = TransformObjectToWorldNormal(float3(nxy, 0));
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.q = float2(v.uv.x / (2.*PI) * NX, sd * SY);
                o.s = sd;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.nWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.posWS));
                if (dot(N, V) < 0) N = -N;
                float t = uTime;
                float2 q = warp(i.q / PS, t);
                float st = strokes(q, t);
                float m = spread(i.q, i.s, t);
                float v = st * (0.6 + 0.4*m);
                float3 blk = float3(0.0030, 0.0034, 0.0034);
                // black body with faint brush relief; green only as hairlines on seams where neighbouring streams move at very different speeds
                float3 alb = lerp(blk, float3(0.011, 0.013, 0.013), smoothstep(0.06, 0.75, v));
                float2 sd = seamDv(q, t);
                float dv = sd.x + 1.6*swirlShear(i.q / PS, t);
                float sh = smoothstep(1.0, 2.0, dv) * (1. - smoothstep(0.018, 0.05, sd.y));
                alb += float3(0.016, 0.075, 0.052) * sh;
                Light L0 = GetMainLight();
                float d0 = max(dot(N, L0.direction), 0.), d1 = max(dot(N, normalize(_RimDir.xyz)), 0.);
                // the web page uses a key light of about (0.85,0.95,1) and this second light at 0.6; scale your main light to taste
                float3 col = alb * (0.05 + 1.7*d0*L0.color + 0.9*d1*_RimColor.rgb);
                col += float3(0.05, 0.08, 0.15) * pow(1. - abs(dot(N, V)), 6.) * (0.35 + 0.65*max(d0, d1)) * 0.6;
                return half4(MixFog(col, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
