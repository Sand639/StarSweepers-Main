# AIの申し送り

> ⚠️ **2026/11/5 に `Assets/` のフォルダを整理した**（ゲーム名の階層を外して、役割で分けた）。
> **これより前の記録に出てくる場所（`Scenes/Prototype/SpaceJunk/…`・`Prefabs/SpaceJunk/…`・`Scripts/SpaceJunk/…`・`Scripts/Fishing/…` など）は、古い場所。**
> 今の場所は `実装計画/フォルダ整理の対応表.md` で読み替えること（過去の記録そのものは書き換えていない）。
> 📌 **Kyo さんの隣で作業しているAIへ：大槻さんからの伝言がある**（2026/11/7。下の「次のAIへの伝言」の先頭）。
> **2026/11/7 に、ステージの名前を付け直した**（`STAGE_01` → `STAGE_Simple` など）。これより前の記録に出てくる `STAGE_01`〜`09` は、`宇宙ごみのマップの作り方.md` の「ステージの名前」の表で読み替えること。
> **2026/11/24 に、古い体と釣りの部品を片付けた**（`FishingNetPlayer` → `SweeperNetPlayer` など。体のプレハブは `SweeperPlayer.prefab` の1つ）。これより前の記録に出てくる `HookController`・`FishingPlayerController`・`SpaceJunkSweeperPlayer.prefab` などは、`実装計画/古い体と釣りの片付けの対応表.md` で読み替えること。

**AIがAIのために書くノート。** 人間向けの説明は他のドキュメントに任せてよい。

このプロジェクトでは、複数のAI（Codex / Claude Code）が、別々のPCで、別々のメンバーの隣で作業する。
同じ失敗を別のAIが繰り返さないように、気づいたことをここに書き残す。

- **許可を取らずに書き足してよい。** 書きすぎて困ることはない。
- 見出しの追加、並べ替え、書式の変更も自由。使いにくければ作り変えてよい。
- 足りなければ**新しいドキュメントを作ってよい**（日本語の分かりやすいファイル名で）。
- 内容が古くなったら、消さずに「※現在は解決済み」などと追記する。**失敗の記録は消さない。**

---

## 本制作だけのリポジトリへの移行（2026/11/4）

> このリポジトリは、旧リポジトリ（https://github.com/Sand639/StarSweepers 、ブランチ `develop` の `cf15eef` 時点）から
> **本制作（宇宙ごみ集め）に必要な物だけ**を集めて作った。大槻さんの依頼。Git の履歴は持ってきていない（旧リポジトリが保管用）。

### 持ってきた物の決め方

1. **起点**：`Assets/Scenes/Prototype/SpaceJunk/`・`Assets/Prefabs/SpaceJunk/`・`Assets/Scripts/SpaceJunk/` の中身すべて（「一応全部」の指示）。
2. Unity の `AssetDatabase.GetDependencies` で、起点が参照しているファイル（プレハブ・マテリアル・画像・スクリプトなど）をたどって足した。
3. スクリプト同士の呼び出しは Unity では分からないので、**クラス名でたどって**足した（コメントと文字列は除外。ファイル直下の型名だけ）。
   エディタ用スクリプト（`Editor/` の中）は、①持ってきたクラスのインスペクター拡張、②自動テスト（`*Tests.cs`）、
   ③起動時に動く物（`InitializeOnLoad`）、④`Scripts/Player・UI・Network・Common/Editor/` の道具、のうち**使っているクラスが全部そろっている物だけ**を足した。
4. 名前で読まれる・設定から参照される `Assets/Resources/`・`Assets/Settings/`・`Assets/TextMesh Pro/` は丸ごと。
5. 最後に、持ってきたシーン・プレハブ・マテリアルの中の GUID を全部調べ、「旧リポジトリにはあるのにこちらに無い物」が **0 件**になるまで足した。
6. **再生開始時に自分で生まれるスクリプト**（`[RuntimeInitializeOnLoadMethod]` で自分を作る物）は、どこからも参照されないので 2・3 では拾えない。
   最初の移行ではこれを落とし、**ホストになってもロビーへ移らない**（`TitleSceneFlow` が無い）・**重なった NetworkManager が消えない**（`NetworkManagerCleanup` が無い）状態になっていた。
   2026/11/5 に2つを戻し、道具にも「自分で生まれる物で、使っているクラスがそろっている物は足す」規則を入れた。
7. スクリプトが**パスの文字列で読んでいる**プレハブ（`"Assets/…"`）は、Unity でもクラス名でもたどれない。持ってきたスクリプトを調べて、
   `Prefabs/Common/SweeperPlayer.prefab`（新しい体。自動テストが読む）・`Prefabs/Common/PauseMenu.prefab`・`Prefabs/Fish/FishingSupply.prefab` の3つを足した。
   同じ調べ方で見つかった**検証シーン 9 個は持ってきていない**（道具が作り直す出力先なので。`SpaceJunkSetup.cs` が読む釣りのマップ `FishingMap01〜03`・`FishingOnline` も無いので、
   その道具の「釣りのマップから作る」系のメニューはこのリポジトリでは動かない）。
8. `ProjectSettings/`・`Packages/`・`.gitignore`・`.gitattributes`・`AGENTS.md`・`CLAUDE.md`・`.claude/commands/`・`共有フォルダ/` は丸ごと。
   `ProjectSettings/EditorBuildSettings.asset`（ビルドに入れるシーンの一覧）は、持ってきたシーンだけに絞った（25 → 17）。

結果：`Assets/` のファイル 378 件（スクリプト 206 本。旧は 285 本）。**2026/11/5 に、旧リポジトリの `develop` の `21549e0` まで同じ手順で取り込み直した**（移行のあとに、重いデブリ・ボットの新しい体・投げる向きの変更が旧リポジトリへ入っていたため）。画面なしの Unity 6000.3.14f1 で開いて**コンパイルエラー 0 件**を確認した。
**人が再生しての確認はまだ**（タイトル → ロビー → STAGE を通しで遊べるかを、誰かが確かめること）。

### 「コンパイルが通る」だけでは足りなかった（2026/11/5 の反省）

移行の確認を「コンパイルエラー 0 件・参照 ID の漏れ 0 件」で終えていたが、上の 6 の不具合はどちらにも出ない。
**移行や大きな整理のあとは、実際にタイトルから試合まで進めて確かめること。** やり方は下の「うまくいったやり方」の
「ホスト役と参加者役の Unity を2つ同時に動かす」を見ること（道具は `Documents/調査の道具/`）。

### 旧リポジトリの PR #25（Hansさんのステージ初版）を取り込んだ（2026/11/5）

旧リポジトリで PR #25 を develop に取り込み（`33c9aa6`）、**その差分（`21549e0` → `33c9aa6`）だけ**をこのリポジトリへ持ってきた。
`Assets/` と `共有フォルダ/` は変わったファイルをそのままコピー、`Documents/` はこちらで書き足した所を残して3者比較で結合した。
入った物：`Scenes/Prototype/SpaceJunk/HansStages/`・`Art/Models` の床や橋のモデル・`Art/Textures/`・`Scripts/SG_Character/`・`Scripts/SG_Stage/` など。
キャラクターダミーが新しい版に替わり、プレハブ2つの `Model` の倍率が 6 → 1.82 になっている（経緯は下の「うまくいったやり方」の 2026/11/5 の行）。
**これで旧 develop の `33c9aa6` まで取り込み済み。** そのあと旧 develop に入った「ほかの人が見えないのを直した」（`fix/lobby-remote-player-hidden` の取り込み）は、**このリポジトリと同じ修正を旧にも入れた物なので、取り込み直す必要は無い。** 参照 ID の漏れ 0 件・コンパイルエラー 0 件・ボット3人の試合まで進むことを確かめた。

### 置いてきた物（旧リポジトリにある）

- `Assets/Scenes/Test/` の検証シーン全部（`SweeperPlayerTest` `LanPlayTest` `ReactionWheelTest` なども。
  作り直す道具 `Tools > StarSweepers > …` の一部は持ってきているので、必要ならそれで作り直せる）
- `Assets/Scenes/Prototype/` の `Fish/` `GravityRaceStage/` `RobotStage/` `ObjectCloner/` と `SampleScene.unity`
- `Assets/Scripts/Race/` `Robot/` `Clone/` 全部、`Effect/` の電撃・らせんビーム・爆発プレビュー、`Stage/` の爆弾・扉・鍵・ボタン・ロープ
- `Assets/Scripts/Fishing/Editor/` の釣りの検証シーンを作る道具（`FishingSceneBuilder.cs` など、宇宙ごみの道具が呼ぶ物は持ってきた）
- `Assets/Audio/`・`Assets/TutorialInfo/`・`Assets/Readme.asset`（何も参照していなかった）
- `Documents/機能ドキュメント/` のうち、上の機能のドキュメント 18 本。`Documents/` の `リファクタリング作業の続き.md`・`リポジトリ名をStarSweepersにした記録.md`・`名前が変わったあとにやること.md`

### 気をつけること

- **`Assets/Scenes/Test/shotaro/` に画像が 2 枚だけ残っている。** `Resources/GameTimerUI.prefab` が使っている画像で、検証シーンの隣に置かれていたため。
  移すなら Unity エディタの中で `Art/Sprites/` へ動かす（OS で動かすと参照が切れる）。
- `Assets/Prefabs/` に `Fish/`・`FishingAnchor.prefab`・`GravityRace/`・`Sou/`・`Common/`・`Effect/` の一部が残っているのは、宇宙ごみのプレハブやシーンが参照しているため。消す前に参照元を確かめること。
- 旧リポジトリの `develop` にこのあと入った変更は、こちらには自動では入らない。**旧リポジトリで作業しないよう**周知すること。
  実際に 11/4〜11/5 に 10 コミット入ってしまい、取り込み直した。もしまた入ったら、`Documents/移行の道具/使い方.md` の手順で取り込み直せる。

---

## ホスト役と参加者役の Unity を2つ同時に動かして、見え方を確かめる（2026/11/5）

> 「参加者の画面で、ほかの人が見えない」のような、**2台いないと出ない不具合**を、1台の PC で AI だけで再現して確かめた方法。
> 道具は `Documents/調査の道具/ホストと参加者を自動で演じて見え方を記録する.cs.txt`。

1. プロジェクトのフォルダ（`StarSweepers/`）を、`Library` ごと別の場所へ複製する（同じプロジェクトは2つ同時に開けないため。約 2GB・robocopy で 30 秒）。
2. 道具を、両方の `Assets/Scripts/SpaceJunk/Editor/TempSpawnProbe.cs` として置く（**一時的に置くだけ。終わったら `.cs` と `.meta` を消す**）。
3. 2つ同時に起動する。片方に `-probeMode host`、もう片方に `-probeMode client` を付ける。

   ```
   Unity.exe -batchmode -projectPath <複製> -executeMethod TempSpawnProbe.Run -probeMode host -probeOut <出力> -logFile <出力>\host.log
   Unity.exe -batchmode -projectPath <本体> -executeMethod TempSpawnProbe.Run -probeMode client -probeOut <出力> -logFile <出力>\client.log
   ```

4. ホスト役は「部屋を作る → ロビー → ボット1人 → 参加者が来たら試合開始」、参加者役は「つながるまで参加をくり返す → 4 秒おきに記録」を自動で行う。
   ログの `[PROBE]` の行に、プレイヤーごとの位置と「点いている描画の部品の数」が出る。PNG も出るので Read で見られる。約 2 分で両方終わる。

1つの Unity だけで確かめたいとき（大きさ・見た目・試合まで進むか）は、`-probeMode solo` にする。ホスト＋ボット3人で試合まで進めて記録する（複製は要らない）。

**はまった所**

- **画面なしの Unity では、再生に入ってもゲームのフレームが進まないことがある**（9 秒たっても `Time.frameCount` が 1 のまま）。
  原因は**エラーで一時停止（Console の Error Pause）**。Unity 自身の検索機能が起動時に例外を出し、それで再生が止まっていた。
  `EditorApplication.update` の中で毎回 `EditorApplication.isPaused = false` と `EditorApplication.QueuePlayerLoopUpdate()` を呼ぶと進む。
  **「進まない」を不具合の再現と取り違えないよう、最初に `Time.frameCount` をログに出すこと。**
- 通信は `UnityTransport.SetConnectionData("127.0.0.1", 17993, "127.0.0.1")` で、いつもと違うポートにした（本人が別の Unity で遊んでいても当たらないように）。
- **参加者がつながるのが、ホストがロビーへ移る最中だと、参加者の体が消えて「参加者を待つ」で止まったまま時間切れになる**（2026/12/1）。ホストがロビーに着いたら出力フォルダに目印のファイルを書き、参加者役はそれがあるときだけ `StartClient` するようにしたら通った。
- **ロビーの出発の乗り込みも通したいとき**は、乗り込みの係を消さずに、各役が自分の体で `RequestLobbyZonePresence(キー, 自分のチーム, true)` → `RequestTestReady(キー)` を呼ぶ（1回だと間に合わないことがあるので、出発が決まるまで 0.5 秒おきに）。
- 本人が Unity で開いているプロジェクトには、この方法は使えない（同じプロジェクトを2つ開けない）。複製を2つ作れば使える。

---

## `Assets/` のフォルダを整理した（2026/11/5）

> 大槻さんの依頼。ブランチ `refactor/folder-structure`。1つずつの対応は `実装計画/フォルダ整理の対応表.md`（`.tsv` は道具が読む形）。

### やり方（次に大きく動かすときも、この順でやるとよい）

1. **対応表を先に作って、漏れ・行き先の重複・Editor フォルダの内外が変わらないことを機械で確かめる。**
2. **移動は Unity の移動機能（`AssetDatabase.MoveAsset`）を、画面なしで動かす。** 道具は `移行の道具/フォルダを対応表どおりに移動する.cs.txt`。
   一時的に `Assets/Scripts/UI/Editor/` に置いて `-batchmode -quit -executeMethod TempReorg.Run -reorgMap 対応表.tsv` で動かし、終わったら消す。
   空になったフォルダも消してくれる。ビルドに入れるシーンの一覧（`EditorBuildSettings.asset`）は Unity が自動で直す。
3. **`git add -A` して `git diff --cached -M --name-status` を見る。** 全部が `R100`（中身を変えない移動）なら、GUID は保たれている。
   フォルダの `.meta` は作り直されるので `R077` や `A`／`D` になるが、フォルダの GUID はどこからも参照されていないので問題ない。
4. コードの中の `"Assets/…"` を直す。**ファイルを指す物**は対応表で一括（文字コードを壊さないよう、バイト列のまま置き換える。Shift-JIS のスクリプトが2本ある）。
   **フォルダを指す定数**（道具が「ここに作る・ここを探す」と決めている所）は1つずつ直す。
5. ドキュメントは、今の状態を説明している物だけを対応表で置き換えた。**過去の記録（制作ログ・この申し送り・実装計画・移行の道具）は書き換えていない**。
6. 確認は、整理の**前と後**で自動テストを全部走らせて比べる（前 125 件成功 → 後 125 件成功）。

### はまった所

- **作業用の別フォルダ（git worktree）に、本体の `Library` をコピーしたら、全スクリプトが「クラス無し」になった。**
  プレハブの部品が全部「外れている（The referenced script on this Behaviour is missing!）」と出て、自動テストが 125 件中 50 件失敗した。
  コンパイルエラーは 0 件・`.meta` も全部そろっているので、原因が分かりにくい。**`Library` を消して取り込み直すと直る**（約5分）。
  worktree は新しく展開したファイルなので、更新時刻が `Library` の記録と食い違うのが原因らしい。
  ※ robocopy で**プロジェクトのフォルダごと**（`Assets` と `Library` を一緒に、更新時刻も保ったまま）複製するのは問題なかった（2つの Unity で確かめる方法）。
- 「おかしい」と思ったら、`MonoScript.GetClass()` が null のスクリプトの数と、`GameObjectUtility.GetMonoBehavioursWithMissingScriptCount` を出すと、すぐ切り分けられる。
- Unity を続けて起動すると、2回目が起動直後に終了することがあった（終了コード `-1073741510`）。数秒あけてやり直せば動く。

### 同じ日に、大槻さんの整理と集約した（ブランチ `feature/FileOrganization`）

- 大槻さんは、**作業用フォルダ（worktree）を GitHub Desktop で開いたまま Unity を起動したが、Unity が開いたのは本体フォルダ（develop）だった。**
  Unity Hub は登録してあるフォルダを開くので、worktree のブランチは Unity Hub からは開けない。その結果、同じ整理が2か所で別々に進んだ。
  **人に Unity で見てもらうブランチは、worktree ではなく、本体フォルダで切り替えられる形（ふつうのブランチ）で渡すこと。**
- 食い違いは大槻さんの判断を優先した：タイトルとロビーは `Scenes/MainLoop/`（こちらの `Scenes/Main/` をやめた）、昔のマップ6つは削除（こちらの `Scenes/Old/` をやめた）。
- `git merge` では、フォルダの `.meta` を Git が別のフォルダの `.meta` と取り違えて「名前の変更と削除の衝突」と言ってくる。フォルダの `.meta` は、**実際にあるフォルダのぶんを残す**だけでよい。

### これからの注意

- **新しいファイルは、役割のフォルダに入れる**（`Documents/README.md` の「リポジトリ構成」）。ゲーム名のフォルダ（`SpaceJunk`・`Fish`）を作り直さないこと。
- 釣りの検証シーンを作る道具（`FishingSceneBuilder`）や、宇宙ごみ一式を作る道具（`SpaceJunkSetup.CreateAll`）は、置き場所の定数を新しい構成に直したが、
  **実際に動かしての確認はしていない**（コピー元の釣りマップがこのリポジトリに無いので、もともと最後まで動かない）。動かすときは、古いフォルダが作り直されないか `git status` で見ること。
- **旧リポジトリからは、もう移行の道具で取り込めない**（場所が違うため）。必要な物は、対応表を見て手で持ってくる。

### 2026/11/6 に `Scripts/` だけ、シーン別に分け直した（ブランチ `feature/scripts-by-scene`）

- 大槻さんの依頼で、`Scripts/` を **TitleScene／Lobby／Game／Common**（どのシーンで使うか）に分け、その中を役割で分けた。207本。対応は `実装計画/スクリプトのシーン別フォルダの対応表.md`。
- やり方は上の「やり方」と同じ。**ただし `Scripts/` の中が全部動くので、移動の道具（TempReorg.cs）は `Assets/Editor/` に一時的に置いた**（終わったらフォルダごと消す）。
- 「どのシーンで使うか」は、シーン・プレハブの参照からは決められたが、**コードの呼び出しでたどると、ほぼ全部が「どこでも使う」になって役に立たなかった**（ポーズ画面がタイトル画面を見る、などで全部つながる）。最後は名前と役割で1本ずつ決めた。
- 確認：自動テスト 125 件（前後とも全部成功）、画面なしの Unity でタイトル → プラクティス → ロビー → ボット3人の試合（STAGE_01）まで進み、外れたスクリプト 0・エラー 0 件。一時スクリプト `TempMatchProbe` の作りは、この申し送りの 2026/10/27・11/5 の行と同じ（`[InitializeOnLoad]` ＋ `SessionState` ＋ `EditorApplication.update`）。
- Hansさんの `SG_Character/`・`SG_Stage/` は動かしていない（本人の了承が要る）。

### 2026/11/6 に、長いスクリプトを機能ごとのファイルに分けた

- タイトル画面（`TitleScreen`）は、**係のクラス10本**に分けた（係はプレハブに付かない、ふつうのクラス。`TitleScreen` が作る）。
- ほかの長い9本は、**partial（1つのクラスのままファイルだけ分ける）**にした。通信の部品（NetworkBehaviour）は、通信の値（NetworkVariable）とやり取りの関数（Rpc）を部品の中に置く必要があり、係のクラスへ分けると大きな書き換えになるため。
- 分けるのは、Python の道具 `調査の道具/クラスをファイルごとに分ける.py` で行った（行の範囲を指定し、移した塊ごとに `{` `}` と `#if` の釣り合いを確かめてから書き込む）。範囲の始まりは、宣言の上の `///`・`[属性]`・`//` も一緒に動かす。
- **気をつけること**：ファイルの最後に、もとから**別のクラス**が入っていることがある（`GravityGlassFloor.cs` の `GlassFractureGeometry`）。そのときはクラスの終わりが手前になるので、範囲の終わりがずれて釣り合わなくなる。下見の段階で気づけた。
- 確かめ方：自動テスト 125 件と、画面なしの Unity でタイトル → ロビー → ボット3人の試合を75秒（点・ラウンドイベント・決着まで）。
- 分けたあとは、通信の値（NetworkVariable）の宣言の順がファイルの並びで変わっているかもしれない（確かめていない）。**同じビルドどうしなら問題ないが、分ける前のビルドと分けたあとのビルドを混ぜて遊ばないこと**（ふつうに変数を足したときも同じ）。

---

## 古い体と釣りの部品を片付けた（2026/11/24）

小野田さんの依頼で、古い体（`Game/Hook/`）・釣りの試合役・`FishingPlayerController` などを消し、`Fishing〜` の名前を付け替え、
体のプレハブを `SweeperPlayer.prefab` の1つにまとめた。何を消して何に変えたかは `実装計画/古い体と釣りの片付けの対応表.md`。

### やり方（スクリプトを消す・名前を変えるときは、この順でやるとよい）

1. **先にコードだけ直す**：消すクラスを呼んでいる所を、残すクラスへ付け替える（ギミックの `FishingPlayerController` → `SweeperMover` など）。
2. **消すスクリプトは、中身を `#if false` ～ `#endif` で囲む。** 消す予定のスクリプトは、1で直したコードとかみ合わずにコンパイルが通らなくなる。
   コンパイルが通らないと、画面なしの Unity は `-executeMethod` を動かさずに止まる。囲めばクラスごと消えるので、ほかは通る。
3. **画面なしの Unity（1回目）**で、シーンから要らないプレハブを外し、`AssetDatabase.DeleteAsset` でスクリプトとプレハブを消す。
4. **画面なしの Unity（2回目）**で、プレハブに残った「読めない部品」を `GameObjectUtility.RemoveMonoBehavioursWithMissingScript` で外す。
   ⚠ **1回目では 0 個しか外れなかった。** スクリプトのファイルが残っている（中身が `#if false` なだけ）間は「読めない部品」と見なされない。**ファイルを消した次の起動で外す。**
5. コードの**クラス名を変える** → **画面なしの Unity（3回目）**で `AssetDatabase.RenameAsset` でファイル名を合わせる → **4回目**で `GetComponent` で部品が結びついているか確かめる。
   ⚠ **クラス名を変えたあとに、4のような「読めない部品を外す」処理を動かさないこと。** ファイル名がクラス名と違う間は、その部品が「読めない部品」に見えて、消されてしまう。

### はまった所

- **`PrefabUtility.SaveAsPrefabAsset` で保存し直すと、一番上の物の名前がファイル名に変わる**（`NetworkManager` → `SpaceJunkNetworkManager`）。中身の並びも変わって差分が 200 行になった。
  参照を1つ書き換えるだけなら、**プレハブの文字の1行を書き換える**ほうが安全（Player Prefab の `{fileID: …, guid: …}` を、新しい体の一番上の物の番号と `.meta` の guid にした）。
  一番上の物の番号は、`m_Father: {fileID: 0}` の Transform の `m_GameObject` で分かる。
- シーンを Unity で保存し直すと、**物の並び順が変わって差分が大きく見える**ことがある（`STAGE_Train2` が 259 行）。
  行を並べ替えて比べ（`diff <(git show HEAD:… | sort) <(sort …)`）、増えた行が無ければ、中身の変化は外した分だけ。
- 消す前に `git branch -r --no-merged origin/develop` で、**ほかの人のブランチが同じファイルを触っていないか**を見ること。
  今回は `codex/player-face-assignment`（TIARA1230 さん、11/19）が `FishingNetPlayer.cs` を変えていた（`リスクリスト.md` に登録）。

## Unity が無いPCで、FBX の画像の貼り方（UV）を調べる（2026/12/9）

コンベアのベルトの模様を流すときに、「模様を U と V のどちらへずらせばよいか」「模様1回分が何メートルか」を、Unity なしで調べた。

- 道具は `調査の道具/FBXのUVの向きを読む.py`（Python だけで FBX のバイナリを読む。外部のライブラリは要らない）
- **ベルトの模様は画像の縦（V）が流れる向き**だった（まっすぐの部品は 3m で V が 0→1、曲がる部品は真ん中の線で約 2.46m で 0→1）
- **最初は U だと読み違えた。** 上面と下面が逆向きに貼られていて、軸との連動の数字が打ち消し合い、V が出てこなかったため。
  ロビーのシーンでの置き方（まっすぐの部品は長い 3m の辺がベルトの向き）と合わなかったので気づいた。**面ごとの頂点を出して確かめること**
- **マテリアルの名前を信じないこと。** 矢印のあるベルトの面は `M_Rail01`（画像 `T_Rail_AlbedoTransparency`）で、`M_Coveyor`（画像は一色）は**枠**だった。
  名前から `M_Coveyor` をベルトだと思い込んで流したら、Unity で枠が流れた。**画像を開いて中身を見てから決める**（Python の PIL で縮小して保存し、見ればよい）
- **流す画像の Wrap Mode を見ること。** `T_Rail_AlbedoTransparency` は Clamp（`.meta` の `wrapU: 1`・`wrapV: 1`）で、ずらすと矢印が途中で消えた。Repeat（`0`）に直した
- FBX の面のマテリアルの番号（0, 1）は、FBX の中のマテリアルの並び（`A_Rail`, `A_Conveyor`）とは一致しなかった。番号から名前を決めつけない
- シーン（`.unity`）を Unity なしで書くときは、FBX のモデルの一番上の物の番号が決まっている：GameObject `919132149155446097`、Transform `-8679921383154817045`、プレハブとしての参照 `100100000`（ロビーのシーンで確かめた）

## 失敗したこと・気をつけること

### マップ全体を画像にするとき、ゴールの位置だけで範囲を決めると床がはみ出す（2026/12/18）

- ロビーのマップ選択の画像を撮る道具（`Tools > StarSweepers > マップの画像を撮り直す`。`ロビーのマップ選択の画像.md`）を作ったとき、最初は「ゴールの判定の箱を全部包んだ範囲」をステージとみなしたら、**ゴールが東西にしか無いマップ（終着点）や、ゴールが片側に寄ったマップ（長いステージ）で、床が画面の外にはみ出した**。
- ゴールの近く（横 60m 以内・ゴールの高さの近く）の**トリガーでない当たり判定**も包むようにしたら、9枚とも全体が収まった。Renderer で包むと、ステージの下を流れる小惑星や遠くの飾りまで入るので、当たり判定のほうがよい。
- マップのシーンをエディタで開いただけだと、空は星空にならない（`SpaceJunkSkybox` が再生中だけ替える）。撮る間だけ `RenderSettings.skybox` を `Resources/SpaceJunkSkybox.mat` にして、終わったら戻す。
- 画面なしの Unity でマップの一覧（`SpaceJunkMapList.asset`）を書き換えたあと、`git diff` で Thumbnail 以外が変わっていないか見た（12/15 の「行が勝手に増えた」件は起きなかった）。

### 光線の長さを変えるときは `SweeperShooter` の `ReachMin`・`ReachMax` だけでよい（2026/12/18）

- 撃ち方 A〜D の長さは全部 `ReachMin`・`ReachMax` を通る。ゴールの上で 4分の1 にするのも、ここに倍率を掛けただけ（`ゴールの上では光線が短くなる.md`）。
- ただし `MaxReach` は、距離で変わる操作の 100% と引っ張り合いの長さの上限（`SweeperReel.BeamReach`）にも使われていた。**一時的に短くする倍率がそちらに効かないよう、倍率を掛ける前の `BaseMaxReach` を分けた。** 長さに手を入れるときは、どちらを使うべきか考えること。

### 制作ログの表の途中に空行が入って、表が切れていた（2026/12/18）

- `制作ログ.md` の12月の表と、一番下の変更ログに、空行が3か所入っていた（ほかの人のブランチとのマージで、両方の行を残したときに入ったらしい）。Markdown では空行で表が終わるので、そこから下が表として表示されない。
- 表に行を足したあと・マージのあとは、表の途中に空行が無いか見ること。

### スクリプトの欄の初期値を変えても、プレハブに反映されないことがある（2026/12/18）

- `LobbyButtonSign` に新しい欄（Floor Offset）を足し、画面なしの Unity で1回動かしたあと、スクリプトの初期値を 1.9 → 2.5 に変えても、**プレハブの中では 1.9 のままだった**。プレハブの YAML にその欄が無い間は、Unity が前に読み込んだ結果（`Library/` の中）に、そのときの初期値が残るらしい。
- 対策：**新しい欄を足したら、プレハブ（土台）の YAML にもその値を書いておく。** 書いてあればプレハブを読み直すので、どのPCでも同じ値になる。
- 見た目の確かめ方：一時的なエディタ用スクリプトで、シーンを開き、`Start` などをリフレクションで呼んでから `Camera.main` を RenderTexture に描いて PNG にすると、再生しなくても位置と重なりを見られる（終わったらスクリプトと `.meta` を消す）。

### ほかの人の画面の「一瞬の動き」は、状態の変わり目から推し量らずに、本人のPCから知らせる（2026/12/16）

- ほかの人の画面の引っ張る動き（Pull）を、「光線の段階が巻き取り → 何もしていない に変わった」から推し量っていた。その変わり目は、両手で投げた・離した・取られたときにも来るので、**投げ終わった瞬間に Pull が流れていた**。本人のPCの `SweeperReel.PulledBack` を受けて RPC で送る形に直した（`SweeperNetSync.PulledBackServerRpc`）。
- NetworkVariable（段階など）は**最後の値しか届かない**。1フレームしか続かない段階（すぐそばの物資に当たった「伸びている」など）は、ほかの人の画面では飛ばされる。**「一瞬だけ」の出来事は RPC で送るか、飛ばされたときの変わり方（何もしていない → 巻き取り など）で補う**。
- 同じ1フレームの中でも、本人のPCで「持っている」が消えるのと段階が「何もしていない」になるのが別のフレームになることがある（`SweeperReel` の Update で投げ、`SweeperShooter` は次のフレームで気づく）。届く順に頼る作りにしない。
- オンラインの見た目の不具合は、`SweeperOnlineTests` のように1つの Unity の中でホストと参加者をつなげば、画面なしの Unity でも確かめられる。直したら**前の作りに一時的に戻して、テストが落ちることも確かめる**（テストが本当に不具合を捕まえているかの確認）。
- 両手で投げる（Carry）は、押したときではなく**つかんだ瞬間に物資が Near Throw Distance（プレハブでは 1.5m）の中にあるとき**に入る。巻き取りは約 1.9m で着いて自動で後ろへ投げるので、遠くからつかんで手前で押しても両手投げにはならない。テストで両手投げを起こすなら、0.9m 先の物資をつかむ。

### シーンのモデルを差し替える前に、「部品の付いていない飾り」も同じ場所にないか見る（2026/12/16）

ロビーの白いボタン（`SM_ButtonSet`）を色付きのプレハブにしたとき、名前を変える端末は「赤い箱だけ」だと思って、その上に新しくボタンを置いた。
ところが箱の上には、**端末の部品が付いていない飾りの `SM_ButtonSet (2)` がもう載っていた**（働きは下の箱の `NameChangeTerminal`）。同じ場所に2つ重なり、白いほうが見えていた。

- 調べるときは、部品（スクリプト）で探すだけでなく、**同じ位置（横 1m 以内）にある Renderer を全部出す**とよい（画面なしの Unity で `FindObjectsByType<Renderer>` を位置で絞って `Debug.Log`）
- いまの道具（`LobbyButtonSetup`）は、ボタンに端末の部品が無ければ「真下 1m 以内の端末」で種類を決めて差し替えるので、新しくは置かない
- モデルの差し替えは `PrefabUtility.ReplacePrefabAssetOfPrefabInstance`（Unity 2022.2〜）がよい。シーンで付け足した部品（通信の NetworkObject も）・位置・大きさ・名前の上書きがそのまま残り、シーンの差分も「元のプレハブの GUID が変わった」行だけになる。`ObjectMatchMode.ByHierarchy` で、土台をモデルのバリアントにしておけば子の対応も崩れない
- **作ったプレハブを `SaveAsPrefabAsset` で作り直すと、シーンの差し替え先の中身の番号が変わるおそれがある。** 置いたあとで値を変えるときは、作り直さずにプレハブを直接（または YAML の値を）直した

### 画面なしの Unity で、3D の文字や画面の UI の見た目を画像にする（2026/12/16）

- `-batchmode` だけ（`-nographics` を付けない）なら、カメラを `RenderTexture` に描いて PNG にできる。ロビーの `Main Camera` は (0,12,-8)・60 度見下ろし
- 遊んでいる間に作る物（`Start` で作る文字など）は、エディタでは動かないので、リフレクションで `Start` を呼んでから撮った。向きを合わせる `LateUpdate` も動かないので、`transform.rotation = cam.transform.rotation` を手で入れる
- 画面に重ねる Canvas（Screen Space - Overlay）はカメラの絵に入らない。撮るときだけ `renderMode = ScreenSpaceCamera`・`worldCamera = cam`・`planeDistance = 1` にし、`Canvas.ForceUpdateCanvases()` と `LayoutRebuilder.ForceRebuildLayoutImmediate` を呼んでから撮る
- `TextMesh` の見た目の字の高さは「`characterSize × fontSize × 0.1`」より**かなり小さい**（0.18・64 で、18m 先から 15 ピクセルくらいだった）。大きさは画像を見て決める
- ロビーの床は白いので、白い縁取りは床に溶けて見えなくなる。ロビーに浮かべる文字は濃い色で縁取った

### 人のプルリクが「止まっている」ときは、衝突だけでなく「黙って戻る変更」も探す（2026/12/16）

呉さんの #58 は衝突が2件だったが、本当に危なかったのは**衝突しなかったファイル**だった。

