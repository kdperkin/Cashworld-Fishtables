// CashWorld: Galaxy Raid - hyperspace / portal jump used when the background changes.
// Light streaks rush outward from a dark centre (warm orange on the left, electric blue on the right).
// _Intensity 0..1 drives everything: at 0 it is invisible, at 1 it hides the old world completely.
// It sits between the backdrop and the characters, so the fish keep swimming in front of it.
Shader "CashWorld/WarpTunnel"
{
    Properties
    {
        _Intensity ("Intensity", Range(0, 1)) = 0
        _WarmColor ("Warm streaks (left)", Color) = (1.0, 0.55, 0.15, 1)
        _CoolColor ("Cool streaks (right)", Color) = (0.15, 0.6, 1.0, 1)
        _Streaks ("Streak count", Float) = 260
        _Speed ("Rush speed", Float) = 2.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha      // premultiplied: can both cover the background and add light
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WarmColor, _CoolColor;
                half _Intensity, _Streaks, _Speed;
                float _Travel;   // set by script: how far we have flown (keeps the rush smooth as speed changes)
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A a) { V o; o.positionCS = TransformObjectToHClip(a.positionOS.xyz); o.uv = a.uv; return o; }

            float h1(float x) { return frac(sin(x * 91.3458) * 47453.5453); }

            half4 frag(V i) : SV_Target
            {
                if (_Intensity <= 0.001) return 0;
                float2 p = (i.uv - 0.5) * float2(1.78, 1.0);
                float r = length(p);
                float ang = atan2(p.y, p.x);                    // -pi..pi
                float a01 = ang / (2.0 * PI) + 0.5;

                // streak lanes around the circle; each lane has its own speed, length and brightness
                float lane = floor(a01 * _Streaks);
                float lf = frac(a01 * _Streaks);
                float seed = h1(lane);
                float width = smoothstep(0.5, 0.0, abs(lf - 0.5)) ;
                width = pow(width, 3.0);
                float speed = 0.6 + seed * 1.4;
                // dashes moving outward along the lane; log radius makes them stretch as they near the edge
                float d = log(r + 0.02) * 1.6 - _Travel * speed + seed * 13.0;
                float len = 0.35 + 0.5 * h1(lane + 1.9);       // long and short streaks
                float dash = smoothstep(0.0, 0.15, frac(d)) * smoothstep(len, len * 0.5, frac(d));
                float lit = step(0.42, h1(lane + 3.3));          // about half the lanes are empty: dark gaps like real light-speed
                float bright = width * dash * lit * (0.3 + 0.7 * h1(lane + 7.1));
                bright *= smoothstep(0.04, 0.35, r);           // the dark hole in the middle

                // warm on the left, cool on the right, mixed at top and bottom
                float side = saturate(0.5 - cos(ang) * 0.5);    // 1 = left, 0 = right
                half3 streakCol = lerp(_CoolColor.rgb, _WarmColor.rgb, smoothstep(0.25, 0.75, side));
                streakCol = lerp(streakCol, half3(1, 1, 1), pow(bright, 4.0) * 0.6);   // white-hot cores

                // soft glow of the tunnel walls, and a dark core
                half3 glow = streakCol * smoothstep(0.15, 1.0, r) * 0.12;
                half3 col = streakCol * bright * 2.2 + glow;

                float k = _Intensity;
                float cover = saturate(k * 1.25);              // how much of the old world is hidden
                col *= k;
                return half4(col, cover);                      // premultiplied: dark tunnel over the backdrop + light
            }
            ENDHLSL
        }
    }
    Fallback Off
}
