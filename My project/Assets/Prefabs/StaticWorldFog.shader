Shader "FOG/StaticWorldFog"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.24, 0.32, 0.36, 1)
        _FogDensity ("Density", Range(0, 0.5)) = 0.13
        _NoiseScale ("World Noise Scale", Range(0.02, 2)) = 0.35
        _FogEdgeFade ("Edge Fade (XYZ)", Vector) = (0.17, 0.17, 0.17, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "RenderType"="Transparent"
            "Queue"="Transparent+100"
            "DisableBatching"="True"
        }

        Pass
        {
            Name "WorldFog"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            // Use the back faces of the box so the fog also renders from inside it.
            Cull Front
            ZWrite Off
            // The sampled opaque depth clips the integrated volume, including walls.
            ZTest Always

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _FogDensity;
                float _NoiseScale;
                float4 _FogEdgeFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float FogHash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Smooth, stationary 3D noise; it never uses camera coordinates or time.
            float FogNoise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = lerp(FogHash(cell), FogHash(cell + float3(1, 0, 0)), f.x);
                float b = lerp(FogHash(cell + float3(0, 1, 0)), FogHash(cell + float3(1, 1, 0)), f.x);
                float c = lerp(FogHash(cell + float3(0, 0, 1)), FogHash(cell + float3(1, 0, 1)), f.x);
                float d = lerp(FogHash(cell + float3(0, 1, 1)), FogHash(cell + float3(1, 1, 1)), f.x);
                return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_FogDensity <= 0.00001)
                    return half4(0, 0, 0, 0);

                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    float depth = rawDepth;
                    float nearDepth = 1.0;
                    bool hasOpaque = rawDepth > 0.000001;
                #else
                    float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
                    float nearDepth = UNITY_NEAR_CLIP_VALUE;
                    bool hasOpaque = rawDepth < 0.999999;
                #endif

                float3 originWS = GetCameraPositionWS();
                // Also support the orthographic scene camera in the editor.
                if (unity_OrthoParams.w > 0.5)
                    originWS = ComputeWorldSpacePosition(uv, nearDepth, UNITY_MATRIX_I_VP);

                float3 rayWS = normalize(input.positionWS - originWS);
                float3 originOS = TransformWorldToObject(originWS);
                // Do not normalize the object-space ray: its parameter stays in world metres.
                float3 rayOS = mul((float3x3)GetWorldToObjectMatrix(), rayWS);
                float3 safeRay = lerp(-1.0, 1.0, step(0.0, rayOS)) * max(abs(rayOS), 0.000001);
                float3 a = (-0.5 - originOS) / safeRay;
                float3 b = ( 0.5 - originOS) / safeRay;
                float3 lo = min(a, b);
                float3 hi = max(a, b);
                float entry = max(0.0, max(lo.x, max(lo.y, lo.z)));
                float exit = min(hi.x, min(hi.y, hi.z));

                if (hasOpaque)
                {
                    float3 opaqueWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                    exit = min(exit, dot(opaqueWS - originWS, rayWS));
                }

                float lengthWS = exit - entry;
                if (lengthWS <= 0.0001)
                    return half4(0, 0, 0, 0);

                const int steps = 20;
                float stepLength = lengthWS / steps;
                float opticalDepth = 0.0;
                [loop]
                for (int i = 0; i < steps; ++i)
                {
                    float t = entry + (i + 0.5) * stepLength;
                    float3 pOS = originOS + rayOS * t;
                    float3 edgeDistance = 0.5 - abs(pOS);
                    float3 fadeDistance = edgeDistance / max(_FogEdgeFade.xyz, 0.0001);
                    float edge = smoothstep(0.0, 1.0, min(fadeDistance.x, min(fadeDistance.y, fadeDistance.z)));
                    float3 pWS = originWS + rayWS * t;
                    float cloud = FogNoise(pWS * _NoiseScale * float3(1.0, 1.6, 1.0));
                    float density = edge * lerp(0.35, 1.0, smoothstep(0.15, 0.85, cloud));
                    opticalDepth += density * _FogDensity * stepLength;
                }

                float opacity = 1.0 - exp(-opticalDepth);
                return half4(_FogColor.rgb, saturate(opacity * _FogColor.a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
