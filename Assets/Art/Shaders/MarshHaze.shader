// Style B's low haze: a full-screen pass (URP Full Screen Pass Renderer Feature, before post-processing) that blends
// a height fog over the scene from the depth buffer. Thick at the ground and thinning with height, warm where it
// faces the key light (the "volumetric" glow of the concepts) and cooler elsewhere. Under water it turns into an even
// murk round the camera. One texture read per pixel, no ray marching.
// Driven by globals that MarshHaze sets every frame; with no MarshHaze in the scene the density is 0 and the pass
// leaves the image alone.
//   _DH_HazeParams     x density at the base, y falloff per metre, z base height, w max cover
//   _DH_HazeColor      rgb the haze away from the light
//   _DH_HazeGlow       rgb the haze toward the light (already scaled by scatter)
//   _DH_HazeLightDir   xyz unit vector toward the key light
//   _DH_HazeWater      x 0 above water to 1 under it, y murk density per metre, z sky distance in metres
//   _DH_HazeWaterColor rgb the murk
Shader "DragonflyHunter/MarshHaze"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "MarshHaze"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _DH_HazeParams;
            float4 _DH_HazeColor;
            float4 _DH_HazeGlow;
            float4 _DH_HazeLightDir;
            float4 _DH_HazeWater;
            float4 _DH_HazeWaterColor;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                #if UNITY_REVERSED_Z
                    float depth = SampleSceneDepth(uv);
                    bool sky = depth <= 1e-6;
                #else
                    float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(uv));
                    bool sky = depth >= 1.0 - 1e-6;
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 eye = GetCameraPositionWS();
                float3 ray = world - eye;
                float dist = length(ray);
                float3 dir = ray / max(dist, 1e-4);
                if (sky) dist = _DH_HazeWater.z;

                // Height fog: density d0 * exp(-falloff * (h - base)), integrated along the ray in closed form.
                float d0 = _DH_HazeParams.x;
                float falloff = max(_DH_HazeParams.y, 1e-4);
                float base = _DH_HazeParams.z;
                float dy = dir.y * dist;
                float atEye = d0 * exp(-falloff * (eye.y - base));
                float k = falloff * dy;
                float along = abs(k) > 1e-3 ? (1.0 - exp(-k)) / k : 1.0 - 0.5 * k;
                float depthOptical = max(atEye * dist * along, 0.0);
                float cover = min(1.0 - exp(-depthOptical), _DH_HazeParams.w);

                float toward = saturate(dot(dir, _DH_HazeLightDir.xyz));
                float glow = toward * toward * toward * toward;
                glow = glow * glow * 0.85 + toward * 0.15;
                float3 color = lerp(_DH_HazeColor.rgb, _DH_HazeGlow.rgb, saturate(glow));

                // Under water: an even murk with the distance, replacing the air's haze.
                float water = _DH_HazeWater.x;
                float murk = 1.0 - exp(-_DH_HazeWater.y * (sky ? 40.0 : dist));
                cover = lerp(cover, murk, water);
                color = lerp(color, _DH_HazeWaterColor.rgb, water);
                return half4(color, saturate(cover));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