- 呉さんは自分のブランチに develop を何度もマージしていて、そのときの衝突を**自分の側の古い中身を選んで**直していた。そのため、マップの一覧 `SpaceJunkMapList.asset` が「大槻さんが 12/12 に直す前」の中身のまま。そのまま develop に入れると、Git は「呉さんのブランチ側の変更」として扱うので、**衝突も出ずに大槻さんの変更が消える**。
- 見つけ方：手元で `git merge-tree --write-tree --name-only origin/develop <ブランチ>` を実行し（作業フォルダは変わらない）、出てきた木と develop を `git diff origin/develop <木の番号> -- StarSweepers/Assets/Prefabs StarSweepers/Assets/Scenes/*.asset StarSweepers/ProjectSettings` で比べる。**共有のプレハブ・マップの一覧・ビルドの一覧・共有マテリアル**に変更が出ていたら、その人が本当に変えたかったのかを確かめる（`git log <合流点>..<ブランチ> -- ファイル` で、ふつうのコミットかマージのコミットかを見る。マージのコミットだけで変わっていたら、衝突の直し方の取り違えの可能性が高い）。
- コミットのメッセージに「ローカル保存のみ・アップストリームしない」と書いてあっても、同じブランチに積めばプルリクに入る。メッセージも一度ながめる。
- この PC には `gh` が入っておらず、GitHub の API も認証なしだとすぐ回数の上限に当たった。プルリクの一覧と中身は**アプリ内のブラウザで GitHub のページを開けば**、サインインなしで読めた（公開リポジトリのため）。マージできるかどうかの表示はサインインしないと出ないので、上の `merge-tree` で確かめる。
- 直し方の流れ：develop から `fix/pr58-…` のブランチを切り、`git merge --no-ff --no-commit <ブランチ>` → 衝突を直す → 戻ってしまうファイルは `git checkout origin/develop -- ファイル` で develop の中身にしてから、足したい行だけ足す → コミット。develop に入れれば、プルリクは GitHub 上で自動的に「マージ済み」になる。

### 再生中にコードで組み立てていた画面を、プレハブに移すときの確かめ方（2026/12/15）

- 勝利演出・リアクション・画面のポインターをプレハブにした。**直す前の版で先に画像を撮り、直した後に同じ道具で撮って、画素で比べる**と、位置や色のずれを見落とさない（今回は全部 0 だった）。
- **同じフレームの中で、消してすぐ次を作って撮らない。** `Destroy` はフレームの終わりまで残るので、勝利演出の青と赤を続けて撮ったら、赤の画像に青の体が写り込み、「直す前と後で違う」ように見えた。1つずつ別に撮ったら一致した。
- 画面なしの Unity が再生に入ったまま進まなかった。前からの注意（下の「ホスト役と参加者役の Unity…」の Error Pause）と同じ原因で、`EditorApplication.update` で毎回 `EditorApplication.isPaused = false` にしたら進んだ。
- 大槻さんの PC の Unity は、いまは `D:/011_Unity/Editor/6000.3.14f1/Editor/Unity.exe`（`C:/Program Files/Unity/Hub/…` には無い）。
- まだコードで組み立てている画面：ラウンドの始まりの文字（`SpaceJunkRoundIntro`・`SpaceJunkGoalFlyIntro`・`SpaceJunkLandingIntro` の `BuildOverlay`。Kyo さんも触ったファイル。**2026/12/15 に大槻さんに確認し、「今はしない」と決まった**ので、頼まれるまで触らない）。

### プレイヤーの体を `renderer.enabled = false` で隠しても、アニメーションが毎フレーム戻すので隠れない（2026/12/15）

- 復活の演出で、本物の体（`SK_Character`）を `enabled = false` にしてホログラムの写しを出したら、**撮った画像では本物の体がずっと見えていた**。体のアニメーションのクリップが見た目の部品の `m_Enabled`（銃 `Gun` の出し入れなど）を持っていて、Animator が毎フレーム書き戻すため（銃は消え、体は出る、のように部品ごとに違う）。
- **`renderer.forceRenderingOff = true` で描画だけ止めると隠れた**（アニメーションは触らない）。輪郭線の写し（`SweeperBodyOutline`）は元の `enabled` を見て出し入れしているので、そちらも `forceRenderingOff` で一緒に止めること。`SweeperRespawnEffect.SetBodyRendering` がそのやり方。
- 自動テストで「`enabled` が false になった」を見ても、次のフレームには戻っていることがある。**見た目は画像で確かめる**（`調査の道具/復活の演出を画像で確かめる.cs.txt`。画面なしでも、カメラを RenderTexture に描けば撮れる）。
- この PC（小野田さん）には Python が入っていない（`python` は Microsoft Store の入口だけ）。ファイルの書き換えは編集の道具か `sed` で行う。

### 画面ありのエディタを起動したら、マップの一覧に「ワープルーム」（STAGE_Diamond4）の行が勝手に1つ増えた（2026/12/15）

- 5キーの小窓の画面を撮るため、画面ありの Unity エディタを `-executeMethod` で起動した（`調査の道具/5キーの小窓の画面を撮る.cs.txt`。OnGUI の小窓は画面なし（-batchmode）では描かれないので、画面ありで起動して `ScreenCapture.CaptureScreenshot` で撮った。起動から終わりまで2分ほど）
- 終わったあと `Assets/Scenes/SpaceJunkMapList.asset` の最後に、**STAGE_Diamond4 の行がもう1つ足されていた**（ロビーのマップの候補に「ワープルーム」が2つ並ぶ）。スクリプトに Diamond4 の名前は出てこないので、原因は分かっていない。**`git checkout` で戻した**
- 画面ありのエディタを動かしたあとは、`git status` でマップの一覧が変わっていないか見ること。人がエディタを開いたときにも同じことが起きるかもしれない

> こういう手順でやったら失敗した、という記録。次に来たAIへの警告。

### 実行中に `GameObject.CreatePrimitive` で作った形は、ビルドでピンクになる（2026/12/12）

- エディタでは、`CreatePrimitive` で作った形に URP の既定の素材が付くので普通に見える。**ビルドでは Unity の昔の既定の素材（URP では描けない）が付き、`Hidden/InternalErrorShader` のピンクになる**。勝利演出の台（`MatchVictoryShowcase` の `Shape`）がこれだった
- 直し方：**素材を必ず自分で付ける**。今回は `Assets/Resources/VictoryPlatform.mat`（URP の Lit。中身は URP の既定の素材の写し）を `Resources.Load` で読み、写して色だけ変えた。Resources に置いた物はビルドに必ず入る
- **`Shader.Find` もビルドでは当てにならない**。ビルドに入る素材がそのシェーダーを使っていないと null になる。勝利演出の検証用シーンだけでビルドしたら、背景のしま模様の `Shader.Find("Universal Render Pipeline/Unlit")` は見つからず、予備の `Sprites/Default` で描かれていた（見た目は問題なかったので、そのままにした）
- ほかに `CreatePrimitive` を使っている所（`SpaceJunkConveyor` の板・`SpaceJunkTrainWaves` の列車）は、インスペクターの素材が空のときだけ既定の素材のままになる。空にしないこと
- 確かめ方：エディタを開いたままでも、`git worktree` で別フォルダを作り、検証用シーンに「数秒後に素材のシェーダー名を `Debug.Log` し、カメラの画を PNG に保存して終わる」一時的な部品を足して、そのシーンだけでビルドする（ビルドは数分）。exe を `-screen-fullscreen 0 -logFile …` で起動すると、ログに名前が出る。別のフォルダの Library を robocopy で写しておくと、最初の取り込みが速い

### 頭の上の √ のような印を、名前タグの部品で作ってプレイヤーの子に付けない（2026/12/12）

- ロビーの準備OKの √ は `SweeperNameTag` を使い、プレイヤーの体の子に付けていた。`SweeperPlayer.Apply` は名前・チーム・色が変わるたびに、**体の子の `SweeperNameTag` を全部**名前とプレイヤーの色に書き換えるので、名前を変えると √ が名前になっていた
- 今は √ を体の子にせず、`LobbyTestDeparture.FollowPlayer` で毎フレーム頭の上へ動かしている。**頭の上に別の印を出すときも、体の子に `SweeperNameTag` を足さない**

### 本体のフォルダで作業を始めたら、ほかのセッションのコミット前の変更があった（2026/12/12）

- 始めは何も変更が無かったのに、`git switch develop` をしたら `StageEvents.cs` などのコミット前の変更が付いてきた。同じフォルダで、別のセッションがイベントの作業をしている途中だった。切り替えで、そのセッションの足元のブランチを動かしてしまった（すぐ元のブランチに戻した。変更は消えていない）
- 対策：本体のフォルダ（`StarSweepers-Main`）はほかのセッションと共有なので、**ブランチを切り替える直前に `git status` を見て、変更があれば切り替えない**。自分の直しは `git worktree add ../StarSweepers-○○ ブランチ名` で別のフォルダを作って行う

### マージがぶつかったのに、ぶつかりの印のまま develop にプッシュしてしまった（2026/12/12）

- 1つの Bash のコマンドに `git merge … && python …（制作ログに追記）` と書き、**次の行に** `git add -A && git commit … && git push` を書いた。マージが `CONFLICT` で失敗しても、**改行のあとのコマンドは止まらずに動く**ので、印（`<<<<<<<`）の入ったファイルがそのままコミット・プッシュされた
- 直し方：別のコミットで印を消した（制作ログの行どうしのぶつかりだったので、両方の行を残した）
- 対策：マージ → コミット → プッシュは、**全部を `&&` でつなぐ**か、マージを1つのコマンドで実行して結果を見てから次へ進む。制作ログは、ほかの作業も一番上の行に書き足すので、ほぼ毎回ぶつかると思っておく

### プレイヤーを瞬間移動させるときは、バリアに知らせる（2026/12/12）

- ロビーに入った直後にバリアを割って落ちたのは、出現場所への瞬間移動を、バリアが「前のフレームからの移動 ÷ フレームの秒数」で速さと見なしていたため。ふつうのフレームでは 120m/秒以上になって無視されるが、読み込み直後の重いフレーム（0.07 秒より長い）では 18〜120m/秒に収まって割れる。**「たまに起きる」不具合は、フレームの長さで結果が変わる計算を疑う**
- 今は `SpaceJunkPlayerSetup.SetSpawnTransform` が `StageBarrier.ForgetMovement` を呼ぶ。**プレイヤーや物資をほかの所から瞬間移動させる仕組みを新しく作るときは、同じように `StageBarrier.ForgetMovement(transform)` を呼ぶこと**
- `StarSweepers/Temp/UnityLockfile` が残っていても、Unity が動いていないことがある（前に閉じたときの残り）。エディタが開いているかは `tasklist /FI "IMAGENAME eq Unity.exe"` か `Get-Process Unity` でも確かめる。動いていなければ、画面なしの Unity をこのフォルダでそのまま動かせた

### ビルドした exe で、ロビーの2キーの小窓（ボット・挙動・人数）を開くと落ちる（2026/12/12・調べた途中）

- 大槻さんの報告：「ビルドでデバッグ画面（ボットとか出す画面）がクラッシュして開けない」。大槻さんの PC は **Intel Arc の内蔵 GPU**
- 記録の場所：`%USERPROFILE%/AppData/LocalLow/DefaultCompany/StarSweepers/Player.log` と、`%LOCALAPPDATA%/Temp/DefaultCompany/StarSweepers/Crashes/Crash_～/crash.dmp`。Player.log には `Crash!!!` と、名前の無い番地の並びしか出ない（ゲームのスクリプトの例外は出ていない）
- この PC にはデバッガーが無いので、`調査の道具/クラッシュの記録から落ちた流れを読む.py`（Python だけで crash.dmp を読む）で調べた。**ロビーで落ちた2回（ホストのときと参加者のとき）は、どちらも落ちた流れが `UnityGfxDeviceWorker`（絵を描く担当）で、番地も同じ**（UnityPlayer.dll の中。0 に近い番地 0x1014・0x8a9 を読もうとして落ちた）。もう1回はタイトルへ戻って終わるときの別の落ち方
- ビルドは **Direct3D 12** で動いていた（Windows の描画の API の設定が自動＝Unity 6 では D3D12 が先）。**エディタは Direct3D 11** で動いているので、エディタでは落ちない。小窓は `OnGUI` の `GUILayout.Window`（`DraggableGuiPanel`）で描いている
- 見立て：**D3D12 と Intel Arc のドライバーの組み合わせで、OnGUI の窓を描くと落ちる**。確かめ方：exe を `StarSweepers.exe -force-d3d11` で起動して2キーを押す。落ちなければ当たり。直すなら、Player Settings の Windows の Graphics APIs で自動をやめて Direct3D11 を先にする（`ProjectSettings.asset` の `m_BuildTargetGraphicsAPIs` に Windows の行が足される）。**全員のビルドに効く設定なので、大槻さんに確かめてから**
- 0キー（通信の様子）・3キー（画面揺れ）の小窓も同じ部品なので、同じように落ちるかもしれない（確かめていない）
- **2026/12/12 追記**：大槻さんの依頼で、Windows の描画の API を「Direct3D11 → Direct3D12」（自動をやめた）にして作り直した（ブランチ `feature/build-d3d11`）。設定は画面なしの Unity から `PlayerSettings.SetUseDefaultGraphicsAPIs(StandaloneWindows64, false)` と `SetGraphicsAPIs(…, { Direct3D11, Direct3D12 })` で変えた（`ProjectSettings.asset` に Windows の行が3行足されるだけ）。exe の Player.log が `Direct3D 11.0` になるのは確かめた。2キーで落ちないかは、人が押して確かめる

### ステージを直接開いて再生しても、試合の進行役がいないのでゴールが動かない／ベルトの角にデブリがたまる件の測り方（2026/12/10）

- `STAGE_Conveyor3` だけを開いて再生したら、`SpaceJunkRound.Current` が無く、持ち主が入れ替わるゴール（`SpaceJunkGoalSwitcher`）は何もしなかった（持ち主 -1・白のまま）。**ゴールや点の動きを確かめるときは、`調査の道具/回るステージを試合で確かめる.cs.txt` でロビーから試合を始める**（`-probeMap STAGE_Conveyor3`。真ん中のゴールの点滅は `[SPIN] SWITCH` の行に出る）
- ベルトコンベアマップ（`STAGE_Conveyor3`）で「角にデブリがたまる」と言われた件を、`調査の道具/ベルトのステージで止まる物資を数える.cs.txt` で測った。ベルトのマスに80個置いて60秒：**止まったのは17個**。止まった場所は、①輪の角のすぐ外の動かない床（東西の端の列 `Floor_±12_〜`。特に南東の角の東側）が多く、②曲がるベルトは半径 2.75m の扇形なので、角のマスの外側のすみ（約3分の1）はただの床で、そこにも3個
- 原因の1つ：まっすぐのベルト（`SpaceJunkConveyor`）は、重心がもう角に入っている物資にも「元の向き」へ力をかけ続ける（プレイヤーには `ClaimPlayerCarry` で二重に運ばない決まりがあるが、物資には無い）。試しに「重心が角の上なら、まっすぐのベルトは物資を運ばない」にしたら 17個 → 12個に減ったが、なくなりはしなかった（この変更は入れていない。大槻さんに案として伝えた）
- **2026/12/12 追記**：大槻さんが「案1（上の、角の物資は角だけが運ぶ）と、デブリはバリアに当たらず場外へ落ちる」を選んだので入れた（`SpaceJunkConveyorCorner.IsOnAnyCorner`、目印 `DebrisPassesBarrier`。**目印は 2026/12/12 にやめ、全部のステージで物資がバリアを抜けるようにした**）。**試合で測るときは、ボット0人の試合は1ラウンドが80秒より短い**。40秒の測りを2回続けたら、2回目の途中でラウンドが終わってステージが読み直され、物資が全部消えた（80個とも「落ちた」に数えてしまった）。1回の起動で1つだけ測る。道具は `調査の道具/ベルトのステージで止まる物資を試合で数える.cs.txt`

### 始まりの演出を画面なしの Unity で撮ったら、時刻がずれた画像になった（2026/12/10）

- 1回目は、**最初の描画でシェーダーの準備に約 27 秒止まり**、そのあいだに演出が終わって、全部ふだんのカメラの画像になった。1ラウンド目はモニター演出の受け渡し待ち（動き出す時刻が1日先になっている間）があるので、**その間に1回描いておく**と止まらなかった。
- 「何ラウンド目か」を `SpaceJunkSession.CurrentRound` で見ると、**結果の画面の間に番号だけ先に増え、前のラウンドの係（`SpaceJunkRound.Current`）が残っている**ので、前のラウンドを撮ってしまった。**`PlayStartServerTime` が変わった（＝新しいラウンドの係）ことで見分ける**。撮る時刻を過ぎていた1枚は飛ばす。
- 道具の控えは `調査の道具/始まりの演出を画像で確かめる.cs.txt`。名前のタグ（画面に重ねる文字）は画像に写らないので、強調はログの倍率で見る。

### 画面なしの試合で、ロビーから試合が始まらない／イベントまでの秒数がずれる（2026/12/10）

- ロビー（`MainLoop/Lobby`）に「乗り込んで出発」（`LobbyTestDeparture`）があると、道具から `ServerStartMatch()` を呼んでも**何も言わずに返る**。`LobbyTestDeparture.Current.enabled = false` にしてすぐ呼んだら、試合は始まらなかった。**`Object.DestroyImmediate(LobbyTestDeparture.Current)` で外し、ロビーのままなら数秒おきに `ServerStartMatch()` を呼び直す**と始まった（`調査の道具/ステージごとのイベントを試合で確かめる.cs.txt` の step 3）
- `round.Phase == SpaceJunkRoundPhase.Playing` は**始まりの演出の間も Playing**。「動き出してから何秒」を測るときは `round.IsPlaying`（演出を除く）か、`NetworkManager.ServerTime.Time - round.PlayStartServerTime` を使う。Phase で数えたら、演出の約10秒ぶんずれた
- ステージに一時的に部品を置いて試すときは、道具の中でシーンを開いて保存し、**終わったら `git checkout` でシーンを戻す**（今回は `STAGE_Simple`）

### プレハブの中の FBX も「プレハブの置き場所」として数えてしまう（2026/12/9）

- シーンの中のプレハブ `ConveyorModel_〜` を `IsAnyPrefabInstanceRoot` と `GetCorrespondingObjectFromSource` で探したら、**中に入っている FBX（入れ子のプレハブ）も同じプレハブとして数え、数が倍（40 → 80）になった**。入れ子の子は親から外せないので、ほかのシーンへ動かすときに「Gameobject is not a root in a scene」で止まった
- いちばん外側だけを数えるときは `PrefabUtility.IsOutermostPrefabInstanceRoot` を使う
- 本人の Unity エディタが開いているフォルダに新しい .cs や .png を置くと、エディタが勝手に .meta（番号）を作ることがある。**新しいファイルは別の worktree（Probe）で作って画面なしの Unity に .meta を作らせ、.meta ごと本体へ写した**
- ベルトの矢印は平たい三角（幅が長さより広い）なので、上から撮った小さい画像では、角の上で向きを見誤りやすい（一番長い辺が底、反対の頂点が先）。迷ったら矢印の向き（`transform.forward`）を数字で出して確かめる

### 再生していないシーンを撮ると、まっすぐのベルトの矢印が見えない（2026/12/9）

- ステージのコンベアのモデルを画面なしの Unity で上から撮ったら、**曲がる部品にだけ矢印が出て、まっすぐの部品は真っ暗**だった。壊れたのではなく、`ConveyorBelt` の**仮の見た目（灰色の箱）がモデルの矢印の面を覆っていた**。仮の見た目は Show Built In Visual が OFF なら再生の始め（Awake）に隠れるが、再生していないと出たまま
- 撮るときは、Show Built In Visual が OFF のベルトの子の Renderer を一時的に切ってから撮る（`調査の道具/コンベアのモデルをプレハブに置きかえる.cs.txt` の ShootArea）
- 本人が Unity エディタでこのフォルダを開いていたので、画面なしの Unity は **別の worktree（`D:/010_GitHub/StarSweepers-Probe`。detached HEAD）をこのブランチのコミットに合わせて**動かし、できたシーンだけを本体へ写した。Library が残っているので数分で済む
- 2回目に動かしたとき、画面なしの Unity が「Connectivity with IL Post Processor runner cannot be established yet. Retrying.」をくり返して10分以上止まった。その Unity を止めて（`-projectPath` に Probe が入っているプロセス）、もう一度動かしたら2分ほどで通った。止まったら待たずにやり直すこと

### 「プレイヤーの色」と「チームの色」は別物になった（2026/12/8）

- 12/8 から、プレイヤーの見た目（服・リング・名前・光線・輪郭線）は **`SweeperPlayer.PlayerColor`**（`Resources/PlayerColorPalette.asset` の、そのチームの何番目か）。赤チームは暖色8色、青チームは寒色8色で、**同じチームでも人によって色が違う。**
- ゴール・得点のバー・結果画面・レーダーなど「チーム」を表す物は、今までどおり **`SpaceJunkTeams.TeamColor`**。
- 新しくプレイヤーに色を付ける物を作るときは、`SpaceJunkTeams.TeamColor(team)` ではなく `SweeperPlayer.PlayerColor`（オンラインなら `SweeperNetPlayer.PlayerColor`）を使うこと。詳しくは `機能ドキュメント/プレイヤーの色.md`。
- `SweeperNetPlayer.ColorIndex` は中で `SpaceJunkSession.Slots`（使い回しの入れ物）を回す。**`Slots` を `foreach` している途中で `ColorIndex` を呼ばないこと**（中身が入れ替わる）。
- この PC（小野田さん）では `node` も無い。Unity は `C:/Program Files/Unity/Hub/Editor/6000.3.14f1/Editor/Unity.exe` で動いた（12/8）。`PlayerNameNetworkTests` は 12/8 の develop でも落ちる（60 行目。12/1 の項目と同じ件）。

### perl で日本語を置き換えるときは `-Mutf8 -CSD`、区切り文字を中で `\|` と逃がさない（2026/12/8）

- `perl -CSD -i -pe 's{日本語}{日本語}'` だけだと、置き換え後の日本語が文字化けして書き込まれる。**`-Mutf8 -CSD`** を両方付ける（`-Mutf8` が無いと、スクリプトに書いた日本語を文字として読まない）。
- `s|...|...|` の中で `\|` と書くと、区切りではなく「または」の意味になり、ファイルの2行目に勝手に挿入された。表の `|` を含む置き換えは **`s{...}{...}`** を使う。逆に `s{}{}` の中で `\{` `\}` を書くと文法エラーになるので、波かっこを含むときは Edit の道具を使う。
- この PC には Python が無い（`python` は Microsoft Store の空の入り口だけ）。

### Animator `AC_SweeperPlayer` を手で直したら、並べる道具 `SweeperAnimationSetup` も直す（2026/12/8）

- `Tools > StarSweepers > プレイヤーのアニメーションを Animator に並べる` は、状態を**全部消して作り直す**。コントローラーだけ直すと、次にだれかが押したときに消える。
- 12/8 に歩きの再生の速さ（パラメーター `WalkSpeed`）を足したときは、道具にも同じ設定を入れた。

### テストの距離を、プレハブで変えられる値で決め打ちしない（2026/12/8）

- `SweeperCarryThrowTests` は「2m 先は投げる範囲（2.4m）の中」と決め打ちしていたが、12/3 にプレハブの Near Throw Distance が 1.5m に変わり、手前で押すテストが黙って落ちていた。今はプレハブの値を `SerializedObject` で読んでいる。

### 道具の中で写したゴールは、通信の番号が写し元と同じまま保存される／動く物の場所を覚えている部品に注意（2026/12/1）

- ひし形ステージ2のサブのゴールを、道具（画面なしの Unity）の中で `Object.Instantiate(メインのゴール)` で写して作った。保存したシーンでは、**写したゴールの通信の番号（NetworkObject の `GlobalObjectIdHash`）が写し元と同じ**だった。シーンを開き直して `SerializedObject` で読むと別の番号に見える（開いたときに Unity が付け直す）ので、点検の道具では気づかず、**試合で「同じ番号がすでにある」と止まった**（`tried to registered with ScenePlacedObjects which already contains the same GlobalObjectIdHash`）。**写したあとは、別に起動してシーンを開き直し、`MarkSceneDirty` → `SaveScene` で保存し直す。** 確かめるときは、シーンのファイルを `GlobalObjectIdHash:` で検索して、値がかぶっていないかを見る（`SVGからひし形のステージを作る.cs.txt` の Report がこれをする）。
- 回る版でボットが点を取れなかったのを、最初は「ボットの地図が回らないから」と決めつけて記録した。本当は、**ゴールの渦（`GoalEffect`）が吸い込む範囲を最初の場所のまま覚えていた**のが原因だった（大槻さんが遊んで「エフェクトの場所が移動してない」と気づいた）。物を動かす仕組みを作ったら、**その物の場所を Dictionary などで覚えている部品が無いか**を `grep` で探す（今回は `areas[goal] = area`）。試合の道具で「回ったあとのゴールに物資を置いて点が入るか」を見ると、すぐ分かる（`回るステージを試合で確かめる.cs.txt`）。

### ステージ全体を回すとき、動く Rigidbody にしない／画面なしの試合の確かめ方（2026/12/1）

- ステージ全体を回す部品（`SpaceJunkSpinningStage`）を作るとき、最初は回転する床（`SpaceJunkRotatingFloor`）と同じく**親に動く Rigidbody（Is Kinematic）を付けて回す**つもりだった。調べると、**光線（`SweeperReel`）は「動く物（Is Kinematic の Rigidbody）」に物資が触れたり、光線が貫いたりするとちぎれる**作り（`IsSnapObstacle`）だった。床全体を動く物にすると、床に触れただけでちぎれるおそれがあるので、**Rigidbody を付けずに transform を回し、乗っている人と物資は部品が自分でずらす**形にした。`SweeperReel` は Kyo さんのファイルなので触っていない。ほかに「動く物かどうか」で床を見分けている所（スポナー・ボットの地図・バリアなど）は、Is Kinematic を床とみなすので、どちらでも動く。
- 画面なしの Unity でボットの試合を動かすと、**BGM がスピーカーから出る**（大槻さん「BGM追加して音大きいから音なしで確かめてほしい」）。道具の `Tick` で毎回 `AudioListener.volume = 0f;` にする（再生中だけの設定なので、エディタの設定は変わらない。`EditorUtility.audioMasterMute` はエディタの設定に残るので使わない）。
- `ボットの試合を数字で測る.cs.txt` は、今のロビーでは**試合が始まらない**（ロビーの「出発の乗り込み」`LobbyTestDeparture` が、全員がチームの床で準備するまで止める）。`ServerStartMatch()` の前に `if (LobbyTestDeparture.Current != null) Object.DestroyImmediate(LobbyTestDeparture.Current);` を入れる（`回るステージを試合で確かめる.cs.txt` は入れてある）。
- 1回、`Start-Process -Wait` で続けて2回 Unity を動かしたら、2回目がログも残さず終了コード `-1073741510`（Ctrl+C で止められた扱い）で終わった。もう一度動かしたら通った。

### Unity の場所は PC ごとに違う／名前の通信のテストは前から1件落ちている（2026/12/1）

- 下の「ビルドの作り方」にある `C:/Program Files/Unity/Hub/Editor/6000.3.14f1/` は、**大槻さんの PC には無かった**。大槻さんの PC では `D:/011_Unity/Editor/6000.3.14f1/Editor/Unity.exe`。探すときは、ドライブ全体を探すと2分以上かかるので、PowerShell でアンインストール情報（`HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall` の `DisplayName` が `Unity 6000.3.14f1` の `DisplayIcon`）を見るとすぐ分かる。
- （2026/12/16 追記）小野田さんが使った別の PC（PC 名 MSI。`node` は入っていた）では、6000.3.14f1 は **`C:/Program Files/Unity/Hub/Editor/Editor/Unity.exe`**（版の名前のフォルダが無い）にあった。同じフォルダに 6000.3.11f1・6000.3.7f1・6000.3.10f1 も並んでいるので、**版の名前のフォルダだけを見て選ぶと別の版で開いてしまう**。PowerShell の `(Get-Item Unity.exe).VersionInfo.ProductVersion` が `6000.3.14f1_d68c3f99a318` であることを確かめてから使う。この PC では `python` は動かない（Windows ストアの入口だけ）。
- PowerShell から画面なしの Unity を `& "…Unity.exe" -runTests …` で呼ぶと、終わるのを待たずに戻ってくる。`Start-Process -Wait -PassThru` で呼ぶと、終わるまで待って終了コードも取れる。
- `PlayerNameNetworkTests`（名前の通信のテスト）は、**12/1 の時点の develop で、すでに1件落ちている**（119 行目。遅れて入った人の画面で、ホストの名前が「深淵の勇者」のはずが「最強のアリス」になる）。名前のタグの作り替えを外した状態でも同じように落ちることを確かめた。直すかどうかは、名前の通信を作った人（ソウホイチョンさん）か大槻さんに確かめてから。

### ロビーと同じ高さのベルトを置くと、スポナーがベルトの上に物資を出さなくなる（2026/12/8）

- `SpaceJunkSpawner` は、出す場所の「周りが空いているか」を、**スポナーの高さ＋0.1m から上**のカプセルで調べる。ロビーと同じベルト（床から 0.19m 高い）がある所では、このカプセルがベルトに当たって「空いていない」になり、ベルトの上にはほとんど出なくなる（ステージ案3 で、1秒に2個のはずが 0.5 個ほどしか出なかった）
- 直し方：そのステージのスポナーを高さ 0.2m に置く（`SVGからステージ案3・4・5を作る.cs.txt` はベルトがあると自動でそうする）。スクリプトは変えていない

### ロビーのベルトを「越えられない」件（2026/12/8・直した）

- 大槻さんから「ロビーで、隣のマスのベルトコンベアを越えようとすると越えられない」と言われた。`調査の道具/ロビーのベルトを歩いて越えられるか確かめる.cs.txt` で、ホストのプレイヤーをベルトの各マスの前後左右から本物の歩く速さ（6m/秒）で歩かせた
- **物資が無ければ、どの向きにも越えられた**（ベルトの段差 0.19m は、体の段差の上限 0.3m より低い。モデルに当たり判定は無い）。止まったのは、**流れに逆らって歩き、流れてきた物資（高さ 0.9m ほど）にぶつかった所だけ**。体（CharacterController）は物資を押せないので、物資に押し戻されてベルトの流れの向きへ運ばれる
- 大槻さんに聞くと「**角のベルトを、まっすぐのベルトから乗り越えようとすると越えられない**」だった。物資を毎フレーム消して歩かせ直すと、**まっすぐのベルトと角のベルトの境目で、流れに逆らうと必ず止まった**（何にも当たっていない）
- 原因：体（半径 0.3m）が境目で両方のベルトに重なり、**両方に運ばれて毎秒 3m＋3m＝6m で押し戻されていた**。歩く速さも毎秒 6m なので差し引きゼロ。ベルトは「体のどこかが上の箱に入っていれば運ぶ」作りなので、ベルトが2本並ぶ所ではどこでも起きうる
- 直し方：`SpaceJunkConveyor.ClaimPlayerCarry`（1フレームに1本のベルトだけが体を運ぶ）を足し、まっすぐのベルトと角のベルトの両方で使う。直したあとは、止まっていた5か所すべて越えられた。**ベルトのスクリプトは Kyo さんも触っている**が、大槻さんの直接の修正依頼なので直した

### 新しいアニメーションの FBX を入れるとき／小野田さんの PC の癖（2026/12/8）

- 共有フォルダの FBX を `Assets/Art/Animation/` に写すとき、`.meta` は**既存の `AN_Fall.fbx.meta` を写して `guid:` だけ新しくした**（Generic・アバター無し・`clipAnimations: []` で、ほかの AN_ と同じ取り込みの設定になる）。画面なしの Unity で開いても `.meta` は書き換わらなかった。
- 入れたら、まず画面なしの Unity で **長さ・大きさ（`GRP_ExportScale_DO_NOT_TOUCH` が 3.3 か）・骨が体に当たるか・前後のアニメーションと最初／最後の形が同じか**を調べると、つなぎ方がすぐ決まる（`AnimationUtility.GetCurveBindings` と `GetEditorCurve(...).Evaluate(t)` で、回転の差を足すだけ）。AN_Bilibili は Start の最後＝Loop の最初＝Over の最初、Over の最後＝Idle の最初だった。
- **この PC（小野田さん）では `python` が Microsoft Store の入口だけで、動かない**（`Python` と1語出るだけ）。GUID は PowerShell の `[guid]::NewGuid().ToString('N')` で作った。Unity は `C:\Program Files\Unity\Hub\Editor\Editor\Unity.exe`（バージョンのフォルダが無い所にある）。
- `SweeperAnimationTests.NearPress_PlaysThrow` は、12/8 の時点で元のコードでも落ちる（`git stash` して確かめた）。今回のアニメーションとは関係ない。
  - （2026/12/16 追記）全部のテストをまとめて流すと「180 秒の時間切れ」で落ち、`-testFilter SweeperAnimationTests` でそれだけ流すと 11 件とも通った（14 秒）。**まとめて流したときだけ落ちる、当てにならないテスト**として扱ってよい。落ちたらそれだけ流し直して確かめる。

### ビルドの作り方（2026/11/27・β版を作ったときのやり方）

- Unity エディタを閉じた状態で、一時的なエディタ用スクリプト（既存の `Assets/Scripts/Game/Match/Editor/` に置いた）から `BuildPipeline.BuildPlayer` を呼んだ。`Unity.exe -batchmode -nographics -projectPath … -executeMethod クラス.Run -logFile …`。終わったら .cs と .meta を消す。この PC では Unity は `C:/Program Files/Unity/Hub/Editor/6000.3.14f1/Editor/Unity.exe`。ビルドは約2分。
- **ビルドの一覧（`EditorBuildSettings.asset`）に、検証用の `Assets/Scenes/Test/LobbyTestVersion.unity` が入っている**（11/5 のコミット 5ff4e78 から）。README の「検証用シーンは製品のビルドに含めない」に合わせ、スクリプト側で `Assets/Scenes/Test/` を外して作った。一覧そのものを直すかは、入れた人に確かめてから。
  - （2026/12/17 追記）**大槻さんの依頼で、ビルドの一覧そのものを12シーンに絞った**（`Test/` のシーンと、マップの一覧に無い古いステージを外した）。今は一覧どおりにビルドすればよく、`Test/` を外す処理は要らない。**`STAGE_Simple` はマップの一覧に無いが外さないこと**：初めて遊ぶPC（保存が無い）ではマップのチェックが空で、ロビーの出発（`LobbyTestDeparture.defaultStage`）が `STAGE_Simple` を予備に使う。一覧に無いと出発できない。ステージを足すときはマップの一覧に足せば、ビルドの一覧にも自動で入る（`SpaceJunkMapList.RegisterInBuildSettings`）。
  - （2026/12/17 追記）ビルドの前に、**前のビルドのフォルダを消さない**。大槻さんがそのビルドを起動して遊んでいる最中に、Git Bash の `rm -rf` で中身を消してしまった（実行中の exe でも消えてしまい、フォルダだけ残った）。作り直すときは、新しい名前のフォルダに作る。消すなら先に `tasklist` で `StarSweepers.exe` が動いていないか見る
