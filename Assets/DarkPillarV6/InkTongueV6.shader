// Dreamwalker / Ink Tongue v6: black ink tongues with a faint green core, played back from a baked 2D fire-and-smoke
// simulation (InkLick_v6.jpg: R = heat, G = ink smoke; 48 looping frames of 384 x 96 px in a 4 x 12 atlas).
// They come out where the ink has spread and a green brush stream reaches the pillar's outline; a roar throws more.
// The sheets are built every frame by DarkPillarV6Visual.cs. Untested in Unity (written 2026-12-14).
// Import InkLick_v6.jpg with: sRGB off, no mipmaps, Wrap Clamp, Filter Bilinear, Compression None.
Shader "Dreamwalker/Ink Tongue v6"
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
        [HideInInspector] _RimDir ("unused here", Vector) = (0,1,0,0)
        [HideInInspector] _RimColor ("unused here", Color) = (0,0,0,1)
        _Lick ("Lick atlas (R heat, G smoke)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "InkTongue"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "InkPillarV6Common.hlsl"
            TEXTURE2D(_Lick); SAMPLER(sampler_Lick);
            struct Attributes { float4 positionOS:POSITION; float4 info:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float4 info:TEXCOORD0; float fog:TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.info = v.info; // x = s along the pillar, y = side (-1/1), z = local angle at the outline, w = metres out
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float2 lickTile(float f, float u, float pv)
            {
                float c = gmod(f, 4.), r = floor(f / 4.);
                float2 uv = float2((c + clamp(frac(u), 0.0015, 0.9985)) / 4., (r*96. + clamp(pv, 0.5, 95.5)) / 1152.);
                uv.y = 1. - uv.y; // the atlas is laid out from the top row; Unity's v starts at the bottom
                return SAMPLE_TEXTURE2D_LOD(_Lick, sampler_Lick, uv, 0).rg;
            }
            float2 lick(float u, float pv, float fr)
            {
                if (pv > 95. || pv < 0.) return float2(0, 0);
                float f0 = floor(fr); float w = frac(fr);
                return lerp(lickTile(f0, u, pv), lickTile(gmod(f0 + 1., 48.), u, pv), w) * smoothstep(95., 78., pv);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float s = i.info.x, sd = i.info.y, d = i.info.w; float t = uTime;
                float2 q = float2(i.info.z / (2.*PI) * NX, s * SY);
                float m = spread(q, s, t);
                // averaged over a short stretch so the tongues swell and fade along the edge instead of switching on and off
                float e = 0.;
                for (int k = 0; k < 4; k++) { float o = (float(k) - 1.5) * 0.09 * SY; float2 qq = (q + float2(0., o)) / PS; e += smoothstep(0.85, 1.7, seamDvSmooth(warp(qq, t), t) + 1.6*swirlShear(qq, t)); }
                e *= 0.25;
                float g = clamp(smoothstep(0.42, 0.75, m) * e * (1. + 0.6*uRoar) + 0.4*uRoar*m, 0., 1.2);
                float gate = smoothstep(0.12, 0.6, g);
                float K = 230.;
                float2 fl = lick(s*K/384. + (sd > 0. ? 0.37 : 0.), (d / (0.35 + 0.65*g))*K + 1., gmod(t*18. + (sd > 0. ? 23. : 0.), 48.));
                fl *= gate;
                float ends = smoothstep(0., 0.25, s) * smoothstep(0., 0.25, uFront - s) * lerp(1., smoothstep(0., 0.25, uLen - s), uDone);
                fl *= ends;
                float smoke = smoothstep(0.02, 0.22, fl.y) * 0.95;
                float h1 = smoothstep(0.15, 0.85, fl.x) * 0.85, h2 = smoothstep(0.7, 1., fl.x) * 0.55;
                float3 c = float3(0.002, 0.003, 0.003);
                c = lerp(c, float3(0.010, 0.012, 0.014), h1);
                c = lerp(c, float3(0.035, 0.045, 0.06), h2);
                float a = max(smoke, max(h1, h2));
                clip(a - 0.004);
                return half4(MixFog(c, i.fog), a);
            }
            ENDHLSL
        }
    }
}
