# LobbyButtonSign（ロビーのボタンの説明の文字）と、プレハブを作る道具 LobbyButtonSetup

| 項目 | 内容 |
| --- | --- |
| スクリプト | `Assets/Scripts/Lobby/Gimmick/LobbyButtonSign.cs`、道具は `Assets/Scripts/Lobby/UI/Editor/LobbyButtonSetup.cs` |
| 付いている場所 | `Assets/Prefabs/Gimmick/LobbyButton.prefab`（土台）と、そのバリアント `LobbyButton_Settings`・`_Name`・`_Color`・`_Respawn` |
| 置いてあるシーン | `Assets/Scenes/MainLoop/Lobby.unity`（4 つ） |
| 関係するドキュメント | `機能ドキュメント/ロビーのボタンの色と説明.md` |

## 何をするスクリプトか

ボタンの横の床に「何をするボタンか」を、縁取り付きの文字（`OutlinedWorldText`）を寝かせて貼る。**このPCで操作しているプレイヤーがボタンから Show Distance（4.5m＝床の1.5マス）以内に来たときだけ**、Fade Time（0.15秒）で出て、離れると消える（2026/12/18 に変更。前はボタンの上に浮かべ、いつも出していた）。
ボタンの色は、このスクリプトではなく**プレハブのマテリアル**で付けている。

## プレハブの作り

```
SM_ButtonSet.fbx（鈴木さん＝TIARA1230 さんのボタンのモデル）
└ LobbyButton.prefab（モデルのバリアント）… LobbyButtonSign を付け、台（Button_House）を濃い灰色 LobbyButtonHouse.mat に
   ├ LobbyButton_Settings … ふた（Button_Cap）青・「ゲーム設定」
   ├ LobbyButton_Name     … ふた 緑・「名前を変える」
   ├ LobbyButton_Color    … ふた ピンク・「色を変える」
   └ LobbyButton_Respawn  … ふた オレンジ・「物資を出し直す」
```

- マテリアルは `Assets/Art/Materials/LobbyButtonCap_〜.mat`・`LobbyButtonHouse.mat`（URP の Lit）。**色を変えるときはマテリアルの Base Map の色を変える**
- 文字の色・大きさ・置く距離・出る距離は、各プレハブの `LobbyButtonSign` で変えられる（初期値は土台の `LobbyButton` に書いてある。Floor Offset 2.8・Show Distance 4.5 など）
- **押したときの働き（端末の部品）はプレハブに入れていない。** シーンに置いたボタンに付いたまま（`ColorChangeTerminal`・`SpaceJunkLobbyTerminal`・`SpaceJunkForceRespawnButton`。名前のボタンは飾りで、働きは下の赤い箱の `NameChangeTerminal`）。物資を出し直すボタンは通信の部品（NetworkObject）とシーンの物（DebrisPoint）への参照が要るため、プレハブに入れると壊れやすい
- 新しくボタンを置くときは、バリアントを置いてから、働きの部品を付ける

## 流れ

- `Start` … 親を持たない文字を作る（ボタンの子にすると、ボタンの縮め方 0.7 倍で文字も縮むため）
- `Start` で床の高さも決める … ボタンの見た目（子の Renderer）の下の端を床とみなす
- `Update` … `SweeperNetPlayer.All` のうち自分のもの（IsOwner）が、ボタンから横の距離で Show Distance 以内にいるかを見て、文字の濃さ（Alpha）を 0〜1 へ近づける
- `LateUpdate` … 文字を、ボタンから Floor Offset ぶん横（Floor Direction。空ならロビーの真ん中 X=0 の側）の床の上（Floor Lift ぶん浮かせる）へ動かし、床に寝かせる（X に 90 度。左右の向きだけカメラに合わせる。`OutlinedWorldText.FaceCamera` は OFF）
- `OnEnable`／`OnDisable`／`OnDestroy` … 文字も一緒に出す・隠す・消す

## 道具（メニュー）

| メニュー | すること |
| --- | --- |
| `Tools > StarSweepers > ロビーのボタンのプレハブを作る` | マテリアル（無ければ作る。あれば色はそのまま）と、土台・4 種類のプレハブを作る。**プレハブはまるごと作り直す**ので、手で直したプレハブの値は消える（2回目からは使わず、プレハブを直接直すほうがよい） |
| `Tools > StarSweepers > ロビーのボタンをプレハブに置き換える（MainLoop・Lobby）` | Lobby のシーンにある `SM_ButtonSet` のモデルを、どの端末のボタンかを見て（ボタン自身の部品、無ければ真下 1m 以内の端末）バリアントに差し替える（`ReplacePrefabAssetOfPrefabInstance`。付けてある部品・位置・大きさはそのまま） |

## 気をつけること

- ロビーの床は白いので、文字の縁取りは**濃い紺色**にしている（頭の上の名前は白い縁取り。宇宙の暗い背景の上に出るため）
- **新しい欄を足したら、土台のプレハブ `LobbyButton` にも値を書いておく。** 欄の初期値をスクリプトで変えても、Unity が前に読み込んだプレハブの結果（Library）に古い初期値が残っていて、反映されないことがあった（2026/12/18。Floor Offset を 1.9 → 2.5 にしても 1.9 のままだった）
- 2026/12/16 の時点で、ゲーム設定の端末は「箱（SettingsTerminal）」と「その上のボタン」の両方に `SpaceJunkLobbyTerminal` が付いている（前から。`リスクリスト.md`）

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 新規作成 |
| 2026/12/18 | Claude Code（依頼：小野田 喬） | 床に貼る形・近づいたときだけ出る形に変えたことを書いた。画面なしの Unity で値の古い読み込み結果が残ることがあったので、値はプレハブに書いておくこと（下の「気をつけること」） |
