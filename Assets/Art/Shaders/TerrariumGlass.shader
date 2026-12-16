// The terrarium glass round a generated marsh. Invisible from afar: only the patch of glass within _GlassFadeIn metres
// of _GlassViewer (the player's own bug, set every frame by TerrariumGlassWall) shows, as a faint tint, a sky
// reflection that grows at grazing angles, and slow diagonal shimmer bands.
// Mesh contract: uv is in metres along the wall (x) and up it (y), so the bands keep one size on every wall.
Shader "DragonflyHunter/TerrariumGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.78, 0.90, 0.94, 1)
        _Opacity ("Opacity Face On", Range(0, 1)) = 0.12
        _Reflection ("Reflection", Range(0, 1)) = 0.55
        _ShimmerSpeed ("Shimmer Speed", Float) = 0.6
        _BandScale ("Shimmer Band Size (lower = wider)", Float) = 0.45
        _GlassFadeIn ("Fade In Distance (set by script)", Float) = 5
        _GlassViewer ("Viewer Position (set by script)", Vector) = (0, -1000, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Opacity;
                half _Reflection;
                float _ShimmerSpeed;
                float _BandScale;
                float _GlassFadeIn;
                float4 _GlassViewer;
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
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float near = 1.0 - smoothstep(0.0, max(_GlassFadeIn, 0.001), distance(input.positionWS, _GlassViewer.xyz));
                if (near <= 0.0) discard;

                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 normal = normalize(input.normalWS);
                normal = dot(normal, view) < 0.0 ? -normal : normal;
                half fresnel = pow(1.0h - saturate(dot(normal, view)), 4.0h);

                float wave = sin((input.uv.x * 0.8 + input.uv.y * 0.45) * _BandScale * 6.2831853 + _Time.y * _ShimmerSpeed);
                half bands = pow(saturate(wave * 0.5 + 0.5), 10.0);

                half3 reflection = GlossyEnvironmentReflection(reflect(-view, normal), 0.05h, 1.0h);
                // A sun glint off the pane, so glass face on still catches the light.
                Light sun = GetMainLight();
                half glint = pow(saturate(dot(normal, normalize(sun.direction + view))), 48.0h);

                half3 color = lerp(_Tint.rgb, reflection, _Reflection) + bands * 0.45h + glint * sun.color;
                half alpha = near * saturate(_Opacity + fresnel * 0.5h + bands * 0.25h + glint * 0.6h);
                return half4(MixFog(color, input.fogFactor), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
