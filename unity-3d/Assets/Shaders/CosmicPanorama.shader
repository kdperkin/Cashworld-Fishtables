// CashWorld: Galaxy Raid - painted backdrop (from Meshy) shown as a deep, living layer behind the cosmic ocean.
// The painting sits on a curved screen far behind the planets. To feel 3D rather than flat:
//  - bright areas (nebulas, stars, planets) are pushed toward the camera a little (depth from brightness),
//  - a highlight layer floats over the base at a different speed (parallax),
//  - stars twinkle, the water ripples the image, and light rays sway across it.
// Two paintings can be cross-faded (_MainTex -> _NextTex by _Blend). Edges fade into the sky so it blends in.
Shader "CashWorld/CosmicPanorama"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "black" {}
        _NextTex ("Next painting", 2D) = "black" {}
        _Blend ("Blend to next", Range(0, 1)) = 0
        _Strength ("Strength", Range(0, 1.5)) = 0.8
        _CenterDim ("Darken the middle (keeps play area clear)", Range(0, 1)) = 0.35
        _Tint ("Water tint", Color) = (0.55, 0.75, 1.0, 1)
        _Depth ("Depth push from brightness", Float) = 10
        _Glow ("Floating highlight layer", Range(0, 2)) = 0.6
        _Twinkle ("Star twinkle", Range(0, 2)) = 0.8
        _Ripple ("Water ripple", Range(0, 0.02)) = 0.0012
        _Rays ("Light rays", Range(0, 1)) = 0.25
        _EdgeFade ("Edge fade", Range(0.01, 0.5)) = 0.12
    }
    SubShader
    {
        Tags { "Queue"="Transparent-60" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NextTex); SAMPLER(sampler_NextTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _NextTex_ST;
                half4 _Tint;
                half _Blend, _Strength, _CenterDim, _Depth, _Glow, _Twinkle, _Ripple, _Rays, _EdgeFade;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            half3 Paint(float2 uv)
            {
                half3 a = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
                half3 b = SAMPLE_TEXTURE2D_LOD(_NextTex, sampler_NextTex, uv, 0).rgb;
                return lerp(a, b, _Blend);
            }
            half3 PaintF(float2 uv)
            {
                half3 a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half3 b = SAMPLE_TEXTURE2D(_NextTex, sampler_NextTex, uv).rgb;
                return lerp(a, b, _Blend);
            }

            V vert(A a)
            {
                V o;
                half3 c = Paint(a.uv);
                half lum = dot(c, half3(0.3, 0.55, 0.15));
                // bright things come forward (normals point at the camera)
                float3 p = a.positionOS.xyz + a.normalOS * lum * _Depth;
                o.positionCS = TransformObjectToHClip(p);
                o.uv = a.uv;
                return o;
            }

            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 uv = i.uv;
                // water ripple
                uv += float2(sin(uv.y * 14.0 + t * 0.55), cos(uv.x * 12.0 + t * 0.45)) * _Ripple;   // gentle, slow sway
                half3 col = PaintF(uv);

                // floating highlight layer: the bright parts, drifting slower than the base = parallax
                float2 guv = (uv - 0.5) * 0.97 + 0.5 + float2(sin(t * 0.05), cos(t * 0.04)) * 0.012;
                half3 g = PaintF(guv);
                half gl = saturate(dot(g, half3(0.3, 0.55, 0.15)) * 1.6 - 0.55);
                col += g * gl * _Glow;

                // twinkling stars: small bright points flicker
                float2 cell = floor(i.uv * float2(640, 360));
                float r = h2(cell);
                // a star is a point brighter than its surroundings (compare with a blurred lookup), so big bright areas don't flicker
                half3 blur = lerp(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 5).rgb, SAMPLE_TEXTURE2D_LOD(_NextTex, sampler_NextTex, uv, 5).rgb, _Blend);
                half bright = saturate((dot(PaintF(uv), half3(0.33, 0.33, 0.33)) - dot(blur, half3(0.33, 0.33, 0.33))) * 3.0);
                col += bright * (0.5 + 0.5 * sin(t * (1.5 + r * 4.0) + r * 50.0)) * _Twinkle * 0.35;

                // light rays sweeping down
                float ray = pow(saturate(sin(i.uv.x * 18.0 + i.uv.y * 4.0 + sin(t * 0.15) * 0.6) * 0.5 + 0.5), 8.0) * smoothstep(0.2, 1.0, i.uv.y);
                col += _Tint.rgb * ray * _Rays * 0.35;

                // keep the play area calm
                float2 d = (i.uv - float2(0.5, 0.42)) * float2(1.6, 2.2);
                col *= 1.0 - _CenterDim * saturate(1.0 - dot(d, d));

                col *= lerp(half3(1, 1, 1), _Tint.rgb, 0.35) * _Strength;

                // fade into the sky at the edges so there is no visible border
                half edge = smoothstep(0.0, _EdgeFade, i.uv.x) * smoothstep(1.0, 1.0 - _EdgeFade, i.uv.x)
                          * smoothstep(0.0, _EdgeFade, i.uv.y) * smoothstep(1.0, 1.0 - _EdgeFade, i.uv.y);
                return half4(col, edge);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
