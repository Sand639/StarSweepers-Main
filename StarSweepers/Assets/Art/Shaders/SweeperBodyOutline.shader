// プレイヤーの体の輪郭線（チームの色）を描くシェーダー（URP用）。SweeperBodyOutline.cs が使う。（2026/12/8・小野田さんの依頼）
//
// 体と同じ形（骨で動く形もそのまま）を、面の向き（法線）の方へ _Width m だけふくらませ、**裏の面だけ**を _Color で塗る（よくある「裏返しの殻」）。
//
// **外側の輪郭だけに線を出す（2026/12/8 に直した）**：殻だけだと、腕・頭・脚など部品ごとの殻が、となりの部品の上にも見えて、
// 体の内側にも線が出ていた。そこで同じシェーダーを 2 通りに使う（SweeperBodyOutline.cs が 2 つのマテリアルを作る）。
//   ① 印（_Mode 0）：ふくらませない体の形で、見えている所のステンシルに「このプレイヤーの番号」を書く。色は塗らない。先に描く（Geometry+5）
//   ② 線（_Mode 1）：ふくらませた殻を、ステンシルが「このプレイヤーの番号」**ではない**所にだけ塗る。後に描く（Geometry+10）
// ①で体の上は全部印が付くので、②は体の外にはみ出した部分（＝外側の輪郭）にしか出ない。番号はプレイヤーごとに違うので、ほかのプレイヤーの体の上には線が出る。
// 描き方の切り替え（ColorMask・ZWrite・ステンシル）はマテリアルの値で決める（MaterialPropertyBlock では変えられない）。
// 光も影も付けない。色と太さは SweeperBodyOutline が MaterialPropertyBlock で渡す。
Shader "StarSweepers/SweeperBodyOutline"
{
    Properties
    {
        _Color("色", Color) = (1, 1, 1, 1)
        _Width("太さ（m）", Float) = 0.03
        _Inflate("ふくらませる（線は 1・印は 0）", Float) = 1
        _StencilRef("ステンシルの番号（プレイヤーごと）", Range(0, 255)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("ステンシルの比べ方（線は NotEqual・印は Always）", Float) = 6
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("ステンシルの書き方（線は Keep・印は Replace）", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("裏表（線は Front・印は Back）", Float) = 1
        _ColorMask("色を塗るか（線は 15・印は 0）", Float) = 15
        _ZWrite("奥行きを書くか（線は 1・印は 0）", Float) = 1
        _OffsetUnits("奥行きのずらし（印は -1。体と同じ深さで負けないように）", Float) = 0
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
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest LEqual
            ColorMask [_ColorMask]
            Offset [_OffsetUnits], [_OffsetUnits]

            Stencil
            {
                Ref [_StencilRef]
                Comp [_StencilComp]
                Pass [_StencilPass]
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
                float _Inflate;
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
                positionWS += normalWS * (_Width * _Inflate);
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
