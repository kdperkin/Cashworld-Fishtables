// CashWorld: Galaxy Raid - far-away planets and their rings, seen through the cosmic ocean.
// Surfaces are drawn procedurally (no textures), lit from one side, with a glowing atmosphere rim and a
// water haze so they sit far back behind the characters. _Fade lets backgrounds cross-fade.
Shader "CashWorld/CosmicPlanet"
{
    Properties
    {
        _ColorA ("Colour A (dark)", Color) = (0.20, 0.10, 0.05, 1)
        _ColorB ("Colour B (mid)", Color) = (0.85, 0.55, 0.25, 1)
        _ColorC ("Colour C (light / glow)", Color) = (1.00, 0.90, 0.70, 1)
        _Atmo ("Atmosphere colour", Color) = (0.60, 0.80, 1.00, 1)
        _Style ("Style 0 gas, 1 rocky, 2 lava, 3 ice", Float) = 0
        _Seed ("Seed", Float) = 1
        _Haze ("Water haze colour", Color) = (0.05, 0.15, 0.40, 1)
        _HazeAmt ("Water haze", Range(0, 1)) = 0.3
        _LightDir ("Light direction", Vector) = (-0.5, 0.6, -0.6, 0)
        _Fade ("Fade", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite On

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _ColorC, _Atmo, _Haze, _LightDir;
                half _Style, _Seed, _HazeAmt, _Fade;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; };

            V vert(A a)
            {
                V o;
                float3 ws = TransformObjectToWorld(a.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.p = normalize(a.positionOS.xyz);
                o.n = TransformObjectToWorldNormal(a.normalOS);
                o.v = GetWorldSpaceViewDir(ws);
                return o;
            }

            float h3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h3(i), h3(i + float3(1,0,0)), f.x), lerp(h3(i + float3(0,1,0)), h3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h3(i + float3(0,0,1)), h3(i + float3(1,0,1)), f.x), lerp(h3(i + float3(0,1,1)), h3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 p) { float s = 0, a = 0.5; for (int i = 0; i < 5; i++) { s += a * n3(p); p = p * 2.07 + 5.3; a *= 0.5; } return s; }

            half4 frag(V i) : SV_Target
            {
                float3 p = i.p + _Seed * 3.17;
                float3 N = normalize(i.n), Vd = normalize(i.v), L = normalize(_LightDir.xyz);
                half3 col; half glow = 0;
                int style = (int)round(_Style);
                if (style == 0)          // gas giant: swirling bands
                {
                    float w = fbm(p * 2.5) * 1.6;
                    float t = i.p.y * 9.0 + w + sin(i.p.y * 23.0 + w * 3.0) * 0.35;
                    float b = sin(t) * 0.5 + 0.5, b2 = sin(t * 2.3 + 1.7) * 0.5 + 0.5;
                    col = lerp(_ColorA.rgb, _ColorB.rgb, b);
                    col = lerp(col, _ColorC.rgb, b2 * b2 * 0.6);
                    // a storm spot
                    float spot = smoothstep(0.22, 0.0, length((i.p - normalize(float3(0.6, -0.25, -0.75))) * float3(1, 2.2, 1)));
                    col = lerp(col, _ColorC.rgb * 1.1, spot * 0.8);
                }
                else if (style == 1)     // rocky / ocean world
                {
                    float n = fbm(p * 3.0);
                    col = n < 0.5 ? lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.3, 0.5, n)) : lerp(_ColorB.rgb, _ColorC.rgb, smoothstep(0.5, 0.75, n));
                    float clouds = smoothstep(0.55, 0.8, fbm(p * 4.0 + 9.0));
                    col = lerp(col, half3(1, 1, 1), clouds * 0.55);
                }
                else if (style == 2)     // lava world: dark crust with glowing cracks
                {
                    float n = fbm(p * 3.2);
                    col = lerp(_ColorA.rgb, _ColorB.rgb, smoothstep(0.35, 0.7, n));
                    float crack = 1.0 - smoothstep(0.0, 0.045, abs(fbm(p * 5.0 + 2.0) - 0.5));
                    glow = crack;
                }
                else                     // ice world: pale with streaks
                {
                    float n = fbm(p * 4.0);
                    float streak = sin(i.p.y * 30.0 + n * 8.0) * 0.5 + 0.5;
                    col = lerp(_ColorA.rgb, _ColorB.rgb, n);
                    col = lerp(col, _ColorC.rgb, streak * streak * 0.5);
                }

                float ndl = dot(N, L);
                float shade = smoothstep(-0.25, 0.7, ndl) * 0.95 + 0.06;
                col *= shade;
                col += _ColorC.rgb * glow * 1.8;                       // lava glows on the night side too
                float fres = pow(1.0 - saturate(dot(N, Vd)), 3.0);
                col += _Atmo.rgb * fres * (0.35 + saturate(ndl + 0.3)) * 1.2;
                col = lerp(col, _Haze.rgb, _HazeAmt);
                return half4(col, _Fade);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
