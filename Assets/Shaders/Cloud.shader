// Cloud.shader
// Soft, see-through cloud and mist banks for the view outside the window (OutsideView.cs).
// Thickest where you look straight into the lump, fading to nothing at its edges, so the lumpy shapes
// read as misty cloud instead of solid objects. Cool white-grey, and a little bluer with distance.
Shader "Bilbao/Cloud"
{
    Properties
    {
        _Color ("Colour (alpha = thickness)", Color) = (0.9, 0.93, 0.97, 0.55)
        _HazeColor ("Haze colour", Color) = (0.74, 0.8, 0.88, 1)
        _HazeDistance ("Haze distance (m)", Float) = 200
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Cloud"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _HazeColor;
                float _HazeDistance;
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
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float facing = saturate(dot(normalize(i.normalWS), normalize(toEye)));
                float a = _Color.a * facing * facing;                       // soft edges
                half3 col = lerp(_Color.rgb * (0.85 + 0.15 * normalize(i.normalWS).y), _HazeColor.rgb,
                                 1.0 - exp(-length(toEye) / _HazeDistance));
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
