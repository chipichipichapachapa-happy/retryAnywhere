# Retry Anywhere

Retry Anywhere は、Slay the Spire 2 の終了済みランを、保存済みの map node スナップショットからリトライできるようにする mod です。

## 処理フロー

1. 通常のシングルプレイ中、各 map point に入室する直前のラン状態をスナップショットとして保存します。
2. スナップショットは現在のプロファイル配下の `saves/retryAnywhere/snapshots` に保存され、ラン開始時刻、act index、map point index で索引化されます。
3. プレイヤーが Run History を開くと、各 floor entry をクリックできるようにします。
4. floor entry をクリックすると、そのランと floor に対応するスナップショットを検索します。
5. スナップショットが存在する場合は、`Restore Snapshot` 確認ポップアップを表示します。
6. プレイヤーが復元を確定すると、既存の `current_run.save` と `current_run.save.backup` が存在する場合はバックアップします。
7. 選択されたスナップショットを現在のランセーブとして書き込みます。
8. メインメニューを更新し、ゲーム本体の continue run 処理を呼び出して復元したランを開始します。
9. リトライ中は、Run History 作成、進行状況更新、実績処理、メトリクス送信、Daily score 送信を抑制します。
10. リトライ中に勝利、敗北、リタイアのいずれかでランを終了すると、バックアップしていた元のランデータを復元し、メインメニュー状態に戻します。

## 実装した UI

### Run History の floor entry クリック

Run History の各 floor アイコンをクリックできるようにしています。

- 対応するスナップショットがある場合は、復元確認ポップアップを表示します。
- 対応するスナップショットがない場合は、スナップショットがないことを示すメッセージポップアップを表示します。
- UI の接続は、Run History がランを表示したタイミングと、各 map point history entry が ready になったタイミングで行います。

### Restore Snapshot ポップアップ

選択したスナップショットを復元するか確認するポップアップです。

- Header: `Restore snapshot`
- 実行ボタン: `Restore`
- キャンセルボタン: `Cancel`
- 既存の進行中ランがある場合は、そのランを先にバックアップすることを本文で説明します。
- 進行中ランがない場合は、現在のランデータが置き換えられることを本文で説明します。

### No Snapshot ポップアップ

選択した Run History の floor に保存済みスナップショットがない場合に表示するポップアップです。

- Header: `No snapshot`
- ボタン: `OK`

### リトライ終了処理

設定画面や手動の終了ボタンは実装していません。

代わりに、ゲーム本体の game over 画面や main menu に戻る操作を利用してリトライを終了します。

- リトライ中に game over 画面から continue した場合、元のランデータを復元します。
- リトライ中に main menu に戻った場合、元のランデータを復元します。

## 技術的な実装

### mod 初期化

実装箇所: `retryAnywhereCode/MainFile.cs`

Slay the Spire 2 の mod initializer を使用し、mod id `retryAnywhere` で Harmony patch をまとめて適用します。

### スナップショット作成

実装箇所:

- `RunManagerEnterMapPointInternalPatch`
- `SnapshotStore.SaveBeforeEnterMapPointSnapshot`

`RunManager.EnterMapPointInternal` に Harmony prefix を適用しています。スナップショットを保存する条件は次の通りです。

- ゲーム側がランを保存しようとしていること
- 対象 room がすでに完了済みではないこと
- シングルプレイであること
- スナップショットリプレイ中ではないこと

スナップショットは、次の room が生成される前に `RunManager.ToSave(null)` から作成します。これにより、選択した map node に入室する時点の状態からリトライできます。

スナップショット本体は JSON gzip として圧縮保存します。メタデータは `metadata.json` に分けて保存し、Run History 側では全スナップショット本体を読み込まずに検索できるようにしています。

### スナップショットメタデータ

実装箇所: `retryAnywhereCode/SnapshotMetadata.cs`

各スナップショットには次の情報を保存します。

- 元ランの開始時刻
- act index
- map point index
- floor index
- map 座標
- 概算の room type
- save schema version
- character id
- ascension level
- snapshot phase

元ランの開始時刻で Run History 上のランを識別し、act index と map point index で対象 node を識別します。

### Run History からのスナップショット検索

実装箇所:

- `RunHistoryDisplayPatch`
- `MapPointHistoryEntryReadyPatch`
- `RunHistorySnapshotUi`
- `SnapshotStore.GetActAndIndexForFloor`
- `SnapshotStore.FindSnapshot`

