// Style B insect wings: clear and mostly see-through, both sides drawn, with a thin-film sheen (teal to green) that
// rises at glancing angles (fresnel), a glint where a facet catches the key light, and darker veins and edges so
// the clear wing still has an outline. Lit by the main light and the ambient probe only.
//   Mesh contract for veins and outline: uv0 u runs root (0) to tip (1), v leading edge (0) to trailing edge (1), so the
//   outline is where u or v reaches 0 or 1. A mesh without uvs needs _Veins and _Edges at 0 (the mantis's wings).
Shader "DragonflyHunter/IridescentWing"
{
    Properties
    {
        _BaseColor ("Base Color (alpha = see-through)", Color) = (0.70, 0.74, 0.72, 0.30)
        _SheenColor ("Sheen Color", Color) = (0.30, 0.72, 0.78, 1)
        _SheenStrength ("Sheen Strength", Range(0, 2)) = 0.6
        _Glint ("Glint", Range(0, 4)) = 1.4
        _VeinColor ("Vein Color (alpha = vein strength)", Color) = (0.07, 0.08, 0.07, 0.85)
        _Veins ("Veins (0 none, 1 dragonfly)", Range(0, 1)) = 1
        _Edges ("Dark Outline (needs uvs)", Range(0, 1)) = 1
        _Diffuse ("Diffuse (how much the light tints the membrane)", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SheenColor;
                half _SheenStrength;
                half _Glint;
                half4 _VeinColor;
                half _Veins;
                half _Edges;
                half _Diffuse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // A thin line of width w (in uv) at position c, anti-aliased by the screen-space rate of change.
            half Line(float x, float c, float w)
            {
                float d = abs(x - c);
                float aa = max(fwidth(x), 1e-4);
                return 1.0 - smoothstep(w, w + aa * 1.5, d);
            }

            // The outline: near u or v = 0 or 1. Span is about three times the chord, so u distances count three times.
            half Outline(float2 uv)
            {
                float d = min(min(uv.y, 1.0 - uv.y), min(uv.x, 1.0 - uv.x) * 3.0);
                float aa = max(fwidth(d), 1e-4);
                return 1.0 - smoothstep(0.02, 0.02 + aa * 1.5, d);
            }

            half Veins(float2 uv)
            {
                // Long veins from root to tip: the thick costa on the leading edge, three more across the chord.
                half v = Line(uv.y, 0.04, 0.03);
                v = max(v, Line(uv.y, 0.22, 0.008) * 0.8);
                v = max(v, Line(uv.y, 0.42, 0.007) * 0.7);
                v = max(v, Line(uv.y, 0.64, 0.006) * 0.55);
                // Fine cross veins, denser toward the tip.
                float cells = uv.x * (10.0 + 6.0 * uv.x);
                v = max(v, Line(frac(cells), 0.5, 0.035) * 0.35 * smoothstep(0.08, 0.2, uv.x));
                // The pterostigma: a small dark cell on the leading edge near the tip.
                half stigma = step(0.84, uv.x) * step(uv.x, 0.91) * step(uv.y, 0.1);
                return max(v, stigma);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Each facet flat, turned to face the viewer, so both sides of the thin wing light alike.
                float3 n = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                if (dot(n, v) < 0.0) n = -n;
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndv, 3.0h);
                // Thin film: the tint wanders between teal and green with the viewing angle.
                half3 film = lerp(_SheenColor.rgb, _SheenColor.rgb * half3(0.55h, 1.1h, 0.6h), 0.5h + 0.5h * sin(ndv * 9.0h));
                half3 lit = light.color * (light.shadowAttenuation * (0.35h + 0.65h * abs(dot(n, light.direction))));
                half3 ambient = SampleSH(n);
                // The membrane itself barely takes the light: it is glass, not paper.
                half3 color = _BaseColor.rgb * (lit + ambient) * _Diffuse;
                color += film * (_SheenStrength * (0.04h + fresnel * 1.4h)) * (lit + ambient);
                half3 h = normalize(light.direction + v);
                color += light.color * (_Glint * pow(saturate(dot(n, h)), 48.0h) * light.shadowAttenuation);
                half alpha = saturate(_BaseColor.a * 0.6h + fresnel * 0.4h);

                // Veins and the outline: dark lines that stay visible against the bright marsh.
                half vein = saturate(max(Veins(input.uv) * _Veins, Outline(input.uv) * _Edges));
                half3 veinColor = _VeinColor.rgb * (0.4h + 0.6h * (lit + ambient));
                color = lerp(color, veinColor, vein * _VeinColor.a);
                alpha = lerp(alpha, max(alpha, _VeinColor.a), vein);
                return half4(MixFog(color, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
