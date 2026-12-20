// Style B pond water: a see-through, semi-realistic surface for the low-poly marsh. One forward pass, no shadow
// caster and no depth pass, so it never casts shadows or hides what is under it from the haze.
//  - Ripples: _RippleMap (a tiling normal map) read twice in world X/Z at two scales, scrolling in two directions with
//    the second layer turned, so the surface shimmers instead of sliding one way. _RippleStrength (0-1, set every
//    frame by WaterSurface) calms them as the light drains at dusk and night.
//  - Glints: the main light's specular, so they follow MarshDayCycle's key light: high and white at midday, low and
//    gold at dusk, small and blue-white from the moon at night, and gone once the light is below the horizon.
//    _Smoothness is how tight they are (1 a pin-point, 0 a broad sheen).
//  - Fresnel: at shallow angles the water reflects the sky (the ambient probe, which MarshDayCycle tints) blending to
//    the fog colour toward the horizon; looking straight down it shows the pond's own tint, deeper toward the middle.
//  - Shore: vertex colour alpha is how far in from the shore a vertex is (0 shoreline, 1 centre, see WaterGridMesh).
//    The water fades out over the last _ShoreFade of that, so it melts into the mud with no hard rim.
// Mesh contract: flat, facing up, vertex colour alpha as above (a mesh with no colours reads as deep water throughout).
Shader "DragonflyHunter/MarshWater"
{
    Properties
    {
        _BaseColor ("Water Tint (alpha = opacity looking straight down)", Color) = (0.20, 0.38, 0.40, 0.86)
        _DepthDarken ("Deep Water Brightness (x tint at the centre)", Range(0, 1)) = 0.55
        _ShallowClear ("Shallow Clarity (opacity x at the shore)", Range(0, 1)) = 0.55
        [NoScaleOffset][Normal] _RippleMap ("Ripple Normal Map", 2D) = "bump" {}
        _RippleBump ("Ripple Depth", Range(0, 2)) = 0.22
        _RippleStrength ("Ripple Strength (set by WaterSurface)", Range(0, 1)) = 1
        _RippleScaleA ("Ripple A Tiles per Metre", Float) = 0.09
        _RippleScaleB ("Ripple B Tiles per Metre", Float) = 0.27
        _RippleSpeedA ("Ripple A Drift (tiles/s, xy)", Vector) = (0.012, 0.007, 0, 0)
        _RippleSpeedB ("Ripple B Drift (tiles/s, xy)", Vector) = (-0.009, 0.015, 0, 0)
        _Smoothness ("Glint Tightness", Range(0, 1)) = 0.9
        _GlintStrength ("Glint Strength", Float) = 2
        _SheenStrength ("Broad Sheen Strength", Float) = 0.05
        _Reflection ("Sky Reflection", Range(0, 1)) = 0.85
        _FresnelMin ("Reflection Looking Straight Down", Range(0, 1)) = 0.04
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 5
        _ShoreFade ("Shore Fade (share of the way in)", Range(0.01, 1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RippleMap);
            SAMPLER(sampler_RippleMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _DepthDarken;
                half _ShallowClear;
                half _RippleBump;
                half _RippleStrength;
                float _RippleScaleA;
                float _RippleScaleB;
                float4 _RippleSpeedA;
                float4 _RippleSpeedB;
                half _Smoothness;
                half _GlintStrength;
                half _SheenStrength;
                half _Reflection;
                half _FresnelMin;
                half _FresnelPower;
                half _ShoreFade;
            CBUFFER_END

            // The second ripple layer is turned by this much (radians), so its waves never line up with the first.
            #define RIPPLE_B_TURN 0.61

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half inside : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.inside = input.color.a;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // The rippled surface normal in world space: two scrolling layers in world X/Z, blended (whiteout).
            float3 RippleNormal(float2 xz)
            {
                float t = _Time.y;
                half3 a = UnpackNormalScale(SAMPLE_TEXTURE2D(_RippleMap, sampler_RippleMap, xz * _RippleScaleA + t * _RippleSpeedA.xy), _RippleBump);

                float c = cos(RIPPLE_B_TURN);
                float s = sin(RIPPLE_B_TURN);
                float2 turned = float2(c * xz.x - s * xz.y, s * xz.x + c * xz.y);
                half3 b = UnpackNormalScale(SAMPLE_TEXTURE2D(_RippleMap, sampler_RippleMap, turned * _RippleScaleB + t * _RippleSpeedB.xy), _RippleBump * 0.8h);
                // Turn layer B's slope back into world axes.
                half2 bWorld = half2(c * b.x + s * b.y, -s * b.x + c * b.y);

                half3 n = half3(a.xy + bWorld, a.z * b.z);
                n.xy *= _RippleStrength;
                n = normalize(n);
                // Tangent space here is world X (tangent), world Z (bitangent), world up (normal).
                return float3(n.x, n.z, n.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = RippleNormal(input.positionWS.xz);
                float3 viewWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half inside = saturate(input.inside);
                half deep = smoothstep(0.0h, 1.0h, inside);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lightColor = light.color * light.shadowAttenuation;
                // No glints, and no direct light on the water, once the key light is below the horizon.
                half lightUp = saturate(light.direction.y * 4.0h);

                // The pond's own colour, darker toward the middle where it is deep.
                half3 tint = _BaseColor.rgb * lerp(1.0h, _DepthDarken, deep);
                half3 body = tint * (SampleSH(half3(0, 1, 0)) + lightColor * saturate(light.direction.y) * 0.35h);

                // Sky reflection: the ambient probe in the reflected direction, sliding to the fog colour at the horizon.
                float3 reflected = reflect(-viewWS, normalWS);
                half horizon = 1.0h - saturate(reflected.y * 3.0h);
                half3 sky = lerp(SampleSH(reflected), unity_FogColor.rgb, horizon * 0.6h);
                half facing = saturate(dot(normalWS, viewWS));
                half fresnel = (_FresnelMin + (1.0h - _FresnelMin) * pow(1.0h - facing, _FresnelPower)) * _Reflection;

                // Glints: a tight highlight plus a broad sheen round it, in the key light's own colour.
                float3 halfDir = normalize(light.direction + viewWS);
                half nh = saturate(dot(normalWS, halfDir));
                half power = exp2(_Smoothness * 10.0h + 1.0h);
                half3 glint = lightColor * lightUp * (pow(nh, power) * _GlintStrength + pow(nh, power * 0.08h) * _SheenStrength);

                half3 color = lerp(body, sky, fresnel) + glint;

                half shore = smoothstep(0.0h, _ShoreFade, inside);
                half opacity = _BaseColor.a * lerp(_ShallowClear, 1.0h, deep);
                half alpha = lerp(opacity, 1.0h, fresnel);
                alpha = saturate(alpha + dot(glint, half3(0.3h, 0.59h, 0.11h))) * shore;
                return half4(MixFog(color, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
