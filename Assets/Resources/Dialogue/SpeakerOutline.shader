Shader "CrossTheLine/Dialogue/Speaker Outline"
{
    Properties
    {
        _MainTex ("Sprite Atlas", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _SpriteUV ("Sprite UV Bounds", Vector) = (0, 0, 1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _SpriteUV;
                half4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                return output;
            }

            half SolidPixel(float2 uv)
            {
                if (any(uv < _SpriteUV.xy) || any(uv >= _SpriteUV.zw)) return 0;
                return step(0.5h, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 dx = float2(_MainTex_TexelSize.x, 0);
                float2 dy = float2(0, _MainTex_TexelSize.y);
                half adjacent = max(
                    max(SolidPixel(input.uv + dx), SolidPixel(input.uv - dx)),
                    max(SolidPixel(input.uv + dy), SolidPixel(input.uv - dy)));
                half visible = adjacent * (1 - SolidPixel(input.uv));
                return half4(_OutlineColor.rgb, _OutlineColor.a * visible);
            }
            ENDHLSL
        }
    }
}
