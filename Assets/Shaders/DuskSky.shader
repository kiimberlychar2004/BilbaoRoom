// DuskSky.shader
// The sky outside the window at dusk, from my photo looking down Gabriel Aresti: clear blue overhead,
// fading to a soft pink-peach glow low down, warmest toward where the sun has just set.
// Used as the scene's skybox (OutsideView.cs sets it), so the baked room light picks up its colours too.
Shader "Bilbao/DuskSky"
{
    Properties
    {
        _Top ("Overhead", Color) = (0.33, 0.48, 0.74, 1)
        _Middle ("Middle", Color) = (0.62, 0.7, 0.86, 1)
        _Horizon ("Horizon", Color) = (0.95, 0.76, 0.72, 1)
        _Glow ("Sunset glow", Color) = (1, 0.66, 0.5, 1)
        _SunDir ("Direction the sunlight travels (set by OutsideView.cs)", Vector) = (0, -0.4, -0.9, 0)
        _Ground ("Below the horizon", Color) = (0.32, 0.33, 0.34, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Middle, _Horizon, _Glow, _Ground;
                float4 _SunDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                half3 col;
                if (up >= 0)
                {
                    col = lerp(_Horizon.rgb, _Middle.rgb, smoothstep(0.0, 0.25, up));
                    col = lerp(col, _Top.rgb, smoothstep(0.2, 0.75, up));
                    // the glow where the sun went down: wide, low, warm
                    float toSun = saturate(dot(d, normalize(-_SunDir.xyz)));
                    col += _Glow.rgb * pow(toSun, 6.0) * (1.0 - smoothstep(0.0, 0.45, up)) * 0.6;
                }
                else col = lerp(_Horizon.rgb, _Ground.rgb, smoothstep(0.0, 0.1, -up));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
