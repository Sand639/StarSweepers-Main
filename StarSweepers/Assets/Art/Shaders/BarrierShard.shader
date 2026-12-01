// ステージを囲むバリア（StageBarrier）が砕けたときのかけら。説明は Documents/機能ドキュメント/ステージを囲むバリア.md
// 光を受けない、半透明の単色。色と濃さ（_Color の a）は、スクリプトがかけらごとに MaterialPropertyBlock で渡す（だんだん薄くなって消える）。
Shader "StarSweepers/BarrierShard"
{
    Properties
    {
        _Color ("Color (かけらの色)", Color) = (0.55, 1.0, 0.85, 0.9)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "BarrierShard"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 面の向きで少しだけ明るさを変えて、かけらの形が見えるようにする（光は使わない）
                half shade = 0.75 + 0.25 * abs(normalize(input.normalWS).y);
                return half4(_Color.rgb * shade, _Color.a);
            }
            ENDHLSL
        }
    }
}