Run History がランを表示したとき、mod は Run History の node tree を走査し、`NMapPointHistoryEntry` にクリック処理を接続します。

floor entry がクリックされると、Harmony の access helper を使って `NRunHistory` の private field である `_history` を取得します。クリックされた floor number を act index と map point index に変換し、その run start time に対応する snapshot index を検索します。

### ポップアップ UI

実装箇所:

- `RunHistorySnapshotUi`
- `SnapshotPopupUi`
- `SnapshotLocalization`
- `retryAnywhere/localization/eng/restore_snapshot.json`

ポップアップ UI は、ゲーム本体の `NGenericPopup`、`NVerticalPopup`、`NModalContainer` を使用しています。これにより、独自の Godot scene を追加せず、ゲーム本体に近い見た目と操作感を利用しています。

`SnapshotPopupUi.ShowConfirmation` は `Task<bool>` を返し、プレイヤーの選択を待ってから復元処理を進めます。情報表示のみの場合は `SnapshotPopupUi.ShowMessage` を使います。

ローカライズ文字列は `localization/<language>/restore_snapshot.json` から読み込みます。現在の言語ファイルが存在しない場合は English にフォールバックします。

### 復元とリトライ開始

実装箇所:

- `SnapshotReplayManager.RestoreSnapshotAndStartRunAsync`
- `SnapshotStore.RestoreSnapshotToCurrentRun`

プレイヤーが復元を確定すると、mod は次の処理を行います。

1. `saves/retryAnywhere/backups` 配下に timestamp 付きのバックアップディレクトリを作成します。
2. 既存の `current_run.save` があればコピーします。
3. 既存の `current_run.save.backup` があればコピーします。
4. バックアップメタデータを記録します。
5. 選択したスナップショットを現在のランセーブに書き込みます。
6. `snapshot_replay_active.json` を書き込みます。
7. メインメニューの continue button 状態を更新します。
8. ゲーム本体の `NMainMenu.OnContinueButtonPressedAsync` を呼び出します。

復元後のランは、ゲーム本体の通常の continue run 処理を通して開始されます。

### リトライ中状態の管理

実装箇所:

- `SnapshotReplayState`
- `SnapshotStore.LoadReplayState`
- `SnapshotStore.SaveReplayState`
- `SnapshotReplayManager.IsSnapshotReplayActive`

リトライ中かどうかは `saves/retryAnywhere/snapshot_replay_active.json` に保存します。

このファイルには、リトライが有効か、開始時刻、使用したスナップショット、終了時に復元するバックアップ ID を記録します。

### リトライ中に抑制する副作用

実装箇所:

- `SuppressRunHistoryForSnapshotReplayPatch`
- `SuppressProgressForSnapshotReplayPatch`
- `SuppressAchievementsForSnapshotReplayPatch`
- `SuppressMetricsForSnapshotReplayPatch`
- `SuppressDailyUploadForSnapshotReplayPatch`

`SnapshotReplayManager.IsSnapshotReplayActive` が true の間、次のゲーム本体処理を抑制します。

- Run History entry の作成
- ランデータによるプロファイル進行状況の更新
- end-of-run achievements 処理
- run metrics upload
- daily score upload

これにより、リトライ自体が通常の完了済みランとして記録されることを防ぎます。ただし、これらの hook で対象にしていないゲームシステムには、リトライ結果が影響する可能性があります。

### リトライ終了と元ラン復元

実装箇所:

- `GameOverContinueButtonPatch`
- `ReturnToMainMenuButtonPatch`
- `SnapshotReplayManager.EndSnapshotReplayAndRestoreOriginal`
- `SnapshotStore.RestoreOriginalFromActiveReplay`

プレイヤーがリトライを終了または中断するとき、mod は対象のゲーム本体ボタン処理を intercept します。

リトライ中の active save file を削除し、バックアップされていた `current_run.save` と `current_run.save.backup` が存在する場合は元の場所にコピーします。その後、`snapshot_replay_active.json` を削除します。

復元後はメインメニューのボタン状態を更新し、ゲーム側に復元後のセーブ状態を反映させます。

### Workshop パッケージ構成

Workshop アップロード用フォルダには、mod の動作に必要なファイルのみを含めます。

- `retryAnywhere.dll`
- `retryAnywhere.json`
- `retryAnywhere/mod_image.png`
- `retryAnywhere/localization/eng/restore_snapshot.json`

manifest では、PCK なしの DLL mod として設定しています。