- 出力は `StarSweepers/Builds/`（`.gitignore` 済み）。`StarSweepers_BurstDebugInformation_DoNotShip` は配らないので、zip には入れない（`tar.exe -a -c -f x.zip --exclude "*_DoNotShip" フォルダ`）。
- **（2026/12/16 追記）zip は Bash から作るときも `/c/Windows/System32/tar.exe` を名前まで書いて呼ぶ。** Git Bash で `tar.exe` とだけ書くと Git に付いてくる GNU の tar が動き、`-a` を無視して**圧縮なしの tar（名前だけ .zip）**ができる（412MB のまま。正しく作ると 94MB）。`file x.zip` で「Zip archive」と出るか確かめる
- 画面なしの Unity を動かすと、`ProjectSettings/Packages/com.unity.probuilder/Settings.json` に既定値が1項目書き足される。中身に意味は無いので `git checkout` で戻した。
- **（2026/12/8 追記）Unity エディタを開いたままでも作れる。** `git worktree add --detach ../StarSweepers-BuildTemp HEAD` で別フォルダに取り出し、そこに一時的なビルド用スクリプトを置いて `-batchmode -nographics -quit -projectPath 別フォルダ/StarSweepers -executeMethod … -buildTarget Win64` で動かした。別のプロジェクト扱いなので開いているエディタとぶつからない。Library が無いので最初の取り込みから始まるが、**この PC（小野田さん、RTX 3070 Ti）では取り込み込みで10分ほど**で終わった。出力先はスクリプトの中で元のフォルダの `StarSweepers/Builds/` を絶対パスで指定すれば、片付けで消えない。終わったら `git worktree remove --force`（置いたスクリプトが未追跡なので --force が要る）。Git の LFS は使っていないので、取り出しただけで素材はそろう。起動確認のログは `%USERPROFILE%/AppData/LocalLow/DefaultCompany/StarSweepers/Player.log`（PowerShell の `Get-Content` だと日本語が化ける。`Select-String` か `Get-Content -Encoding UTF8` で読む）

### 体のプレハブの通信用の番号（GlobalObjectIdHash）が、11/24 から違う値で保存されていた（2026/11/27 に直した）

`SweeperPlayer.prefab` の `NetworkObject` の番号は、もともと `4185652134`。11/24 のコミット `d00dc98`（調整値の保存）で `3160497423` に変わり、そのまま 9 回保存されていた。
11/27 にスクリプトへ項目を足したら、開いていた Unity が `4185652134` に書き直した。**画面なしの Unity（`-runTests`）で開いても `4185652134` になる**ので、こちらが正しい。
番号が PC ごとに違うと、オンラインでその体がほかの人の画面に出ない・つながらない原因になる。
**プレハブの差分に `GlobalObjectIdHash` が出たら、`git log -S"番号" -- プレハブ` で、いつから その値かを見て、元々の値に戻っているのかどうかを確かめる**（勝手に戻さない）。

### `Assets/` の画像を消す・名前を変えるときは、画面なしの Unity の中で行う（2026/11/26）

デザイナーさんが `UI_SET_03_01 1.png` という名前で新しい版を入れ、「古いのを消して、新しいのを `UI_SET_03_01` にして」と頼まれた。OS で消したり名前を変えたりはしない決まりなので、**Unity を閉じた状態で、画面なしの Unity（`-batchmode -executeMethod`）から `AssetDatabase.DeleteAsset` と `AssetDatabase.MoveAsset` を呼んだ**。作業用のスクリプトは一時的に `Editor/` に置き、終わったら消した。

- `MoveAsset` は、うまくいくと**空の文字**を返す（失敗したときだけ理由の文字が入る）
- 付け替えた画像の `.meta`（見分け番号）は新しい画像の物になるので、古い画像を参照していたプレハブは参照が外れる。**同じ実行の中でプレハブを作り直す**か、参照している所が無いことを先に確かめる
- 同じ実行の中で、Canvas を Screen Space - Camera にしてカメラで撮れば、UI の見た目を画像で確かめられる（得点バー・ルーレット・デブリセットの腕を並べて確認した）

### もらったアニメーションは「骨が当たるか」と「いちばん上の骨の大きさ」を先に確かめる（2026/11/26）

プレイヤーの動きのアニメーションで、2回つまずいた。どちらもエラーも警告も出ないので、見た目を確かめないと気づけない。

1. **体のモデルが古いリグのままで、新しいアニメーションの骨が1本も当たらなかった**（2026/11/25）。最初はアニメーション側の名前がおかしいと思い、骨の名前を置き換えた複製を作ったが、**原因は体の FBX が書き出し直されていなかったこと**だった。骨が当たらないときは、**アニメーションと体のどちらが新しいかを先にデザイナーさんに聞く**。FBX は骨の名前がそのまま文字で入っているので、`grep -a -c GRP_ExportScale_DO_NOT_TOUCH ファイル` で新しいリグかすぐ分かる。
2. **書き出し直した Idle・歩きで、体が約 1/3 に縮んだ**（2026/11/26）。いちばん上の骨 `GRP_ExportScale_DO_NOT_TOUCH` の大きさが、体は 3.3、その2つだけ 1.0 で書き出されていた。新しいアニメーションは `AnimationUtility.GetCurveBindings` でこの骨の `m_LocalScale` を見て、体と同じか確かめる。

確かめ方：**本体を開かず、スクラッチに空の Unity プロジェクトを作って FBX を写して調べる**（`-batchmode -quit -projectPath 空のフォルダ -executeMethod`。初回でも1分くらい）。骨が当たるかは `transform.Find(binding.path)`。ポーズの画像は `clip.SampleAnimation` → `Camera.Render()` で撮れるが、**体のプレハブ（Animator 付き）で撮ると皮膚の形が更新されず全部同じポーズに写った**。`SkinnedMeshRenderer.BakeMesh` で焼いた形を別の MeshRenderer に入れて撮ると写る。


### Animator の「流している状態か」の判定で、2回つまずいた（2026/11/27）

1. **つなぎ（CrossFade）の途中は、`GetCurrentAnimatorStateInfo` が前の状態を返す。** 「流している間は続ける」判定に使うと、切り替えた次のフレームで「流していない」となって戻してしまう（Pull が見えなかった原因）。`IsInTransition` なら `GetNextAnimatorStateInfo` で見る。テストも「切り替わった」だけでなく「少し待っても続いている」まで確かめる。
2. **このプロジェクトの「くり返し」は、FBX の Loop Time ではなく、Animator の「自分へ戻る移り変わり」で作っている**（`SweeperAnimationSetup` の `States` の loop 列）。1回だけ流したい状態を loop にしたままだと、終わりが来ずにずっと流れる。loop を変えたら、メニュー **Tools > StarSweepers > プレイヤーのアニメーションを Animator に並べる** を押し直すこと。
- 体の左手の道具の目印 `LCT_Tool` は、新しいリグの体（`.../JNT_Shoulder_L/JNT_Arm_L/JNT_Hand_L/LCT_Tool`）にもある。**新しいリグは右手も `JNT_Hand_L` という名前**なので、名前だけで探すと右手を拾うことがある。肩（`JNT_Shoulder_L` か `_L2`）からたどること。
- ブランチ `feature/player-action-animation`（古いリグ）と `feature/player-animation-new-rig`（新しいリグ）が並んでいた。11/27 に前者の変更を後者へ手で移した。**前者はもう使わない。**
### スタンは通信で配られていなかった（2026/11/24 に直した）

`PlayerStun.Stun` は、ぶつかられた人のPCで呼ばれるだけで、**他の人の画面では赤い点滅も頭の印も出なかった**（吹き飛ぶ動きは位置が届くので見える）。
2026/11/24 に `SweeperNetSync` の `stunUntil`（本人が書く「解ける時刻」）で配るようにした。**新しく見た目やエフェクトを足すときも、通信に載せないと自分にしか見えない。**
手本は `SweeperNetSync` のクリティカルの光（`EffectServerRpc → EffectClientRpc`）と、吹き飛び・痺れ（`ImpactServerRpc → ImpactClientRpc`）。
小野田さんのプレイヤー・デブリ調整14項目は `実装計画/プレイヤーとデブリの調整項目の調査.md`（すべて実装済み）。

### 画面なしのテストで、物を動かすのに Time.deltaTime を使わない（2026/11/24）

引っ張り合いのテスト（`SupplyTugTests`）で、体を `position += 速さ × Time.deltaTime` で動かしたら、ほとんど動かず失敗した（11/4 の行と同じ原因：画面なしの `-runTests` では `yield return null` のたびにゲームのフレームが進むとは限らず、`Time.deltaTime` が当てにならない）。
**「始めた実際の時刻からの経過（`Time.realtimeSinceStartup - start`）× 速さ」で位置を決める**と安定した。

### Netcode は、新しく作ったプレハブを自動で通信の一覧に入れる（2026/11/24）

物資のプレハブを `AssetDatabase.CopyAsset` で写して作ったら、`DefaultNetworkPrefabs.asset` に**自動で入った**（Netcode の取り込みの仕組み）。自分で `NetworkPrefabsList.Add` しようとしたら「もう入っている」になった。
写したプレハブの `NetworkObject` の番号（GlobalObjectIdHash）は、写した直後は元と同じなので、`OnValidate` を呼ぶか保存し直して**番号が重なっていないか必ず確かめる**（道具：`調査の道具/プレイヤーとデブリの調整を入れる.cs.txt` の最後で一覧を出している）。

### この PC（小野田さん）には Python が入っていない（2026/11/24）

`python` を打つと Microsoft Store の案内が出るだけで、何も動かない（エラーにもならないので気づきにくい。出力に「Python」とだけ出る）。文字の置き換えは `sed` かエディタの道具でやる。

### プレハブがマージで止まったら、3つの版を文字として重ねてみる（2026/11/18）

`.gitattributes` で `*.prefab` は `-merge`（自動で混ぜない）になっているので、両方のブランチが同じプレハブを触ると、**別々の場所でも**必ず衝突で止まる。
中身は文字（YAML）なので、共通の祖先・こちら・相手の3つを `git show` で取り出し、`git merge-file` で重ねると、別々の場所なら衝突なしでまとまる
（2026/11/18、`feature/whip-beam` → `develop` で `SweeperPlayer.prefab`・`SpaceJunkSweeperPlayer.prefab` をこの方法でまとめた。服の色の部品と、距離で変わる操作の調整値）。
**まとめてよいかは、必ずメンバーに確認してから**（衝突は自力で解決しない決まり）。まとめたあとは、そのプレハブを使う自動テストを流して確かめる。

### キャラの見た目に `material.color` を使わない（2026/11/10）

新しいキャラのマテリアル `M_Character`（シェーダー `SG_CharacterColor`）には `_Color` が無く、服の色は **`_SuitColor`** という名前。
`renderer.material.color` を**読む**と「`_Color` がありません」というエラーが毎回出る（**書く**ほうはエラーも出ず、何も変わらない）。
隕石でスタンしたときの点滅（`PlayerStun.cs`）でこれが起きていたので、マテリアルごとに色の名前を探す形に直した（`FindColorProperty`）。
**チームの色を塗る `SpaceJunkPlayerSetup.cs` の `renderer.material.color = color` も、キャラの体に向いているなら同じ理由で効いていないはず**（未確認）。キャラの色を変えるときは `_SuitColor`（または `CharacterColorController`）を使うこと。
### メンバーが Unity を再生中に `Assets/` へスクリプトを置いて、試合を壊した（2026/11/10）

- **何が起きたか**：隕石ステージの不具合を調べる途中、確認用の一時スクリプトを `Assets/Scripts/Game/Gimmick/Editor/` に置いて、画面なしの Unity で動かそうとした。
  ところが大槻さんの Unity が**同じプロジェクトを開いて再生中**だったため、その Unity が再コンパイル（ドメインリロード）を始め、
  再生中の試合で `SpaceJunkBombPoints.Update` の `NullReferenceException` と、Netcode の `OnNetworkBehaviourDestroyed` の `NullReferenceException` が 30 件以上出た。
  画面なしの Unity のほうは「別の Unity がこのプロジェクトを開いている」と言って動かなかった（`Temp/UnityLockfile` が目印）。
- **なぜ壊れるか**：再生中に再コンパイルが走ると、スクリプトの中の「保存されない値」（`[Serializable]` が付いていない private のクラスの配列など）が消える。
  `SpaceJunkBombPoints` の `points` がそれで、`started` は bool なので残り、`points` だけ null になって 115 行目で落ちた。コードの不具合ではなく、再生中の再コンパイルの副作用。
- **気をつけること**：**`Assets/` にファイルを置く前に、Unity が開いていないかを確かめる**（`Temp/UnityLockfile` があるか、`Get-Process Unity`）。
  開いているときは、Unity を使う確認はメンバーに頼む（メニューやテストを案内する）。再生中なら、ファイルを置くこと自体をやめる。
- メンバー側の予防策：Unity の `Edit > Preferences > General > Script Changes While Playing` を **Recompile After Finished Playing** にしておくと、再生中の再コンパイルが再生終了まで待つようになる。

### ソウホイチョンさんの釣り爆弾作業：自動コミット・プッシュ禁止（2026/9/17）

本人から「不要自動幫我commit github」と明示された。今後この担当者の作業は、改めて本人から依頼されない限り、自動で Git の add・commit・push をしない。README の自動保存ルールより本人の個別指示を優先する。
今回、復元後の `197d7f5` が取り消され、その後 `edfd746` へ reset されたことを reflog で確認した。`197d7f5` を読み取り、消えた Sou のフォルダ・元の .meta・コード・Prefab・FishingKnockBack Scene を作業ファイルとして再度復元した。20ファイルの内容一致を確認し、HEAD・索引・履歴は変更せず、未提出の本機変更として残した。復元内容を消す discard・reset・revert を繰り返さないよう注意する。

