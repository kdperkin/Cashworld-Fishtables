// CashWorld: Galaxy Raid - planet rings (flat disc, uv.x = 0 inner edge .. 1 outer edge).
Shader "CashWorld/CosmicRing"
{
    Properties
    {
        _ColorA ("Ring colour A", Color) = (0.9, 0.75, 0.5, 1)
        _ColorB ("Ring colour B", Color) = (0.6, 0.45, 0.3, 1)
        _Seed ("Seed", Float) = 1
        _Haze ("Water haze colour", Color) = (0.05, 0.15, 0.40, 1)
        _HazeAmt ("Water haze", Range(0, 1)) = 0.3
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-49" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _Haze;
                half _Seed, _HazeAmt, _Fade;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.positionCS = TransformObjectToHClip(a.positionOS.xyz); o.uv = a.uv; return o; }

            float h1(float x) { return frac(sin(x * 127.1 + _Seed * 31.7) * 43758.5453); }
            float n1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(h1(i), h1(i + 1), f); }

            half4 frag(V i) : SV_Target
            {
                float r = i.uv.x;
                float bands = n1(r * 40.0) * 0.6 + n1(r * 110.0) * 0.4;
                float gap = smoothstep(0.02, 0.0, abs(r - 0.62)) ;                  // the big gap
                float edge = smoothstep(0.0, 0.08, r) * smoothstep(1.0, 0.85, r);
                float a = edge * (0.35 + bands * 0.6) * (1.0 - gap * 0.9);
                half3 col = lerp(_ColorB.rgb, _ColorA.rgb, bands);
                col = lerp(col, _Haze.rgb, _HazeAmt);
                return half4(col, a * _Fade);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
