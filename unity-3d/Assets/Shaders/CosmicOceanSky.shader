// CashWorld: Galaxy Raid - "cosmic ocean" sky (URP skybox).
// Deep water that fades from the abyss below to sapphire and violet above, with nebulas and galaxies
// glowing through the surface, twinkling stars, light rays swaying down, and rippling caustics near the top.
// Everything is procedural and animated. Use it as the scene skybox (Lighting > Environment > Skybox Material).
Shader "CashWorld/CosmicOceanSky"
{
    Properties
    {
        _Top ("Surface colour (top)", Color) = (0.34, 0.12, 0.58, 1)
        _Mid ("Water colour (middle)", Color) = (0.04, 0.16, 0.42, 1)
        _Deep ("Abyss colour (bottom)", Color) = (0.005, 0.015, 0.06, 1)
        _NebulaA ("Nebula colour A", Color) = (0.95, 0.30, 0.95, 1)
        _NebulaB ("Nebula colour B", Color) = (1.00, 0.72, 0.28, 1)
        _NebulaC ("Nebula colour C", Color) = (0.25, 0.75, 1.00, 1)
        _Nebula ("Nebula strength", Range(0, 3)) = 1.3
        _Stars ("Stars", Range(0, 3)) = 1.0
        _RayColor ("Light ray colour", Color) = (0.55, 0.80, 1.00, 1)
        _Rays ("Light rays", Range(0, 2)) = 0.8
        _Caustics ("Caustics", Range(0, 2)) = 0.7
        _Drift ("Drift speed", Range(0, 0.2)) = 0.025
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Mid, _Deep, _NebulaA, _NebulaB, _NebulaC, _RayColor;
                half _Nebula, _Stars, _Rays, _Caustics, _Drift;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            V vert(A v)
            {
                V o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float noise3(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash3(i + float3(0,0,0)), hash3(i + float3(1,0,0)), f.x),
                                 lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x),
                                 lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                float s = 0.0, a = 0.5;
                for (int i = 0; i < 5; i++) { s += a * noise3(p); p = p * 2.03 + 11.7; a *= 0.5; }
                return s;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                float t = _Time.y;

                // Water: abyss at the bottom of the screen, sapphire in the middle, violet light toward the surface
                half3 col = lerp(_Deep.rgb, _Mid.rgb, smoothstep(-0.55, 0.05, y));
                col = lerp(col, _Top.rgb, smoothstep(0.05, 0.6, y));

                // Nebulas and galaxies glowing through the water, strongest toward the top, drifting slowly
                float3 q = d * 2.2 + float3(t * _Drift, 0.0, t * _Drift * 0.6);
                float n = fbm(q);
                float n2 = fbm(d * 4.5 + n * 1.7 + float3(-t * _Drift * 1.3, t * _Drift, 0.0));
                float cloud = smoothstep(0.42, 0.82, n2) * smoothstep(-0.25, 0.45, y);
                half3 neb = lerp(_NebulaA.rgb, _NebulaB.rgb, smoothstep(0.35, 0.75, n));
                neb = lerp(neb, _NebulaC.rgb, smoothstep(0.55, 0.85, n2) * 0.6);
                col += neb * cloud * _Nebula * 0.55;
                // bright galaxy cores
                float core = pow(saturate(n2 - 0.55) * 2.2, 3.0) * smoothstep(-0.1, 0.5, y);
                col += (_NebulaB.rgb + 0.3) * core * _Nebula * 0.8;

                // Stars that twinkle, fading out into the deep water
                float3 cell = floor(d * 280.0);
                float h = hash3(cell);
                float star = step(0.9965, h) * (0.55 + 0.45 * sin(t * (2.0 + h * 4.0) + h * 60.0));
                col += star * _Stars * smoothstep(-0.35, 0.25, y) * (0.8 + 0.6 * cloud);

                // Light rays slanting down from the surface, swaying with the water
                float sx = d.x / max(0.2, d.z) + y * 0.35;
                float r1 = pow(saturate(sin(sx * 7.0 + sin(t * 0.18) * 0.35) * 0.5 + 0.5), 7.0);
                float r2 = pow(saturate(sin(sx * 12.0 - t * 0.22 + 1.3) * 0.5 + 0.5), 10.0);
                float rays = (r1 + r2 * 0.7) * smoothstep(-0.25, 0.55, y);
                col += _RayColor.rgb * rays * _Rays * 0.22;

                // Rippling caustic light near the surface
                float c1 = noise3(float3(d.x * 14.0 + t * 0.2, d.z * 14.0, t * 0.3));
                float c2 = noise3(float3(d.x * 22.0 - t * 0.15, d.z * 22.0 + 3.1, t * 0.25));
                float caust = pow(saturate(1.0 - abs(c1 - c2) * 4.0), 6.0);
                col += _RayColor.rgb * caust * smoothstep(0.25, 0.65, y) * _Caustics * 0.18;   // light shimmer

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
