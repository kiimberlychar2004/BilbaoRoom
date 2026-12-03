// Outdoor.shader
// For the street view outside the window (OutsideView.cs). Cheap and soft-looking on purpose:
//   - lit by a fixed sun direction + sky/ground light, worked out right here (no baking, no shadows),
//   - fades into a light blue-grey with distance (haze), so far trees and hills sit back like in real air,
//   - optional window grid for apartment blocks (_Windows = 1): rows of windows and balcony lines,
//     drawn from the position, so a plain box becomes a building.
Shader "Bilbao/Outdoor"
{
    Properties
    {
        _Color ("Colour", Color) = (0.5, 0.5, 0.5, 1)
        _Windows ("Window grid (0/1)", Float) = 0
        _WinColor ("Window colour", Color) = (0.2, 0.22, 0.25, 1)
        _SunDir ("Sun direction (set by OutsideView.cs)", Vector) = (0, -0.5, -0.85, 0)
        _SunColor ("Sun colour", Color) = (1, 0.85, 0.7, 1)
        _SkyLight ("Sky light", Color) = (0.66, 0.7, 0.78, 1)
        _GroundLight ("Ground light", Color) = (0.36, 0.33, 0.28, 1)
        _HazeColor ("Haze colour", Color) = (0.74, 0.8, 0.87, 1)
        _HazeDistance ("Haze distance (m)", Float) = 260
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Outdoor"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _WinColor, _SunColor, _SkyLight, _GroundLight, _HazeColor;
                float4 _SunDir;
                float _Windows, _HazeDistance;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 toSun = normalize(-_SunDir.xyz);
                half3 ambient = lerp(_GroundLight.rgb, _SkyLight.rgb, n.y * 0.5 + 0.5);
                // Soft "wrap" lighting: the sun is behind the trees (golden hour), so faces turned away from it
                // still catch some of it, instead of going flat and dark.
                float wrap = saturate(dot(n, toSun) * 0.5 + 0.5);
                half3 light = ambient + _SunColor.rgb * wrap * wrap;
                half3 albedo = _Color.rgb;

                if (_Windows > 0.5 && abs(n.y) < 0.5)
                {
                    // along the wall: X or Z, whichever the wall runs along
                    float along = abs(n.x) > abs(n.z) ? i.positionWS.z : i.positionWS.x;
                    float2 g = frac(float2(along / 1.8, i.positionWS.y / 2.9));
                    if (g.y < 0.1) albedo *= 1.25;                                    // balcony slab line
                    else if (g.x > 0.22 && g.x < 0.78 && g.y > 0.32 && g.y < 0.82) albedo = _WinColor.rgb;
                }

                half3 col = albedo * light;
                float d = distance(_WorldSpaceCameraPos, i.positionWS);
                float haze = 1.0 - exp(-d / _HazeDistance);
                col = lerp(col, _HazeColor.rgb, haze * 0.9);
                return half4(col, 1);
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
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