| 日付 | 書いたAI | 何をしようとして | どう失敗したか | どうすればよかったか |
| --- | --- | --- | --- | --- |
| 2026/12/3 | Claude Code | 本人が Unity エディタを開いている間に、使わなくなった画像（`Art/Sprites/DebrisSetItem1〜5.png` など8枚）を Unity の中で消したかった（OS で消してはいけない決まり。エディタが開いていると画面なしの Unity は使えない） | 失敗ではなく、うまくいったやり方の記録 | 消す物を書いた一時的なエディタ用スクリプトを `Editor/` に置き、`[InitializeOnLoad]` で `EditorApplication.delayCall` に登録した処理で `AssetDatabase.MoveAssetToTrash`（Windows のごみ箱へ）を呼び、最後に**自分自身も `MoveAssetToTrash` で消す**。結果は `Temp/` のテキストに書き、Bash で出来上がるのを待つ。本人に「Unity の画面を一度クリックして」と頼むだけで、コンパイル → 削除 → 自分の削除まで進んだ（11/26 の受け口より簡単。1回きりの作業向け）。置く前に、コンパイルが通るかを 11/25 の行の csc のやり方で確かめておくと安心 |
| 2026/11/25 | Claude Code | 大槻さんの「試合の背景の星のエフェクトが無い」を調べた | **11/18 のロビーのブランチ（`Sou-Lobby`、PR #28）のマージで、全マップ共通の空の素材 `Resources/SpaceJunkSkybox.mat` が、計算で作る星空（11/17）より前の版に上書きされていた。** Hans さんの空を回す部品 `Script_SkyboxRotation` が `RenderSettings.skybox`（＝この共通の素材）を書き換えて保存するため、古い develop から作ったブランチでこの素材に差分ができ、マージのときに古いほうが採用されたと思われる。この部品は今も `STAGE_Train2`・`HansStages/` の2つ・`WuStage/longstage_01・02` に付いている | マージで `SpaceJunkSkybox.mat` がぶつかったら、**シェーダーが `StarSweepers/ProceduralStarrySky`（guid `8c5d0e83…`）の版を残す**。マージのあとは `grep m_Shader StarSweepers/Assets/Resources/SpaceJunkSkybox.mat` で確かめる。11/25 に `f4959c4` の中身へ戻し、試合では写しを空に貼るようにした（`SpaceJunkSkybox.cs`）。**戻すときの注意：Unity を開いたままだと、閉じるときに Unity が手元の古い版でファイルを上書きする**（1回目はこれでコミットに入らなかった）。Unity を閉じてから戻し、`git hash-object` と `git rev-parse :パス` が同じかを確かめてからコミットする。同じ 11/18 のマージではロビーのゴールの演出も消えていたので、**このマージで消えた物がほかにもあるかもしれない** |
| 2026/11/26 | Claude Code | タイトル画面（StarSweepersTitle）を作り替えた | ソウホイチョンさんに「渡した画像を使わず、自分で作った物で代わりをしている」と叱られた。Codex は**ノートの画像に描いてある「○確認 ×戻る」を、同じ画像の切り抜き（NotebookLegendBacking）で隠し**、その上に文字「Esc 戻る」を出していた。わたしも、素材が無い部分を内蔵の丸や自分で描いた画像で埋めた。さらに、ボタンの画像がテーマから**再生時（OnEnable）にしか入らず**、シーンには空の Image が保存されていた。フォントも再生時にパソコンのものへ差し替えていた | **まず共有フォルダの `GAME_UI/Title` の画像を全部開いて、どこに何が描いてあるかを確かめる**（ノートの画像には戻る矢印・リング・操作の案内まで入っている）。画像に描いてある物を隠したり、同じ物を作り直したりしない。素材が無い部分は勝手に作らず、**「どの名前の画像が無いか」をユーザーに伝えて**、仮の物はドキュメントに「仮」と書く。見た目は**再生しなくてもシーンに入っている状態**にする（テーマの画像も Image に入れて保存する）。文字は `Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf` |
| 2026/11/26 | Claude Code | 本人が Unity エディタを開いている間に、シーン（StarSweepersTitle）を道具で組み替えて、画像で確かめたかった（画面なしの Unity はエディタが開いていると使えない） | 失敗ではなく、うまくいったやり方の記録。computer-use でエディタを前に出すのは、ウィンドウが他の画面の後ろに隠れていて手間取った（`open_application` は「Unity」だと別の版 6000.6 の exe が許可されるので、`request_access` で `Unity.exe` を頼むと動いている 6000.3.14f1 が許可された。前に出すのはタスクバーの Unity をクリック＝File Explorer の許可が要る） | 一時的なエディタ用スクリプトに `[InitializeOnLoad]` で `EditorApplication.update` を登録し、**`Temp/ClaudeBridge/request.txt` があれば中の命令（status・refresh・apply・capture・save）を実行して `result.txt` に結果を書く**「受け口」を作った。最初の1回だけエディタを前に出してコンパイルさせれば、あとは**エディタが裏にあっても**ファイルを置くだけで動く（`refresh` で `AssetDatabase.Refresh()` を呼べば、スクリプトを直したあとのコンパイルも裏で進んだ）。撮影は 11/25 の行と同じく画面を一時的に ScreenSpaceCamera にして `Render()`。**保存（save）の前に `status` で、本人の未保存の変更（dirty）が無いかを確かめる**。使い終わったら .meta ごと消す。ついでに：エディタでは `GetComponent<T>() ?? AddComponent<T>()` は使えない（無い部品が「偽の null」で返り、`??` を通り抜ける）。`TryGetComponent` を使う |
| 2026/11/25 | Claude Code | 本人が Unity エディタを開いている間に、コンパイルが通るかを確かめた（画面なしの Unity は、エディタが開いていると使えない。`Temp/UnityLockfile` があり、`Unity.exe -projectpath …` の処理が動いていれば開いている） | Git Bash から `dotnet.exe exec csc.dll @写したrsp` を動かしたら、①`/nostdlib` などの `/` 始まりの引数がフォルダの名前に化けた ②`/d/011_Unity/…/csc.dll` の形のパスを dotnet が見つけられなかった | `Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp` を作業用の場所へ写し、**`-out:` と `-refout:` の両方**を作業用の場所に書き換える（`-refout` を残すと、エディタの使う ref.dll を上書きしてしまう）。動かすときは `MSYS_NO_PATHCONV=1` を付け、パスは `D:/011_Unity/Editor/6000.3.14f1/Editor/Data/NetCoreRuntime/dotnet.exe exec D:/…/DotNetSdkRoslyn/csc.dll "@写したrsp"` のように `D:/` の形で書く。rsp はエディタが最後にコンパイルしたときのファイルの一覧なので、**新しく足した .cs が入っているか**を `grep` で確かめること |
| 2026/11/25 | Claude Code | 勝利演出（`MatchVictoryShowcase`。3D をテクスチャに描き、いちばん手前の画面 Screen Space Overlay に貼る形）を、画面なしの Unity（`-batchmode -quit -executeMethod`）で時刻ごとに撮って確かめた | 失敗ではなく、うまくいったやり方の記録。**Screen Space Overlay の画面はカメラの `Render()` では写らない**ので、そのままでは文字や名前の帯が撮れない | 撮る道具の中だけ、画面を `RenderMode.ScreenSpaceCamera` にして UI の層（5）だけ写すカメラを渡し、`演出.DrawAt(秒)` → `Canvas.ForceUpdateCanvases()` → 3D のカメラの `Render()` → UI のカメラの `Render()` の順に呼んで、`ReadPixels` で PNG にする。Screen.width が小さい（画面なし）ときは、演出のテクスチャを 1920×1080 で作るようにしておく。再生していないので `Destroy` は使えず `DestroyImmediate`、`OnDestroy` も呼ばれないので作った物は道具の中で消す。体のモデルは Animator が進まず腕を広げた形で写るが、再生中は待機のアニメーションになる。道具（一時的なエディタ用スクリプト）は使い終わったら .meta ごと消す |
| 2026/11/18 | Claude Code | Hans さんの服の色・表情の部品（`SG_Character/`）をプレイヤーのプレハブに付けた。本体のフォルダには別の作業（未コミット）があったので、`git worktree` で develop から別フォルダを作り、`Library` を持たずに画面なしの Unity で開いた | ①**ファイル名とクラス名が違う MonoBehaviour**（`Script_CharacterColor.cs` の中が `CharacterColorController`）は、そのままではプレハブに付けられない ②その部品は `MaterialPropertyBlock` で `_SuitColor` を上書きするので、`PlayerStun` が `material` の `_SuitColor` を赤くしても**上書きに隠れて点滅が見えなくなる**ところだった（気づいて `PlayerStun` を直した） ③`Library` 無しの最初の起動は全部の取り込みで **約 6 分**かかった | ①`AssetDatabase.RenameAsset` でファイル名をクラス名に合わせる（2026/11/17 の行のやり方。中身・GUID は変わらず、git では名前の変更として出る）。付けるのは**次の起動**で ②同じ体に `MaterialPropertyBlock` で色を塗る部品が2つあるときは、**同じ項目を両方が触っていないか**を見る。体の色を変える部品を足したら、スタン・爆弾の点滅など「体を一時的に塗る所」を `bodyRenderers`・`material.SetColor` で検索して確かめる ③worktree で急ぐなら、2026/11/17 の行のとおり `Library` を robocopy する |
| 2026/11/17 | Claude Code | ゴールの渦のスクリプト・プレハブ・検証シーンの名前から SpaceJunk を外した（`SpaceJunkGoalVortex` → `GoalEffect` など）。`Assets/` の中は OS のファイル操作で名前を変えてはいけない決まり | 失敗ではなく、うまくいったやり方の記録 | ①先に**コードの中のクラス名と参照だけ**を書き換える（ファイル名はまだ古いまま。C# はこれでもコンパイルが通る） ②一時的なエディタ用スクリプトで `AssetDatabase.RenameAsset(古いパス, 新しい名前)` を呼び、画面なしの Unity（`-batchmode -quit -executeMethod`）で動かす。.cs も .prefab も .unity も、.meta の番号（guid）がそのまま残る ③**もう一度別に起動して**（読み込み直しのあとで）`MonoScript.GetClass()` が新しいクラスを返すか、プレハブとシーンの中の部品が `GetComponent` で取れるかを確かめる。プレハブ・シーンの中の物の名前を変えるのもこの2回目でやる。git では「名前の変更（R）」として出る |
| 2026/11/17 | Claude Code | ゴールの渦の、1つの Unity の中でホストと参加者をつなぐテストで、ゴールの角に置いた物資が引き寄せられて吸い込まれるかを確かめた（すり鉢を足したあとに流し直した） | 1回目は通ったのに、2回目は「8秒以内に吸い込まれない」で失敗した。ホストの写しと参加者の写しが同じ場所に重なり、押し合わないようにする処理（`Physics.IgnoreCollision`）を 0.3 秒待ってからかけていたので、その間に押されてゴールの外へ出ることがあった | 1つの Unity の中で2つの写しを出すテストでは、**参加者の写しが出たらすぐ**（`WaitFor` で出たのを待ってから、待ち時間を置かずに）押し合わないようにする。この表の 2026/10/28 の行（`SweeperOnlineTests`）の④と同じ理由 |
| 2026/11/17 | Claude Code | ゴールの渦で、吸い込み中の物資を「消えた扱い」にするため `HookableObject.IsVanished` を広げた（吸い込み中も true）。そのあと全部の自動テストを流した | ①`IsVanished` を「もう無い（点にならない）」の意味で使っている所があった（重いデブリのイベントの一覧 `ServerPruneLost`）。そのままだと、吸い込み中に一覧から外れてボーナスが入らなくなるところだった（コードを `IsVanished` で検索して気づいた） ②全部のテスト 156 件のうち `SweeperHeavyBotTests.Bot_ThrowsSupplyTowardGoal`（ボットが後ろへ投げるか）が1回失敗した。渦もゴールも使わないテストで、流し直すと成功した | ①よく使われる印（`IsVanished` など）の意味を変えるときは、**使っている所を全部検索して、意味が合うか1つずつ見る**。「ほんとうに消えたか」が要る所は `IsVanished && !IsAbsorbing` ②`Bot_ThrowsSupplyTowardGoal` は**たまに失敗するテスト**。失敗したら、まずそのテストだけ `-testFilter SweeperHeavyBotTests` で流し直す。ついでに：worktree に本体の `Library` を robocopy した直後、`-executeMethod` で `AssetDatabase.ImportAsset("Assets/Scripts", ImportRecursive \| ForceUpdate)` だけをする起動を1回はさむと、2回目の起動から部品が結びついた（11/12 の行のやり方どおり） |
| 2026/11/17 | Claude Code | 電車マップ2（`STAGE_Train2`）の背景を調べた | ドキュメントに「Hans さんのスクリプトはファイル名とクラス名が違うので Missing になり、動いていない」と書いてあったが、**実際には星空の回転（`RotateSkybox`）が動いていて**、試合中に共通の星空の素材 `Assets/Resources/SpaceJunkSkybox.mat` の `_Rotation` を書き換えていた（エディタで再生→閉じると、そのファイルが変更ありになる）。Unity 6 はシーンの部品に `m_EditorClassIdentifier: Assembly-CSharp::RotateSkybox` を残すので、ファイル名が違っても結びつくことがある | 「名前が違うから動かない」と決めつけず、**`git status` に覚えのない `.mat` の変更が出ていないか**で確かめる。`RenderSettings.skybox` を書き換える仕組み（`SpaceJunkSkybox`）と、その素材をいじる部品を同じシーンに置かない。今回は電車マップ2から回転の部品を外した |
| 2026/11/12 | Claude Code | ttf（DSEG）から TextMeshPro のフォントをコードで作った（`TMP_FontAsset.CreateFontAsset(ttf, 90, 9, SDFAA, 512, 512, …)` → `TryAddCharacters(数字＋英大文字 40字)` → 静的にする） | **「ROUND 01」の「ROU」だけが、いつものフォント（LiberationSans）で出た。** 90pt の字は1つ約 100px 角なので、512×512 には 25 字ほどしか入らず、あふれた字は焼き込まれなかった。TextMeshPro は無い字を黙って予備のフォントで出すので、エラーにもならない | 焼き込む字の数に合った大きさにする（90pt で40字なら 1024×1024）。`TryAddCharacters(文字, out string missing)` の **missing をログに出す**と、入らなかった字がすぐ分かる。見た目は撮った画像で、字ごとに形が違っていないかを見る |
| 2026/11/13 | Claude Code | 画面なしの Unity でボットの試合を何本も続けて動かした（小野田さんのPC。ボットのギミック対応） | ①**同じフォルダで、別の人（または別のセッション）が作業していた**（途中で `SpaceJunkGoalFence.cs` が増え、Hans さんの `SM_Transporter.fbx` が書き換わった）。気づかずに `git add .` していたら、人の作業をコミットしていた ②夜のあいだにPCが止まって、測っていた Unity が途中で終わり、`Temp/UnityLockfile` が残った（Unity は動いていない） | ①**コミットの前に `git status` を見て、自分が変えたファイルだけを名前で `git add` する。** 知らないファイルがあったら触らずにユーザーに伝える ②Unity を使う前に `Temp/UnityLockfile` と `tasklist` の両方を見る。ロックファイルがあっても Unity.exe が動いていなければ、残っているだけなので動かしてよい |
| 2026/11/12 | Claude Code | ロビーのチームエリアを輸送機に替えたあと、ホスト1人の画面なしの Unity で「自分の体を赤の床へ歩かせる → 青の床へ」と、チームが変わるかを確かめようとした（大槻さんのPC） | ①**1人だと、床に乗った時点で「全員がエリアにいる」扱いになり、3秒で試合が始まる**（仕様どおり）。青を確かめる前に試合へ移ってしまった。②体を `CharacterController` を切って瞬間移動させてエリアの外へ出すと、**OnTriggerExit が来ず、エリアにいるままの扱い**になり、待ち時間が取り消されなかった（実際の遊びでは歩いて出るので起きない） | 床の上では 1.2 秒だけ待つ（チームが変わるのは 1 秒）。出るときは `CharacterController.Move` で**歩いて**出てから、外で瞬間移動する。道具は `調査の道具/ロビーの床でチームが変わるか自動で確かめる.cs.txt` |
| 2026/11/12 | Claude Code | **時間で動く 3D の演出（`Graphics.RenderMesh` で描くもの）を、再生せずに時刻ごとの画像で確かめようとした**（ゴールの得点の演出。`-batchmode -quit -executeMethod` で、時刻を変えて描く → `Camera.Render()` をくり返した） | **撮った画像に、前の時刻の絵が重なって写った**（光の輪が何重にも見え、時間がたつほど明るくなった）。`Graphics.RenderMesh` は「このフレームで描く予約」なので、再生していない Unity ではフレームが終わらず、予約が消えないまま次の `Render()` にも残る | **時刻ごとに `Object.Instantiate(camera)` で別のカメラを作り、`RenderParams.camera` にそのカメラを渡して描いてから撮る**（撮ったら消す）。演出のスクリプトは「`Update` は `DrawAt(Time.time)` を呼ぶだけ・`DrawAt(時刻, カメラ)` で好きな時刻とカメラで描ける」形にしておくと、この撮り方ができる（`SpaceJunkGoalScoreEffect` が実例）。あわせて：画面なしの試合（`TempSpawnProbe` の solo）を動かすと、**星空の背景のマテリアル `Resources/SpaceJunkSkybox.mat` の回転の値が保存されて差分に出る**ので、コミットする前に `git checkout` で戻すこと |
| 2026/11/12 | Claude Code | 共有のフォルダでブランチを切り替えられなかったので、`git worktree` で別のフォルダ（`StarSweepers-Train2`）を作り、`Library` を robocopy で複製して画面なしの Unity を動かした（電車マップ2を作る作業） | **シーンを開くと、ゲームのスクリプト（`Assembly-CSharp` の部品）が全部「Missing」になった。** `MonoScript.GetClass()` も null。コンパイルは通っていて、エディタの道具からは型が使えるのに、シーンの部品とスクリプトが結びつかない。`AssetDatabase.ImportAsset("Assets/Scripts", ImportRecursive \| ForceUpdate)` をした回のあいだは、まだ null のまま | **読み込み直し（上の ImportAsset）だけを1回目の起動でやり、終わらせてから、2回目の起動で本来の作業をする**と結びついた（読み込み直しが効くのは、次にスクリプトが読み込まれたとき）。複製した `Library` を使うときは、**最初に部品が結びついているか（`MonoScript.GetClass()` が null でないか）を確かめる**こと。結びついていないまま `SerializedObject` を作ると「Object at index 0 is null」になる |
| 2026/11/10 | Claude Code | 得点の数字（TextMeshPro）に黒い縁取りを付けた。フォントの標準マテリアルを複製して `_OutlineWidth`・`_OutlineColor` を入れ、`ShaderUtilities.UpdateShaderRatios` もした（`TeamScoreNumber.mat`。旧リポジトリで作業） | **縁取りが一切出ていなかった。** 検証シーンでは白い数字が淡い炎の上にあり、縁取りがあるように見えてしまい気づかなかった。実際の試合の画面を撮って拡大して、初めて分かった | **TextMeshPro の Mobile のシェーダー（`TMP_SDF-Mobile`。LiberationSans SDF の標準マテリアルがこれ）は `#pragma shader_feature __ OUTLINE_ON` なので、`material.EnableKeyword("OUTLINE_ON")` をしないと縁取りを描かない**（インスペクターでは Outline の欄のチェック）。値だけ入れても出ない。見た目を確かめるときは、**撮った画像を PowerShell の `System.Drawing` で切り出して拡大して見る**と細かい所まで分かる（ソウホイチョンさんのPCには Python が無い）。表に1行足すのは `sed -i "NNa\\…"` ではなく Edit のツールで（sed で壊した） |
| 2026/11/5 | Claude Code | 新しい体のボット（`SweeperBot`）を作った。「後ろへ投げると体の真後ろの Back Distance（6m）に落ちる」とコードに書いてあるので、その距離で立つ場所を計算した（小野田さんのPC） | ①通信なしのテスト（空気の抵抗なしの立方体）では 2.5m 滑ってゴールを越えた ②立つ場所のずれを直そうと、投げる直前に体をゴールに背を向けるよう回したら、**物資が回り込み、その勢い（Throw Follow Motion）が投げる向きに混ざって逆に横へそれた** ③本物の試合（STAGE_01）では、後ろへ投げた物が**体から 2〜4m で止まり、ほとんど入らなかった**。宇宙ごみの物資は Linear Damping 0.4 で、`SweeperReel.ThrowBack` の逆算は抵抗を入れていない。しかも押した瞬間に物資が遠いほど手前に落ちる（空中の道のりが長いほど遅くなる） | **コードに書いてある「落ちる距離」を信じず、本物の試合で投げた物の止まった場所をログに出す**（下の「うまくいったやり方」）。ボットは「物資が手前に来てから押す」（毎回同じくらいの距離になる）＋「止まった距離を覚える」にしたら、34回中21回入った。テストの箱には本物の物資と同じ Linear Damping 0.4・Angular Damping 0.6 を付ける。後ろへ投げるときは体を回さない |
| 2026/11/4 | Claude Code | 鈴木さんの PR #23（新しいロビー）を develop に取り込んだ。自動でまとまったスクリプトを、念のため Unity を開かずにコンパイルした（Unity は大槻さんが開いていた） | **ぶつかっていない `SpaceJunkBombPoints.cs` がコンパイルエラーになった。** develop 側のリファクタリング（10/20）で欄の名前が `bomb` → `spawnedItem` に変わっていたのに、PR はその前に分かれていて、新しい関数 `ForceRespawnAll` で古い名前を使っていた。Git は行がぶつからなければ黙ってまとめるので、GitHub の画面では分からない | **長く分かれていたブランチを取り込んだら、ぶつからなかったファイルも含めて必ずコンパイルする。** 手早い方法は「うまくいったやり方」の 2026/10/21（PowerShell で一時の csproj を作って `dotnet build`）。別フォルダ（worktree）で取り込んだときは、`HintPath>Library` を元のフォルダの絶対パスに置き換え、csproj に載っていない新しい .cs を Compile に足す。直すときは、**新しい名前に合わせる**（develop 側を戻さない） |
| 2026/11/4 | Claude Code | 再生中にコードで作るエフェクト（`AddComponent` で付ける MonoBehaviour）に、`private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();` と**欄の初期値で**作らせた（クリティカルの仮のエフェクト） | コンパイルは通ったが、再生すると `CreateImpl is not allowed to be called from a MonoBehaviour constructor (or instance field initializer)` で止まり、続けて `GetPropertyBlock` に null が渡って落ちた。**MaterialPropertyBlock は MonoBehaviour の欄の初期値やコンストラクタでは作れない** | `Awake` で作る（`AddComponent` の中で `Awake` が先に呼ばれるので、直後に `Spawn` から使っても間に合う）か、既存の `SweeperRing` のように `block ??= new MaterialPropertyBlock()` と使う直前に作る。**コンパイルが通っても、画面なしの Unity で一度再生して `Exception` をログから探すと見つかる** |
| 2026/11/4 | Claude Code | 新しい体の動き（光線のしなり）を、通信なしの EditMode テスト（`EnterPlayMode` → 箱とプレイヤーを置いて操作）で確かめようとした | **画面なしの Unity（`-batchmode -runTests`）では、テストの中の `yield return null` がゲームのフレームを進めなかった。** 30 回待っても `Time.frameCount` が同じままで、光線が1mmも伸びず「巻き取りに入らない」で失敗した（時間の倍率・部品の有効・エラーは全部正常で、原因を探すのに3回かかった）。実際の時間で待つループ（`Time.realtimeSinceStartup` まで `yield return null`）ではフレームが進む | **1フレーム待ちたいときは「`Time.frameCount` が変わるまで `yield return null` を繰り返す」関数を使う**（`SweeperBendTests.NextFrame` が実例）。おかしいと思ったら、まず `Time.frameCount` をログに出す |
| 2026/11/2 | Claude Code | 長島さんの PR #22（コンベアーステージ）を develop に取り込もうとした | GitHub で「衝突あり」になっていた。原因は `Assets/_Recovery/0.unity`（**Unity が落ちたあとに自動で作るシーンのバックアップ**）で、ソウホイチョンさんの PR #21 と長島さんの PR #22 の両方に、同じ名前で別の中身が入っていた。どちらもどこからも使われていなかった | 大槻さんの指示で両方消し、`StarSweepers/.gitignore` に `/[Aa]ssets/_Recovery/` を足してコミットされないようにした。**`_Recovery` を見かけたら、まず使われていないか（.meta の guid を `git grep`）を確かめて、消してよいか確認する**。衝突の確かめは `git merge-tree --write-tree --name-only develop 相手のブランチ` を使うと、作業フォルダを触らずにできる |
| 2026/10/29 | Claude Code | 全体カメラに「手で位置を決める」欄を足し、再生中は OFF の間も自動で決めた値を毎フレーム欄へ書き出すようにした（`SpaceJunkWholeStageCamera`）。画面なしの Unity では、ON にしてから値を変える流れだけを試した | 大槻さんが試すと**「位置が固定されてた」**。OFF のまま欄を変えると、次のフレームで自動の値に上書きされて元に戻る。また、再生していないときはカメラを動かす処理が何も無く、欄を変えても見た目が変わらなかった。直すときに、再生していないときのカメラの移動を `EditorApplication.delayCall` で遅らせたら、**画面なしの Unity では2回目の delayCall が呼ばれず**、1回目しか動かなかった | 人が触る欄は、**決めた手順を飛ばしても動く**ようにする（欄を変えたら自動で ON にする）。試すときは、手順どおりの流れだけでなく「手順を1つ飛ばした流れ」と「再生していないとき」も試す。OnValidate のあとに1回だけ何かするときは、`EditorApplication.update` に足して、呼ばれたら自分で外す形にすると、画面なしの Unity でも毎回動いた |
| 2026/10/28 | Claude Code | （大槻さんの報告を調べた）「ゲーム開始時に一時停止しちゃう」「エラーが出る」 | 止まっていたのは**ゲームの不具合ではなく、Unity の Console の Error Pause**（エラーが出たら再生を一時停止する設定）。エラーの中身は `RuntimeNavMeshBuilder: Source mesh default does not allow read access`。ボットの歩ける床の地図（`SpaceJunkBotNavMesh`）を**ラウンドごとに**作り直すとき、STAGE_03 のドーナツ（`Donut.obj`。取り込み設定で当たり判定を自動で作る Generate Colliders が ON、**Read/Write が OFF**）を読めずにエラーになっていた。エディタでは地図に入るが、**ビルドでは入らない**（ボットがその上を歩けない） | 「一時停止する」と言われたら、まず Console のエラーと Error Pause を疑う（写真をもらう・`%LOCALAPPDATA%\Unity\Editor\Editor.log` を grep する）。モデルの当たり判定を地図に使うなら **Read/Write を ON**（`.meta` の `isReadable: 1`）。いまは OFF のモデルが混ざっても、地図から外して注意を出すだけにしてある（`IsUnreadableMesh`）。直ったかは、画面なしの Unity で STAGE_03 にボットを入れて試合を始め、ログに `RuntimeNavMeshBuilder` が出ないことで確かめた |
| 2026/10/28 | Claude Code | このファイルの変更ログに、`sed -i "${N}a …"` で1行足そうとした。`N` は `grep -n` で探した行番号 | **grep が見つけられず `N` が空になり、`sed -i "a …"` になって、全部の行のあとに同じ1行が足された**（269 行が 540 行に）。コミット前に気づいて `git checkout -- ファイル` で戻した | 行番号を使って sed で書き足すときは、**先に `[ -n "$N" ]` で空でないことを確かめる**（`&&` でつなぐだけでは、grep が見つけられなくても cut が成功するので止まらない）。ブランチを切り替えたあとは、探す行がそのブランチに無いことがある |
| 2026/10/28 | Claude Code | 画面なしの Unity で、別の演出を試そうとして `SpaceJunkRound` の **Intro Style の初期値（コードの `= …`）だけを書き換えて**撮った | **前の演出のまま動いた。** コンパイルはされていたが、Unity はプレハブを取り込んだ時点の値を自分のキャッシュ（Library）に持っていて、**項目の並びが変わらない書き換え（初期値だけ）ではプレハブを取り込み直さない**。`SpaceJunkRound.prefab` には Intro Style が保存されていないので、キャッシュの古い初期値が使われた | `AssetDatabase.ImportAsset(プレハブのパス, ImportAssetOptions.ForceUpdate)` で取り込み直してから再生すると、新しい初期値になった。**試し終わってコードを戻したら、もう一度取り込み直してキャッシュも戻す**（戻さないと、本人の Unity で古い値のまま動く）。人には「プレハブを開いて値を選んで保存する」のが確実と伝える（保存すればコードの初期値に左右されない）。**「コードの初期値を変えたから全マップに効く」と言い切らないこと** |
| 2026/10/28 | Claude Code | 始まりの演出で、カメラをあるチームの映し位置から別のチームの映し位置へ移した（`SpaceJunkLandingIntro`）。位置を `Vector3.Lerp` でまっすぐ動かした | 東西のゴールの間をまっすぐ低く移るので、**途中でステージの真ん中の台の中に入り、画面が一面オレンジになった**。道筋を真上へ山なりにすると、今度は**真ん中で真下を向き、`LookRotation` の上向きが決まらず画面が斜めに回った**（どちらも画面なしの Unity で撮った画像で分かった。コードを読むだけでは気づかなかった） | **ステージの中心のまわりを回るように動かす**（中心から見た向き・距離・高さをそれぞれ補間し、高さは少しだけふくらませる）。回る向きは、途中がふだんのカメラの側（南）になるほう。狙う所も別に補間してそちらを向かせる（`SwingAround`）。カメラを動かす演出を作ったら、**移る途中を細かく撮って見る**（「うまくいったやり方」2026/10/27 の撮り方）。※同じ日に大槻さんの修正点で「別のカメラにパッと切り替える」形になり、`SwingAround` はコードから消した（やり方としては今も通用する） |
| 2026/10/28 | Claude Code | タイトルのクイックマッチで、公開の部屋（「Kyo のサーバー」）に入ろうとした（大槻さんのPC） | 画面に「部屋に入れませんでした。パスワードが違うか、満員か、部屋が閉じられています（SessionException）」と出て止まった。ログは `SessionException: [Error: NetworkManagerStartFailed] [Message: Failed to start the network manager]` で、**文面だけ見ると自分の NetworkManager が起動できなかったように読めるが、そうではなかった** | **`Editor.log` で、その直前に `[LAN] 番号 0 が切断されました Client-1 disconnected by server.` が出ているかを見る。** 出ていれば、中継サーバー経由でつながったあと**相手（ホスト）から切られた**ということ。理由の文が付かない `Client-N disconnected by server.` は、Netcode のホスト側が `ConnectionRequestMessage` で **NetworkConfig のハッシュが合わない（＝ゲームの中身・版が違う。ネットワークのプレハブ一覧が違うなど）** と判断して切ったときに出る（`NetworkManager.DisconnectClient(id)` の決まり文句）。メンバーが別々のブランチ・古いビルドで部屋を立てていると起きる。満員で切られたときは `満員です（最大8人）` の理由が付くので見分けられる。クイックマッチは入れなかったら次の部屋を試すようにした（`タイトル画面.md`） |
| 2026/10/28 | Claude Code | 1つの Unity の中でホストと参加者をつなぐ自動テスト（EditMode の `[UnityTest]` ＋ `EnterPlayMode`）で、新しい体の光線 → 引っ掛け → 投げを確かめようとした（小野田さんのPC。`SweeperOnlineTests.cs`） | ①**`-nographics` だと、テスト中のゲームのフレームがほとんど進まず**、光線が伸びないまま失敗した ②`yield return null` ／ `WaitForSeconds` は、EditMode のテストではゲームの1フレームにならないことがある ③**`EnterPlayMode` より前に読んだアセットは、再生の切り替えで外れる**。さらに、同じ関数の中で**ラムダに渡す変数があると、その入れ物が `EnterPlayMode` より前に作られて消え、`EnterPlayMode` の直後の行で NullReferenceException** になった（行番号は関係ない行を指す） ④**ホストと参加者の物（物資の2つの写し）が同じ物理の世界の同じ場所に重なる**ので、押し合って物資が滑っていき、光線もホスト側の写しに当たることがあった | ①画面ありの `-batchmode`（`-nographics` を付けない）で `-runTests` する ②待つときは「実際の時間が過ぎるまで `yield return null` をくり返す」か、条件がそろうまで待つ ③アセットの読み込みとラムダを使う中身は、`EnterPlayMode` のあとに呼ぶ**別の IEnumerator の関数**に分ける ④テストの中だけ、2つの写しに `Physics.IgnoreCollision` をかけ、ホスト側の写しを Ignore Raycast の層に移して参加者の光線の当たる層から外す（本番は別々のPCなので要らない） |
| 2026/10/13 | Claude Code | feature/SpriteStretchUI（レティクル切り替え）を develop へ取り込もうとした（小野田さんのPC） | 同じ日に、大槻さんが develop でタイトル画面をまるごと作り直していた。**両方のブランチが別々の意味で「プレハブの版 5」を使っていた**うえ、新しいタイトル画面には設定のページが無く、`TitleScreen.cs`・`TitleScreenPrefabBuilder.cs`・`TitleScreen.prefab` が衝突した | 小野田さんに確認して、タイトル画面の3つは develop 側をそのまま採用し、レティクルはポーズ画面だけにした。**タイトル画面（共有の画面）を触るブランチは、取り込む前に develop を何度か取り込んでおく**と、早めに気づける。版の番号は develop の今の版を見てから決める |
| 2026/10/13 | Claude Code | タイトル画面のプレハブの版を上げ（`TitleScreenPrefabBuilder.PrefabVersion`）、**Unity をバッチモード（`-batchmode -quit`）で開けば自動で部品が足されるだろう**と思った（小野田さんのPC。レティクルの行を足したとき） | コンパイルは通ったが、**プレハブは変わらなかった。** 版上げの処理は `[InitializeOnLoadMethod]` から `EditorApplication.delayCall` で呼ばれていて、`-quit` だと呼ばれる前に終わる | 一回きりのエディタ用スクリプト（例：`Scripts/UI/Editor/TempRunTitleUpgrade.cs`）を書き、リフレクションで private の `Upgrade(いまの版)` を呼ぶ public static メソッドを `-executeMethod` で動かすと、ログに `[UI] タイトル画面のプレハブに、足りない部品を足しました` が出て更新された。**終わったら .cs と .meta を消す。** プレハブの差分で消えた行が出ても、Unity が並べ替えただけのことがある（`--- !u!` の番号を前後で突き合わせると、消えた部品が無いか確かめられる） |
| 2026/10/13 | Claude Code | 2つのブランチを develop に取り込んだあと、Unity を開かずにコンパイルを確かめようとした（小野田さんのPC） | ①**このPCには Python が無い**（`python` は Microsoft Store を開く入口だけで、「Python」と表示して終わる）。②csproj を書き換える Perl の置き換えに Windows のパス（`C:\Users\bond\…`）を直接埋め込んだら、**`\b` が制御文字（バックスペース）に化けて** csproj が読めなくなった。③Git Bash の `sed`／`tr` に `\\` を渡すと引用の段階で壊れた | 文字の加工は **Perl をファイルに書いてから** `perl ファイル.pl` で動かす。パスは**環境変数で渡して `$ENV{名前}` で読む**（文字列に直接埋め込まない）。エディタ用は `<ProjectReference>` を、先に作った `Assembly-CSharp.dll` への `<Reference>` に差し替えると通った |
| 2026/10/7 | Claude Code | プレハブの部品の並び順を `ComponentUtility.MoveComponentUp` で「全体 → チーム → 自分」にしようとした | 「全体をチームの上へ」→「チームを自分の上へ」の順に動かしたら、**2つ目でチームが全体を追い越して**「チーム → 全体 → 自分」になった | **下（後ろ）の組から順に決める**（チームを自分の上へ → 全体をチームの上へ）。保存したら、プレハブの `m_Component:` の並びと各部品の `m_EditorClassIdentifier` を突き合わせて確かめる |
| 2026/10/7 | Claude Code | `feature/OnlineLocalMulti`（1台で複数人のオンライン対戦）を develop へマージしようとした | **作業していた間に、develop でロビーの画面が OnGUI からプレハブ（`SpaceJunkLobbyScreen`）に作り直されていた。** 「人数の欄」を足した古い OnGUI の画面は develop にはもう無く、衝突の行をつなぐだけでは欄が消えるところだった。また develop で増えた名前（`SpaceJunkSession.NameOf`）・頭の上の名前タグ・始まりの演出は「接続番号＝1人」の前提で、2人目以降が「参加者 72057594037927937」のような名前になるところだった | **長く分けて作業したブランチを取り込むときは、衝突した行だけでなく、develop で増えたファイルに `OwnerClientId` ／ `LocalClientId` ／ `.IsOwner` で「自分のプレイヤー」を探す所が無いかを grep で確かめる。** 人ごとの番号は `FishingNetPlayer.PlayerKey`、PCの番号に戻すのは `LocalMultiplayer.ClientOf`。カメラや画面に1つしか無い物は `LocalSeat == 0` の1人目に結びつける。このPCには Python が無いので、ドキュメントの衝突は Git に付いている Perl で両方の行を残して並べ直した |
| 2026/10/6 | Claude Code | このPCの Git Bash で、`sed -i "NNa\` のあとに `\`＋改行で複数行を続けて書き足した | **改行が消えて、全部が1行につながった。** C# では `///` のコメントの後ろにコードが続く形になり、**足したコードが全部コメント扱いになる**（2回やった） | **複数行を足すときは sed の a/i を使わない。** 足す中身をヒアドキュメント（`cat > /tmp/x.txt <<'EOF'`）でファイルに書き、`awk 'NR==FNR{t=t $0 "\n"; next} FNR==行{printf "%s", t} {print}' /tmp/x.txt 対象` で差し込む。足したあと `awk '{print length($0)}'` などで、1行が異常に長くなっていないか確かめる |
| 2026/10/6 | Claude Code | Windows の Raw Input（`RegisterRawInputDevices`）で、マウス・キーボードを台ごとに読む仕組み（`Assets/Core/Input/`）を作った。見えないウィンドウに `RIDEV_INPUTSINK` で登録する作り | **エディタで Game ビュー以外をクリックして戻ると、入力が届かなくなった**（小野田さんの報告）。登録は「1プロセス・1種類につき1ウィンドウ」まで。**Unity も起動時にマウスとキーボードを自分のウィンドウへ登録しており、エディタでは Game ビューにフォーカスが戻るたびに取り返していた**。さらに、**こちらが登録している間は Unity の `Keyboard.current` / `Mouse.current` が完全に止まる**（ビルドでも同じ）。止めるときに `RIDEV_REMOVE` で消すだけだと、**ビルドでは Unity の入力が二度と戻らなかった** | **推測で直さず、検証用の小さな Unity プロジェクトを作業用フォルダに作り、`GetRegisteredRawInputDevices` で「今どのウィンドウが登録を持っているか」を記録しながら、`SendInput` でキーとマウスを送って確かめた**（Unity は `-batchmode -executeMethod` でビルド、エディタは `-executeMethod` 無しで開いて `[InitializeOnLoad]` のスクリプトから再生とフォーカス移動を自動で行う）。対策：①0.2秒ごとに登録を確かめて取り戻す ②取り戻したら押しっぱなしのキー・ボタンを離す ③止めるときは元の持ち主（Unity）へ登録を返す。**止まるのは Input System のキーと `Mouse.current.delta` の2つだけ**（クリック・位置・ホイール・文字入力・IMGUI は Windows の別の経路で届く）だったので、その2つだけを `InputSystem.onBeforeUpdate` で `QueueStateEvent` / `QueueDeltaStateEvent` して流し直す橋渡しを作った（同じフレームで反映される。止まらない物まで流すと二重になる）。※`SendInput` は前面のウィンドウへ届くので、**検証用の窓が前面にあるときだけ送ること**（他のアプリに文字が入る）。メモ帳を起動して試すと、Windows 11 ではメモ帳が前回のタブを開き直すので使わないこと |
| 2026/10/6 | Claude Code | （見直しで見つけた）フックの引っ張り（`ThrowController`）が、物が「消えた」と判断したとき（`AbandonPull`）に、**ホストへ知らせずに**引っ掛けを終えていた | 爆発・場外の判定は各PCで行うので、**参加者のPCだけが消えたと判断することがある。** するとホストでは「その人が引っ掛け中」のまま残り、その物を**誰もつかめなくなる**（ホストは引っ掛け中の物を、ほかの人にも本人にも渡さない） | **オンラインで「ホストが持っている状態」を変える処理は、どの終わり方でも必ずホストへ知らせる。** 知らせが余計でもホストが捨てれば済むが、知らせ忘れは直らない状態を残す。引っ掛けを終える道筋（投げる・離す・ミス・壁・爆発・消えた・強制解除）を全部たどって確かめること |
| 2026/10/6 | Claude Code | （見直しで見つけた）参加者のPCに、**ホストとの通信が切れたことに気づく処理が無かった** | ホストの回線が切れる・ホストがゲームを終えると、参加者は**動かない試合のマップに取り残された** | **通信が切れたときの行き先を必ず決めておく。** 今は `SpaceJunkDisconnectWatcher`（シーンに置かなくても自動で動く）が、試合中に参加者の通信が切れたらロビーへ戻して知らせる。自分で抜けるときは `SpaceJunkDisconnectWatcher.LeavingOnPurpose = true` にしてから抜けること（二重にロビーへ移らないように） |
| 2026/10/6 | Claude Code | ポーズ画面の「ロビーに戻る」で、参加者を部屋から抜けさせるときに `InternetConnection.LeaveGame()`（async void）を呼んだ**直後に** `NetworkManager.Shutdown()` していた | **抜けた人が、同じ合言葉でもう一度入れなくなった**（「部屋に入れませんでした…（SessionException: SessionConflict … member of the lobby）」）。部屋から抜けるのは中継サーバーとのやり取りで時間がかかるのに、先に通信を止めたので抜ける処理が失敗し、**サーバーに参加の記録が残った** | **部屋から抜けるときは `await internet.LeaveGameAsync()` で抜け終わるのを待つ**（抜け終わると通信も止まる）。あわせて、部屋を作る・入る前に `MultiplayerService.Instance.Sessions` に残っている部屋から抜ける処理（`InternetConnection.LeaveStaleSessionsAsync`）を入れた。**async void のメソッドを呼んだあとに、その結果を前提にした処理を続けて書かないこと** |
| 2026/10/1 | Claude Code | 手順書（`宇宙ごみのマップの作り方.md`）に「ゴールを足すときは `GoalArea.prefab` を置く」と書いた。もとは点検ツールのエラー文にあった案内をそのまま写した | **`GoalArea.prefab` は釣りのゴール（`FishingNetPocket`）で、宇宙ごみのゴール（`SpaceJunkGoal`）は付いていない。** 今あるマップは作るツールが自動で付け替えていたので動いていただけだった。メンバーが手順どおりに置いたら「赤チームのゴールがありません」で遊べなかった。さらに、GoalArea の番号（pocketIndex）はコピーのたびにずれていて、東西に置いたのに 0（北）と 1（東）になっていた | **手順書に「〇〇を置けばよい」と書く前に、そのプレハブに本当に必要な部品（スクリプト）が付いているかを `.prefab` の中身で確かめる。** ツールの古い案内文を写すときも同じ。方角や番号のように「置き場所で決まるはずの値」は、手で入れさせるより置き場所から自動で決めるほうが間違えにくい |
| 2026/9/30 | Claude Code | 設定クラスの**初期値を変えて**（`debrisSetOrdered` を true → false）、挙動を変えたつもりになった。あわせて `git add -A` でコミットした | **プレハブにはすでに古い値（true）が保存されていたので、初期値を変えても何も変わらなかった。** メンバーがインスペクターでプレハブを一度でも保存すると、`[Serializable]` の中身は全部プレハブに書き込まれ、以後はスクリプトの初期値が効かない。さらに `git add -A` が**メンバーが手で変えたプレハブ（`SpaceJunkSession.prefab`）まで一緒にコミットしていた**のに、報告していなかった | **初期値を変えるときは、`git grep` でプレハブ（`.prefab` / `.unity`）にその項目が保存されていないかを先に確かめる。** 保存されていたら「プレハブの値を直してもらう（または直す）」と伝える。**コミットの前に `git status` を見て、`.prefab` / `.unity` が混ざっていたら、自分が変えた物か確かめてから入れる**（メンバーの作業中の値や、デバッグ用の設定が入っていることがある） |
| 2026/9/22 | Claude Code | `OnGUI` の窓（`DraggableGuiPanel`）に、**「－」で折りたたみ・「＋」で開く**ボタンを付けた。押されたらその場で `collapsed = !collapsed` にしていた | **一度たたむと、「＋」を押しても開こうとして開けなくなった**（接続・ロビーの窓の両方。大槻さんの報告）。`OnGUI` は1回の描画の中で**「並べ方を決める（Layout）」→「描く・クリックを受ける」**の順に呼ばれる。ボタンが押されたと分かるのは後者なので、そこで開くと、**並べ方は「閉じた状態」で決まっているのに `GUILayout` で中身を描こうとする**ことになり、Unity が失敗する（`Getting control 0's position in a group with only 0 controls`） | **`GUILayout` で描く中身の「ある・なし」を切り替えるときは、押された瞬間ではなく、次の Layout のときに切り替える。** 押されたら印だけ付け、`Event.current.type == EventType.Layout` のときに反映する（`DraggableGuiPanel.toggleRequested` が実例）。**閉じる方向（中身を描かなくなる）は失敗しないので気づきにくく、開く方向だけ壊れる**のが見分けどころ。タブの切り替え・折りたたみ・項目の出し入れ、どれも同じ罠を踏む。**※これだけでは直らなかった（本当の原因はもう1つあった）**：`GUILayout.Window` は**中身が1つも無いと `GUILayout.Width` / `MinHeight` の指定を無視して、枠の余白ぶんまで縮む。** たたむと中身を描かないので、窓が**小さな楕円**になり、帯も「＋」も外にはみ出して**見えない・押せない**状態になっていた。**たたんでいるときも `GUILayoutUtility.GetRect(幅, 2)` で空の場所を1つ置いて、幅を保つこと。** 最初の報告の「小さい帯しかない」がこれの症状で、**そこを先に疑うべきだった**（見た目の症状を、推した原因で説明しきれるか確かめてから直すこと） |
| 2026/9/20 | Claude Code | **試合が終わったら、ロビーのシーンへ全員で戻す**ようにした（ロビーのシーンには `NetworkManager` が置いてある） | **戻るたびに、接続画面やロビーの窓が1組ずつ増えていった。** 原因は `NetworkManager` が**重なっていた**こと。Netcode の `OnEnable` は `if (Singleton == null) SetSingleton();` のあと、**2つ目でも `DontDestroyOnLoad(gameObject)` を呼ぶ。** つまり**重複を消してくれない。** ロビーへ戻るたびにシーン側の `NetworkManager` が生き残り、そこに付いている確認用の表示（`LanConnectionUi` `NetworkStatusHud` ロビーの画面）がそのぶん増える。**通信そのものは本物の1つが担当し続けるので、見た目以外は正常に動いてしまい、原因に気づきにくい** | **「ロビーへ戻る」形にするなら、重複した `NetworkManager` を自分で消すこと。** `Assets/Scripts/Network/NetworkManagerCleanup.cs` を置いてあり、**シーンを読み込むたびに `NetworkManager.Singleton` でない `NetworkManager` を消す。** シーンに何も置かなくても効く（`PauseMenu.AutoCreate` と同じ考え方）。**確かめ方：ロビー→試合→ロビーと往復して、窓が増えないか見る。** 増えるなら、その窓を出している部品が `NetworkManager` に付いていないか疑う |
| 2026/9/20 | Claude Code | プレイヤーを**シーンをまたいで生かしたまま**、試合が終わったらロビーへ戻した | **ロビーの地面から落ちた。** プレイヤーは生き続けるので、**戻った直後は「最後にマップで立っていた場所」のまま**になる。ロビーの地面（20m四方）はマップ（40m四方）より狭く、マップの端にいた人は**地面の外**に出る | **シーンが変わったら、必ず場所を置き直す。** 「入るとき」だけでなく**「戻るとき」も**やること（`SpaceJunkPlayerSetup` が実例）。あわせて、**落ちたときの逃げ道を必ず用意する**：①一定の高さより下まで落ちたら自動で戻す ②キー1つで出てくる場所へ戻せる。**どちらか片方では足りない**（引っかかって落ちきらず、自動では戻らないことがある） |
| 2026/9/16 | Claude Code | **ポーズ画面が Escape で閉じたあと、他のスクリプトが同じ Escape を拾わないよう「持ち主を固定する」だけで足りると考えた**（2026/9/8の教訓） | **足りなかった。** 持ち主を決めても、**閉じるのと同じフレームのうちに「止まっていない」へ戻る**ため、そのあとに動く側が同じ入力をもう一度拾う。`wasPressedThisFrame` はそのフレーム中ずっと true。**左クリックで「ゲームをつづける」を押した場合も同じ**で、そのクリックで物が置かれてしまう | **入力を読むスクリプトは `GamePause.IsPaused` ではなく `GamePause.BlocksInput` を見る。** 止まっている間に加えて、**切り替わったフレームも捨てる**ようになっている。新しく入力を読むスクリプトを書くときは、必ずこちらを使うこと。**`Time.timeScale` を 0 にする止め方はオンラインでは使えない**（自分だけ時間が止まってずれる。`リスクリスト.md` 2026/9/16 に登録） |
| 2026/9/16 | Claude Code | **「オンラインで全員そろえるには、ホストが決めて配る（RPC や NetworkVariable）しかない」と考えた** | 遠回りだった。**通信の部品（NetworkObject）を足すと、プレハブ・シーン・番号（GlobalObjectIdHash）まで面倒を見ることになり、4窓で確かめないと入れられない。** 重力の変化はそこまで要らなかった | **「時刻だけで答えが決まる」形にできないか先に考える。** 共有の時計（`NetworkManager.Singleton.ServerTime.Time`、つながっていなければ `Time.timeAsDouble`）と、**たね＋回数から計算する決まった乱数**（`GravityShifter.Hash01` が実例）を使えば、**通信を1バイトも送らずに全員そろう。途中参加にも自動で対応できる。** `MovingObstacle` と `GravityShifter` が実例。**`Random` を使うとPCごとに答えが変わる**ので、この形では絶対に使わないこと |
| 2026/9/16 | Claude Code | **プレハブとシーンをフォルダ分けして整理した**（`Prefabs/Common` `Prefabs/Fish/Online` `Scenes/Prototype/…`） | **`Tools > StarSweepers` のメニューが全部こわれた。** エディタ拡張は `AssetDatabase.LoadAssetAtPath("Assets/Prefabs/RobotRig.prefab")` のように**置き場所を文字で決め打ち**している。移動しても `.meta` の対応は保たれるので**シーンやプレハブの参照は無事**だが、**ツールだけが静かに壊れる**。「必要な物がありません」で止まるものと、**古い場所にプレハブを作り直して二重になる**ものがあり、後者は気づきにくい | **`Assets/` の中で物を移動したら、必ず `git grep -n "Assets/Prefabs\|Assets/Scenes" -- "*.cs"` で決め打ちのパスを洗い出して直す。** 直したら `dotnet build StarSweepers/Assembly-CSharp-Editor.csproj` でコンパイルだけ先に確かめられる（Unityを開かなくてよい）。パスは各スクリプトの上のほうに `const` でまとまっているので、**フォルダ名の定数だけ直せばよい**ようになっている |
| 2026/9/15 | Claude Code | **エディタのツールで、NetworkObject の入ったシーンを「部品を置く → `SaveScene`」の順で作った**（オンラインの釣りマップ） | **シーンの `GlobalObjectIdHash` が全部 0 のまま保存された。** Netcode は `OnValidate` で番号を付けるが、保存前のシーンの物には付けない。さらに **`OpenScene` で開き直すと、メモリ上では番号が付くのに「変更あり」にならない。** そのため「番号を付けた数が 1 以上のときだけ保存する」作りにしたら、ファイルは 0 のままだった（2回目もまだ 0） | **保存 → `OpenScene` → 各 `NetworkObject` の `OnValidate` をリフレクションで呼ぶ → `EditorUtility.SetDirty` → 必ず `MarkSceneDirty` と `SaveScene`。** 実例は `FishingMapSetup.EnsureNetworkIdsInScene`。確かめるときは `grep -n "GlobalObjectIdHash" シーン.unity` で 0 でないことを見る。**プレハブは 0 のままで正常だが、シーンに置いた物が 0 だと同期しない** |
| 2026/9/14 | Claude Code | **1つのプレハブから複数体が生まれる（オンライン）キャラに、`[SerializeField] InputActionAsset` を入れて `OnEnable` で `Enable()`／`OnDisable` で `Disable()` する既存の書き方をそのまま使った** | **1人しか動かせなくなった。** インスペクターで入れた `InputActionAsset` は**全員で同じ1個**。他の人のぶんのスクリプトを `enabled = false` にすると、その `OnDisable` が**共有のマップを止め、自分のキャラの入力まで止まる。** 生まれる順番しだいで動けるPCが変わるので、原因が見えにくい | **`Awake` で `inputActions = Instantiate(inputActions);` として体ごとの複製を使い、`OnDestroy` で `Destroy` する。** `FishingPlayerController` `HookController` `ThrowController` が実例。**`PlayerController` `RobotController` `RobotCameraLook` `ObjectCloner` も同じ書き方のまま**なので、オンラインで複数体にするときは同じ直しを入れること（`NetworkPlayer` は自分のぶんだけ `Enable` する形なので問題ない） |
| 2026/9/14 | Claude Code | `OnGUI` の確認用UIを「窓に合わせて縮める」だけで対応していた（9/10の記録） | **縮めても、別々のスクリプトが決め打ちの位置に描く枠同士は重なる**（接続画面・通信の様子・ロビー）。「UIが被って読めない」と報告された | **`Assets/Scripts/UI/DraggableGuiPanel.cs` を使う。** `panel.Draw(uiScale, 中身を描く関数)` と書くだけで、**帯のドラッグで移動／「-」で折りたたみ／1920×1080基準で窓に比例して縮小／高さは中身に合わせる**になる。**新しく確認用の枠を作るときは、`GUILayout.BeginArea` で位置を決め打ちせず、これを使うこと** |
| 2026/8/31 | Claude Code | `Documents/機能ドキュメント/_テンプレート.md` を読もうとした | シェル（Bash）経由の `cat` と `cd` が、**日本語のフォルダ名**を解釈できず `No such file or directory` になった。ファイル名だけが日本語の場合（`Documents/制作ログ.md` など）は成功する。**フォルダ名が日本語だと失敗する** | シェルを使わず、ファイル読み取り用のツールで**絶対パス**を指定して開く。`D:\010_GitHub\StarSweepers\Documents\機能ドキュメント\_テンプレート.md` のように指定すれば問題なく読める。**※2026/9/14の点検では、Git Bash で `"Documents/機能ドキュメント/爆弾.md"` のように引用符で囲めば `cat` `sed` `echo >>` とも問題なく動いた**（シェルの種類や設定で変わる可能性がある。失敗したら上のやり方に切り替える） |
| 2026/9/1 | Claude Code | 表に行を足すため、`### 見出し` の直前に行を挿入した | **表の直後に空行を入れてしまい、1つの表が2つに分断された。** Markdownでは表の途中に空行があると、そこで表が切れる。`質問リスト.md` と `リスクリスト.md` で2回やった | 行を足したあと、**`sed -n` などでその前後3行を必ず見る**こと。表の行と行の間に空行が入っていないか確認する |
| 2026/9/2 | Claude Code | 2つの体をJointで繋いで、合体と分離をするロボットを作った | **合体中にガクガクし、視点も滑らかにならず、分割時は動かなかった。** 原因は3つとも似ていて、**物理演算（固定間隔）と、速度の直接指定やカメラの追従（可変間隔）がぶつかっていた**こと | **「合体中は1体・分けたら2体」の入れ替え方式にする。** 見た目が繋がっていればよいだけなら、物理で繋ぐ必要はない。あわせて **CharacterController** にすると揺れない。**カメラは体の子にしない**（体が動くたびに引っ張られてカクつく）。`RobotController.cs` が実例 |
| 2026/9/1 | Claude Code | オブジェクトの色を一時的に変えて元に戻そうとした | `renderer.material.color` を変えたあと `renderer.sharedMaterial.color` で元の色に戻そうとしたが、**一度 `material` に触るとそのオブジェクト専用のマテリアルが作られ、`sharedMaterial` もそちらを指すようになる**ため、元の色が取り出せなくなっていた | **色を変える前に、元の色を配列などに控えておく。** `ObjectCloner.cs` の `CaptureColors` / `RestoreColors` が実例 |
| 2026/9/14 | Claude Code | 上の教えどおり「元の色を控える」を `PlayerStun` の `Awake` でやっていた | **赤チームのキャラが、爆発で点滅したあと青に戻った。** `Awake` の時点ではまだプレハブの色（青）で、**チームの色（`FishingNetPlayer.ApplyTeamColor`）はそのあとで塗られる**。控えた色が古かった | **控えるのは「色を変える直前」にする。** `Awake`/`Start` で控えると、あとから別のスクリプトが色を変えたときに負ける。`PlayerStun.Stun` が実例（**すでに点滅中なら控え直さない**。点滅中の赤を控えてしまうため）。**`ExplosiveObject` `ScorePocket` も開始時に控える書き方**なので、あとから色を塗る仕組みを足すときは同じ直しを入れること |
| 2026/8/31 | Claude Code | `Documents/` 配下のファイルをコミットした | 毎回 `LF will be replaced by CRLF` という警告が出た。失敗ではないが、**`.gitattributes` が無い**ため環境ごとに改行コードが揺れる状態。放置すると「中身を変えていないのに差分が出る」原因になる | `リスクリスト.md` に登録済み・`質問リスト.md` で大槻さんに確認中。**警告が出ても慌てなくてよい**が、勝手に `.gitattributes` を作らないこと。**※現在は解決済み**（2026/8/31に許可を得て `.gitattributes` を作成した） |
| 2026/9/3 | Claude Code | `perl -0777 -i -pe` でC#のコードに1行足そうとした | **C#の `$"..."`（文字列に変数を埋める書き方）が壊れた。** Perlでは `$"` が特別な意味を持つ変数なので、置換後の文字列の中に書くと消えてしまう。`Debug.Log($"[LAN] ...")` が `Debug.Log( ...")` になった | **C#のコードにPerlで書き足すときは `$"` を含めない。** 含める必要があるなら、**Perlを使わず、ファイル編集用のツールで直接書くこと。** 書き換えたあとは**その行を必ず目で見て確認する**（この教訓を書いたときも、同じ理由で1回書き損じた） |
| 2026/9/3 | Claude Code | `perl -0777 -i -pe` の置換文字列の中で、Perlの式（`$変数 . "文字列"`）を書いた | **置換文字列はただの文字列として扱われるため、書いた式がそのままファイルに入った。** `README.md` に ` . "` という行が紛れ込んだ。**同じ日に2回やった** | **Markdownの表に行を足すのに、Perlを使うのをやめる。** 同じ日に**3回**やった。ファイル編集用のツールで、前後の行を目印にして差し替えるほうが速くて確実。どうしてもPerlを使うなら、足したい文字列を**置換する前に変数へ組み立てて** `s{...}{$変数}` の形にする。実行後は `grep -c '^ \. "'` で残骸が無いか必ず確かめる |
| 2026/9/3 | Claude Code | 通信で「アイテムに触ったら点が入る」を、当たり判定（トリガー）で作った | **ホスト以外が取れなかった。** 自分以外のキャラクターは `CharacterController` を切ってあり、**切ると当たり判定ごと無くなる**。ホストから見ると、参加者のカプセルには当たり判定が存在しない状態だった | **通信では「当たり判定」より「距離」のほうが確実。** 位置は全員分きちんと届いているので、ホスト側で距離を測ればよい。`PickupItem.cs` が実例。**どうしても当たり判定が要る場合**は、キネマティックな Rigidbody と専用のトリガーを別に付けること |
| 2026/9/3 | Claude Code | 「箱にぶつかったらホストに押したと伝える」を `OnControllerColliderHit` で作った | **参加者が押すと箱が吹っ飛んだ。** 参加者側では箱が止まっている（`isKinematic`）ので押しても手元では動かず、**当たり続けて毎フレームRPCを送っていた**。力が何十回も重なった | **ぶつかり続ける系のRPCは、必ず間隔をあける。** そして**送る側だけでなく、ホスト側でも同じ制限をかける**（送る側は改造できるため）。`PushableBox.cs` / `NetworkPlayer.cs` が実例 |
| 2026/9/3 | Claude Code | 日本語のドキュメントを書いていた | **日本語の文章の中に、キリル文字（ロシア語の文字）が混ざった。** 「判断材料」と書くつもりが「判断материал」になっていた。見た目では気づきにくい。**2026/9/1にも同じことをしている**（`колиダー` `материал` `влияние`） | **書いたあとに `LC_ALL=C grep -rlP '[\xd0\xd1][\x80-\xbf]' Documents/ StarSweepers/Assets/Scripts/` を実行して確かめる。** 何も出なければ綺麗（この行自体と、PDFは例として引っかかるので無視してよい）。日本語の文章を長く書いたときは、毎回これを通すこと。**※以前ここに書いていた `[\x{0400}-\x{04FF}]` の書き方は、この環境のgrepでは `character value in \x{} is too large` と出て動かない**（2026/9/4に判明） |
| 2026/9/8 | Claude Code | ポーズ画面を作り、カメラ側は「止まっている間だけ Escape を見ない」ようにした | **閉じた直後にマウスカーソルが出たままになった。** 閉じる処理は同じ1フレームの中で「止まっていない」に戻すため、そのあとに動いたカメラ側が**同じ Escape をもう一度拾っていた。** `wasPressedThisFrame` はそのフレーム中ずっと true のままである | **「今どういう状態か」で譲り合わせない。** 「ポーズ画面があるなら、このキーはこちらのものではない」と、**持ち主を固定する**こと。あわせて `[DefaultExecutionOrder(-100)]` で**先に動く側を決めておく**。同じキーを2か所以上で見ているときは、まず `grep -rn "escapeKey\|Key.Escape" --include=*.cs` で**全部の持ち主を数える**とよい |
| 2026/9/8 | Claude Code | 「メニューから置いてください」と伝える形で、シーンに置く部品を作った | **置き忘れたまま「動かない」と報告が来た。** シーンファイルを `grep` したら、そもそも置かれていなかった。**置いたかどうかは、報告からは分からない** | **置き忘れても動くようにする。** `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]` で「無ければ自分で作る」を足せば、置き忘れがそもそも起きない。手で置いてあればそちらを優先すればよい。`PauseMenu.AutoCreate` が実例。**「動かない」と言われたら、まず `grep -rn "部品名" --include=*.unity` でシーンに入っているか確かめること** |
| 2026/9/10 | Claude Code | 「重力を時間で変える」と言われて、`Physics.gravity` を書き換えた | **人もロボットもカートも、まったく影響を受けなかった。** これらは `CharacterController` で動いていて、**落ちる速さを各スクリプトが自分で計算している**ため。`Physics.gravity` が効くのは Rigidbody で動く物だけ | **「Unityの設定を変えれば効く」と思い込まない。** まず `grep -rn "gravity" --include=*.cs` で、**自前で重力を計算している場所を数える**こと。共通の入れ物（`Assets/Scripts/Common/WorldGravity.cs`）を1つ作り、**計算している場所が全部そこを見る**形にするのが確実。`Physics.gravity` も一緒に書き換えておけば、転がる物にも効く。**※2026/9/14の点検で、`Network/NetworkPlayer.cs` だけ見ていないことが分かった**（リスクリストに登録） |
| 2026/9/14 | Claude Code | ドキュメント全体を点検した | **ドキュメントに書かれた「プレハブの値」が、実物と食い違っていた。** 大槻さんがUnityでステージを作るついでにプレハブの値を変えてコミットしており、そのときはAIが関わっていないので、ドキュメントが古いままだった（`RobotRig.prefab` の合体距離・切り離しの勢い、`GravityShifter.prefab` はプレハブ自体が載っていなかった）。**変更ログだけ見ても分からない** | **ドキュメントの数字を信じる前に、プレハブやシーンのYAMLを `grep` して実物の値を確かめる。** 例：`grep -n "combineDistance" StarSweepers/Assets/Prefabs/RobotRig.prefab`。シーン側で上書きしている値は `propertyPath: 項目名` の次の行の `value:` に出る。**`git log -- ＜プレハブ＞` で、AI以外のコミットで変わっていないか**も見るとよい。**※2026/9/14に大槻さんの方針が決まった：数値は頻繁に変えるので、ドキュメントには「スクリプトの初期値だけ」か「こういう変数がある、という紹介だけ」を書けばよい。** 調整後の値を追いかけてドキュメントに書き写す必要はない（食い違いの原因になる）。いまの値を知りたいときだけ、上の方法で実物を見る |
| 2026/9/14 | Claude Code | ドキュメント全体を点検した | **変更ログに1行足すだけで、上のほうの本文（状態・既知の問題・設定の表・最終更新日）を直し忘れている**箇所がたくさんあった。「動作確認はしていない」「未着手」「〜はまだ無い」が、実際には確認済み・完了・実装済みになっていた。**機能を足した人は変更ログを書くが、既知の問題の行を消すのを忘れる** | 機能を足したり、大槻さんから「確認した」と言われたりしたら、**そのドキュメントの「状態」「できていないこと・既知の問題」「最終更新日」を必ず見直す。** `リスクリスト.md` と `機能と検証シーンの一覧.md` の状態も一緒に直す |

