# ConveyorBeltScroll（ベルトの模様を流す）

| 項目 | 内容 |
| --- | --- |
| スクリプト | `StarSweepers/Assets/Scripts/Game/Gimmick/ConveyorBeltScroll.cs` |
| 付いている場所 | 検証用シーン `Test/ConveyorBeltScrollTest.unity` の `StraightBelts`・`TurnBelt`だけ（プレハブ `ConveyorModel_〜` に付けていたが、2026/12/9 に矢印を線に沿って流す `ConveyorArrowFlow` に変えて外した） |
| 関係するドキュメント | `機能ドキュメント/ベルトの模様を流す.md` |
| 自動テスト | `Scripts/Game/Gimmick/Editor/ConveyorBeltScrollTests.cs` |

## 何をするスクリプトか

コンベアのモデルのベルト面（いまのモデルでは `M_Rail01` を使っている、矢印のある面。`M_Coveyor` は枠）の模様を、画像の縦（V）の向きにずらし続けて、ベルトが動いているように見せる。見た目だけ。

## 流れ

| いつ | 何をするか |
| --- | --- |
| `Awake` | 自分と子の Renderer から、Belt Material を使っている面（何番目のマテリアルか）を集める（`RefreshSlots`）。Preview Stripes が ON なら仮の縞模様の画像を作る。OFF なら、ベルトの画像の Wrap Mode が Repeat でないときに Console に注意を出す（`WarnIfClamped`） |
| `Update` | 速さ（Follow Conveyor があればその速さ×向き、無ければ Speed）からずれを進め（`NextOffset`）、集めた面に MaterialPropertyBlock で `_BaseMap_ST` を上書きする |
| `OnDestroy` | 仮の縞模様の画像を消す |

主な関数：`NextOffset(いまのずれ, 速さ, 模様1回の長さ, 経過時間)`（次のずれ。0〜1 に折り返す。テストでも使う）、`RefreshSlots()`（面を集め直す）。

## 気をつけること

- マテリアルのファイルは書き換えない（`sharedMaterial` を触らない）。MaterialPropertyBlock は**その面だけ**（マテリアルの番号を指定）に掛けるので、枠（`M_Rail01`）は動かない
- 向きは `Vector3.Dot(ベルトの FlowDirection, ベルトの forward)` で読む（+1／-1／止まっていれば 0）。速さは `SpaceJunkConveyor.Speed`（このスクリプトのために足した）
- テスト（再生していない状態）では `Awake` が呼ばれないので、テストは `RefreshSlots()` を直接呼んでいる

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 新規作成 |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 流す面を `M_Rail01` に直した（`M_Coveyor` は枠だった） |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 画像が Clamp のときに注意を出す `WarnIfClamped` を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | プレハブから外したことを「付いている場所」に書いた |
