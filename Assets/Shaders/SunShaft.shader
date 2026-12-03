// SunShaft.shader
// The visible beams of sunlight in the air (like dusty light in The Last of Us).
// Drawn on a stack of see-through sheets (SunShafts.cs). Each sheet only lights up where it's inside the
// beam (SunBeam.hlsl), and only faintly, so together they look like a soft glowing volume of light.
// Additive: it only ever adds light, never darkens. Walls and furniture in front still hide it.
Shader "Bilbao/SunShaft"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.85, 0.65, 1)
        _Strength ("Strength", Float) = 0.05
        _Length ("Fades out after (m)", Float) = 4.5
        _Rect ("Glass rect (x0, x1, y0, y1)", Vector) = (0, 1, 0, 1)
        _Mullion ("Middle bar (x, half width)", Vector) = (0.5, 0.04, 0, 0)
        _WindowZ ("Window plane Z", Float) = 5.5
        _SunDir ("Sun direction", Vector) = (0, -0.5, -0.85, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SunBeam.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Strength, _Length, _WindowZ;
                float4 _Rect, _Mullion, _SunDir;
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
                float t;
                float beam = SunBeam(i.positionWS, _Rect, _Mullion.xy, _WindowZ, normalize(_SunDir.xyz), t);
                if (beam <= 0.0) return 0;

                float fade = saturate(t / 0.3) * saturate(1.0 - t / _Length);          // in from the glass, out with distance
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float facing = abs(dot(normalize(i.normalWS), normalize(toEye)));       // sheets seen edge-on vanish (no lines)
                float near = saturate((length(toEye) - 0.3) / 0.9);                    // don't glow in your face
                // Slow drifting brighter/darker streaks, like moving dust.
                float drift = 0.8 + 0.2 * sin(i.positionWS.x * 5.0 + i.positionWS.y * 3.0 + _Time.y * 0.25)
                                        * sin(i.positionWS.z * 4.0 - _Time.y * 0.18);
                float a = beam * fade * facing * near * drift * _Strength;
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
