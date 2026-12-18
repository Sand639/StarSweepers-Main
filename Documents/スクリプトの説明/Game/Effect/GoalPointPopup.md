# GoalPointPopup（ゴールに入った点数を浮かべる）

| 項目 | 内容 |
| --- | --- |
| スクリプト | `Assets/Scripts/Game/Effect/GoalPointPopup.cs` |
| 付いている場所 | どこにも置かない（得点のたびに作って、1.3 秒で消える） |
| 一緒に使うスクリプト | `SpaceJunkGoal`（`ScoredDetail` を出す）、`SpaceJunkRound.Collect.cs`（`LastCollectPoints`）、`OutlinedWorldText`（文字） |
| 関係するドキュメント | `機能ドキュメント/活躍ログ（仮）とゴールの点数表示.md` |

## 何をするスクリプトか

物資がゴールに入ったとき、ゴールの上に「＋1」「＋3」のような**入った点数**を、ゴールのチームの色・白い縁取りで浮かべる。
**最初は OFF**（`GoalPointPopup.PopupEnabled`。6 キーの小窓で切り替える。このPCだけに効く）。

## 流れ

1. ホストがゴールで物資を数える（`SpaceJunkGoal.Collect`）。`SpaceJunkRound.ServerCollect` が数えたら、その 1 個の点数（`LastCollectPoints`。得点制はボーナス込み、3 種類ルールは 1）と投げた人を `FlashClientRpc` で全員に配る
2. 全員のPCで `ShowScored(点数, 投げた人)` → `ScoredDetail`
3. `OnScored` … ON なら、ゴールの床の真ん中（`SpaceJunkGoalScoreEffect.TryGetGoalArea`）から 1.5m 上に文字を出す。同じゴールに続けて入ったら、少しずつ上にずらす（3 段まで）
4. `Animate` … のぼりながら（だんだんゆっくり）、ポンと大きくなって、最後の 3 割で薄くなって消える

## 気をつけること

- 見た目の数値はいまはコードの定数。中身が決まったらプレハブにする
- ロビーの練習用のゴール（`SpaceJunkLobbyGoal`）は点数を数えないので、出ない
- 6 キーの小窓の「＋3」は、閉じていないゴールがあればそのゴールで `ShowScored(3, -1)` を呼ぶ（床も光る）。無ければカメラの先に出す

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 新規作成 |
