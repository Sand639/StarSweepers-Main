// プレイヤーの体の輪郭線（チームの色）を描くシェーダー（URP用）。SweeperBodyOutline.cs が使う。（2026/12/8・小野田さんの依頼）
//
// 体と同じ形（骨で動く形もそのまま）を、面の向き（法線）の方へ _Width m だけふくらませ、**裏の面だけ**を _Color で塗る。
// 体の後ろにはみ出した部分だけが見えるので、まわりに線が付いて見える（よくある「裏返しの殻」の作り方）。
// 光も影も付けない。色は SweeperBodyOutline が MaterialPropertyBlock で渡す。
Shader "StarSweepers/SweeperBodyOutline"
{
    Properties
    {
        _Color("色", Color) = (1, 1, 1, 1)
        _Width("太さ（m）", Float) = 0.03
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SweeperBodyOutline"
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                // ワールドの長さ（m）でふくらませる（体の大きさを変えても線の太さは同じ）
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS, true);
                positionWS += normalWS * _Width;
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