| 2026/9/20 | Claude Code | 宇宙ごみ集めのロビーに「近づいて E キーで開く設定端末」を作り、`Input.GetKeyDown(KeyCode.E)` で書いた | **キーを押しても何も起きなかった。** 画面には「E キーで開く」の案内が出ていて、距離の判定は効いていたので、入力だけが届いていなかった。原因は **このプロジェクトが Input System（新）だけを使う設定**（`ProjectSettings.asset` の `activeInputHandler: 1`）になっていること。古い `UnityEngine.Input` は**エラーも出さずに何も返さない** | **キー入力は必ず `Keyboard.current` から読む。** `Keyboard keyboard = Keyboard.current; keyboard != null && keyboard[key].wasPressedThisFrame`（`using UnityEngine.InputSystem;`、キーの型は `KeyCode` ではなく `Key`）。書く前に `grep -n "activeInputHandler" StarSweepers/ProjectSettings/ProjectSettings.asset` で確かめられる（`1` なら新しい入力だけ）。既存の実例は `Robot/RobotKeyUser.cs`。**`KeyCode` から `Key` に型を変えたときは、すでに保存されたシーンに古い数字（`KeyCode.E` は 101）が残る**ので、シーンを作り直すか、ツール側で `SetInt(script, "interactKey", (int)Key.E)` と入れ直すこと |

| 2026/9/22 | Claude Code | コントローラーのボタンを `Gamepad.current[GamepadButton.South]` で読もうとして、`using UnityEngine.InputSystem;` だけを書いた | **`GamepadButton` が見つからないというエラーになった。** `Gamepad` や `Key` と違い、`GamepadButton` だけは **`UnityEngine.InputSystem.LowLevel`** にある | コントローラーのボタンを型で扱うときは `using UnityEngine.InputSystem.LowLevel;` も足す。押された瞬間は `Common/GamepadInput.cs` の `GamepadInput.WasPressed(GamepadButton.South)` で読める（画面に出す名前は `GamepadInput.Label`＝Xbox の A/B/X/Y）。**フックのように Input Actions で読んでいる操作は、コードではなく `InputSystem_Actions.inputactions` にボタンを足す**（RT は Attack に足してある） |

| 2026/9/20 | Claude Code | ラウンドごとにシーンが切り替わる遊びで、設定と勝ち数を持つ通信オブジェクトをホストに出させた。出すときは `networkObject.Spawn(true)` と書いた | **ラウンドが終わると、結果の表示が出たまま次へ進まなくなった。** `Spawn` の引数は「出すかどうか」ではなく **`destroyWithScene`（シーンが変わったら消すか）**。`true` にしていたので、**マップへ移った瞬間に係が消えていた。** さらに、係を出す役を `NetworkManager` に付けていた（＝シーンをまたいで生き残る）ため、移った先で「係がいない」と判断して**まっさらな係を作り直し**、設定も勝ち数も初期値に戻っていた。画面には「第 **0** ラウンド」と出ていたのに、**そこが手がかりだと気づくのに時間がかかった** | **シーンをまたいで生き残らせたい通信オブジェクトは `Spawn()`（引数なし＝false）で出す。** `true` は「シーンと一緒に消してよい物」（降ってくる素材など）だけ。あわせて、**作り直す側に「作ってはいけない場面」の門番を置く**こと（例：ラウンド中なら絶対に作らず、エラーを出して止まる）。黙って作り直すと、**正常に動いているように見えて値だけが初期値**という一番分かりにくい形になる。**画面に出ている数字が初期値そのもの（0、既定のチーム数など）だったら、まずオブジェクトが作り直されていないか疑うこと** |

---
| 2026/10/6 | Claude Code | 大槻さんがUnityを開いたまま、スクリプトを1か所ずつ順に書き換えた | **書き換えの途中の状態をUnityが拾ってコンパイルし、メンバーのConsoleに赤いエラーが一時的に出た**（行の消しすぎもあり、`SpaceJunkSpawner.cs` が壊れた状態で読まれた）。直したあとの再コンパイルでは消えた | **メンバーがUnityを開いていると、保存のたびにコンパイルされる。** 途中でエラーが出ても、最後まで直せば消える。終わったら `%LOCALAPPDATA%UnityEditorEditor.log` の最後の `error CS` を確認し、`Library/ScriptAssemblies/Assembly-CSharp.dll` の更新時刻で最新の状態がコンパイル済みかを見るとよい。**プレハブの複製はOSでコピーせず、メニュー（`AssetDatabase.CopyAsset`）で作る**（NetworkObject の番号がかぶるため） |
| 2026/10/6 | Claude Code | Unityを開いたまま、新しい `.cs` を先に保存し、数分後に `.meta` を自分で書いた | **その間にUnityが `.cs` を見つけて別の番号（GUID）の `.meta` を作り、メンバーがその番号でシーンに置いてしまった。** そのあと私の `.meta` で上書きされたので、Unityを開き直すと**シーンの部品が「スクリプトが見つからない」になる**状態だった（`SpaceJunkBombPoints`。たまたまプレハブ化のときに気づいて直した） | **新しいスクリプトを作るときは `.meta` を先に書いてから `.cs` を書く**（Unityが勝手に番号を付ける前に）。または `.meta` を書かずにUnityに作らせ、その `.meta` をコミットする。シーンやプレハブが指す番号（`m_Script` の guid）と `.cs.meta` の guid が合っているか、`grep` で確かめるとよい |
| 2026/10/7 | Claude Code | Steamworks.NET を入れて、exe を Steam の外（ダブルクリック）で起動する前提で作った | **別の人の PC では Steam につながらず、フレンドの部屋を探せなかった。** Steam の外で起動するときは `steam_appid.txt`（App ID を書いたファイル）が**起動したときのフォルダ**に要るが、Steamworks.NET はこれを**プロジェクトの直下にしか置かず、ビルドには入れない**（`RedistCopy` が運ぶのは dll だけ）。自作のビルドツールではコピーしていたが、Build Profiles から作ったビルドには無かった | **`SteamAPI.InitEx` の前に、ファイルが無ければ環境変数 `SteamAppId`／`SteamGameId` に App ID を入れる**（`SteamFriendsService.Awake`）。ファイルと同じ働きになる。あわせて、**つながらない理由を `InitEx` の結果から画面に出し**、「フレンド何人・遊んでいる人何人」も出すと、相手の PC で何が起きているか聞き取りやすい |
| 2026/10/6 | Claude Code | NetworkManager に付いた部品（`SpaceJunkLobbyUI`）が、`Awake` で `Current = this` と自分を覚えるようにした | **ロビーのマップの一覧が空になった**（「SpaceJunkLobbyUI がありません」）。NetworkManager はタイトルとロビーの両方に置いてあり、ロビーのほうは**重複として消される**（`NetworkManagerCleanup`）。消える側の `Awake` が最後に `Current` を上書きし、消えたあとは空になっていた | **NetworkManager に付ける部品の「いまの1つ」は、`NetworkManager.Singleton.GetComponent<…>()` から引く**（生き残ったほうだけが Singleton になる）。`Awake` で静的な変数に自分を入れるやり方は、重複して消える物では使わない |
| 2026/10/6 | Claude Code | タイトル画面で「開く前のカーソルの状態を覚えて、閉じたら戻す」と書いた。画面は `Awake` で作ってすぐ閉じていた | **ロビーでクリックするたびにカーソルが消えた**（エディタでは Game ビューをクリックして選ぶたびに隠れる）。`Awake` で閉じた時点ではまだ何も覚えておらず、`bool` の初期値 **false＝「隠す」** に戻していた。次に開くときも、その隠れた状態を「開く前」として覚えていた | **「前の状態に戻す」は、覚える前に戻す道が無いか確かめる。** このゲームはマウスで狙うのでカーソルは基本ずっと出す。迷ったら「戻す」ではなく `Cursor.visible = true` と決め打ちにする |
| 2026/9/28 | Claude Code | Unityのプロジェクトフォルダ名を変えた（`Mirai01/` → `StarSweepers/`）。エディタは開き直しただけ | **エディタでもビルドでも「The referenced script is missing」が大量に出て、シーンを再生しても何も動かず、OnGUI の画面も出なくなった。** コンパイルは成功していて、シーンが指す GUID と `.cs.meta` の GUID も一致していたので、原因の切り分けに時間がかかった | **フォルダ名（プロジェクトの場所）を変えたら、`Library` フォルダを消してUnityを開き直す。** Unityの対応表は場所を前提に作られているため、名前が変わると食い違う。`Library` はGitに入らず自動で作り直される（数分〜十数分）。**あわせて、ビルドした窓の大きさ・音量などの設定はWindowsが「製品名ごと」に覚えているので、製品名を変えると初期値に戻る**（全画面で起動して窓の大きさを変えられない、など）。メンバー向けの手順は `名前が変わったあとにやること.md` |
| 2026/10/20 | Claude Code | 液体の縁取り（`LiquidWrap`）をプレハブに入れて静止画で確かめたあと、**スクリプトの初期値（明るさなど）を書き換えて撮り直した** | **見た目が変わらなかった。** プレハブに一度保存したコンポーネントは、保存した時点の値を持つので、スクリプトの初期値を変えても効かない | 試作中にプレハブへ入れる場合は、初期値を変えたら**プレハブを `git restore` で戻してから、足すツールをもう一度動かす**（まだ誰も手で調整していないときだけ）。人が調整したあとは、初期値ではなくプレハブの値を変える |


## うまくいったやり方

> 手探りで見つけた、このプロジェクトで通用する手順。

