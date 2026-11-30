// PlanarMirror.shader
// Shows the reflection that PlanarMirror.cs draws into _ReflectionTex. The texture was drawn from the
// mirrored camera, so each screen pixel of the mirror just reads the same pixel of that texture.
// _Tint keeps it looking like slightly grey-blue glass rather than a hole in the wall.
Shader "Bilbao/PlanarMirror"
{
    Properties
    {
        _ReflectionTex ("Reflection (set by PlanarMirror.cs)", 2D) = "grey" {}
        _Tint ("Tint", Color) = (0.9, 0.92, 0.94, 1)
        _Brightness ("Brightness (set per mirror by PlanarMirror.cs)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.screenPos.xy / i.screenPos.w;
                return SAMPLE_TEXTURE2D(_ReflectionTex, sampler_ReflectionTex, uv) * _Tint * _Brightness;
            }
            ENDHLSL
        }
        // So the mirror still shows up in the depth pass (e.g. for ambient occlusion).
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
