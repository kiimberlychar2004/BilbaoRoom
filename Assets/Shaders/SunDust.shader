// SunDust.shader
// Tiny floating specks of dust that sparkle only while they drift through the beam of sunlight
// (outside the beam they're invisible, just like real dust). Used by the particle system SunShafts.cs makes.
Shader "Bilbao/SunDust"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.9, 0.75, 1)
        _Strength ("Strength", Float) = 1.2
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
            Name "Dust"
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
                float _Strength, _WindowZ;
                float4 _Rect, _Mullion, _SunDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float beam : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);   // particles are already in world space
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.color = v.color;
                float t;
                o.beam = SunBeam(p, _Rect, _Mullion.xy, _WindowZ, normalize(_SunDir.xyz), t);  // per speck, cheap
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float d = length(i.uv * 2.0 - 1.0);
                float dot_ = saturate(1.0 - d); dot_ *= dot_;                       // soft round speck
                float a = dot_ * i.beam * i.color.a * _Strength;
                return half4(_Color.rgb * i.color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