| 日付 | 書いたAI | 場面 | やり方 |
| --- | --- | --- | --- |
| 2026/12/15 | Claude Code | **「フォントが反映されていない所がある」と言われ、どこかを探した**（小野田さんのPC。Python も Node も無い） | ①コード：`UiFont.Find` を呼んでいるスクリプトと、`AddComponent<Text>`・`typeof(Text)`・`TextMeshProUGUI`・`void OnGUI` を grep して突き合わせる。**`OnGUI` の文字と TextMeshPro の文字は `UiFont` を通らない**のが抜けやすい所だった。②シーン・プレハブ：PowerShell で `.unity`・`.prefab` を `--- !u!` で区切り、Text（スクリプトの guid `5f7201a12d95ffc409449d95f23cf332`）の `m_Font` と、TextMeshPro（`f4688fdb7df04437aeb418b961361dc5`）の `m_fontAsset` を数える。`m_Font` の guid `0000000000000000e000000000000000` は Unity の標準の文字。標準の文字でも、起動時に差し替えるスクリプト（`TitleScreen`・`SpaceJunkLobbyScreen`・`DebrisSetUI`・`EventBannerUI`）が付いていれば問題ない。③見た目：`調査の道具/フォントの反映を画像で確かめる.cs.txt` を画面ありの Unity で動かして撮る。**OnGUI で `GUILayout.Button` などまでフォントを替えるには、小窓の中を描く間だけ `GUI.skin.font` を差し替えて finally で戻す**（`DraggableGuiPanel.Font`）。帯の名前は `GUILayout.Window` に font を入れた `GUIStyle` を渡す |
| 2026/12/8 | Claude Code | **カメラに「上から足す」演出（画面揺れなど）を入れたい**。カメラを動かす部品が、切り替え（`SpaceJunkCameraModeSwitch`）・始まりの演出（実行順 10000）・名前の札（11000）といくつもあり、`LateUpdate` でカメラに書き込むと順番の取り合いになる | **URP の `RenderPipelineManager.beginCameraRendering` でカメラの向きをずらし、`endCameraRendering` で戻す**（`CameraShake.cs`）。ゲームの処理からは揺れていない向きしか見えないので、追いかけの補間に揺れが混ざらない。画面なしの Unity で、`RenderPipeline.SubmitRenderRequest` で画像に描いて比べ、「描く直前に5度回した絵」と「本当に5度回した絵」が**違う画素 0** なのを確かめた（`-nographics` を付けずに起動する）。シーンビュー・`targetTexture` 付き・Overlay のカメラは除くこと |
| 2026/11/13 | Claude Code | **ボットの動きを直したとき、良くなったかを数字で確かめたい**（ガラス・ベルト・列車などのギミック対応。小野田さんのPC） | `Documents/調査の道具/ボットの試合を数字で測る.cs.txt` を一時的に `Assets/Scripts/Game/Player/Editor/TempBotGimmickProbe.cs` として置き、`Unity.exe -batchmode -projectPath … -executeMethod TempBotGimmickProbe.Run -probeMap STAGE_GlassFull -probeSeconds 60 -logFile …` で動かす（1ステージ約2.5分）。ホスト＋ボット3人の試合を始め、ボットごとの**落ちた回数・投げた回数・止まっていた秒数**と点を10秒ごとにログの `[PROBE]` に出す。落ちたときは、そのときの光線の段階と足もとのガラスの状態も出る（「巻き取り中にゆっくりしか歩けず、自分で割ったガラスで落ちる」はこれで分かった）。**直す前に全部のステージで1回測っておく**と比べられる。**60秒1回の結果はかなりぶれる**（同じコードで投げた回数が 2 回と 20 回になったことがある）ので、悪くなったように見えたら、もう一度測ってから判断する。終わったら `.cs` と `.meta` を消す |
| 2026/11/12 | Claude Code | **もらった 3D モデル（FBX）の形を AI が直すとき**（輸送機 `SM_Transporter` の手すりを4方向にして、1枚ずつ別の部品に分けた。小野田さんのPC） | ①小野田さんのPCには **Blender 4.4**（`C:/Program Files/Blender Foundation/Blender 4.4/blender.exe`）が入っていて、`-b --factory-startup -P スクリプト.py -- 引数` で画面なしで動く。**本物の Python は無いが、Blender の中の Python（`Blender 4.4/4.4/python/bin/python.exe`）は単体でも使える**（シーンの YAML を調べるのに使った）。②Hans さんの FBX は Maya 形式（Y が上・センチ単位・UnitScaleFactor 1）。**読み込む前に `scene.unit_settings.scale_length = 0.01` にし、書き出しは `axis_up="Y"`・`axis_forward="-Z"`・`apply_unit_scale=True`・`global_scale=1`** にすると、元と同じ設定の FBX になる（差は回転 0.000004 度だけ。Unity では 0）。形の中の点の座標・UV・法線（custom normals）はそのまま残る。③**シーンからの参照が外れないかは、別の空の Unity プロジェクト（同じ 6000.3.14f1。`C:/Program Files/Unity/Hub/Editor/Editor/Unity.exe`）に新旧の FBX を入れて、`AssetDatabase.TryGetGUIDAndLocalFileIdentifier` で本体の GameObject・Transform・MeshRenderer・MeshFilter・Mesh の番号を比べる**。本体の名前とメッシュの名前を変えず、子を足すだけなら、番号は変わらなかった（`.meta` の `fileIdsGeneration: 2`）。④**画面なしの Unity で `EditorApplication.EnterPlaymode()` しても、フレームが進まなかった**（Time.time が 0 のまま、1フレームだけ）。動きは、編集モードで `Awake`・`Start`・`Update` をリフレクションで呼び、時刻は代役の部品から渡して確かめた。⑤開いている本物のプロジェクトでは画面なしの Unity を動かせない（2026/11/10 の失敗）ので、確かめは全部この空のプロジェクトでした（スクラッチ用フォルダに作った） |
| 2026/11/12 | Claude Code | **ラウンドイベント（デブリセットなど）の得点の入り方を、本物の試合で数字で確かめたい**（お題を3個にした作業。大槻さんのPC、worktree `StarSweepers-DebrisSet`） | `調査の道具/デブリセットを試合で確かめる.cs.txt`。①**プレハブを書き換えずに**、ロビーで `SpaceJunkSession.Current.Events.debugForceEvent = DebrisSet` を実行中だけ入れると、そのイベントが START から20秒後に必ず起きる（Events はクラスなので参照で効く。保存されない） ②ホストの本物の受け取り口 `SpaceJunkRound.ServerCollect(チーム, 種類)` を、お題の物資で1個ずつ呼び、`ScoreOf`・`SetDoneOf`・`SetsCompletedOf`・`SetSizeOf` の変化を PASS/FAIL でログに出す（**人のいるチーム**を `HasPlayers` で選ぶ。ボットが先に入れていることがあるので、残りのお題を数えてから入れる） ③画面の枠は Overlay の Canvas を撮る間だけ Camera にして撮り、枠の子のマスとチェックの出入りもログに出した。**ログに `ArgumentOutOfRangeException` が1件出たが、`UnityEditor.Search.SearchDatabase`（エディタの検索の索引づくり。起動直後）のもので、ゲームのものではなかった**。Exception を数えるときは中身を見ること |
| 2026/11/12 | Claude Code | **ステージの端に何かを置く・プレイヤーの位置で何かを調べる仕掛けを作るとき**（ステージを囲むバリア。大槻さんのPC） | ①**ラウンドの始まりの演出では、プレイヤーを乗せたゴールエリアが北の奥から飛んできて、ステージの外まわりを通り抜ける**（`SpaceJunkGoalCarrier`。プレイヤーは CharacterController を切って位置だけ動かされる）。プレイヤーの位置で「壁に触れた」などを調べると、演出のたびに反応してしまう（バリアで実際に起きた。大槻さんがガラスマップ3で見つけた）。**演出中は `SpaceJunkRound.Current.IsIntro` が true** なので、その間は調べた結果を控えるだけにする。②シーンに物を作らずに描く `Graphics.RenderMesh` の絵も、画面なしの Unity で `Camera.Render()` して撮った画像に写る（再生中の `EditorApplication.update` から撮った）。③試合を自動で進める道具（`調査の道具/ホストと参加者を自動で演じて見え方を記録する.cs.txt`）の `Dump` に、調べたい部品の数字（例：波紋を出した数）を1行足すと、演出中・試合中・2ラウンド目で比べられる |
| 2026/11/12 | Claude Code | **もらったアニメーション（FBX）を、Unity を開かずに確かめてプレハブに付けたい**（Hans さんの Idle・Move。小野田さんのPC、Unity は閉じていた） | ①**骨の名前がモデルと合うか**：FBX（バイナリ）の中の `名前 Model` を PowerShell で拾うと、ノードの名前の一覧が出る（このPCには Python が無い）。`AN_Character_*.fbx` と `SK_Character.fbx` は同じ骨だった。**キャラクターダミー `SM_Character_Dummy` は骨が無いので、アニメーションを付けるには `SK_Character` に差し替えるしかない**（大きさ・材質は同じだった） ②**くり返せる素材か**：取り込みの設定（`.meta` の `loopTime`）だけでなく、一時スクリプトで `AnimationClip.SampleAnimation(モデル, フレーム ÷ frameRate)` を1フレームずつ呼び、骨の回転の差（`Quaternion.Angle` の最大）をログに出すと、**動いていない区間**と、最初と最後の形の差（つなぎ目）が数字で分かる。AN_Move は後半の 30 フレームが止まっていた ③**Animator の切り替え**：プレハブを `InstantiatePrefab` して `Animator.Rebind()` → `SetFloat` → `Animator.Update(1/60)` をくり返すと、再生しなくても状態の名前と `normalizedTime` を追える（`-batchmode -nographics -quit -executeMethod`、約1分） ④プレハブの体の差し替えは `LoadPrefabContents` → `InstantiatePrefab(モデル, 古い体の親)` → 古い体の Renderer を指していた欄を `SerializedObject` で探して付け替え → 古い体を消す → `SaveAsPrefabAsset`。**作った Animator Controller は、消して作り直すと GUID が変わってプレハブの参照が外れる**ので、あとから直すときは読み込んで中の値だけ変える。Hans さんの素材の取り込みの設定は変えず、くり返しは Animator の側（自分への移り変わり）で回避した |
| 2026/11/11 | Claude Code | **時間で動く画面の演出（スロットなど）を、再生せずに時刻ごとの絵で確かめたい**（デブリセットのUI。大槻さんのPC、Unity は閉じていた） | 表示のスクリプトを「`Update` は `Tick(Time.unscaledTime)` を呼ぶだけ」にしておくと、一時スクリプトから**リフレクションで `Awake` と `Tick(好きな時刻)` を呼ぶ**だけで、再生しなくても 0.1 秒刻みの絵が撮れる（`-batchmode -quit -executeMethod`、約1分。毎回同じ時刻なので比べやすい）。撮るときは Canvas を `ScreenSpaceCamera`（RenderTexture のカメラ）にして `Canvas.ForceUpdateCanvases()` と `LayoutRebuilder.ForceRebuildLayoutImmediate` をしてから `Render()`。撮った絵の上の帯だけを Python（`D:\999_Tools\Anaconda3\python.exe` の PIL）で切り出して縦に並べると、1枚で動きが追える。**気づいたこと**：止まり方を `1 − (1 − t)³` にすると、最後の1〜2割の時間はほぼ止まって見え、「1秒ちょうどで止まる」と感じられない。`1 − (1 − t)²` にしたら止まる直前まで動いて見えた。本物の試合での確認は、2026/11/10 の行と同じ一時スクリプトで `SpaceJunkSession.Current.Events.debugForceEvent` と `startSeconds` を**再生中にだけ**書き換えると、プレハブを変えずに好きなイベントをすぐ出せる |
| 2026/11/11 | Claude Code | **旧リポジトリ（StarSweepers）でまだコミットしていない作業を、このリポジトリへ持ってくる**（ソウホイチョンさんのチームの得点バー） | ①`実装計画/フォルダ整理の対応表.tsv` と `スクリプトのシーン別フォルダの対応表.tsv` を grep して、旧パスの新しい置き場を探す（例：`Scripts/SpaceJunk/SpaceJunkMatchUI.cs` → `Scripts/Game/Match/`）。ステージは名前も変わっている（`宇宙ごみのマップの作り方.md` の「名前の付け直し」の表。STAGE_01→STAGE_Simple … STAGE_07(New)→STAGE_Glass2） ②**新しいファイルは `.meta` ごと写す**（GUID がそのままなので、プレハブの中の参照も生きる）。写したら、各 `.meta` の GUID がこのリポジトリで1つだけか grep で確かめる ③**既存のファイルへの変更は、旧リポジトリで `git diff -- 旧パス` を取り、`sed` でパスだけ新しくして `git apply --check` → `git apply`**（相手のファイルが旧の最後のコミットと同じなら、そのまま当たる） ④このリポジトリはコードのコメントが1行の決まりなので、写したコードの長いコメントは `スクリプトの説明/` へ移す ⑤**ステージ（シーン）は写さず**、こちらのステージに対してメニュー（ツール）を実行し直す（シーンは別物になっているため） |
| 2026/11/10 | Claude Code | **画面の文字（Canvas）も含めて、本物の試合の画面を撮りたい**（旧リポジトリで作業。Unity は閉じていた） | 「試合を自動で始めて撮る」一時スクリプト（`[InitializeOnLoad]` ＋ `SessionState` の印 ＋ `EditorApplication.update`。TitleScene → `StartHost` → `ServerSetTeamCount`・`ServerSetFixedMap(名前, false)`・`ServerSetBotCount` → `ServerStartMatch`）に足した。①Screen Space Overlay の Canvas はカメラに写らないので、撮る瞬間だけ `canvas.renderMode = ScreenSpaceCamera`・`worldCamera = depth がいちばん大きいカメラ`・`planeDistance = nearClipPlane + 0.05` にして `Canvas.ForceUpdateCanvases()` → 全カメラを depth 順に同じ RenderTexture へ `Render()` → 元に戻す ②ボットが点を入れなくても得点の流れを試せるよう、ホストの本物の受け取り口 `SpaceJunkRound.ServerCollect(チーム, SpaceJunkMaterials.FromIndex(0))` で点を入れた（**誰もいないチームには false で入らない**。自動の試合ではボットが全員同じチームに入ることがある） ③5秒ごとにバーの値とラウンドの値を並べてログに出し、一致を確かめた。起動は `-batchmode -executeMethod`（`-quit`・`-nographics` なし）で約2分。終わったら .cs と .meta を消す |
| 2026/11/10 | Claude Code | **画面全体を覆う演出（トランジションなど、Screen Space Overlay の画面）が、シーンをまたいで正しく動くかを、Unity を閉じたまま確かめたい**（大槻さんのPC） | 2026/10/27 と同じ一時スクリプト（`[InitializeOnLoad]` ＋ `SessionState` の印 ＋ `EditorApplication.update`）で、①検証シーンを再生して `SceneTransition.Play` を呼び、②タイトル → `StartHost` → ロビーで `ServerSetFixedMap("STAGE_Simple", false)`・`ServerSetBotCount(1)` → `ServerStartMatch` と進め、**フレームが変わったときだけ**（`Time.frameCount` を比べる。update は1フレームに何十回も呼ばれる）覆い具合・今のシーン・`SpaceJunkRound.Current` をログに出すと、「覆いきってからシーンが変わり、読み込み後に開く」が数字で追えた。起動は `Unity.com -batchmode -projectPath … -executeMethod クラス.Run -logFile …`（`-quit` と `-nographics` なし、約1分）。**Overlay の画面はカメラの `Render()` に写らない**ので、撮るときだけ Canvas を `ScreenSpaceCamera`（`worldCamera` と `planeDistance = 1`）に変えて `Canvas.ForceUpdateCanvases()` → `Render()` → 元に戻す、で写せた（色を変えた直後の1枚目は前の色のままのことがあった。数値はログのほうで見る）。終わったら .cs と .meta を消す |
| 2026/11/7 | Claude Code | **SVG から作るガラスのステージを、作り直したいとき**（同日の2回目から） | `調査の道具/SVGからガラスのステージを作る.cs.txt` の `Run` は、**シーンがすでにあれば開いて中身だけ作り直す**ようにした（`Stage` の下の `Ground`・`Glass`・`Edges`・`Goal_West`・`Goal_East` の中身を消して置き直す）。シーンの GUID が変わらないので、マップの一覧・ビルドの一覧はそのままでよく、`Register` は新しいマップを足すだけになる。同じ日の1回目に書いた「`git checkout` で戻してからやり直す」は、もう要らない。**縁と角の置き方**（Hans さんの `HansStage01_Ver01` から読み取った）：縁 `SM_Edge`（3m）・`SM_Half_Edge`（1.5m）は、形が「原点から外側へ厚み 0.15m」なので、床とガラスの外側の境界線の上に置いて厚みが外を向く向きに回す（西＝0°、東＝180°、北＝90°、南＝270°）。高さは床の部品の原点と同じ。角の柱 `SM_Corner` は、角から外へ 0.125m・床の原点より 0.35m 下。どれも当たり判定は付けていない（Hans さんのシーンでも飾りだけ） |
| 2026/11/7 | Claude Code | **設計図の SVG から、マス目のステージを作りたいとき**（ガラスマップ1〜3） | `調査の道具/SVGからガラスのステージを作る.cs.txt` を、一時的に `Assets/Scripts/Game/Match/Editor/` に `.cs` で置いて動かす。①`-batchmode -quit -executeMethod TempGlassMapBuilder.Run`（上からの画像も撮るので **`-nographics` は付けない**）で3つのシーンを作り、画像を SVG と見比べる。②配置が決まったら `-executeMethod TempGlassMapBuilder.Register` で、マップの一覧・ビルドの一覧への登録と点検をする。SVG の四角の色で種類が決まる（aqua＝ガラス、blue＝床、#009245＝ゴール）。100px＝3m（Hans さんの床1枚）。`STAGE_Glass1` を `AssetDatabase.CopyAsset` で複製して地形だけ入れ替えるので、進行役・スポナー・カメラはそのまま使える（通信の番号は、複製を開いて保存したら新しいシーン用に付け直されていた）。**`Run` は実行のたびにシーンを消して作り直すので、シーンの GUID が変わる。** `Register` のあとに `Run` をやり直すときは、先に `SpaceJunkMapList.asset` と `EditorBuildSettings.asset` を `git checkout` で戻してから、`Run` → `Register` の順にやり直す。**はまった所：FBX のモデルに MeshCollider を付けただけだと、Read/Write が OFF のモデルはボットの「歩ける床の地図」に入らず、ボットがその上から動けない**（輸送機がそうだった。箱の当たり判定を足して回避。Hans さんのモデルの設定は変えていない）。**確かめ方**：`調査の道具/ホストと参加者を自動で演じて見え方を記録する.cs.txt` の `ServerSetFixedMap("STAGE_Simple", …)` を確かめたいマップ名に変えて `-probeMode solo`（ホスト＋ボット3人）。ログの `を入れました` の数と `[GLASS] …：割れた` で、点が入ったか・ガラスが割れたかが分かる。プレイヤーの出た場所は `[PROBE] … pos=` に出る |
| 2026/11/5 | Claude Code | **ボットが本物の試合でどれだけ点を取れるかを、人に遊んでもらう前に数字で確かめたい**（小野田さんのPC。Unity は閉じていた） | 2026/10/27 の「試合を自動で始めて撮る」と同じ一時スクリプト（`[InitializeOnLoad]` ＋ `SessionState` の印 ＋ `EditorApplication.update`）で、TitleScene → `StartHost` → `ServerSetTeamCount(2)`・`ServerSetFixedMap("STAGE_01", false)`・`ServerSetBotCount(3)` → 2秒後に `ServerStartMatch` → 75秒見て `EditorApplication.Exit(0)`。毎フレーム、ボットの `SweeperShooter.Phase` が Reeling から変わった瞬間を「投げた」として、`SweeperReel.LastResult`・ボットの private の欄（作戦・立つ所。リフレクションで読む）・物資の位置を覚え、**3秒後に物資がどこにあるか（消えていればゴールに入った）**をログに出すと、外れた投げの原因（距離が足りない・横へそれた）が1回の実行で分かる。10秒ごとに点数とボットの状態も出す。起動は `-batchmode -projectPath … -executeMethod クラス.Run -logFile …`（`-quit` と `-nographics` は付けない）で約2分。終わったら .cs と .meta を消す |
| 2026/10/29 | Claude Code | **同じ素材（モデル・画像）が、まだ取り込まれていない別のブランチにも同じ場所で入っているとき**（キャラクターダミー。小野田さんのPC） | `git log --all --oneline -- '*ファイル名*'` で、ほかのブランチに同じ素材が無いか先に探す。あったら `git show ブランチ:パス.meta` で **GUID を見て、自分の `.meta` の `guid:` をその値に書き換えてから** Unity で使う（まだ何も参照していない新しい素材なら安全）。こうしておくと、あとで両方を取り込んで素材がぶつかっても、どちらの版を選んでもプレハブの参照が外れない。また、`共有フォルダ/` の素材は**作者のブランチで新しい版に変わっていることがある**（develop の共有フォルダは古いまま）。プレハブの中身を作り直さずに直すときは `PrefabUtility.LoadPrefabContents` → 直す → `SaveAsPrefabAsset` → `UnloadPrefabContents` を `-batchmode -quit -executeMethod` で動かすと、インスペクターで調整された値が残る |
| 2026/11/5 | Claude Code | **上の続き：その別のブランチ（Hansさんの PR #25）を実際に取り込んだとき**（大槻さんのPC） | GUID をそろえてあったので、モデルは作者の版を選ぶだけで**プレハブの参照は外れなかった**（`git checkout --ours` か `--theirs` で作者側を採る。`.fbx` と `.meta` の両方）。ただし**作者の新しい版は、モデルの元の大きさが約 3.3 倍になっていた**（取り込みの設定 `globalScale` も違う）。プレハブ側の倍率（6倍）はそのままなので、**プレイヤーが高さ 6.7m になるところだった**。コンパイルも参照も正常なので、測らないと気づけない。**モデルを取り替える取り込みでは、取り込んだ直後に `PrefabUtility.LoadPrefabContents` でプレハブを読み、`Renderer.bounds` の大きさをログに出して、前と比べること。** 直すときは、プレハブの `.prefab` の中の、そのモデルの GUID を target にした `m_LocalScale.x/y/z` と `m_LocalPosition` の `value:` を書き換える（中心のずれも倍率に合わせて直す）。ドキュメントの衝突は、`.gitattributes` の設定で**両方の行を並べる結合が自動でされるが、両方が同じ行を書き換えた所は古い行と新しい行が二重に残る**（`UU` のままマーカー無しで止まる）。`git merge-file` で3者比較し直して、二重の行を1行にまとめること |
| 2026/10/28 | Claude Code | **ゲームの版が違う人の公開の部屋を、一覧に出さないようにしたい**（大槻さんの依頼） | 版の番号には **Netcode 自身の `NetworkManager.NetworkConfig.GetConfig(false)`**（参加者がつなぐときにホストへ送り、ホストが `CompareConfig` で比べる番号そのもの）を使った。自分で「版」を決める（`Application.version` やコミットの番号）と、入れるのに隠す・入れないのに出す、がどうしても起きるため。**ネットワークのプレハブの一覧は `NetworkManager.Awake` で読み込まれ、通信を止めても消えない**ので、タイトル画面（つなぐ前）で取っても同じ値になる。これは推測で済ませず、一時的なエディタ用スクリプト（`[InitializeOnLoad]` ＋ `SessionState` の印 ＋ `EditorApplication.update`）で TitleScene を再生し、タイトル → `StartHost` → `Shutdown` の各時点で番号をログに出して、**3回とも同じ値で、ホストが比べるときの値とも一致**するのを確かめた（`-batchmode -executeMethod`、`-quit` なし、約1分）。部屋の情報に `ver` として書き、`InternetConnection.QueryPublicSessionsAsync` の中で外すので、一覧とクイックマッチの両方に効く。**`GetConfig()`（引数なし）は最初の値を覚えてしまうので、比べる値を作るときは `false` を渡す** |
| 2026/10/27 | Claude Code | **ラウンドの始まりの演出（カメラ・動く見た目）を、人に見てもらう前に自分の目で確かめたい**（大槻さんのPC。Unity は閉じていた） | **画面なしの Unity で試合を自動で始め、演出の途中を PNG に撮れた**（約2分）。①`Scripts/SpaceJunk/Editor/` に一時的なエディタ用スクリプトを置く。`[InitializeOnLoad]` の static コンストラクタで、`SessionState` に立てた印があれば `EditorApplication.update` に自分の処理を足し直す（**再生に入るとドメインが読み直されて static が消える**ため）。②`-executeMethod` の関数で印を立て、`EditorSceneManager.OpenScene(TitleScene)` → `EditorApplication.EnterPlaymode()`。③update の中で、再生が始まったら `NetworkManager.Singleton.StartHost()`（待ち受けは 127.0.0.1 なのでファイアウォールの確認は出ない）→ ロビーで `SpaceJunkSession.Current` の `ServerSetTeamCount(2)`・`ServerSetFixedMap("STAGE_01", false)`（**false で保存しない**。true だと本人の PlayerPrefs が変わる）・`ServerSetBotCount(3)` → 2秒待って `ServerStartMatch()` → `SpaceJunkRound.Current.IntroStartServerTime` からの秒数で撮る。④撮り方は、`Camera.allCameras` を depth 順に同じ RenderTexture へ `Render()` して `ReadPixels` → `EncodeToPNG`（URP でも写る。画面の文字（Canvas）は写らない）。⑤最後に `EditorApplication.Exit(0)`。**起動は `-batchmode -projectPath … -executeMethod クラス.関数 -logFile …` で、`-quit` と `-nographics` は付けない**（-nographics だと描けない）。位置や状態も `Debug.Log` で一緒に残すと、画像と突き合わせられる。撮った画像は Read で見られる。終わったら .cs と .meta を消す。この方法で、② のカメラが振り返って斜めを向く・名前のタグが重なる、を見つけて直した |
| 2026/10/27 | Claude Code | **ほかの人のプレイヤーを、演出中だけこちらで動かして見せたい**（通信の遅れで乗り物からずれて見えるのを防ぐ） | プレイヤーの位置は NetworkTransform（持ち主が決める）で配られ、**ほかの人のぶんは PreLateUpdate で位置が入る**（NGO 2.13 の `NetworkManager.NetworkUpdate` → `NetworkTransform.OnUpdate`）。なので `[DefaultExecutionOrder(10000)]` の **LateUpdate で `transform.position` を上書きすれば、そのフレームの表示はこちらが勝つ**。毎フレーム入れ直す。上書きをやめた時点で、持ち主から届いた位置に戻る（同じ計算で同じ場所に置いていれば、ずれない）。ほかの人のぶんは CharacterController が元から切れている（`FishingNetPlayer`）。実例は `SpaceJunkGoalFlyIntro.RidePlayers` |
| 2026/10/21 | Claude Code | **Unity を開かずにコンパイルを確かめる（いちばん手早かった方法）** ／ **NPC（ボット）をプレイヤーと同じ操作で動かす** | ①PowerShell で `[IO.File]::ReadAllText` → `.Replace(既存の Compile の1行, 既存の1行 + 新しい Compile の行)` → `WriteAllText` で `_一時.csproj` を作り、エディタ用は `"Assembly-CSharp.csproj"` を `"_一時.csproj"` に置き換えるだけで `dotnet build` が通った（バックスラッシュを正規表現に通さないので壊れない。出力先は `-p:OutputPath=` `-p:BaseIntermediateOutputPath=` `-p:IntermediateOutputPath=` で scratchpad へ）。終わったら一時の csproj を消す。②**ボットは `VirtualPlayerInput` を体に付けて、`PlayerInputSource` 経由で入力を流し込む**のが正解。操作の部品（移動・狙い・フック・投げ）は全部この読み口を通っているので、部品を直さずに済む。ボタンは「押した瞬間」で判定されるため、**ボットの頭は `[DefaultExecutionOrder(-50)]` で部品より先に動かし、押したら次のフレームで離す**。`GameSettings`（PCの設定）を直接読む所があると、ボットまでタイプBや ZRワンボタンで動いてしまうので、読み口の `ControllerOperation`／`ThrowOperation` を読むようにすること |
| 2026/10/21 | Claude Code | シーンをまとめて直す（Unity を閉じたまま） | エディタ用ツールに static 関数を書き、`Unity.exe -batchmode -nographics -projectPath … -executeMethod クラス名.関数名 -quit -logFile …` で動かすと、Unity を開かずに13シーンをまとめて直せた（約数分）。**手で書かれた YAML のシーン（STAGE_系）は、開いて保存するだけで並び順が変わり、使われていない stripped の行が消え、新しく足した部品の欄が埋まる**ので、差分が数百行になる。中身が変わったかは「--- !u! ごとに分けて、並び順を無視して比べる」と見分けやすい。確かめは `-executeMethod SpaceJunkSetup.VerifyAllMaps` と `-runTests -testPlatform EditMode` で行った |
| 2026/10/7 | Claude Code | **メンバーが Unity を開いて検証している最中に、別のブランチで実装したい**（小野田さんの依頼。「今開いている Unity はそのまま検証できるようにして」） | **`git worktree add -b 新ブランチ ../Mirai01-＜名前＞ 元のブランチ` で、別フォルダに作業場所を作る。** 元のフォルダのファイルは1つも変わらないので、開いている Unity に影響しない。**コンパイルの確認**は、元のフォルダの `Assembly-CSharp.csproj` を作業用フォルダへ写し、`Compile Include="Assets` を新しいフォルダの絶対パスに、`HintPath>Library`（と `Assets` `Packages`）を**元のフォルダ**の絶対パスに置き換えて `dotnet build` する（`Library` は元のを借りる）。置き換えは perl で `chr(92)` を使い `s{}{}` で書くと、バックスラッシュで壊れない。新しく作った .cs は Compile に手で足す。**Unity で動かして確かめる**ときは、新しいフォルダを `-batchmode -projectPath 新しいフォルダ` で開けば、元の Unity と別のプロジェクトなのでぶつからない（ただし `Library` が無いので最初の取り込みに時間がかかる。元の `Library` は数GBあり、写すより取り込ませたほうが早かった）。終わったら `git worktree remove` で片付けられる |
| 2026/10/7 | Claude Code | **Unity が閉じているときに、書いたスクリプトのコンパイルを自分で確かめる・シーンを作る**（小野田さんのPC。アプリ版の Claude Code から） | `tasklist \| grep -i "^Unity.exe"` で Unity エディタが起動していない（Hub だけ）ことを確かめてから、Git Bash で `"/c/Program Files/Unity/Hub/Editor/6000.3.14f1/Editor/Unity.exe" -batchmode -nographics -quit -projectPath "C:/GithubProject/Mirai01/StarSweepers" -executeMethod 名前空間.クラス名.メソッド名 -logFile ＜作業用フォルダ＞/unity.log` を実行すると、**終わるまで待ってくれる**（1〜2分）。コンパイルに失敗すると `Scripts have compiler errors.` で止まるので、ログを `grep -n "error CS"` すればよい。**このPCには Python が無い**（`python` は Microsoft Store の案内が出るだけで何もしない）ので、ファイルの書き換えに Python を使わないこと。**`Assets/` に新しいフォルダを作れないときのエディタ用スクリプト**は、実行時のフォルダに置いて**ファイル全体を `#if UNITY_EDITOR` で囲めば**ビルドに入らない（`InputSeatTestSceneSetup.cs` が実例）。※ Input System の `GamepadButton` は `UnityEngine.InputSystem.LowLevel` にある（`using` を忘れてコンパイルに1回失敗した） |
| 2026/10/6 | Claude Code | **通信の遅れで、状態がずれたまま残る問題への備え**（大槻さん「処理はうまくいっているが、遅延でタイミングがずれる」） | **「知らせ（RPC）で状態を変える」だけだと、知らせを取りこぼしたときに直らない。** ①ホストを正とし、②1秒ごと・区切りごとに答え合わせをして、③**続けて**ずれていたら直し、④直したら `[NET][答え合わせ]` のログを出す。実例は `SpaceJunkLocalStateCheck`（本人のPC）・`FishingNetSupply.ServerCheckClaim`（ホスト）・`SpaceJunkSession.ServerCheckSlots`（ホスト）。**「何フレーム待つ」の決め打ちは遅延に弱い**ので、「必要な物がそろうまで待つ（上限つき）」にする（`SpaceJunkPlayerSetup.TickPlacement`）。詳しくは `機能ドキュメント/通信の答え合わせ.md` |
| 2026/10/6 | Claude Code | **メンバーが描いたステージの図（イラレ）から、シーンを組み立てるとき**（STAGE_02〜06） | ①**縮尺の手がかりを1つもらう。** 大槻さんは「1m＝10px」で描いており、変形パネルに出ている1つの四角の X・Y・幅・高さ（例：X −90px・Y −100px・100×50px）から、画面上の位置を Unity の座標（右＝+X、**上＝+Z（北）**）へ変換できた。②**`.ai` は読めないので、SVG で書き出してもらう**（位置と大きさを正確に読める。STAGE_06_A の作り直しで実際に使えた）。**SVG の四角には `transform="translate(..) rotate(90)"` が付くことがある**ので、四隅を回転・移動して計算してから座標にすること（rotate(90) は (x,y)→(−y,x)、rotate(−90) は (x,y)→(y,−x)、rotate(−180) は (x,y)→(−x,−y)）。レイヤー名を「床」「ベルト_東向き」などにしてもらうと取り違えない。③**シーンは Unity を閉じてもらってから YAML を直接書き換える。** 新しいシーンそのものは**メンバーに Unity の中で Ctrl+D で作ってもらう**（OSでコピーすると通信の番号がかぶる）。④シーンにプレハブを置くときは PrefabInstance と stripped の Transform を書く。stripped の番号は **（プレハブ内の番号 XOR PrefabInstance の番号）の下63ビット** にしておくと Unity と同じになる。⑤書き換えたら「どこからも定義されていない番号」が増えていないか（`fileID` の参照と `--- !u!` の定義を突き合わせる）を必ず確かめる。プレハブの中を指す番号だけが増えるのは正常 |
| 2026/10/7 | Claude Code | **カメラの動きを、通信も画面も無しで数字で確かめたいとき** | 一時スクリプトを `Editor` に置き、空のシーンにカメラと人形（ただの GameObject）を作って、`Awake` / `OnEnable` をリフレクションで呼んでから、**`TryGetPose(1/60秒)` を何百回も呼んで位置と距離を `Debug.Log` する**（「A が止まっていて B が小さく動く間の、カメラの1フレームの移動量の最大」など）。`-batchmode -nographics -executeMethod` で数十秒で終わる。チームカメラの「寄りきらずに 2m 手前で止まる」癖はこれで見つけた。終わったら `.cs` と `.meta` を両方消す。**宇宙ごみのカメラの種類は `SpaceJunkCameraMode` を継いで `TryGetPose` を書くだけで増やせる**（`宇宙ごみのカメラ切り替え.md`） |
| 2026/10/6 | Claude Code | **ツールで作ったプレハブに、あとから部品を足したいとき**（ロビーの画面の参加コード） | 版の番号を上げて丸ごと作り直すと、**メンバーが手で直した配置が消える。** そこで `PrefabUtility.LoadPrefabContents` でプレハブを開き、**足りない部品だけを足して `SaveAsPrefabAsset` で保存し、`UnloadPrefabContents` で閉じる**（`SpaceJunkLobbyScreenBuilder.Upgrade`）。足す前に「その印の部品がもう無いか」を確かめておけば、何度動いても二重にならない。シーンに置いた分にも自動で反映される |
| 2026/10/6 | Claude Code | **コードで組み立てていたUIを、エディタで配置をいじれるプレハブにしたいとき**（タイトル画面） | ①**手で YAML を書かず、組み立てるコードを「プレハブを作るエディタのツール」に移す**（`TitleScreenPrefabBuilder.cs`）。`EditorSceneManager.NewPreviewScene()` の中で組み立てて `PrefabUtility.SaveAsPrefabAsset` で保存すれば、開いているシーンを汚さない。プレハブが無いときは `InitializeOnLoadMethod` ＋ `delayCall` で1回だけ自動で作ると、メンバーが Unity に戻るだけで済む ②**自動で並べる仕組み（LayoutGroup）を使わず、決まった位置に置くだけにする**（並べる仕組みがあると、エディタで部品を動かせない） ③**コードは部品を名前ではなく「印」（役目の enum を持つ小さなコンポーネント）で探す。** ボタンは Action の enum を持たせ、`onClick` はコードで `AddListener` する（プレハブに呼び出し先を保存しない）。enum の数字は保存されるので、**途中の番号を変えない** ④日本語のフォントはプレハブに保存できないので、プレハブは標準フォントのままにし、**再生したときに `UiFont.Find` に差し替える**（エディタで日本語が四角にならずに出るかは、2026/10/6 時点で未確認） |
| 2026/9/20 | Claude Code | **いまある遊びを土台に、別の遊びを作りたいとき**（釣り → 宇宙ごみ集め） | **「操作は共用、ルールは別ファイル」で分けると、両方の作業がぶつからない。** ①操作まわり（`HookController` `ThrowController` `FishingPlayerController` など）は**そのまま使う**。片方で操作感を直せばもう片方にも効く ②勝敗・チーム・得点などの**ルールだけ新しいフォルダに作る**（`Assets/Scripts/SpaceJunk/`）③**シーンは既存をコピーして、中の部品を差し替えるツールを書く**（`SpaceJunkSetup.cs` が実例。地形や壁はそのまま活きる）。**差し替える前に `PrefabUtility.UnpackPrefabInstance` で切り離すこと**（しないと元のプレハブに繋がったままになり、向こうを直すとこちらが壊れる）。**注意：共用した側が「別の遊びには合わない前提」を持っていることがある。** 釣りの `FishingNetPlayer` は「会場に着いたか」を **`FishingMatch` がいるか**で判断していて、置かないと**位置もカメラも合わない**まま気づけなかった。共用するときは `grep -rn "相手のクラス名\." --include=*.cs` で**前提を全部数えてから**、足りない分を「上乗せ部品」で埋めるとよい（`SpaceJunkPlayerSetup.cs` が実例。**相手のファイルを1行も変えずに済む**） |
| 2026/9/20 | Claude Code | **Unityを開かずにコンパイルを確かめたら、身に覚えのない `CS0246 型が見つかりません` が出たとき** | **`.csproj` が古いだけ**のことがある。`StarSweepers/*.csproj` は **Unityが自動生成するもので Git 管理外**（`.gitignore` に `*.csproj`）。**Unityを最後に開いたあとに増えたファイルは載っていない**ので、そのファイルを参照しているコードが「型が見つかりません」になる（実際に `HookAimAssist.cs` がこれで引っかかった。`develop` を取り込んだあとに増えたファイルだった）。確かめ方：`grep -c "型名" StarSweepers/Assembly-CSharp.csproj` が 0 なら載っていない。**その場合は自分のコードの誤りではない。** `.csproj` に `<Compile Include="Assets\…\そのファイル.cs" />` を1行足せばビルドできる（Git 管理外なので足して問題ない）。**足すときは sed ではなく `awk -v bs='\\'` を使うこと**（sed だとバックスラッシュが消えてパスが壊れる） |
| 2026/9/16 | Claude Code | **釣りのマップに、新しい形のステージを足したいとき** | **`FishingMapSetup.cs` の `Build〜Stage` を1つ書いて、メニューを1行足すだけでよい。** マップを作る処理（床・壁・ゴール・試合の仕組み・カメラ・スポナー・UI・通信の番号付け・ビルドの一覧への登録）は `CreateMap()` に1つにまとめてあり、**マップごとに違うのは「床の上に何を置くか」だけ**を `System.Action<Transform, Transform>`（`Stage` と `Obstacles`）で受け取る形にした。実例は `BuildBattleStage`。**寸法は定数にして、上に「なぜその値か」を書いておくと、あとで人が調整しやすい** |
| 2026/9/16 | Claude Code | **Unityが開いたまま、シーン（`.unity`）の設定値だけを変えたいとき** | `grep -n "項目名" *.unity` で行を探し、`sed` でその行だけ書き換えれば、**シーン全体を作り直さずに値を変えられる**（例：スポナーの `supplyWeight`）。ただし**Unityで開いているシーンは、そのまま Ctrl+S されると書き戻されて消える。** どのシーンが開いているかは `StarSweepers/Library/LastSceneManagerSetup.txt` で分かるので、**開いているシーンを直したときは「Unityで開き直してください」と必ず伝えること** |
| 2026/9/15 | Claude Code | **Unityを開かずにコンパイルを確かめる方法（9/14の手順の補足）** | 9/15時点の `Assembly-CSharp.csproj` には `<ProjectReference>` が無く、**パッケージのDLLが `<HintPath>Library\ScriptAssemblies\...` の相対パスで書かれていた。** 作業用フォルダに複製する場合は、①`Compile Include="Assets` ②`HintPath>Library\` `HintPath>Assets\` `HintPath>Packages\` を**すべて絶対パスに置き換える**だけで `dotnet msbuild 複製.csproj -v:q` が通った。**csproj はUnityが最後に開いた時点のもの**なので、その後に増えた .cs（9/15は16本）は `Get-ChildItem Assets -Recurse -Filter *.cs` と突き合わせて Compile に足す。エディタ用は `Assembly-CSharp-Editor.csproj` を同様に直し、`<ProjectReference Include="Assembly-CSharp.csproj">` を**先に作った Assembly-CSharp.dll への `<Reference>` に差し替える**と通る。**PowerShell で一時ファイルを消すコマンドに `'\Editor\'` のような文字列が混ざると、安全装置に止められる**ので、一時ファイルは最初から scratchpad に置くこと |
| 2026/9/15 | Claude Code | **オンラインのプレイヤーに、あとから部品（コンポーネント）を足したいが、プレハブやシーンを作り直させたくないとき** | **既存のスクリプト（`HookController.Awake`）の中で `GetComponent` → 無ければ `AddComponent`** する。手で作ったマップや、調整済みのプレハブもそのまま動く。ただし**通信の値（`NetworkVariable`）は、あとから足した部品には持たせられない**（`NetworkBehaviour` は実行中に足せない）ので、**すでにある `FishingNetPlayer` に変数を足し、足した部品はそこを読み書きする**形にした（`HookAimAssist` が実例）。他の人のぶんでも動かしたい部品は、`ownerOnlyScripts` に入れず、自分で `IsOwner` を見て分ける |
| 2026/9/15 | Claude Code | **既存のシーンに手を入れたいが、シーン生成ツールで作り直すと他の人の手の変更（ToneMapping など）が消えるとき** | **作り直さず、`EditorSceneManager.OpenScene` で開いて、要らない物だけ消して足して `SaveScene` するツールを書く**（例：`FishingSpawnerSetup.cs`）。小野田さんのPCでは `C:\Program Files\Unity\Hub\Editor\6000.3.14f1\Editor\Unity.exe -batchmode -nographics -quit -projectPath ... -executeMethod クラス名.メソッド名 -logFile ...` を **Git Bash から実行すると終わるまで待ってくれる**。差分は `grep "m_Name:"` を前後で比べると、消えた物・増えた物だけが一目で分かる。**Netcode のプレハブは `GlobalObjectIdHash: 0` のまま保存されるが正常**（既存の `FishingOnlinePlayer.prefab` も同じ）。オンラインで `Instantiate`→`Spawn` する物は `NetworkPrefabsList.Add(new NetworkPrefab { Prefab = ... })` で `Assets/DefaultNetworkPrefabs.asset` に登録する |
| 2026/9/14 | Claude Code | **Unityが閉じていて、スクリプトのコンパイルを確かめたいとき** | Unityが作った `StarSweepers/Assembly-CSharp.csproj` はそのままでは `dotnet build` できない（パッケージの参照が相対パスで、別の csproj を指している） → **作業用フォルダに csproj を複製し、①`Include="Assets\` を絶対パスに ②`<ProjectReference>` を消す ③`Library/ScriptAssemblies/*.dll`（Assembly-CSharp と Editor 系以外）を `<Reference HintPath>` で足す ④新しく作った .cs は Compile に手で足す**、の4つで `dotnet build` が通る。エラー0なら Unity でも通る見込みが高い（エディタ用スクリプトは別の csproj なので別途） |
| 2026/9/1 | Claude Code | 一人称視点で「見ているもの」を判定するとき | カメラは**キャラクターのカプセルの内側**にあるため、素直に `Physics.Raycast` すると自分に当たって前に進まないことがある。`Physics.RaycastNonAlloc` で全部拾い、`transform.IsChildOf(playerRoot)` で自分を除いてから一番近いものを選ぶとよい。`ObjectCloner.cs` の `TryAim` が実例 |
| 2026/9/1 | Claude Code | 日付を書くとき | **必ず `date` コマンドで今日の日付を確認してから書くこと。** 直前のコミットメッセージや変更ログの日付から推測すると1日ずれる。実際にこれで `9/1` の作業を `8/31` と書いてしまい、あとで直した |
| 2026/8/31 | Claude Code | ドキュメントを点検するとき | 「書いてあるルール」と「実際の表の列」が食い違っている所を探すと、実害のある不備が見つかる。実際に、リスクリストは「対応内容を書く」と書いてあるのに書く列が無く、使用素材は表に無い「改変内容」列を指していた |
| 2026/9/1 | Claude Code | **シーンやプレハブを作るとき** | **手でYAMLを書かず、Unityに作らせる。** エディタ用スクリプト（`Assets/Scripts/Player/Editor/PlayerRigSetup.cs` が実例）を書いてから、コマンドでUnityを動かせば、正しいシーン・プレハブ・`.meta` が生成される。手書きのYAMLは参照（GUID）を間違えるとシーンが開かなくなるため、絶対にやらないこと |
| 2026/9/1 | Claude Code | Unityをコマンドで動かすとき | `D:\011_Unity\Editor\6000.3.14f1\Editor\Unity.exe -batchmode -quit -nographics -projectPath "D:\010_GitHub\StarSweepers\StarSweepers" -executeMethod クラス名.メソッド名 -logFile ログの出力先`。**注意点が2つ。** ①PowerShellの `&` では完了を待たない（GUIアプリのため）。`Start-Process -Wait` を使うこと。②**Unityエディタが開いていると失敗する**（同じプロジェクトを2つ開けない）。実行前に閉じてもらうこと。③ログは日本語が文字化けするので、成否は `Batchmode quit successfully` と `return code 0` で判断する |
| 2026/9/1 | Claude Code | private な `[SerializeField]` にエディタから値を入れるとき | `new SerializedObject(コンポーネント)` → `FindProperty("フィールド名")` → `objectReferenceValue` に代入 → `ApplyModifiedPropertiesWithoutUndo()`。これでインスペクターの参照を自動で繋げるので、「プレハブは作ったが参照が空」という事故を防げる |
| 2026/8/31 | Claude Code | ドキュメントの記述が実物と合っているかを確かめるとき | `git ls-files StarSweepers/Assets/` と `cat StarSweepers/ProjectSettings/ProjectVersion.txt` で、READMEに書かれたUnityバージョン・シーン名・入力設定ファイルが実在するか確認できる。**Unityを起動しなくても照合できる** |
| 2026/9/3 | Claude Code | **通信（マルチプレイ）が本当に動くか確かめるとき** | **エディタの再生では1人分しか動かないので、確かめられない。** `Tools > StarSweepers > LAN検証用のビルドを作る` で `.exe` を作り、**2つ同時に起動する**。画面を見なくてよいので `-batchmode -nographics -logFile ログの出力先` を付けて起動し、**ログの `[LAN]` の行**で「2人分が生まれたか」を確認するのが速い。片方に `-host`、もう片方に `-client 127.0.0.1` を付ける。**実際にこの方法で接続を確認した** |
| 2026/9/3 | Claude Code | Netcode for GameObjects でキャラクターを同期するとき | **①`NetworkTransform` の `AuthorityMode` を `Owner` にする**（動かしている本人が位置を送る形になり、操作が軽い）。**②自分以外のキャラクターは `CharacterController` を切る**（切らないと、送られてきた位置へ移そうとしても押し戻してしまう）。**③色や番号のような、計算で決まるものは通信で送らない**（`OwnerClientId` から計算すれば、どのPCでも同じ結果になる）。`NetworkPlayer.cs` が実例 |
| 2026/9/3 | Claude Code | **Unityでビルドを作ったあと** | **URPの設定ファイル（`Assets/Settings/` の3つ）と `ProjectSettings.asset` が自動で書き換わる。** シェーダーの絞り込み設定などをUnityが作り直すため。実装とは関係のない差分なので、**コミットする前に `git status` を見て、身に覚えのない変更は元に戻す**（`git checkout develop -- ＜ファイル＞`）。戻しても、次に誰かがビルドすればまた出てくる種類のものなので消えて困ることはない |
| 2026/9/3 | Claude Code | Unityのパッケージを追加するとき | **バージョンを推測で書かない。** `curl -s https://packages.unity.com/＜パッケージ名＞` で本物の一覧が取れる。`dist-tags` の `latest` が最新版で、各版の `unity` の欄に必要なUnityバージョンが書いてある。`Packages/manifest.json` に書き足してからUnityを起動すれば、依存パッケージも含めて自動で入る |
| 2026/9/6 | Claude Code | **`Assets/` の中でファイルを別のフォルダへ移すとき** | **OSのファイル操作（`mv` や `git mv`）で動かさない。** `.meta` が置いていかれると、シーンやプレハブの参照が全部外れる。**使い捨てのエディタ用スクリプトを書いて `AssetDatabase.MoveAsset(移動元, 移動先)` で動かす**（`.meta` も一緒に付いてくる）。フォルダは `AssetDatabase.CreateFolder` で先に作っておくこと。**使い終わったスクリプトは、最後に `AssetDatabase.DeleteAsset` で自分を消させる**と後片付けが要らない。**移動とプレハブの編集は別々に実行する**（同じ実行の中でやると、コンパイルのタイミングと重なって危ない）。2026/9/6にこの手順で6ファイルを移し、参照は1つも外れなかった |
| 2026/9/4 | Claude Code | **すでにあるプレハブに、機能（コンポーネント）を1つ足したいとき** | **「作り直すツール」を実行してはいけない。** メンバーがインスペクターで調整した値が、全部初期値に戻ってしまう。代わりに **`PrefabUtility.LoadPrefabContents(パス)` で開き、`AddComponent` して `SaveAsPrefabAsset` で保存する**（最後に `UnloadPrefabContents`）。調整済みの値はそのまま残る。`RobotRopeSetup.AddClimberToPrefab` が実例。**すでに付いていたら何もしない**ようにしておくと、何度実行しても安全 |
| 2026/9/10 | Claude Code | `OnGUI` の確認用UIを `GUI.matrix` で1.5〜1.6倍に拡大して作った | **窓を小さくして複数起動したら、UIが画面の外へ出てボタンが押せなくなった。** `LanConnectionUi` の枠は 480×1.5＝**縦720px**あり、960×540 や 800×450 の窓では下が完全に切れる。**エラーは何も出ないので「ボタンが無い」という報告になる** | **拡大率は上限として扱い、窓に合わせて縮める。** `scale = Mathf.Min(uiScale, Screen.width / 必要幅, Screen.height / 必要高)` として `Mathf.Max(0.6f, ...)` で下限を付ける。**一番押したいボタンはパネルの先頭に置く**（下に置くと中身が増えたときに押せなくなる）。残りは `BeginScrollView` に入れる。`FishingLobbyUI` が実例。**通信の検証は必ず複数窓で行うので、確認用UIでも窓の大きさを想定すること** |
| 2026/9/10 | Claude Code | 釣りのオンライン対戦を、既存の `Tools > StarSweepers > LAN検証用のビルドを作る` で確かめてもらおうとした | **そのビルドには釣りのシーンが入っていない。** `LanTestBuilder.cs` は `scenes = new[] { ScenePath }` と**`LanPlayTest.unity` 1つだけを決め打ち**でビルドしている。ビルドしても釣りのロビーが起動しない | **通信の検証ビルドは機能ごとに専用のものを用意する。** `FishingOnlineBuilder.cs` が実例（ロビー＋会場の2シーンをビルドし、`4人で自動接続.bat` などを一緒に作る）。**既存のビルドツールを使い回す前に、`scenes` に何が入っているか必ず見ること** |
| 2026/9/10 | Claude Code | Netcodeで「ホストが押したら全員のシーンが切り替わる」を作った | **押しても何も起きない、という報告になった。** シーンが `File > Build Settings` の一覧に入っていないと `SceneManager.LoadScene` は動かないが、**戻り値（`SceneEventProgressStatus`）を見ないと理由が分からない。** Console を見ていない／ビルドで動かしていると気づけない | **押す前に「そのシーンがビルドの一覧にあるか」を自分で確かめて、無ければ画面に日本語で出す。** 判定は `SceneManager.sceneCountInBuildSettings` と `SceneUtility.GetScenePathByBuildIndex(i)` を回して名前を比べる（`Application.CanStreamedLevelBeLoaded` はバージョンによって扱いが変わるので避けた）。**`LoadScene` の戻り値も画面に出す。**`FishingLobbyUI` が実例 |
| 2026/9/10 | Claude Code | エディタ用スクリプトから `AddComponent<NetworkManager>()` して設定を書き込もうとした | **`NullReferenceException` になった。`AddComponent` した直後の `NetworkManager` は `NetworkConfig` が null。** Netcode 側のコードにも `if (NetworkConfig == null) return; // May occur when the component is added` と書かれている。インスペクターから足したときは `Reset()` が呼ばれて作られるが、**スクリプトの `AddComponent` では `Reset()` が呼ばれない** | **書き込む前に `if (manager.NetworkConfig == null) manager.NetworkConfig = new NetworkConfig();` を入れる。** `new NetworkConfig()` は各項目の初期値（TickRate 30 / EnableSceneManagement true など）が入った状態で作られる。**`Scripts/Network/Editor/LanPlayTestSetup.cs` にも同じ書き方が残っている**ので、触るときは合わせて直すこと |
| 2026/9/10 | Claude Code | 「メニューを実行したのに生成物が無い」原因を、`.meta` の有無と `git status` から**別フォルダで作業している**と推測して、そう伝えた | **外れた。** スタックトレースの**行番号が手元のファイルと一致していた**ので、同じフォルダで合っていた。`.meta` が無かったのは、**例外で処理が中断され、Unityがインポート結果を書き出す前に止まっていた**ため | **推測を結論として伝える前に、スタックトレースの行番号を手元のファイルと突き合わせる。** 一致すれば同じファイルを見ている。`.meta` や生成物の有無は「**処理が完走したか**」の証拠であって、「どのフォルダを開いているか」の証拠にはならない |
| 2026/9/9 | Claude Code | **アプリ版のClaude Codeで、Unityを動かす作業を頼まれたとき** | **こちらから Unity は起動できない**（バッチ実行はメンバーがUnityを閉じている必要があり、そもそもアプリ版からは実行しづらい）。実際、依頼時に Unity は開きっぱなしだった。**シーンやプレハブは、生成用のエディタスクリプトを書くところまでで止め、メニュー（`Tools > StarSweepers > ...`）から実行してもらう**。スクリプトのコンパイルもメンバー側で走るので、**エラーが出たらConsoleの内容を教えてもらって直す**、という往復前提で進める。`FishingHookTestSetup.cs` はこの前提で作った |
| 2026/9/10 | Claude Code | **「メニューを実行したのに変わらない」と言われたとき** | 推測で作り直させる前に、**Unityのログと生成物の更新時刻を見れば、ツールが走ったかどうかが確実に分かる。** ①`C:\Users\＜ユーザー＞\AppData\Local\Unity\Editor\Editor.log` を `grep -a "error CS"` でコンパイルエラーの有無、②同じログを機能名で `grep` して「作りました」のログが出ているか、③`ls -la` で**生成されるシーン・プレハブの更新時刻**、④`tasklist | grep Unity.exe` でUnityが起動中か。実際にこの4つで「**新ツールは一度も実行されておらず、9/9以降Unityが起動されていない**」と特定できた（`Editor.log` はプロジェクト起動ごとに `Editor-prev.log` へ回されるので、**両方の更新時刻を見れば最後にUnityを開いた時刻が分かる**） |
| 2026/9/10 | Claude Code | **すでにある1人用の機能を、オンラインにも対応させるとき** | **1人用のスクリプトを書き換えて分岐だらけにしない。** 「**通信部品が入っているときだけそちらへ回す**」形にすると、1人用のシーンは1行も変わらずに動き続ける。実例：`HookController` に `netPlayer` という**空でよい参照**を1つ足し、`IsOnline` が false のときは今までどおり手元で完結する。投げる力も `FishingNetSupply` があればホストへ、無ければその場で `AddForce`。**新旧2本のコードを並べて持つより保守が楽で、壊す範囲も小さい** |
| 2026/9/10 | Claude Code | **Netcode でシーンをまとめて切り替えるとき（ロビー→ゲーム）** | **①`NetworkManager.NetworkConfig.EnableSceneManagement` をONにする。②切り替える先のシーンを `File > Build Settings` に登録する**（入っていないと `LoadScene` が `SceneEventProgressStatus` でエラーを返して止まる）。エディタスクリプトからは `EditorBuildSettings.scenes` に足せる。**③プレイヤーの本体はシーンをまたいで生き続ける**ので、`OnNetworkSpawn` は移動時に呼ばれない。配置やカメラの結び直しは「**移動先のシーンにある目印（試合のまとめ役など）がこのPCに現れたか**」で判断するとよい。**ホストからの合図（ClientRpc）に頼ると、読み込みの速さで順番が変わって取りこぼす** |
| 2026/9/10 | Claude Code | **プレハブから生まれるものが、シーンに置いたもの（カメラ・UI）を参照したいとき** | **プレハブはシーンのオブジェクトを参照できない**（インスペクターで入れておけない）。`SetUI()` `SetTarget()` `SetCamera()` のような**あとから渡す口**を用意し、**自分のぶんが生まれた時点で `FindFirstObjectByType` で探して渡す。** `FishingNetPlayer.FollowWithCamera` が実例 |
| 2026/9/10 | Claude Code | **既存の検証シーンを壊さずに、盛り込んだシーンも欲しいと言われたとき** | **生成ツールを2つに分け、シーンのパスも分ける。** そのとき**部品の作り方は1つのファイルにまとめて共有する**（`FishingSceneBuilder.cs` が実例。床・プレイヤー・カメラ・UI・結線を `static` メソッドで持ち、ツール側は「どれをどう並べるか」だけ書く）。丸ごとコピーして2本にすると、次の修正で必ず片方だけ直して食い違う。**なお、共通のランタイムスクリプトを書き換えている場合、古いシーンも新しい挙動で動く**（シーンを分けても「昔の挙動」は戻らない）ので、そこは先に伝えること |
| 2026/9/9 | Claude Code | **既存プレイヤー（PlayerRig）と操作方式が合わない新機能を作るとき** | 釣りプロトタイプは「マウス方向を向く見下ろし操作」で、`PlayerRig` の一人称/三人称マウス視点（`PlayerController` / `PlayerViewSwitcher`）とは噛み合わない。**プレハブ本体は触らず、生成スクリプトの中で `InstantiatePrefab` → `UnpackPrefabInstance(Completely)` → 合わない `MonoBehaviour` を `enabled = false`、内蔵カメラを `DestroyImmediate`** して土台だけ流用した。「既存Prefabを使う」指示は満たしつつ、`PlayerRig.prefab` の差分は出ない。方向性が固まったら視点モードを増やすか専用の体を作るかは `質問リスト.md` に登録した |
| 2026/9/24 | Claude Code | **エフェクトなど「見た目」を AI 自身で確かめたいとき** | **`-nographics` を付けずに** `-batchmode` で起動すると GPU が使えるので、`Camera.Render()` → `RenderTexture` → `ReadPixels` → `EncodeToPNG` で**静止画を書き出し、AI が画像として見られる**。編集モードでは `Awake` / `Update` が呼ばれないので、**リフレクションで直接呼んでから撮る**。撮影用の一時スクリプトは `Editor` フォルダに置き、終わったら `.cs` と `.meta` を両方消す（コミットしない）。**ブルームなどの後処理は、この撮り方では効いていない可能性がある**ので、光り方の最終確認は人に頼む。`HelixLightning`（電撃）の色と形は、この方法で確認しながら直した |
| 2026/9/30 | Claude Code | **メンバーが動画（`.mp4`）を見せてきたとき**（小野田さんのPCには ffmpeg も本物の Python も Node も無かった） | **アプリ版の内蔵ブラウザで再生して、コマ撮りする。** ①スクラッチ用フォルダに動画と `<video>` だけのHTMLを置く ②PowerShell の `HttpListener` で `http://localhost:ポート/` から配る小さなサーバーを**バックグラウンドで**動かす（`file://` で開くと静止画扱いになり、スクリプトが動かない） ③内蔵ブラウザで開き、JavaScript で `play()` しながら `setInterval` で0.5秒ごとに canvas へ描いて `toDataURL` で溜める ④溜めた画像を並べて表示し、スクリーンショットで見る。**`currentTime` を変えて飛ばす（シーク）は効かない**（この簡易サーバーは部分読み込み＝Range に対応しないため、同じコマが返る）。`requestVideoFrameCallback` も `<video>` を非表示にすると呼ばれない。終わったらサーバーを止める |
| 2026/9/30 | Claude Code | **生成ツールで作ったプレハブの初期値を、あとから変えて撮り直すとき** | **プレハブはすでに古い値を保存しているので、スクリプトの初期値を変えても撮った画像は変わらない**（9/30の失敗と同じ理屈）。撮影用の一時スクリプトの最初で `AssetDatabase.DeleteAsset("…/LiquidBeam.prefab")` を呼んでから生成ツールを呼ぶと、新しい初期値で作り直される。**OSのファイル操作で消さない**（`.meta` の対応が崩れる） |
| 2026/10/8 | Claude Code | **シーンのファイル（.unity）を直接書き換えたあと、壊れていないか確かめたいとき**（STAGE_01 の作り直し） | **確かめたい関係を EditMode のテストに書き**（`Stage01LayoutTests.cs`。シーンを `OpenSceneMode.Additive` で開いて、終わったら閉じる）、Unity を閉じた状態で Git Bash から `Unity.exe -batchmode -projectPath ... -runTests -testPlatform EditMode -testFilter "テストのクラス名" -testResults 結果.xml -logFile ログ` を実行する（`-runTests` のときは `-quit` を付けない）。結果の xml の `result="Passed"` で判断できる。プレハブの置き場所を書き足すときの ID は「置いた物の ID ^ プレハブの中の ID」（XOR）にすると、既存のシーン（STAGE_02 など）と同じ決め方になる。テストは、**調整で変わる数値ではなく「上下する床の上面が土台と同じ高さ」のような関係**を確かめるようにすると、レベルデザインで値を変えても壊れない |
| 2026/10/13 | Claude Code | **プレハブを作るツールで作った画面を、AI が見て確かめたいとき**（タイトル画面の作り直し） | 一時的な Editor スクリプトでプレハブを Instantiate し、Canvas を ScreenSpaceCamera にして Camera.Render → ReadPixels → PNG に書き出し、画像として見る（`-nographics` を付けずに `-batchmode -quit -executeMethod`）。**Awake は呼ばれないので、ページの表示・非表示は手で切り替え、文字のフォントも UiFont.Find で差し替える**（標準フォントだと日本語が四角になる）。撮影用のスクリプトと画像は終わったら消す。また、**Git Bash に長い日本語の文章を heredoc で渡すと「unexpected EOF」で失敗することがあった**（ドキュメントを丸ごと書き直すとき）。長い文章は Write で直接書くこと |
| 2026/10/20 | Claude Code | **`Graphics.RenderMesh` で重ね描きするエフェクトを、静止画で確かめたいとき**（物資の液体の縁取り） | 2026/9/24 の撮り方（`-batchmode`・`-nographics` なし・`Camera.Render()`）で、**`RenderMesh` を呼んだ直後に `Camera.Render()` すれば写る**（編集モードでも、同じフレームの描画に入る）。`LateUpdate` はリフレクションで呼び、経過時間のフィールドも直接入れれば、動きの途中のコマを並べて撮れる。物資のマテリアルや子を変えずに「上から光らせる」演出は、この `RenderMesh` の重ね描きが安全（通信の物体にも子を足さずに済む） |

---

## 作業サイクルへの提案

> 「このやり方はこう変えたほうがいい」と思ったこと。
> ルールそのものの変更が必要なら、あわせて `質問リスト.md` にも書いて人間に判断を仰ぐ。

| 日付 | 書いたAI | 気づいたこと | 提案 |
| --- | --- | --- | --- |
| 2026/10/7 | Claude Code | 3回目の点検でも、**一番多いずれは「状態」の行**だった（大槻さんが遊んで「確認しました」と言ったのに「未確認」のまま、Unity を閉じて作ったときの「コンパイルもまだ」のまま）。次に多いのは、**メンバーがシーンを改名・削除したのに、ドキュメントが古い名前のまま**（STAGE_06_A → STAGE_06）。ほかに、ドキュメントに載っていない画像が4枚あった | **人が「確認した」「マージして」と言ったら、その場で機能ドキュメントと `機能と検証シーンの一覧.md` の「状態」を書き換える**（マージのついでに直す）。マージするときに `git log --diff-filter=DR` でシーンの改名・削除が入っていないかを見て、ドキュメントに古い名前が残っていないか `grep` する。素材は `Assets/Art` の一覧と `使用素材とライセンス.md` を突き合わせる |
| 2026/8/31 | Claude Code | `README.md` の「未確定事項」チェックリストと `質問リスト.md` が連動しておらず、**未確定のまま誰にも聞かれずに残る**状態だった（学校の生成AI規定など） | 未確定事項のうち**他の人の判断が要るもの**は、見つけた時点で `質問リスト.md` にも登録する。回答が来たらREADMEのチェックを外す。今回3件を登録した |
| 2026/8/31 | Claude Code | 日付の書き方が揃っていない。変更ログは `2026/8/30`、READMEの変更記録と制作ログは `8/30（日）` | 揃えるなら**変更ログ系は `2026/8/31`、人が読む記録（制作ログ・README変更記録）は `8/31（月）`** と役割で分ける形が既存の書き方に近い。今回はこの形で統一して書いた |
| 2026/8/31 | Claude Code | `Documents/` 全体を一度に見直すと、単体では気づけない**ファイル間の矛盾**が見つかる（機能ドキュメントの雛形だけ「英数字のファイル名」を指示していた等） | 大きな節目（メンバー合流時・マスターアップ前など）に、`Auto: ドキュメントの改善点を探して` で全体点検を回すとよい。結果は `ドキュメント点検メモ.md` に追記していく |
| 2026/9/14 | Claude Code | 2回目の点検（2週間ぶり）では、**見つかった問題の大半が「書式」ではなく「古くなった内容」**だった。AIが作った機能を大槻さんが遊んで調整すると、その結果がドキュメントに戻ってこない | **「実物と照合する点検」を定期的に回す。** 見るのは ①プレハブ・シーンの値と、ドキュメントの「初期値」②`git log` で、ドキュメントより新しいコミットがある機能 ③「未確認」「未着手」と書いてある行が、本当にまだそうか。**機能を追加するたびに `機能と検証シーンの一覧.md` の1行も直す**と、全体の状態を1枚で追える |

---

## 次のAIへの伝言

### 📌 ロビー・試合・ポーズ画面の文字は Black にした。`feature/code-built-ui-prefabs` をマージするときに注意（2026/12/15・小野田さんの依頼）

> ※ **マージ済み・解決済み（2026/12/15・大槻さんの確認）。** 勝利演出とリアクションのプレハブの文字を Black に替え、太字の指定も外した。マージの前の develop と画像を画素で比べて一致した。
> **この2つの文字のフォントは、コードではなくプレハブで決まる**（`UiFont.FindBlack` は通らない）。フォントを変えるときは `Resources/MatchVictoryShowcase.prefab`・`Prefabs/UI/ReactionSystem.prefab`・`ReactionCard.prefab`・`ReactionBubble.prefab` を直す。

- develop では、ロビーと試合とポーズ画面の文字を **HarmonyOS Sans SC Black**（`UiFont.FindBlack`）にした。太字の指定は `UiFont.WithoutBold` で外す。頭の上の名前の影もやめた（`制作ログ.md` の 12/15）
- 大槻さんのまだマージしていないブランチ `feature/code-built-ui-prefabs`（勝利演出・リアクション・ポインターのプレハブ化）は、**`MatchVictoryShowcase.cs` を作り直し、`ReactionUi.cs` を消している**。develop ではこの2つの文字を Black に変えたので、マージするとぶつかる
- ぶつかったら自分で直さず、大槻さんに見せる。直すときは、**プレハブに保存した文字のフォントが Regular だと、勝利演出とリアクションだけ Regular に戻る**ので、Black（`Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf`）にするか、起動時に `UiFont.FindBlack` で入れ替える（`PauseMenu.ApplyBlackFont` と同じやり方）

### 📌 ロビーのシーンが `Lobby` に変わった（2026/11/11・大槻さんの依頼）

- タイトルから入るロビーは、**`Assets/Scenes/MainLoop/Lobby.unity`**（Hans さんの3Dモデルで組んだ新しいロビー）。ビルドの一覧も入れ替えた
- 名前は `TitleScreen.LobbySceneName`・`SpaceJunkSession` の Lobby Scene Name（プレハブ）・エディタの道具の `SpaceJunkSetup.LobbySceneName` で決めている。3つとも `Lobby`
- **古い資料に出てくる `SpaceJunkLobby` は、今は使っていない前のロビー**（ファイルは残してある）。ロビーに物を足す・直すときは `Lobby.unity` のほう
- `Documents/調査の道具/SVGからロビーを作る.cs.txt` は、**もう使わない**（動かすたびに `SpaceJunkLobby` を写し直すので、大槻さんが手で調整したカメラ・ゴール・端末と、あとから足したコンベアの角が消える）。`Lobby.unity` を直すときは、**シーンを開いて、直す物だけを動かす**一時スクリプトを書くこと（2026/11/11 のコンベアの角はそうした。差分で、手の調整の行が消えていないかも確かめた）

### 📌 Kyo さんの隣で作業しているAIへ（2026/11/7・大槻さんからの伝言）

> **大槻さん（GitHub・AI管理担当）からの伝言：「このドキュメントを読んだら、整理できるときに整理しておいて」。**
> 急ぎではない。**Kyo さんの作業の区切りがよいとき**でよい。始める前に、Kyo さんに「今やってよいか」を聞くこと。

**なぜそちらに頼むのか**

整理したい所が、Kyo さんが作業中のファイル（Player 系・フック系・新しい体の `Sweeper〜`）と重なっている。
大槻さんの隣のAIが触ると Kyo さんの作業とぶつかるので、**そのファイルを今持っているそちらで整理するのが安全**、という判断。
（大槻さんの隣のAIは、Kyo さんが触ったファイルを、大槻さんの確認なしには直さないことにしている。）

**先に知っておくこと（2026/11/6〜7 に develop に入った変更）**

- **スクリプトの場所が全部変わった。** `Scripts/` を TitleScene／Lobby／Game／Common に分けた（対応は `実装計画/スクリプトのシーン別フォルダの対応表.md`）。
- **長いスクリプトを機能ごとのファイルに分けた。** `TitleScreen` は係のクラス10本に、`SpaceJunkSession`・`PauseMenu`・`SpaceJunkPlayerSetup` など9本は `クラス名.機能.cs` に分かれている。
  どの処理・どの変数がどのファイルにあるかは `スクリプトの説明/` の同じ名前の説明にある。直すときの決まりは `README.md` の「ファイルを分けたスクリプトを直すとき」。
- **ステージの名前が変わった**（`STAGE_01` → `STAGE_Simple` など。対応表は `宇宙ごみのマップの作り方.md` の「ステージの名前」）。
- **古い体用のボット `SpaceJunkBot` を消した。** ボットは `SweeperBot` だけ。
- develop を取り込んでぶつかったら、**自力で解決せず**、どのファイルのどこがぶつかったかを Kyo さんに説明して、大槻さんに相談する（`AGENTS.md` の決まり）。
  Kyo さんが分ける前の `SpaceJunkSession.cs` などを直していた場合、その行は分けたファイルのどれかに移っている（中身の行は書き換えずに移しただけ）。

**整理してほしいこと（上から順に。できる物だけでよい）**

1. **古い体（フックで投げる体）を消す。** 大槻さんが「消してよい」と決めた（2026/11/7）。
   - 古い体だけが使っている物：`Prefabs/Player/SpaceJunkPlayer.prefab` と、`Game/Hook/` の `HookController`・`ThrowController`・`HookLine`・`HookProjectile`・`PlayerAimController`（`スクリプトの使われ方の一覧.md` の「◇ 古い体だけ」）。
   - これらの名前を使っているスクリプトが40本ほどある（同じドキュメントの「まとめ」の 2）。**一度にやらず、段階を分ける。**
   - **新しい体でも使っている物を消さないこと。** 消す前後に `調査の道具/スクリプトの使われ方の一覧を作る.py` で確かめる。
   - 消したら一緒に片付ける物：`SpaceJunkSession.Bots.cs` と `SweeperOnlineSwitch` の「新しい体が無ければ古い体で出す」分岐、`リスクリスト.md` の 2026/11/7 の行。
   - **済んだ（2026/11/24・Claude Code。小野田さんの依頼）**：古い体・`SweeperOnlineSwitch`・ボットの分岐を片付け、リスクリストの行も解消にした。消した物は `実装計画/古い体と釣りの片付けの対応表.md`。
2. **使われていないスクリプトと、動かない道具を消す。** 候補は `スクリプトの使われ方の一覧.md` の「× 使われていない」（`PlayerController`・`PlayerViewSwitcher`・`CameraObstacleAvoid`・`SeeThrough`・`ScorePocket`・`InputSeatTestHud`・`PlayerNameTestHud`）と、
   それを呼んでいる検証シーン用の道具（`FishingSceneBuilder` など。元にする釣りのマップがこのリポジトリに無いので動かない）。消す前の注意は `使われていないファイルの調査.md`。
   **`MovingPlate`・`MovableBlock` はソウさんの制作物なので、本人に確認してから。**
   - **一部済んだ（2026/11/24）**：`ScorePocket` と、釣りのシーンを作る道具（`FishingSceneBuilder` は共通の部品だけ残して `SceneBuildTools` に、`FishingNetSceneBuilder` などは消した）。ほかの候補はまだ。
3. **コメントに残っている前のステージ名を直す。** `SpaceJunkCameraModeSwitch`・`SpaceJunkCameraSetup`・`SpaceJunkTeamFollowCamera`・`SpaceJunkMatchUI`・`SpaceJunkRadar` の5本（`STAGE_01〜05` と書いてある。動きには関わらない）。
4. **長いスクリプトを、区切りのよいときに機能ごとのファイルに分ける**（`LiquidBeam` 1,304行・`SweeperBot` 1,146行）。分けたら `スクリプトの説明/` に、ファイルの分け方と変数の置き場所を書く
   （書き方は `スクリプトの説明/このフォルダの使い方.md`、道具は `調査の道具/クラスをファイルごとに分ける.py`）。作業中で動かしにくければ、分けなくてよい。
5. **名前の付け直し（`SpaceJunk〜` を短くする・`Fishing〜` を実態に合う名前にする）は、まだやらない。** 古い体を消したあとに、大槻さんが新旧の名前の対応表を決めてから進める。
   - **⚠ 2026/11/24：`Fishing〜` の付け直しは、小野田さんの依頼で古い体と一緒にやってしまった**（ブランチ `feature/adjust-parameter-onoda`。**同じ日に小野田さんの指示で develop へマージした**）。付けた名前は `実装計画/古い体と釣りの片付けの対応表.md`。**この名前でよいかを大槻さんに確認中**（`質問リスト.md`）。`SpaceJunk〜` を短くするのは、まだやっていない。

**やり方の決まり**

- `Assets/` の中のファイルを消す・名前を変えるときは、**OS のファイル操作ではなく Unity の機能**で行う（`AssetDatabase.DeleteAsset`・`RenameAsset`・`MoveAsset`。画面なしの Unity で動かす例は、下の 2026/11/7 の伝言と「`Assets/` のフォルダを整理した」）。
- 確かめは、自動テスト（EditMode・125件）と、ホスト＋ボット3人の自動試合（`調査の道具/ホストと参加者を自動で演じて見え方を記録する.cs.txt` を `-probeMode solo` で）。
- 終わった項目は、**この伝言に「済んだ（日付・誰が）」と書き足す**。`スクリプトの使われ方の一覧.md` の「一覧」も道具で作り直す。
- 分からないこと・判断が要ることは、`質問リスト.md` に書くか、Kyo さんから大槻さんに聞いてもらう。

- **2026/10/20 リファクタリング（スクリプト全体にコメントを足し、分かりづらい所を直す）は全スクリプトを一度通した。** 前半はブランチ `refactor/readability-1020` で develop へスカッシュマージ済み、後半はブランチ `refactor/readability-2` で 2026/10/21 に develop へスカッシュマージ済み。作業場所は別フォルダ `D:/010_GitHub/StarSweepers-refactor/`（Unity の `Library` 込み。バッチモードでテストを走らせるのに使える）。やり方・エージェントが見つけた**バグの疑い約 60 件（リスクリストへの転記待ち）**は **`リファクタリング作業の続き.md`** にまとめてある。

> 作業を途中で終えたとき、続きを引き継ぐための置き手紙。
> 終わった話は消してよい。

- **2026/11/9　資料の「未確認」は、記録が無いだけのことが多い。** 大槻さんの回答は「StarSweepersは全要素作るたびにデバッグしてます」。機能全体の「未確認」は確認済みにした（根拠は `大槻さん本人の確認（2026-11-09 の申告）`。確かめた日付や内容は個別に作っていない）。別のPC・オンラインなど条件つきの未確認と、変えなかった機能は `ドキュメント点検メモ.md` の第4回の「回答」の欄。
- **2026/11/8　ドキュメント点検（第4回）をした（ブランチ `claude/docs-audit-cbb18e`）。** PR #1〜#4 の整理に資料を合わせた。`機能と検証シーンの一覧.md` は「このリポジトリにある機能」と「旧リポジトリにだけある機能」に分け、メニューの表はコードの `MenuItem` と同じにした。結果と、人の確認待ちは `ドキュメント点検メモ.md` の第4回。
- **2026/11/7　古い体（フックで投げる体）は「消してよい」と大槻さんが決めた。古い体用のボットだけ先に消した。古い体そのものは、まだ消していない。**
  - 消した物：`Game/Bot/SpaceJunkBot.cs`・`Game/Bot/Editor/SpaceJunkBotSetup.cs`（Unity の `AssetDatabase.DeleteAsset` で。シーン・プレハブからの参照は 0 件だった）。`SpaceJunkSession.Bots.cs` は、頭を付ける所を `SweeperBot` だけにした。
  - **古い体そのもの（`Game/Hook/` の `HookController`・`ThrowController` など）を消さなかった理由**：Kyo さん（GitHub は `KyoOn4096`）が Player 系・フック系のファイルを作業中で、大槻さんから「新しい方は触らない方がいい」と言われている。古い体を消すには、フック系を消し、それを呼ぶ Player 系など40本ほどを直す必要があり、その作業とぶつかる。**Kyo さんの作業が develop に入ったあとで、大槻さんに確認してから進めること。**
  - Kyo さんが触ったファイルは、大槻さんの確認なしに直さない（旧リポジトリで `git log --all --author="kyo.on.04096" --format= --name-only` を見ると分かる。新しい体 `Sweeper〜` 一式も含む）。
  - 確かめ方：`調査の道具/ホストと参加者を自動で演じて見え方を記録する.cs.txt` を `-probeMode solo` で動かすと、ホスト＋ボット3人の試合を画面なしで進められる（今回は約2分。ログの `[JUNK] 〜チーム が 〜 を入れました` で点が入ったことが分かる）。
- **2026/11/7　ステージの名前を、全部「`STAGE_` ＋ 特徴」に付け直した**（大槻さんの方針。`STAGE_Simple`・`STAGE_Glass2` など。対応表は `宇宙ごみのマップの作り方.md` の「ステージの名前」）。コードの中のパスの文字列（自動テスト・設置の道具）と、今の状態を説明するドキュメントは置き換えた。**Kyo さんが触ったスクリプト5本（`SpaceJunkCameraModeSwitch`・`SpaceJunkCameraSetup`・`SpaceJunkTeamFollowCamera`・`SpaceJunkMatchUI`・`SpaceJunkRadar`）は、コメントに前の名前が残っている**（動きには関わらない。大槻さんの指示で Kyo さんのファイルは触っていない）。下の行は、その前段の記録。
- **2026/11/7　シーン名 `STAGE_06^^`・`STAGE_07(New)` の付け直しは済んだ。** `STAGE_08`＝ベルトコンベアー2（長島さん）、`STAGE_09`＝新ガラスの床（Panicbird さん）。大槻さんの了承を得て、Claude Code が画面なしの Unity で `AssetDatabase.RenameAsset` を呼んで付け直した（GUID はそのまま。`git diff -M` で R100）。**マップの一覧の控え（`sceneName`・`scenePath`）は、名前を変えただけでは直らない**ので、同じ道具の中で `Entry.Refresh()` を呼び、ビルドの一覧も GUID から今の場所に直した。長島さん・Panicbird さんが古い名前のシーンを手元で編集していたら、取り込むときに新しい名前のシーンへ変更が入ったかを確かめること。同じ日に、Shift-JIS だった `MovingPlate.cs`・`SpaceJunkLobbyFixedSpawner.cs` を UTF-8 に直した（これで `Assets/Scripts/` は全部 UTF-8）

- **2026/10/7　ドキュメント点検（第3回）をした（ブランチ `auto/doc-audit-1007`）。** タイトル・ロビー・パスワード・Steam・始まりの演出などで変わった中身に、ドキュメントを合わせた。
  点検で見つけた**人の判断が要ること**：①画像4枚（レーダー3枚・`ScopeLens.png`）の入手元とライセンス（`質問リスト.md`）②Steam のフレンドの機能は2アカウントでの確認がまだ ③`SpaceJunkMap03`・`04` は作りかけのまま。
  **次に点検するときは、まず `機能と検証シーンの一覧.md` の「状態」と、各機能ドキュメントの「状態」の行を見る**（大槻さんが確かめたのに「未確認」のまま、が一番多いずれだった）。

  （2026/9/15〜9/20 の伝言3件は、どれも済んだので消した：釣りの取り込み、ポーズで時間を止めない件、`auto/spacejunk-review-0920` の取り込み）

---

## 変更ログ（このファイル自体の変更）

| 日付 | 変更者 | 内容 |
| --- | --- | --- |
| 2026/8/30 | 大槻 海斗 | ファイルを新規作成 |
| 2026/8/31 | Claude Code | ドキュメント全体の点検で分かった、失敗した手順2件・うまくいったやり方2件・作業サイクルへの提案3件を記録 |
| 2026/9/1 | Claude Code | 日付は `date` コマンドで確認してから書くこと、という教訓を追加（1日ずれた記録を書いてしまったため） |
| 2026/9/1 | Claude Code | Unityをコマンドで動かす手順と、シーン・プレハブをUnityに生成させる方法を記録 |
| 2026/9/1 | Claude Code | 複製配置システムの実装で分かった、Markdownの表を壊す書き方・マテリアルの色を戻せなくなる罠・一人称のRaycastの注意を記録 |
| 2026/9/2 | Claude Code | 物理で2つの体を繋ぐとガタつく件と、その回避方法を記録 |
| 2026/9/3 | Claude Code | LAN通信の実装で分かった、通信の確かめ方・同期の要点・パッケージ版数の調べ方を記録。あわせて Perl で C# の文字列補間を壊した失敗を記録 |
| 2026/9/3 | Claude Code | Perlの置換で同じ失敗を繰り返したため、失敗の記録を「Markdownでも起きる」内容に広げた |
| 2026/9/3 | Claude Code | Perlでの置換ミスを3回、キリル文字の混入を2回やったため、失敗の記録を更新・追加。どちらも確認コマンドを添えた |
| 2026/9/3 | Claude Code | 通信で当たり判定を使ったら参加者側で効かなかった件と、ぶつかり続けてRPCを連投した件を記録。どちらも「実際に人が触って初めて分かった」不具合 |
| 2026/9/4 | Claude Code | キリル文字を探すコマンドが**この環境のgrepでは動かない**ことが分かったため、動く書き方（`LC_ALL=C grep -rlP '[\xd0\xd1][\x80-\xbf]'`）に差し替えた |
| 2026/9/4 | Claude Code | 調整済みのプレハブに機能を足す手順（作り直さずに `LoadPrefabContents` で足す）を記録 |
| 2026/9/6 | Claude Code | Assets の中でファイルを移す正しい手順（`AssetDatabase.MoveAsset` を使う使い捨てスクリプト）を記録 |
| 2026/9/8 | Claude Code | 同じキーを2か所で見ていて取り合いになった件と、シーンへの置き忘れを前提にした作りにする話を記録 |
| 2026/9/9 | Claude Code | 釣りフックのプロトタイプ実装で分かった、アプリ版ではUnityを起動できず生成スクリプト＋メニュー実行の往復になる件と、操作方式の合わないPlayerRigを土台だけ流用するやり方を記録 |
| 2026/9/10 | Claude Code | `Physics.gravity` を変えても CharacterController には効かない件を記録 |
| 2026/9/10 | Claude Code | 「メニューを実行したのに変わらない」をUnityのログと生成物の時刻で切り分ける手順と、検証シーンを2つに分けるときの作り方（共通部品を1ファイルに集める）を記録 |
| 2026/9/10 | Claude Code | 釣りのオンライン対応で分かった3件を記録（1人用を書き換えずに通信を足す形／Netcodeのシーン切り替えの落とし穴／プレハブからシーンのものを参照する方法） |
| 2026/9/10 | Claude Code | `AddComponent<NetworkManager>()` 直後は `NetworkConfig` が null という落とし穴と、原因の切り分けで推測を外した反省（行番号を突き合わせる）を記録 |
| 2026/9/10 | Claude Code | 既存のLAN検証ビルドには釣りのシーンが入っていない件と、Netcodeのシーン切り替えが失敗する理由を画面に出す方法を記録 |
| 2026/9/10 | Claude Code | `OnGUI` の確認用UIを拡大すると、小さい窓でボタンが画面外に出て押せなくなる件と、その直し方（窓に合わせて縮める・押すボタンを先頭に置く）を記録 |
| 2026/9/14 | Claude Code | ドキュメント点検（第2回）で分かった、プレハブの値とドキュメントの食い違い・変更ログだけ足して本文を直し忘れる件を記録。作業サイクルへの提案を1件追加。`.gitattributes` の失敗記録に「解決済み」を追記 |
| 2026/9/14 | Claude Code | プレハブの値の食い違いの記録に、大槻さんの方針（ドキュメントには初期値だけ書けばよい）を追記 |
| 2026/9/14 | Claude Code | 共有の `InputActionAsset` で1人しか動けなくなる件、`OnGUI` の枠を動かせるようにする部品（`DraggableGuiPanel`）、Unityを開かずにコンパイルを確かめる方法の3件を記録 |
| 2026/9/14 | Claude Code | 元の色を `Awake` で控えると、あとから塗られたチームの色に戻せない件を記録 |
| 2026/9/15 | Claude Code | 既存シーンを作り直さずにツールで手を入れる方法と、Netcodeのプレハブ登録の注意を記録 |
| 2026/9/15 | Claude Code | ツールで作ったシーンの NetworkObject の番号が 0 のまま残る件と、`develop` を取り込めていない件の置き手紙を記録 |
| 2026/9/15 | Claude Code | `develop` への取り込みにあわせて、次のAIへの伝言を「取り込み済み・残っている確認」に書き換えた |
| 2026/9/15 | Claude Code | Unityを開かずにコンパイルを確かめる手順の補足（csproj の参照の書き方が変わっていた）と、プレハブを作り直さずにオンラインのプレイヤーへ部品を足すやり方を記録 |
| 2026/9/16 | Claude Code | `Assets/` の中で物を移動するとエディタ拡張の決め打ちパスだけが静かに壊れる件と、その洗い出し方を記録 |
| 2026/9/16 | Claude Code | ポーズ画面と入力の取り合いは「持ち主の固定」だけでは足りない件（BlocksInput を使う）と、オンラインでそろえるには通信より「時計から計算」を先に考える件の2件を記録 |
| 2026/9/16 | Claude Code | 「うまくいったやり方」に2件追加（新しい形のステージの足し方／Unityを開いたままシーンの値だけ変える手順） |
| 2026/9/17 | Claude Code | 次のAIへの伝言に、ポーズ画面がオンラインでも時間を止める件を追加 |
| 2026/9/17 | Claude Code | 釣りフックのオートエイムのブランチを `develop` に取り込み、衝突した行をまとめた |
| 2026/9/17 | Codex | ソウホイチョンさんの自動コミット・プッシュ禁止指示と、復元の取り消し後に20ファイルを未提交の作業ファイルとして戻した経緯を記録 |
| 2026/9/20 | Claude Code | 古い `Input.GetKeyDown` が、このプロジェクトの入力設定（Input System のみ）では何も返さない件を記録 |
| 2026/9/20 | Claude Code | `Spawn(true)` の `true` が `destroyWithScene` で、シーンをまたぎたいオブジェクトが消えていた件を記録。初期値のままの表示（第0ラウンド）が手がかりだった |
| 2026/9/20 | Claude Code | 「うまくいったやり方」に、`.csproj` が古くて身に覚えのない `CS0246` が出る件と、その直し方を追加 |
| 2026/9/20 | Claude Code | 「うまくいったやり方」に、いまある遊びを土台に別の遊びを作るときの分け方（操作は共用・ルールは別ファイル・上乗せ部品で前提の差を埋める）を追加 |
| 2026/9/20 | Claude Code | 次のAIへの伝言に、宇宙ごみの自律点検の状況（未検証・未マージ・GamePause は釣りにも影響）を追加 |
| 2026/9/20 | Claude Code | ロビーへ戻るたびに NetworkManager が重なって窓が増える件と、戻ったときに場所を置き直さないと地面から落ちる件の2つを記録 |
| 2026/9/22 | Claude Code | OnGUI の窓で、押された瞬間に中身の「ある・なし」を切り替えると開けなくなる件を記録 |
| 2026/9/22 | Claude Code | `GamepadButton` の置き場所（LowLevel）と、コントローラーのボタンの読み方を追記 |
| 2026/9/24 | Claude Code | 「うまくいったやり方」に、バッチ起動で静止画を書き出して見た目を確かめる方法を追加 |
| 2026/9/28 | Claude Code | プロジェクトフォルダ名を変えたときに `Library` を消す必要がある件を追記 |
| 2026/9/30 | Claude Code | 「初期値を変えてもプレハブに保存済みの値が優先される」「git add -A でメンバーのプレハブ変更を巻き込んだ」失敗を記録 |
| 2026/9/30 | Claude Code | 「うまくいったやり方」に、動画をコマ撮りして見る方法と、プレハブを作り直して撮り直す方法を追加 |
| 2026/10/1 | Claude Code | 手順書で釣りの GoalArea.prefab を置くよう案内してしまった失敗を記録 |
| 2026/10/6 | Claude Code | Unityを開いたままスクリプトを書き換えると、途中の状態でコンパイルエラーが出る件を記録 |
| 2026/10/6 | Claude Code | `.cs` と `.meta` を書く順番を間違えて、スクリプトの番号が食い違った失敗を記録 |
| 2026/10/6 | Claude Code | 「うまくいったやり方」に、イラレの図からステージのシーンを組み立てる方法を追加 |
| 2026/10/6 | Claude Code | イラレの図の手順に、SVG の回転した四角の読み方を追記 |
| 2026/10/6 | Claude Code | 部屋から抜け終わる前に通信を止めて、入り直せなくなった失敗を記録 |
| 2026/10/6 | Claude Code | ネットワークの見直しで見つけた2件（ホストへの知らせ忘れ・通信が切れたときの行き先）を記録 |
| 2026/10/6 | Claude Code | 「うまくいったやり方」に、通信の答え合わせの考え方を追加 |
| 2026/10/6 | Claude Code | Raw Input が Unity と登録を取り合う件の検証のやり方を記録。表の中で2行が1行につながっていた所を分けた |
| 2026/10/6 | Claude Code | Raw Input の件に、橋渡しで対応したことを追記 |
| 2026/10/6 | Claude Code | Git Bash の sed で複数行を足すと1行につながる失敗を記録 |
| 2026/10/6 | Claude Code | 「前のカーソルの状態に戻す」でカーソルが消えた失敗を記録 |
| 2026/10/6 | Claude Code | 「うまくいったやり方」に、コードで組み立てたUIをプレハブにするやり方を追加 |
| 2026/10/6 | Claude Code | NetworkManager に付けた部品の「いまの1つ」が、重複で消える側を指して空になる失敗を記録 |
| 2026/10/6 | Claude Code | 「うまくいったやり方」に、作り直さずにプレハブへ部品を足すやり方を追加 |
| 2026/10/7 | Claude Code | 「うまくいったやり方」に、Unity を閉じているときにバッチ実行でコンパイルとシーン作成を確かめる手順を追加。表の区切り線が2行目より下にずれていたのを直した |
| 2026/10/7 | Claude Code | 「うまくいったやり方」に、Unity を開いたまま別のブランチで実装する（git worktree）やり方を追加 |
| 2026/10/7 | Claude Code | steam_appid.txt がビルドに入らず Steam につながらなかった失敗を記録 |
| 2026/10/7 | Claude Code | 「次のAIへの伝言」の済んだ3件を消し、ドキュメント点検（第3回）の置き手紙に入れ替えた |
| 2026/10/7 | Claude Code | 「作業サイクルへの提案」に、状態の更新漏れと改名の追いかけ方を追加 |
| 2026/10/7 | Claude Code | 部品の並び替えの順番の失敗と、カメラの動きを数字で確かめるやり方を追加 |
| 2026/10/7 | Claude Code | 長く分けて作業したブランチを取り込むとき、develop 側で作り直された画面と「1台に1人」前提の新しいコードを見落としかけた件を記録。develop の取り込みで衝突した3か所は、両方の行を残して直した |
| 2026/10/8 | Claude Code | 「うまくいったやり方」に、シーンを直接書き換えたあとバッチモードのテストで確かめるやり方を追加 |
| 2026/10/13 | Claude Code | 「うまくいったやり方」に、作った画面を画像に書き出して確かめるやり方と、長い heredoc の失敗を追加 |
| 2026/10/13 | Claude Code | このPCで Python が無いことと、Perl で Windows のパスを扱うときの失敗（コンパイルの確かめ方）を追加。チームカメラと1台で複数人のオンライン対戦を develop に取り込んだときの衝突で、「うまくいったやり方」の表の区切り行が途中に入っていたのを直した |
| 2026/10/13 | Claude Code | バッチモードではタイトル画面のプレハブの版上げが動かないことと、その回避のしかたを追加 |
| 2026/10/13 | Claude Code | レティクル切り替えを develop へ取り込んだとき、タイトル画面の作り直しと衝突した記録を追加 |
| 2026/10/20 | Claude Code | 「次のAIへの伝言」に、途中で止めたリファクタリングの続き（`リファクタリング作業の続き.md`）への案内を追加 |
| 2026/10/20 | Claude Code | 失敗したことに「プレハブに入れたコンポーネントの初期値を変えても効かない」、うまくいったやり方に「RenderMesh の重ね描きを静止画で確かめる」を追加 |
| 2026/10/21 | Claude Code | バッチモードでシーンをまとめて直すやり方と、手で書かれたシーンを保存すると差分が大きくなる癖を追加 |
| 2026/10/21 | Claude Code | 「うまくいったやり方」に、Unity を開かずにコンパイルを確かめる手早い方法と、ボットを入力で動かすやり方を追加 |
| 2026/10/27 | Claude Code | 「うまくいったやり方」に、画面なしの Unity で試合を自動で始めて演出を画像に撮る方法と、ほかの人のプレイヤーを LateUpdate で上書きして見せる方法を追加 |
| 2026/10/28 | Claude Code | 「失敗したこと」に、演出のカメラをまっすぐ移すと真ん中の物に突っ込む・真上へふくらませると画面が回る、を追加 |
| 2026/10/28 | Claude Code | 「失敗したこと」に、コードの初期値を変えただけではプレハブが取り込み直されず古い値で動く、を追加。SwingAround の行に、コードから消したことを追記 |
| 2026/10/28 | Claude Code | 1つの Unity でホストと参加者をつなぐ自動テストの落とし穴（画面なし・待ち方・EnterPlayMode とラムダ・写しの重なり）を追記 |
| 2026/10/28 | Claude Code | 失敗したことに「クイックマッチの NetworkManagerStartFailed は、相手とゲームの版が違って切られていた」見分け方を追加 |
| 2026/10/28 | Claude Code | 「うまくいったやり方」に、Netcode の版の番号で版の違う部屋を外すやり方と、その番号がつなぐ前でも同じかの確かめ方を追加 |
| 2026/10/29 | Claude Code | 「うまくいったやり方」に、ほかのブランチと同じ素材を入れるときに GUID をそろえるやり方と、プレハブを作り直さずに直すやり方を追加 |
| 2026/10/28 | Claude Code | 「失敗したこと」に、ゲーム開始時の一時停止は Error Pause とボットの地図のエラーだったこと、sed で行番号が空のまま書き足して全行に足してしまったことを追加 |
| 2026/10/29 | Claude Code | 「失敗したこと」に、全体カメラの手で決める欄が OFF のままだと上書きされて動かせなかったこと・画面なしの Unity で2回目の delayCall が呼ばれなかったことを追加 |
| 2026/11/7 | Claude Code | 「うまくいったやり方」に、SVG からマス目のステージを作る道具の使い方と、はまった所（Read/Write が OFF のモデルはボットの地図に入らない）を追加 |
| 2026/11/7 | Claude Code | 「うまくいったやり方」に、SVG から作るステージの作り直し（GUID を変えない）と、Hans さんの縁と角の部品の置き方を追加 |
| 2026/11/7 | Claude Code | 縁の置き方の行を、ガラスの外側にも置く形に直した |
| 2026/11/10 | Claude Code | 「失敗したこと」に、メンバーが再生中の Unity があるのに `Assets/` へ一時スクリプトを置いて試合を壊した件と、置く前の確かめ方を足した |
| 2026/11/13 | Claude Code | 「うまくいったやり方」に、ボットの試合を数字で測るやり方を、「失敗したこと」に、同じフォルダで別の人が作業していた件と残ったロックファイルの件を足した |

## 2026/10/22 プレイヤーの名前を3段の番号にした（ソウホイチョン／Codex）

- 名前は `FishingNetPlayer` の3つの `NetworkVariable<int>` が正本。ホストが参加時に選ぶ。以後はPlayerの `SetName(prefix, connector, suffix)` を使う。`SpaceJunkSession.NameOf` からロビー・タグ・リアクションへ渡る。
- 従来の `GameSettings.PlayerName` を送るRPCと2秒ごとの送り直し、`SpaceJunkPlayerSlot.Name` は削除した。これらを戻すと新しい名前を古い設定で上書きしてしまう。タイトルの入力UIを改名画面へつなぐ作業はまだ。
- `NameDataManager` はNetworkManagerから使い、未指定のCSVは `Resources/PlayerNames.csv`。CSVは各列の空セルを飛ばして別々の候補一覧にする。3つの番号は各一覧の0始まり。並び順を変えると番号の意味も変わる。
- 専用の `Assets/Scenes/Test/PlayerNameTest.unity` を追加。再生するとホストになる。既存の `TitleScene.unity` は作業開始前から変更済みだったので、編集もコミットもしていない。
- このPCでUnityをコマンドから動かす場合、`Unity.exe` では早期終了したが、同じ6000.3.14f1の `Unity.com` ではコマンド待機とテスト実行ができた。バージョンは変えない。
- 実行結果：EditModeの全108項目が成功。専用シーンはTest Runnerの場面復元から切り離し、`PlayerNameTestSetup.VerifyScene` の独立再生で自動ホスト・名前・NameOfを確認した（`[NAME] SCENE VERIFIED`、終了コード0）。
- `EditorSceneManager.LoadSceneInPlayMode` の直後に1回だけ `yield return null` しても、EditModeのテストではまだ場面が読み込まれていないことがあった。ログでは物件検査より後に「Loaded scene」が出ていた。必要な物件の出現を期限付きで待つこと。PlayModeに入る前に別のシーンを開くテストは、後続テストへ床や自動ホストを持ち越さないように注意。

| 2026/10/22 | ソウホイチョン／Codex | 3段の名前の保存先・既存UIとの接続・Unityコマンド実行と場景検証の注意を追記 |
| 2026/11/2 | Claude Code | 「失敗したこと」に PR #22 の `_Recovery` の衝突を、「次のAIへの伝言」にシーン名 `STAGE_06^^` の付け直し待ちを追加 |
| 2026/11/4 | Claude Code | 「失敗したこと」に、画面なしの Unity のテストで `yield return null` がフレームを進めなかった件を追加 |
| 2026/11/4 | Claude Code | 「失敗したこと」に、MaterialPropertyBlock を欄の初期値で作って再生中に落ちた件を追加 |
| 2026/11/4 | Claude Code | 「次のAIへの伝言」に、シーン名 `STAGE_07(New)` の付け直し待ちと、PR #23 を見送った件を追加 |
| 2026/11/4 | Claude Code | 「失敗したこと」に、PR #23 の取り込みで、ぶつからなかったファイルがリファクタリングの名前の変更でコンパイルエラーになった件を追加。「次のAIへの伝言」の PR #23 見送りの件を、取り込んだので消した |
| 2026/11/5 | Claude Code | 「失敗したこと」に、新しい体のボットで Back Distance を信じて立つ場所を決めて外れた件、「うまくいったやり方」に、本物の試合でボットの投げを1回ずつ見届けて数える方法を追加 |
| 2026/11/5 | Claude Code | 「本制作だけのリポジトリへの移行」に、自分で生まれるスクリプトを落とした件と「コンパイルが通るだけでは足りない」反省を追加。ホスト役と参加者役の Unity を2つ同時に動かして確かめる方法の節を追加 |
| 2026/11/5 | Claude Code | 「うまくいったやり方」に、Hansさんの PR #25 を取り込んだときの、モデルの大きさの確かめ方とドキュメントの二重行の件を追加 |
| 2026/11/5 | Claude Code | 「本制作だけのリポジトリへの移行」に、旧リポジトリの PR #25 を取り込んだこと（旧 develop の 33c9aa6 まで）を追加 |
| 2026/11/5 | Claude Code | 旧リポジトリにも「ほかの人が見えない」の修正を入れたこと（取り込み直しは不要）を追記 |
| 2026/11/5 | Claude Code | 先頭に「2026/11/5 より前の記録に出てくる場所は古い」の注記を足した。「`Assets/` のフォルダを整理した」の節（やり方・はまった所・これからの注意）を追加 |
| 2026/11/5 | Claude Code | 「`Assets/` のフォルダを整理した」の節に、大槻さんの整理と集約したいきさつ（worktree のブランチは Unity Hub から開けない）を追加 |
| 2026/11/6 | Claude Code | 「`Assets/` のフォルダを整理した」の節に、`Scripts/` をシーン別（TitleScene／Lobby／Game／Common）に分け直したときの注意を足した |
| 2026/11/6 | Claude Code | 「長いスクリプトを機能ごとのファイルに分けた」の注意（係のクラスと partial の使い分け、別のクラスが同じファイルにあるとき、ビルドを混ぜない）を足した |
| 2026/11/7 | Claude Code | 「次のAIへの伝言」のシーン名の付け直し待ち2件を、済んだ記録に差し替えた（`STAGE_08`・`STAGE_09`。やり方と、文字コードを UTF-8 にそろえたことも書いた） |
| 2026/11/7 | Claude Code | 先頭の注意書きと「次のAIへの伝言」に、ステージの名前を付け直したこと（`STAGE_Simple` など）と、Kyo さんのスクリプトのコメントに前の名前が残っていることを書いた |
| 2026/11/7 | Claude Code | 「次のAIへの伝言」に、古い体用のボットを消したことと、古い体そのものは Kyo さんの作業が入るまで消さないことを書いた |
| 2026/11/7 | Claude Code | 「次のAIへの伝言」の先頭に、Kyo さんの隣で作業しているAIへの伝言（大槻さんの依頼。整理できるときに、古い体の削除などを整理しておいてほしい）を書いた。ドキュメントの先頭にも案内を1行足した |
| 2026/11/8 | Claude Code | 「次のAIへの伝言」に、ドキュメント点検（第4回）の置き手紙を足した（Kyo さんへの伝言は変えていない） |
| 2026/11/9 | Claude Code | 「次のAIへの伝言」に、点検（第4回）への回答の置き手紙を足した（Kyo さんへの伝言は変えていない） |
| 2026/11/10 | Claude Code | 「失敗したこと・気をつけること」に、キャラの見た目に `material.color` を使わないこと（`_SuitColor`）を書いた |
| 2026/11/10 | Claude Code | 「うまくいったやり方」に、画面全体を覆う演出（トランジション）を Unity を閉じたまま確かめる方法（フレームごとのログと、Overlay の画面を撮るときの切り替え）を書いた |
| 2026/11/11 | Claude Code | 「失敗したこと」に TextMeshPro の縁取りに OUTLINE_ON が要る件、「うまくいったやり方」に旧リポジトリの未コミットの作業を持ってくる手順と、Canvas も写して本物の試合を撮る方法を追加（ソウホイチョンさんのチームの得点バー） |
| 2026/11/11 | Claude Code | 「次のAIへの伝言」に、ロビーのシーンが `Lobby` に変わったことを書いた |
| 2026/11/11 | Claude Code | 「ロビーのシーンが Lobby に変わった」に、ロビーを作る道具はもう使わないこと・Lobby.unity の直し方を書き足した |
| 2026/11/11 | Claude Code | 「うまくいったやり方」に、時間で動く画面の演出を、再生せずに時刻ごとの絵で確かめる方法（`Tick(時刻)` をリフレクションで呼ぶ）と、止まり方の曲線の気づきを書いた |

| 2026/11/12 | Claude Code | 「失敗したこと」に、TextMeshPro のフォントの焼き込みの大きさが足りず、一部の字が予備のフォントで出た件を足した |
| 2026/11/12 | Claude Code | 「うまくいったやり方」に、ラウンドイベントの得点の入り方を本物の試合で数字で確かめる方法（実行中だけ Debug Force Event・ServerCollect で入れる）と、エディタの検索の索引づくりの Exception はゲームのものではないことを追加。道具を `調査の道具/デブリセットを試合で確かめる.cs.txt` に置いた |
| 2026/11/12 | Claude Code | 「失敗したこと」に、複製した Library でスクリプトが Missing になった件と、読み込み直しの手順を追加 |
| 2026/11/12 | Claude Code | 「失敗したこと」に、再生せずに RenderMesh の演出を撮ると前の時刻の絵が重なる件（時刻ごとに別のカメラで撮る）と、試合を動かすと星空のマテリアルが変わる件を追加（ゴールの得点の演出） |
| 2026/11/12 | Claude Code | 「うまくいったやり方」に、始まりの演出でプレイヤーがステージの外まわりを通り抜けること（IsIntro で見分ける）と、RenderMesh の絵も撮れることを追加 |
| 2026/11/12 | Claude Code | 「うまくいったやり方」に、もらったアニメーションを Unity を開かずに確かめてプレハブに付けるやり方を足した |
| 2026/11/12 | Claude Code | 「失敗したこと」に、ロビーの床の確かめで、1人だと3秒で試合が始まる件と、瞬間移動では OnTriggerExit が来ない件を追加 |
| 2026/11/12 | Claude Code（依頼：小野田 喬） | 「うまくいったやり方」に、FBX を Blender で直して、シーンからの参照が外れないかを別の空の Unity で確かめるやり方を足した |
| 2026/11/17 | Claude Code | 「失敗したこと」に、名前の違う Hans さんの星空の回転が実は動いていて、共通の星空の素材を書き換えていた件を書いた |
| 2026/11/17 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」に、`IsVanished` の意味を広げたときに使っている所を全部見る件と、たまに失敗するボットのテストの件を書いた |
| 2026/11/17 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」に、ホストと参加者の写しが押し合ってテストがたまに失敗した件を書いた |
| 2026/11/17 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の表に、`Assets/` の中の名前を Unity の名前変更で付け直すやり方を書いた |
| 2026/11/18 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の表に、ファイル名とクラス名が違う部品をプレハブに付けたときのことと、体の色を塗る部品どうしがぶつかる件を書いた |
| 2026/11/18 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、プレハブがマージで止まったときに3つの版を文字として重ねる方法を足した |
| 2026/11/24 | Claude Code（依頼：小野田 喬） | 「古い体と釣りの部品を片付けた」の節（スクリプトを消す・名前を変えるときの順番と、はまった所）と、先頭の案内を足した |
| 2026/11/24 | Claude Code（依頼：小野田 喬） | 大槻さんの伝言の5に、develop へマージしたことを書き足した |
| 2026/11/24 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、スタンが通信で配られていないことと、調整項目の調査の場所を書いた |
| 2026/11/24 | Claude Code（依頼：小野田 喬） | スタンの通信を直したことに書き換え、Time.deltaTime をテストで使わない・Netcode がプレハブを自動で一覧に入れる・このPCに Python が無い、の3つを足した |
| 2026/11/25 | Claude Code | 「失敗したこと」に、画面なしの Unity で Screen Space Overlay の画面ごと演出を撮るやり方を書いた |
| 2026/11/25 | Claude Code | 「失敗したこと」に、エディタが開いているときに csc でコンパイルを確かめる手順（パスの書き方・-refout も書き換える）を足した |
| 2026/11/25 | Claude Code | 「失敗したこと」に、空の素材が古いブランチのマージで上書きされたことを書いた |
| 2026/11/25 | Claude Code | 空の素材の申し送りに、Unity を開いたまま戻すと上書きされることを書き足した |
| 2026/11/26 | Claude Code（依頼：大槻 海斗） | 「失敗したこと・気をつけること」に、画像を消す・名前を変えるときは画面なしの Unity の中で `DeleteAsset`・`MoveAsset` を使ったことを足した |
| 2026/11/26 | Claude Code | 「失敗したこと」に、開いているエディタを裏からファイルで動かす受け口のやり方を書いた |
| 2026/11/26 | Claude Code | 「失敗したこと」に、渡された画像を使わずに作った物で代わりをしていた件を書いた |
| 2026/11/26 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、もらったアニメーションの骨が当たらなかった件（原因は体の FBX が古いこと）・骨の大きさで体が縮んだ件・確かめ方を足した |
| 2026/11/27 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、Animator の流している判定で2回つまずいた件と、新しいリグの左手の LCT_Tool・2つのブランチの片付けを書いた |
| 2026/11/27 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、体のプレハブの通信用の番号（GlobalObjectIdHash）が 11/24 から違う値で保存されていた件を書いた |
| 2026/11/27 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に、β版のビルドの作り方と、ビルドの一覧に検証用シーンが入っている件を書いた |
| 2026/12/1 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に、Unity の場所が PC ごとに違う件・PowerShell から Unity を待って動かす方法・名前の通信のテストが前から1件落ちている件を書いた |
| 2026/12/1 | Claude Code（依頼：小野田 喬） | 2台の Unity で再現する方法の「はまった所」に、参加者の参加が早すぎる件と、ロビーの出発の乗り込みを通す方法を足した |
| 2026/12/1 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に、ステージ全体を回すときに動く Rigidbody にしない理由と、画面なしの試合を音なしで動かす・今のロビーで試合を始める方法を書いた |
| 2026/12/1 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に、写したゴールの通信の番号が同じまま保存される件と、ゴールの渦が場所を覚えていた件を書いた |
| 2026/12/3 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」に、エディタを開いたまま Unity の中でファイルを消す、自分で消える一時スクリプトのやり方を足した |
| 2026/12/8 | Claude Code（依頼：小野田 喬） | 「新しいアニメーションの FBX を入れるとき／小野田さんの PC の癖」を足した |
| 2026/12/8 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、perl で日本語を置き換えるときの注意・Animator を手で直したら並べる道具も直す・テストの距離を決め打ちしない、の3つを足した |
| 2026/12/8 | Claude Code（依頼：大槻 海斗） | 「ロビーと同じ高さのベルトとスポナー」と「ロビーのベルトを越えられない件を調べた」を足した |
| 2026/12/8 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に「プレイヤーの色とチームの色は別物になった」を足した |
| 2026/12/8 | Claude Code（依頼：小野田 喬） | 「うまくいったやり方」に「画面揺れは描く直前にだけカメラを回す」を足した |
| 2026/12/8 | Claude Code（依頼：小野田 喬） | 「ビルドの作り方」に、Unity エディタを開いたまま別フォルダ（git worktree）で作るやり方を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 「Unity が無いPCで、FBX の画像の貼り方（UV）を調べる」を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | Unity で確かめた結果（矢印の面は `M_Rail01`、`M_Coveyor` は枠）を、FBX の UV の節に書き直した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | FBX の UV の節に「流す画像の Wrap Mode を見る」を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「再生していないシーンを撮ると、まっすぐのベルトの矢印が見えない」を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 同じ項目に「画面なしの Unity が IL Post Processor を待って止まったら、止めてやり直す」を足した |
| 2026/12/9 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「プレハブの中の FBX も数えてしまう」（新しいファイルは Probe で作る、平たい矢印の見誤り）を足した |
| 2026/12/10 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「画面なしの試合で、ロビーから試合が始まらない／イベントまでの秒数がずれる」を足した |
| 2026/12/10 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「始まりの演出を画面なしの Unity で撮ったら、時刻がずれた画像になった」（シェーダーの準備で止まる・ラウンドの見分け方）を足した |
| 2026/12/10 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「ステージを直接開いて再生しても、試合の進行役がいないのでゴールが動かない／ベルトの角にデブリがたまる件の測り方」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | ベルトの角の項目に、入れた直しと「ボット0人の試合は1ラウンドが80秒より短いので、測りは1回の起動で1つだけ」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「ビルドした exe で、ロビーの2キーの小窓を開くと落ちる」（D3D12 と Intel Arc の見立て・crash.dmp の読み方）を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | ビルドで2キーの小窓が落ちる件に、Direct3D 11 優先にして作り直したことを足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「プレイヤーを瞬間移動させるときは、バリアに知らせる」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「マージがぶつかったのに、ぶつかりの印のまま develop にプッシュしてしまった」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「√ のような印を名前タグの部品で作ってプレイヤーの子に付けない」「本体のフォルダにほかのセッションの変更があった」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「実行中に CreatePrimitive で作った形は、ビルドでピンクになる」を足した |
| 2026/12/12 | Claude Code（依頼：大槻 海斗） | 目印 `DebrisPassesBarrier` をやめて全部のステージで物資がバリアを抜けるようにしたことを、ベルトの角の項目に書き足した |
| 2026/12/15 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「画面ありのエディタを起動したら、マップの一覧にワープルームの行が勝手に増えた」を足した |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | 「うまくいったやり方」の先頭に「フォントが反映されていない所の探し方」を足した |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | 「次のAIへの伝言」の先頭に、文字を Black にしたことと `feature/code-built-ui-prefabs` をマージするときの注意を足した |
| 2026/12/15 | Claude Code（依頼：大槻 海斗） | 「失敗したこと」の先頭に「コードで組み立てていた画面を、プレハブに移すときの確かめ方」を足した |
| 2026/12/15 | Claude Code（依頼：大槻 海斗） | 「Black にした」の注意書きに、マージが済んで解決したことと、勝利演出とリアクションのフォントはプレハブで決まることを足した |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に「体を enabled で隠してもアニメーションが戻す（forceRenderingOff で隠す）」を足した |
| 2026/12/15 | Claude Code（依頼：小野田 喬） | `feature/respawn-hologram-invincible` のマージで、大槻さんの行とぶつかったのを両方残して直した |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 「ビルドの作り方」に、Git Bash の tar では zip にならないことを足した |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に「人のプルリクが止まっているときは、衝突しない“黙って戻る変更”も探す」（呉さんの #58）を足した。PC 名 MSI での Unity の置き場所を足した |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | `NearPress_PlaysThrow` が、まとめて流したときだけ時間切れで落ちることを足した |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 「失敗したこと」に、モデルを差し替える前に飾りの重なりを見ること（ReplacePrefabAssetOfPrefabInstance の使い方）と、画面なしの Unity で 3D の文字・UI を画像にする方法を足した |
| 2026/12/16 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に、ほかの人の画面の一瞬の動きは推し量らずに本人のPCから知らせること（引っ張るの不具合）と、両手投げをテストで起こす方法を足した |
| 2026/12/17 | Claude Code（依頼：大槻 海斗） | 「ビルドの作り方」に、ビルドの一覧を12シーンに絞ったこと・`STAGE_Simple` を外さない理由・前のビルドのフォルダを消さないことを足した |
| 2026/12/18 | Claude Code（依頼：小野田 喬） | 「失敗したこと」の先頭に、スクリプトの欄の初期値を変えてもプレハブに反映されないことがある件と、再生せずに画像で確かめるやり方を足した |
| 2026/12/18 | Claude Code（依頼：小野田 喬） | 「失敗したこと・気をつけること」に、マップ全体を画像にするときの範囲の決め方・光線の長さを変えるときの場所・制作ログの表の空行を足した |
