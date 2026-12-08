// 列車が通る道の予告（AOE）。説明は Documents/機能ドキュメント/電車の交差点（ステージ案2）.md
// 線路に沿った細長い板に貼る。UV の v が線路に沿った位置（0＝列車が出てくる側、1＝反対の端）。
// 線路を 3m ごとのマス（_Cells 個）に分け、先頭のマス（_Head の位置）がいちばん濃く、うしろのマスほど薄くなる（_TrailCells マスで消える）。
// マスの中には、列車の進む向きの矢印を2つ出す（設計図の「電車出現ポイント」の印と同じ形）。
// _Head（0〜1 より少し先まで）は、スクリプト（SpaceJunkTrainWaves）が MaterialPropertyBlock で毎フレーム渡す。
Shader "StarSweepers/TrainWarning"
{
    Properties
    {
        _Color ("Color (マスの色)", Color) = (1.0, 0.09, 0.18, 0.85)
        _ArrowColor ("Arrow Color (矢印の色)", Color) = (0.82, 1.0, 0.23, 1)
        _Head ("Head (先頭の位置 0-1)", Float) = 0.5
        _Cells ("Cells (マスの数)", Float) = 19
        _TrailCells ("Trail Cells (うしろに何マス残るか)", Float) = 4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "TrainWarning"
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
                half4 _ArrowColor;
                float _Head;
                float _Cells;
                float _TrailCells;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            // 先が +v を向いた三角形（マスの中の座標 p。x は横 0〜1、y は線路に沿って 0〜1）
            float Arrow(float2 p, float y0, float h)
            {
                float t = (p.y - y0) / h;
                return (t >= 0.0 && t <= 1.0 && abs(p.x - 0.5) <= 0.4 * (1.0 - t)) ? 1.0 : 0.0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float cells = max(1.0, _Cells);
                float cell = floor(input.uv.y * cells);
                float headCell = floor(_Head * cells);

                // 先頭より前（まだ届いていない所）と、うしろに残る数より後ろは出さない
                float behind = headCell - cell;
                if (behind < 0.0 || behind >= max(1.0, _TrailCells))
                {
                    discard;
                }

                // 先頭のマスが一番濃く、うしろほど薄く（マスごとに段になって薄くなる）
                float fade = 1.0 - behind / max(1.0, _TrailCells);

                float2 p = float2(input.uv.x, frac(input.uv.y * cells));
                float arrow = max(Arrow(p, 0.08, 0.38), Arrow(p, 0.5, 0.38));

                // マスのふちを少し暗くして、1マスずつの区切りを見せる
                float edge = step(p.y, 0.03) + step(0.97, p.y);
                half3 color = lerp(_Color.rgb, _ArrowColor.rgb, arrow) * (1.0 - 0.35 * saturate(edge));
                half alpha = (arrow > 0.5 ? _ArrowColor.a : _Color.a) * fade;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
