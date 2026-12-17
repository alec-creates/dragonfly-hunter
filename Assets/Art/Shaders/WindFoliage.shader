// Reeds and grass that sway in the wind. Lit by the main light (with its shadows), the ambient probe and fog, and
// nothing else, which keeps it cheap for the thousands of blades in the marsh.
// Mesh contract: uv.y runs 0 at a blade's base to 1 at its tip (how far it bends); uv.x is a per-blade random phase.
// The marsh weather (WeatherWindSway) adds a lean downwind and a livelier flutter through the globals _DH_WindSway
// (0 calm to 1 gale), _DH_WindParams (direction x, direction z, speed, phase) and _DH_Rain (0 to 1); with no weather
// all read 0. How far each material leans in a storm is per material: calm sway stays gentle, a gale or a downpour
// bends it clearly. Every offset is sideways (never down) and capped by _MaxBend, so short plants never fold into
// the ground.
// Style B: _Facet lights each triangle flat (its normal from screen-space derivatives, so a bending blade keeps
// sharp facets for free), _BaseShade darkens toward the base like ambient occlusion inside a clump, and _Cull lets a
// one-sided folded blade show both faces.
// _DH_ReedFrom / _DH_ReedTo (globals; xyz the close chase camera and its creature, w the corridor's radius at each
// end, from.w 0 off) part the blades in the corridor between them: each bends smoothly aside and down from its root,
// so the reeds never wall off the player and nothing is cut or dithered. Every pass bends the same, so the shadows
// follow the parted blades.
// _ClearSight (per material, 1 for broad leaves: skunk cabbage, arrowhead, fern fronds) also hides what a bend cannot
// move far enough: a leaf wider than the corridor. Its pixels inside the camera-to-creature line of sight (a 3D tube of
// the same radii) and right in front of the lens are dithered out, so the creature is never behind a leaf. Shadows stay.
// Blades close to that camera also lose their dark base, so the bed around a close camera is not a black wall.
Shader "DragonflyHunter/WindFoliage"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.30, 0.52, 0.22, 1)
        _TipColor ("Tip Color", Color) = (0.55, 0.68, 0.34, 1)
        _WindStrength ("Wind Strength (m at the tip)", Float) = 0.35
        _WindSpeed ("Wind Speed", Float) = 1.1
        _WindScale ("Gust Size (lower = bigger gusts)", Float) = 0.06
        _StormLean ("Storm Lean (m at the tip, full gale)", Float) = 0.55
        _StormFlutter ("Storm Flutter (extra sway, x calm)", Float) = 1.0
        _RainStir ("Rain Stir (how much a downpour alone sways it, 0-1)", Range(0, 1)) = 0.35
        _MaxBend ("Max Tip Travel (m; keep under the plant's height)", Float) = 0.9
        _Facet ("Facet (flat-shaded triangles, 0-1)", Range(0, 1)) = 1
        _BaseShade ("Base Shade (brightness at the base, 0-1)", Range(0, 1)) = 0.55
        _ClearSight ("Clear Line of Sight (broad leaves 1: hidden between a close camera and its creature)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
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
            float _StormLean;
            float _StormFlutter;
            float _RainStir;
            float _MaxBend;
            half _Facet;
            half _BaseShade;
            half _ClearSight;
            float _Cull;
        CBUFFER_END

        // The normal used for lighting: the mesh's, or the triangle's own when faceted.
        float3 FacetNormal(float3 normalWS, float3 positionWS)
        {
            float3 flat = normalize(cross(ddy(positionWS), ddx(positionWS)));
            return normalize(lerp(normalize(normalWS), flat, _Facet));
        }

        // Globals set every frame by the weather; not per material, so they stay outside the SRP Batcher buffer.
        float _DH_WindSway;
        float4 _DH_WindParams;
        float _DH_Rain;
        float4 _DH_ReedFrom;
        float4 _DH_ReedTo;

        // Bends a blade out of the corridor between a close chase camera and its creature (see _DH_ReedFrom); its root
        // stays put and the bend grows toward the tip, so the blade leans aside like one pushed by the camera.
        float3 PartReeds(float3 positionWS, float2 uv)
        {
            if (_DH_ReedFrom.w <= 0.0) return positionWS;
            float2 a = _DH_ReedFrom.xz;
            float2 ab = _DH_ReedTo.xz - a;
            float len2 = max(dot(ab, ab), 1e-4);
            float t = saturate(dot(positionWS.xz - a, ab) / len2);
            float2 off = positionWS.xz - (a + ab * t);
            float d = length(off);
            float radius = max(lerp(_DH_ReedFrom.w, _DH_ReedTo.w, t), 1e-3);
            float inside = saturate(1.0 - d / radius);
            inside = inside * inside * (3.0 - 2.0 * inside);
            // Fade out past the creature, so the blades round it and behind it keep standing.
            inside *= 1.0 - smoothstep(0.85, 1.0, dot(positionWS.xz - a, ab) / len2);
            if (inside <= 0.0) return positionWS;
            float2 side = d > 1e-3 ? off / d : float2(-ab.y, ab.x) * rsqrt(len2);
            float bend = saturate(uv.y);
            // Below the line of sight a blade is no wall: only what rises above it is bent down and away.
            float sight = lerp(_DH_ReedFrom.y, _DH_ReedTo.y, t);
            float above = max(positionWS.y - (sight - radius), 0.0);
            positionWS.xz += side * (radius * 1.3 * inside * bend);
            positionWS.y -= above * 0.6 * inside * bend;
            return positionWS;
        }

        // 0 far from a close chase camera, 1 right at it (within about two corridor radii): used to lift the dark bed
        // around the lens.
        half NearCamera(float3 positionWS)
        {
            if (_DH_ReedFrom.w <= 0.0) return 0.0h;
            float d = distance(positionWS, _DH_ReedFrom.xyz);
            return (half)saturate(1.0 - d / (_DH_ReedFrom.w * 2.2));
        }

        // Broad leaves (_ClearSight) inside the line of sight from a close chase camera to its creature, or right in front
        // of the lens, are dithered out (see the header). Call from every pass that writes colour or depth for the view.
        void ClipSight(float3 positionWS, float2 pixel)
        {
            if (_ClearSight <= 0.0 || _DH_ReedFrom.w <= 0.0) return;
            float3 a = _DH_ReedFrom.xyz;
            float3 ab = _DH_ReedTo.xyz - a;
            float len2 = max(dot(ab, ab), 1e-4);
            float along = dot(positionWS - a, ab) / len2;
            float t = saturate(along);
            float d = distance(positionWS, a + ab * t);
            float radius = max(lerp(_DH_ReedFrom.w, _DH_ReedTo.w, t), 1e-3) * 1.15;
            float inside = saturate((1.0 - d / radius) * 3.0);
            // Stop short of the creature, so the leaves it sits on or behind stay.
            inside *= 1.0 - smoothstep(0.8, 0.95, along);
            // Anything within half a corridor radius of the lens goes too, whichever way it lies.
            inside = max(inside, saturate((1.0 - distance(positionWS, a) / max(_DH_ReedFrom.w * 0.6, 0.15)) * 3.0));
            float noise = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
            clip(noise - inside * _ClearSight);
        }

        float3 ApplyWind(float3 positionWS, float2 uv)
        {
            float bend = uv.y * uv.y;
            float t = _Time.y * _WindSpeed;
            float phase = uv.x * 6.2831853;
            // A slow gust rolling across the marsh, plus each blade's own flutter.
            float gust = sin(t + (positionWS.x + positionWS.z * 0.7) * _WindScale) * 0.6 + sin(t * 2.3 + phase) * 0.25;
            float2 offset = float2(gust, gust * 0.45 + sin(t * 1.7 + phase) * 0.2) * _WindStrength;

            // Weather: a gale, or a downpour on its own, leans the whole bed downwind in waves that roll along the wind,
            // and makes it flutter harder.
            float storm = saturate(max(_DH_WindSway, _DH_Rain * _RainStir));
            float2 dir = _DH_WindParams.xy;
            dir /= max(length(dir), 1e-3);
            float along = positionWS.x * dir.x + positionWS.z * dir.y;
            float pulse = 0.65 + 0.35 * sin(_DH_WindParams.w - along * _WindScale * 2.0 + phase * 0.3);
            offset *= 1.0 + storm * _StormFlutter;
            offset += dir * (storm * _StormLean * pulse);

            // Sideways only, and never further than _MaxBend at the tip, so nothing folds flat into the ground.
            float travel = length(offset);
            offset *= min(1.0, max(_MaxBend, 0.0) / max(travel, 1e-4));
            return PartReeds(positionWS + float3(offset.x, 0.0, offset.y) * bend, uv);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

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
                ClipSight(input.positionWS, input.positionCS.xy);
                float3 normalWS = FacetNormal(input.normalWS, input.positionWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, saturate(input.uv.y));
                // Close to a chase camera the base shading eases off, so the nearest blades are not a black wall.
                half near = NearCamera(input.positionWS);
                albedo *= lerp(lerp(_BaseShade, 1.0h, near * 0.6h), 1.0h, saturate(input.uv.y * 1.6h));
                // Blades are thin: light the side facing away from the sun a little too, so it is never black.
                half facing = abs(dot(normalWS, mainLight.direction)) * 0.75h + 0.25h;
                half3 direct = mainLight.color * (facing * mainLight.shadowAttenuation * mainLight.distanceAttenuation);
                half3 color = albedo * (direct + SampleSH(normalWS) * (1.0h + near * 0.5h));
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            DepthVaryings DepthVert(Attributes input)
            {
                DepthVaryings output;
                output.positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target
            {
                ClipSight(input.positionWS, input.positionCS.xy);
                return 0;
            }
            ENDHLSL
        }

        // So SSAO darkens the reed beds too.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag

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
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz), input.uv);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 DepthNormalsFrag(Varyings input) : SV_Target
            {
                ClipSight(input.positionWS, input.positionCS.xy);
                float3 normalWS = FacetNormal(input.normalWS, input.positionWS);
                // Face the camera, so a blade seen from behind still occludes sensibly.
                float3 toEye = GetWorldSpaceViewDir(input.positionWS);
                if (dot(normalWS, toEye) < 0.0) normalWS = -normalWS;
                return half4(normalWS, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
