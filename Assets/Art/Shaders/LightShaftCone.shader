// Style B's fake light shafts: additive, faceted cones (LowPolyMesh.ShaftCone) standing on the sun's beam axis. URP
// has no volumetric light, so the "god rays" of the concepts are these. Each facet glows by how squarely it faces the
// camera, so the cone's silhouette fades out softly and the faceting shows inside it; the beam fades in from its foot
// and out toward the top, and where it meets the ground or a plant it fades over _SoftDepth metres instead of cutting
// a hard line. LightShafts sets _BaseColor per shaft (rgb the light, a how strongly it shows) through a property block.
Shader "DragonflyHunter/LightShaftCone"
{
    Properties
    {
        _BaseColor ("Color (alpha = strength)", Color) = (1, 0.95, 0.8, 0.1)
        _EdgePower ("Edge Softness", Range(0.5, 4)) = 1.6
        _SoftDepth ("Soft Intersection (m)", Range(0.01, 4)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _EdgePower;
                half _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = abs(dot(normalize(input.normalWS), v));
                half edge = pow(facing, _EdgePower);
                half along = smoothstep(0.0h, 0.22h, input.uv.y) * smoothstep(0.0h, 0.4h, 1.0h - input.uv.y);

                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragEye = -TransformWorldToView(input.positionWS).z;
                half soft = saturate((sceneEye - fragEye) / max(_SoftDepth, 1e-3));

                half3 color = _BaseColor.rgb * (_BaseColor.a * edge * along * soft);
                // Additive: fog fades the beam toward nothing, not toward the fog colour.
                color = MixFogColor(color, half3(0, 0, 0), input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
