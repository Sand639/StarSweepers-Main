# OutlinedWorldText（3D の世界に浮かべる、縁取り付きの文字）

| 項目 | 内容 |
| --- | --- |
| スクリプト | `Assets/Scripts/Common/UI/OutlinedWorldText.cs` |
| 付いている場所 | 遊んでいる間に作られる（シーンやプレハブには置かない） |
| 使っているスクリプト | `LobbyButtonSign`（ロビーのボタンの説明）、`GoalPointPopup`（ゴールの「＋1」） |

## 何をするスクリプトか

3D の世界に文字（`TextMesh`）を浮かべ、まわりを縁取る。毎フレーム、カメラと同じ向きにそろえる（ビルボード）。
文字は Black のフォント（`UiFont.FindBlack`）。

## 作り

```
（Create で作った物）OutlinedWorldText
├ Text        元の文字（重なり順 1＝手前）
├ Outline0〜7 縁取りの写し（重なり順 0＝奥。8 方向に少しずらし、少し奥に置く）
```

- `Create(親, 名前, fontSize, characterSize, 縁取りの割合, 基準の位置)` で作る。**元の文字を先に作る**ので、`GetComponentInChildren<TextMesh>()` は元の文字を返す
- `Text`・`Color`・`OutlineColor`・`Alpha`（全体の濃さ。消えていく演出用）を変えられる
- `FaceCamera` を false にすると、向きをそろえない

## 気をつけること

- 縁取りのずらし幅は「`characterSize × fontSize × 0.1` × 割合」。この物を拡大・縮小すれば縁取りも一緒に伸び縮みする
- 透明な物として描かれるので、元の文字と縁取りの前後は「重なり順（sortingOrder）」で決めている。ほかの透明な物と重なったときの前後は、カメラからの距離で決まる
- 日本語を出せる（TextMeshPro ではなく昔からの `TextMesh` を使っているのは、作ったその場で日本語の字を足せるため）

## 変更ログ

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 新規作成 |
