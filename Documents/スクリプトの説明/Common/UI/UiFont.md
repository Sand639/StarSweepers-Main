# UiFont（画面の文字のフォントを用意する）

| 項目 | 内容 |
| --- | --- |
| スクリプト | `StarSweepers/Assets/Scripts/Common/UI/UiFont.cs`（本体。static クラス）・`UiFontLibrary.cs`（Black を指しておく置き場） |
| 付いている場所 | シーンには置かない。使う側のスクリプトが `UiFont.Find(...)` などを呼ぶ |
| 使うファイル | `Assets/Resources/HarmonyOS_Sans_SC_Regular.ttf`（ふつうの太さ）・`Assets/Resources/UiFontLibrary.asset`（`Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf` を指している） |
| 関係するドキュメント | `使用素材とライセンス.md`（HarmonyOS Sans の行。**ゲームの中に使っていると書くのが条件**） |

## 何をするスクリプトか

Unity に最初から入っている文字は日本語を持っていないので、そのままだと四角（□□□）になる。
画面に文字を出すスクリプトは、ここからフォントを受け取って使う。

## 関数

| 関数 | 返すもの | 使っている所 |
| --- | --- | --- |
| `Find(size)` | **HarmonyOS Sans SC Regular**。無ければパソコンの日本語フォント（Yu Gothic UI など）、それも無ければ Unity の標準の文字 | タイトルの予備の画面（`TitleScreen` のプレハブ。タイトルのシーンでは使っていない）だけ |
| `FindBlack(size)` | **HarmonyOS Sans SC Black**（太い字）（リアクションと勝利演出は、プレハブに直接 Black を入れてある）。無ければ `Find` と同じもの | **ロビーと試合の画面の文字ぜんぶ**：ロビーの画面・ラウンドの始まり／着地／ゴールへ飛ぶ演出の文字・名前の札（`SpaceJunkNameplate`）と名前タグ（`SweeperNameTag`）・デブリセット・イベントの帯・「復活まで」と勝敗の表示・接続が切れたときの知らせ・ロビーコンソール・ポーズ画面（`PauseMenu` が `Awake` でプレハブの文字を全部替える） |
| `BlackTmp()` | Black から作った **TextMeshPro のフォント**（最初に呼ばれたときに作る） | `ApplyBlack` の中 |
| `ApplyBlack(label)` | TextMeshPro の文字を Black にする。縁取りなどを付けたマテリアルなら、その見た目を写した Black 用のマテリアルを作って付ける | 「RED win!」（`RoundWinnerTransitionEffect`）・得点の数字（`TeamScoreBarUI`） |

## OnGUI（Unity の古い表示の仕組み）で使うとき

- 文字の見た目（`GUIStyle`）を作るときに `font = UiFont.FindBlack(…)` を入れる
- `GUILayout.Button` など、見た目を渡さずに描くものまで替えたいときは、`DraggableGuiPanel` の `Font` に入れる。
  小窓の中を描いている間だけ `GUI.skin.font` を差し替え、終わったら戻す（ほかの小窓には移らない）。帯の名前は、フォントを入れた枠の見た目で描く
- デバッグ用の小窓（3〜5キー・0キー）は替えていない（Unity の標準の文字のまま）

## 気をつけること

- **Black は「もう太い字」なので、太字（Bold）の指定はしない。** 指定すると、Unity が無理に太らせてつぶれる。直した所は太字の指定を外してある。プレハブで太字になっている文字は、フォントを入れるときに `UiFont.WithoutBold` で外す（斜体は残す）
- Black の ttf の取り込み設定（Font Names）に、Regular と同じくパソコンのフォント（Yu Gothic UI など）を並べた。Black に無い字は、それで代わりに出る
- TextMeshPro のフォントは、**ゲームを動かしたときに ttf から作る**（72pt・余白 7・1024×1024・使うときに字を足す形）。英数字と記号の95字は最初に焼き込む。
  1024×1024 には 140 字ほどしか入らない（あふれた字は TextMeshPro が黙って別のフォントで出す）ので、**漢字やかなを TextMeshPro で Black にするなら、大きさを見直す**
- 縁取りのマテリアルを写すときは、字の画像（`_MainTex`）・画像の大きさ・`_GradientScale`（余白＋1）を Black のものにして `ShaderUtilities.UpdateShaderRatios` をかける。シェーダーとキーワード（`OUTLINE_ON`）は元のまま
- 得点の数字は、ステージに置いているフレーム版（`TeamScoreBarFrameUI`）では**出さない設定**（`showScoreNumbers` が off）。出すようにすると Black で出る

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | 新規作成（Black を使う `FindBlack`・`BlackTmp`・`ApplyBlack` と、置き場の `UiFontLibrary` を足したとき） |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | ロビーと試合の画面の文字を全部 Black にしたので、関数の表と太字の外し方（`WithoutBold`）を直した |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | ポーズ画面も Black にしたので表を直した |
| 2026/12/15 | Claude Code（依頼：大槻 海斗） | 勝利演出とリアクションは、プレハブに Black を入れた形になった（`FindBlack` は呼ばない。フォントを変えるときはプレハブを直す） |
