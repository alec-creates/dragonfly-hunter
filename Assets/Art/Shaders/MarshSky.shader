// The marsh sky: a zenith-to-horizon gradient that melts into the fog colour at the horizon, a sun and a moon placed
// by the day cycle, stars that come out at night, and soft clouds drifting on a flat sky plane. All values are set
// every frame by MarshSky.cs from Resources/MarshSkySettings. One pass, no textures.
Shader "DragonflyHunter/MarshSky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.30, 0.50, 0.78, 1)
        _HorizonColor ("Horizon", Color) = (0.68, 0.79, 0.86, 1)
        _HazeColor ("Haze (fog colour)", Color) = (0.66, 0.74, 0.74, 1)
        _HazeParams ("Haze (x: band height as sin)", Vector) = (0.15, 0, 0, 0)
        _SunDir ("Sun Direction", Vector) = (0, 0.8, 0.6, 0)
        _SunColor ("Sun Colour", Color) = (1, 0.96, 0.88, 1)
        _SunParams ("Sun (x radius rad, y brightness, z glow)", Vector) = (0.019, 3, 0.8, 0)
        _MoonDir ("Moon Direction", Vector) = (0, 0.6, -0.8, 0)
        _MoonColor ("Moon Colour", Color) = (0.86, 0.90, 1, 1)
        _MoonParams ("Moon (x radius rad, y brightness, z glow)", Vector) = (0.026, 0, 0, 0)
        _StarParams ("Stars (x intensity, y density, z twinkle)", Vector) = (0, 160, 0.35, 0)
        _CloudParams ("Clouds (x coverage, y opacity, z scale)", Vector) = (0.42, 0.75, 0.55, 0)
        _CloudOffset ("Cloud Offset", Vector) = (0, 0, 0, 0)
        _CloudLit ("Cloud Lit", Color) = (1, 0.99, 0.96, 1)
        _CloudShade ("Cloud Shade", Color) = (0.66, 0.72, 0.80, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _HazeColor;
                float4 _HazeParams;
                float4 _SunDir;
                half4 _SunColor;
                float4 _SunParams;
                float4 _MoonDir;
                half4 _MoonColor;
                float4 _MoonParams;
                float4 _StarParams;
                float4 _CloudParams;
                float4 _CloudOffset;
                half4 _CloudLit;
                half4 _CloudShade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            // Hashes by Dave Hoskins (MIT): stable without sin() precision issues.
            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i);
                float b = Hash12(i + float2(1, 0));
                float c = Hash12(i + float2(0, 1));
                float d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0.0;
                float amplitude = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += ValueNoise(p) * amplitude;
                    p = p * 2.03 + float2(17.1, 9.2);
                    amplitude *= 0.5;
                }
                return sum;
            }

            // A soft-edged disc of the given angular radius around a direction, plus how close we are to its centre.
            float Disc(float3 dir, float3 centre, float radius, out float angle)
            {
                angle = acos(clamp(dot(dir, centre), -1.0, 1.0));
                return 1.0 - smoothstep(radius * 0.82, radius, angle);
            }

            float Stars(float3 dir, float density, float twinkle)
            {
                float3 p = dir * density;
                float3 cell = floor(p);
                float3 local = frac(p);
                float3 rnd = Hash33(cell);
                // Only some cells hold a star; brighter ones are rarer.
                float present = step(0.86, Hash12(cell.xy + cell.z * 7.31));
                float size = lerp(0.035, 0.09, rnd.z * rnd.z);
                float star = present * smoothstep(size, 0.0, length(local - (0.25 + 0.5 * rnd)));
                float flicker = 1.0 - twinkle * 0.5 * (1.0 + sin(_Time.y * (1.5 + rnd.x * 3.0) + rnd.y * 6.2831));
                return star * flicker * (0.4 + rnd.x * 0.9);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.direction);
                float height = dir.y;
                float up = saturate(height);

                // Gradient from horizon to zenith, then a band of haze that matches the fog right at the horizon.
                float3 color = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(up, 0.5));
                float band = 1.0 - smoothstep(0.0, max(_HazeParams.x, 0.001), height);
                color = lerp(color, _HazeColor.rgb, band * band);

                // Sun: a bright disc and a warm glow that spreads wide low in the sky.
                float3 sunDir = normalize(_SunDir.xyz);
                float sunAngle;
                float sunDisc = Disc(dir, sunDir, _SunParams.x, sunAngle);
                float sunFacing = saturate(dot(dir, sunDir));
                float lowSun = 1.0 - saturate(sunDir.y * 3.0);
                float3 sunGlow = _SunColor.rgb * _SunParams.z * (pow(sunFacing, 48.0) * 0.6 + pow(sunFacing, 6.0) * (0.12 + 0.35 * lowSun));
                color += sunGlow;

                // Moon: a pale disc with soft mottling, and a faint halo.
                float3 moonDir = normalize(_MoonDir.xyz);
                float moonAngle;
                float moonDisc = Disc(dir, moonDir, _MoonParams.x, moonAngle);
                float moonFacing = saturate(dot(dir, moonDir));
                float3 moonSide = normalize(cross(moonDir, float3(0, 1, 0.001)));
                float3 moonUp = cross(moonSide, moonDir);
                float2 moonUv = float2(dot(dir, moonSide), dot(dir, moonUp)) / max(_MoonParams.x, 1e-4);
                float mottling = 0.78 + 0.22 * Fbm(moonUv * 2.5 + 3.0);
                color += _MoonColor.rgb * _MoonParams.z * pow(moonFacing, 300.0) * 0.35;

                // Stars, fading out toward the horizon haze.
                float stars = _StarParams.x > 0.001 ? Stars(dir, _StarParams.y, _StarParams.z) * _StarParams.x * smoothstep(0.02, 0.25, height) : 0.0;

                // Discs sit behind the clouds; the sun sinks behind the horizon haze.
                float aboveHorizon = smoothstep(-0.01, 0.02, height);
                float3 discs = _SunColor.rgb * sunDisc * _SunParams.y * aboveHorizon
                    + _MoonColor.rgb * moonDisc * mottling * _MoonParams.y * aboveHorizon;
                color += discs * (1.0 - band * 0.6) + stars;

                // Clouds on a flat sky plane: big near the zenith, squashed and thinning toward the horizon.
                float2 cloudUv = dir.xz / (height + 0.18) * _CloudParams.z + _CloudOffset.xy;
                float shape = Fbm(cloudUv);
                float coverage = _CloudParams.x;
                float cloud = smoothstep(1.0 - coverage, 1.0 - coverage + 0.28, shape + 0.25 * coverage);
                cloud *= smoothstep(0.0, 0.22, height) * _CloudParams.y;
                // Lit tops, darker bellies, and a silver lining toward the sun or moon.
                float shade = saturate((shape - (1.0 - coverage)) * 2.2);
                float3 cloudColor = lerp(_CloudLit.rgb, _CloudShade.rgb, shade);
                cloudColor += _SunColor.rgb * pow(sunFacing, 8.0) * 0.45 * _SunParams.z
                    + _MoonColor.rgb * pow(moonFacing, 12.0) * 0.25 * _MoonParams.z;
                color = lerp(color, cloudColor, cloud);

                // Below the horizon the sky is pure haze, so the ground's fog meets it with no seam.
                color = lerp(color, _HazeColor.rgb, saturate(-height * 40.0));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
