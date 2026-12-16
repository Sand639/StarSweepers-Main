# ActivityFeed（活躍ログ・仮）と、仮の絵・小窓

| 項目 | 内容 |
| --- | --- |
| スクリプト | `Assets/Scripts/Game/UI/ActivityFeed.cs`（表示）、`ActivityIconPainter.cs`（仮の絵を計算で描く）、`ActivityFeedDebugPanel.cs`（6 キーの小窓）、`Game/UI/Editor/ActivityIconExport.cs`（仮の絵を書き出すメニュー） |
| 付いている場所 | どこにも置かない（ゲームの開始時に自動で作る） |
| 画像 | `Assets/Resources/ActivityIcon_Goal.png`・`ActivityIcon_Steal.png`・`ActivityIcon_BombStun.png`（仮） |
| 関係するドキュメント | `機能ドキュメント/活躍ログ（仮）とゴールの点数表示.md` |

## 何をするスクリプトか

「誰が・誰を・どうしたか」を、FPS のキルログのように 1 行ずつ並べる。1 行は「左：した人　真ん中：絵　右：された人（いなければ出さない）」。
**中身がまだ決まっていないので形だけ。最初は OFF**（`ActivityFeed.FeedEnabled`。6 キーの小窓で切り替える。このPCだけに効く）。

## 知らせを出している所

| できごと | 呼んでいる所 | 左 | 右 |
| --- | --- | --- | --- |
| ゴールに入れた | `SpaceJunkGoal.ShowScored(点数, 投げた人)`（全員のPCで呼ばれる） | 投げた人 | なし |
| 引っ張り合いで奪った | `NetSupply.OnHookedByChanged`（つかんでいる人が、別のチームの人から直接移ったとき。全員のPCで呼ばれる） | 奪った人 | 奪われた人 |
| 爆弾でスタンさせた | `ExplosiveObject.ApplyPlayerEffect`（爆発は全員のPCで起きる。スタンできる状態だったときだけ） | 爆弾を最後に投げた人（いなければ出さない） | スタンした人 |

- 人は参加番号（`SweeperNetPlayer.PlayerIndex`）で渡す。名前は `SpaceJunkSession.NameOf`、色は体の色（`SweeperPlayer.PlayerColor`）
- 新しいできごとを足すときは、`ActivityKind` に足し、`ActivityIconPainter` に仮の絵を足して、出したい所で `ActivityFeed.Report(種類, した人, された人)` を呼ぶ。OFF のときは何もしないので、呼ぶ側で ON かを見なくてよい（重い処理を挟むときだけ `FeedEnabled` を先に見る）

## 表示

- 画面に重ねる Canvas（並び順 15。名前のタグより手前、デブリセットのお題の枠より奥）。1920×1080 を基準に伸び縮み
- **自分のチームのゴールが画面の右半分に見えていれば右上、そうでなければ左上**に並べる（0.5 秒ごとに見直す。デブリセットのお題の枠と同じ考え方）。上からの位置は、お題の枠より下（上から 300）
- 新しい行がいちばん上。5 行まで。6 秒で消える（最後の 0.5 秒で薄くなる）
- 見た目の数値はいまはコードの定数（`TopOffset` など）。中身が決まったらプレハブにしてインスペクターで変えられるようにする

## 仮の絵

- `Resources/ActivityIcon_〜.png` があればそれを使い、無ければ `ActivityIconPainter` がその場で描く
- 本物の素材が来たら、**同じ名前の画像で上書きするだけ**でよい（Sprite として読み込む設定にする）
- `Tools > StarSweepers > 活躍ログの仮アイコンを書き出す` は、まだ無い画像だけを書き出す（あれば上書きしない）

## 気をつけること

- 各PCが自分で見たできごとを出すので、爆弾のスタンは、PCによって当たった・当たらないがずれると行がずれることがある（`リスクリスト.md`）
- 奪ったの判定は「つかんでいる人の番号が、別のチームの人の番号へ直接変わった」こと。引っ張り合いの決着と、つかんでいた人の光線が切れて残った人に移ったときの両方が入る

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 新規作成 |
