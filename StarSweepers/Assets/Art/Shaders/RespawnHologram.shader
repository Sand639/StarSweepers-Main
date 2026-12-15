// 復活の演出（SweeperRespawnEffect）。説明は Documents/機能ドキュメント/復活の演出と無敵.md
// 5つの部品を1つのシェーダーで描く（どれを描くかは、スクリプトが _Part で渡す）。
//   0 = 体 … 体のモデルの写しを、ホログラムの光で描く。_ClipHeight（世界の高さ m）より上は描かない。下ほど濃く、境目が明るく光る
//   1 = 台 … 床に置くホログラムの台。暗い円盤に、光る輪・回る目盛り・中心の光
//   2 = 光の筒 … 台から立ちのぼる半透明の筒。上へ行くほど消え、縦の光の筋が下から上へ流れる
//   3 = 走査の輪 … 体を作っている高さに浮かぶ細い光の輪（生まれ終わると広がって消える）
//   4 = 粒 … 台から立ちのぼる小さな光（カメラのほうを向く板）
// 色を足して光らせる。台は下の床を少し暗くする（Blend One OneMinusSrcAlpha。アルファが下を暗くする量）。
Shader "StarSweepers/RespawnHologram"
{
    Properties
    {
        _Color ("Color (光の色。スクリプトがプレイヤーの色を入れる)", Color) = (0.3, 0.9, 1, 1)
        _Part ("Part (0=体 1=台 2=筒 3=走査の輪 4=粒。スクリプトが入れる)", Float) = 0
        _ClipHeight ("Clip Height (体をここ[世界の高さ m]まで描く。スクリプトが入れる)", Float) = 100
        _Appear ("Appear (出ている量 0-1。スクリプトが入れる)", Range(0, 1)) = 1
        _HoloTime ("Holo Time (時刻。スクリプトが入れる)", Float) = 0
        _Brightness ("Brightness (明るさ)", Range(0, 4)) = 1.4
        _BaseDark ("Base Dark (台の円盤が下の床を暗くする強さ)", Range(0, 1)) = 0.55
        _ScanDensity ("Scan Density (体の横縞の細かさ 本/m)", Range(4, 80)) = 32
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RespawnHologram"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Part;
                float _ClipHeight;
                float _Appear;
                float _HoloTime;
                float _Brightness;
                float _BaseDark;
                float _ScanDensity;
            CBUFFER_END

            #define TAU 6.2831853

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 seed : TEXCOORD1; // 粒ごとの乱数（粒の板だけ）
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fade : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.uv = input.uv;
                output.fade = 1;

                if (_Part > 3.5)
                {
                    // ---- 粒：台の上から、乱数ごとの速さでのぼって消える（カメラのほうを向く板） ----
                    float phase = frac(_HoloTime * (0.45 + 0.5 * input.seed.x) + input.seed.y);
                    float3 root = float3(input.positionOS.x, phase * 1.6, input.positionOS.z);
                    float3 centerWS = TransformObjectToWorld(root);
                    output.fade = smoothstep(0.0, 0.15, phase) * (1.0 - smoothstep(0.6, 1.0, phase));
                    float size = 0.05 * (0.6 + 0.8 * input.seed.x);
                    float3 cameraRight = UNITY_MATRIX_V[0].xyz;
                    float3 cameraUp = UNITY_MATRIX_V[1].xyz;
                    float3 positionWS = centerWS + (cameraRight * input.uv.x + cameraUp * input.uv.y) * size;
                    output.positionWS = positionWS;
                    output.normalWS = float3(0, 1, 0);
                    output.positionHCS = TransformWorldToHClip(positionWS);
                    return output;
                }

                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionHCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // 光（色を足す）。alpha は下を暗くする量
            half4 Glow(float intensity, float darken)
            {
                float3 color = _Color.rgb * intensity * _Brightness;
                return half4(color, darken);
            }

            // 体：境目より上は描かない。ふちが光り、横縞が流れ、境目がいちばん明るい。下ほど濃い（固まってきている）
            half4 BodyPart(Varyings input)
            {
                float y = input.positionWS.y;
                float below = _ClipHeight - y;
                clip(below);

                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 normal = normalize(input.normalWS);
                float rim = pow(1.0 - saturate(abs(dot(normal, viewDir))), 2.0);

                float scan = 0.6 + 0.4 * step(0.45, frac(y * _ScanDensity - _HoloTime * 2.5));
                float edge = exp(-below * 30.0);
                float solid = saturate(below / 0.5);

                float intensity = (0.25 + 0.35 * solid + rim * 1.3) * scan + edge * 3.0;
                float3 color = lerp(_Color.rgb, float3(1, 1, 1), saturate(edge * 0.8 + rim * 0.15)) * intensity * _Brightness;
                // 少しだけ下を暗くして、明るい床の上でも形が分かるようにする
                float darken = saturate(0.15 + 0.25 * solid) * _Appear;
                return half4(color * _Appear, darken);
            }

            // 台：暗い円盤の上に、外の輪・回る目盛りの輪・内の輪・放射の線・中心の光
            half4 BasePart(Varyings input)
            {
                float2 p = (input.uv - 0.5) * 2.0;
                float r = length(p);
                if (r > 1.0) return half4(0, 0, 0, 0);

                float angle = atan2(p.y, p.x) / TAU + 0.5; // 0〜1
                float t = _HoloTime;

                float outer = smoothstep(0.035, 0.0, abs(r - 0.94));
                float halo = exp(-abs(r - 0.94) * 22.0) * 0.5;

                // 回る目盛りの輪（16 本の切れ目）
                float dashes = step(0.38, frac(angle * 16.0 + t * 0.35));
                float tickRing = smoothstep(0.03, 0.0, abs(r - 0.78)) * dashes;

                // 逆向きに回る、3 つに切れた弧
                float arcs = step(0.55, frac(angle * 3.0 - t * 0.6));
                float arcRing = smoothstep(0.018, 0.0, abs(r - 0.66)) * arcs;

                float inner = smoothstep(0.02, 0.0, abs(r - 0.42));

                // 放射の線（8 本。内の輪と外の輪のあいだだけ）
                float spoke = smoothstep(0.012, 0.0, abs(frac(angle * 8.0) - 0.5) / 8.0 * TAU * r) * step(0.44, r) * step(r, 0.76) * 0.4;

                // 中心から外へ広がる波
                float wave = exp(-abs(r - frac(t * 0.8)) * 18.0) * (1.0 - r) * 0.6;

                float center = exp(-r * r * 9.0) * 0.9;

                float intensity = (outer * 1.4 + halo + tickRing * 1.1 + arcRing * 0.9 + inner * 0.9 + spoke + wave + center) * _Appear;
                float darken = smoothstep(1.0, 0.9, r) * _BaseDark * _Appear;
                return Glow(intensity, darken);
            }

            // 光の筒：上へ行くほど消え、横から見たふちが濃い。縦の光の筋が下から上へ流れる
            half4 BeamPart(Varyings input)
            {
                float u = input.uv.x;
                float v = input.uv.y;
                float3 viewDir = normalize(_WorldSpaceCameraPos - input.positionWS);
                float3 normal = normalize(input.normalWS);
                float side = 1.0 - saturate(abs(dot(normal, viewDir)));

                float fadeUp = pow(saturate(1.0 - v), 1.8);
                float column = floor(u * 24.0);
                float seed = frac(sin(column * 12.9898) * 43758.5453);
                float flow = frac(v * 1.5 - _HoloTime * (0.6 + seed * 0.6) + seed);
                float streak = smoothstep(0.0, 0.08, flow) * (1.0 - smoothstep(0.2, 0.45, flow));
                float across = smoothstep(0.5, 0.0, abs(frac(u * 24.0) - 0.5));

                float intensity = (0.18 + side * 0.55 + streak * across * 0.9) * fadeUp * _Appear;
                return Glow(intensity, 0.0);
            }

            // 走査の輪：細い光の輪と、そのまわりのにじみ
            half4 ScanPart(Varyings input)
            {
                float2 p = (input.uv - 0.5) * 2.0;
                float r = length(p);
                float ring = exp(-abs(r - 0.9) * 40.0) * 1.6 + exp(-abs(r - 0.9) * 10.0) * 0.4;
                ring *= 1.0 - smoothstep(0.97, 1.0, r);
                float intensity = ring * _Appear;
                half4 glow = Glow(intensity, 0.0);
                glow.rgb += exp(-abs(r - 0.9) * 60.0) * 0.6 * _Appear;
                return glow;
            }

            // 粒：小さな四角い光（データの欠片）
            half4 ParticlePart(Varyings input)
            {
                float2 p = abs(input.uv);
                float box = smoothstep(1.0, 0.6, max(p.x, p.y));
                float intensity = box * input.fade * 1.4 * _Appear;
                return Glow(intensity, 0.0);
            }

            half4 frag(Varyings input) : SV_Target
            {
                if (_Part > 3.5) return ParticlePart(input);
                if (_Part > 2.5) return ScanPart(input);
                if (_Part > 1.5) return BeamPart(input);
                if (_Part > 0.5) return BasePart(input);
                return BodyPart(input);
            }
            ENDHLSL
        }
    }
}
