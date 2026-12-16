// Reeds and grass that sway in the wind. Lit by the main light (with its shadows), the ambient probe and fog, and
// nothing else, which keeps it cheap for the thousands of blades in the marsh.
// Mesh contract: uv.y runs 0 at a blade's base to 1 at its tip (how far it bends); uv.x is a per-blade random phase.
// The marsh weather (WeatherWindSway) adds a lean downwind and a livelier flutter through the globals _DH_WindSway
// (0 calm to 1 gale) and _DH_WindParams (direction x, direction z, speed, phase); with no weather both read 0.
Shader "DragonflyHunter/WindFoliage"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.30, 0.52, 0.22, 1)
        _TipColor ("Tip Color", Color) = (0.55, 0.68, 0.34, 1)
        _WindStrength ("Wind Strength (m at the tip)", Float) = 0.35
        _WindSpeed ("Wind Speed", Float) = 1.1
        _WindScale ("Gust Size (lower = bigger gusts)", Float) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            float _WindStrength;
            float _WindSpeed;
            float _WindScale;
        CBUFFER_END

        // Globals set every frame by the weather; not per material, so they stay outside the SRP Batcher buffer.
        float _DH_WindSway;
        float4 _DH_WindParams;

        // Tip lean, in multiples of _WindStrength, at full weather sway.
        #define WEATHER_LEAN 1.6
        // How much stronger the gust and flutter get at full weather sway.
        #define WEATHER_FLUTTER 1.0

        float3 ApplyWind(float3 positionWS, float2 uv)
        {
            float bend = uv.y * uv.y * _WindStrength;
            float t = _Time.y * _WindSpeed;
            float phase = uv.x * 6.2831853;
            // A slow gust rolling across the marsh, plus each blade's own flutter.
            float gust = sin(t + (positionWS.x + positionWS.z * 0.7) * _WindScale) * 0.6 + sin(t * 2.3 + phase) * 0.25;
            float3 offset = float3(gust, 0.0, gust * 0.45 + sin(t * 1.7 + phase) * 0.2);

            // Weather: the whole bed leans downwind, pulsing in waves that roll along the wind, and flutters harder.
            float sway = saturate(_DH_WindSway);
            float2 dir = _DH_WindParams.xy;
            dir /= max(length(dir), 1e-3);
            float along = positionWS.x * dir.x + positionWS.z * dir.y;
            float pulse = 0.65 + 0.35 * sin(_DH_WindParams.w - along * _WindScale * 2.0 + phase * 0.3);
            offset *= 1.0 + sway * WEATHER_FLUTTER;
            offset.xz += dir * (sway * WEATHER_LEAN * pulse);
            return positionWS + offset * bend;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, saturate(input.uv.y));
                // Blades are thin: light the side facing away from the sun a little too, so it is never black.
                half facing = abs(dot(normalWS, mainLight.direction)) * 0.75h + 0.25h;
                half3 direct = mainLight.color * (facing * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half3 color = albedo * (direct + SampleSH(normalWS));
                return half4(MixFog(color, input.fogFactor), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv));
            }

            half4 DepthFrag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
