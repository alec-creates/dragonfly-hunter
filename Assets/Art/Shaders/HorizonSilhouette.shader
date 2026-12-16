// Distant hills and treeline: flat, unlit silhouettes coloured by MarshSky.cs. Each layer fades toward the haze (the
// fog colour) by its own _Haze, and its base fades fully into the haze so it rises out of the fogged ground. Parts in
// front of the sun or moon pick up a faint glow. With _GroundMode on it draws the far ground instead: a flat plain in
// the ground colour under the scene's own fog. Opaque, no lighting, no shadows.
Shader "DragonflyHunter/HorizonSilhouette"
{
    Properties
    {
        _Haze ("Haze (0 crisp, 1 lost in the haze)", Range(-0.5, 1)) = 0.4
        _GroundMode ("Ground Mode", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+50" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Haze;
            float _GroundMode;
            float _Cull;
        CBUFFER_END

        // Set globally by MarshSky.cs.
        half4 _DH_SilhouetteColor;
        half4 _DH_HazeColor;
        float4 _DH_GlowDir;
        half4 _DH_GlowColor;
        half4 _DH_GroundColor;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "Silhouette"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float height : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.height = input.uv.y;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (_GroundMode > 0.5)
                {
                    return half4(MixFog(_DH_GroundColor.rgb, input.fogFactor), 1.0);
                }
                float3 view = normalize(input.positionWS - GetCameraPositionWS());
                // Aerial perspective: the base sits deep in the haze, the tops stand out against the sky.
                float baseHaze = 1.0 - smoothstep(0.0, 0.55, input.height);
                float haze = saturate(_Haze + (1.0 - saturate(_Haze)) * baseHaze * 0.85);
                float3 color = lerp(_DH_SilhouetteColor.rgb, _DH_HazeColor.rgb, haze);
                float facing = saturate(dot(view, normalize(_DH_GlowDir.xyz)));
                color += _DH_GlowColor.rgb * pow(facing, 12.0) * (0.35 + 0.65 * input.height);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull [_Cull]
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            DepthVaryings DepthVert(Attributes input)
            {
                DepthVaryings output = (DepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
