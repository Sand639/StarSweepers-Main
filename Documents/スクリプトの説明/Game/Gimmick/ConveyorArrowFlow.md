# ConveyorArrowFlow・ConveyorArrowPath（ベルトの矢印を線に沿って流す）

| 項目 | 内容 |
| --- | --- |
| スクリプト | `StarSweepers/Assets/Scripts/Game/Gimmick/ConveyorArrowFlow.cs`・`ConveyorArrowPath.cs` |
| 付いている場所 | `Stage/STAGE_Conveyor3`・`Stage/STAGE_Conveyor3B`・`MainLoop/Lobby`・`Test/ConveyorArrowFlowTest` の一番上の `ConveyorArrows` |
| 関係するドキュメント | `機能ドキュメント/ベルトの矢印を線に沿って流す.md` |
| 自動テスト | `Scripts/Game/Gimmick/Editor/ConveyorArrowFlowTests.cs` |

## 何をするスクリプトか

- `ConveyorArrowPath`（MonoBehaviour ではない）… ベルトの流れの線。まっすぐの区間（`Segment.Line`）と4分の1の円の区間（`Segment.Arc`）を、終わりと始まりが近い順につなぐ（`Link`）。線の始まりから何 m の所の位置と向きを返す（`Evaluate`）
- `ConveyorArrowFlow` … シーンのベルト（`SpaceJunkConveyor`）と角（`SpaceJunkConveyorCorner`）から区間を集めて線を作り、矢印を等間隔に並べて、ベルトの速さで線の上を進める。見た目だけ

## 流れ

| いつ | 何をするか |
| --- | --- |
| 最初の `LateUpdate` | `Build()`：区間を集め（`CollectSegments`）、つなぎ（`ConveyorArrowPath.Link`）、線ごとに矢印を並べる |
| 毎フレームの `LateUpdate` | `Step(Time.deltaTime)`：矢印がいる区間の速さ（`SignedSpeed`）だけ進め、線の端を越えたら反対の端へ戻し、置き直す |
| `OnDestroy` | 矢印と板のメッシュを消す |

## 気をつけること

- **最初の `Update` ではなく `LateUpdate` で作る。** まっすぐのベルトの `FlowDirection` は、ベルトの `Update` で初めて決まるため
- 角の半径・どちらの4分の1か・速さは、角のスクリプトの公開されている `TryGetFlowVelocity` で読む（角の中心から真ん中の向きに 1m の所で確かめる）。半径は、角の出入り口の向き（10度以内）にある一番近いまっすぐのベルトの端まで。内側と外側の輪が近いステージで、となりの輪のベルトを拾わないようにするため
- `SpaceJunkConveyor`・`SpaceJunkConveyorCorner` は Kyo さんが触ったことのあるファイルなので書き換えていない。値を読むのに足りなくなったら、書き換える前に大槻さんに確認すること
- 矢印は `HideFlags.DontSave`。道具から再生していない状態で `Build()` を呼んでも、シーンを保存したときに入らない
- 線の作り方を変えたら、テストの `Build_JoinsBeltCornerBeltIntoOneLineAndMovesArrows`（ロビーと同じ形：ベルト・角・ベルト）を確かめる

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 新規作成 |
