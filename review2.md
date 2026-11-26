# プロジェクトレビュー2 対応結果

確認日: 2026-11-27

## 対応済み

### 1. プロセス処理前の特権有効化

- 閾値判定後、全Cleaner実行前に特権付与を1回実施。
- ProcessWorkingSetのみの実行経路にも特権付与を適用。
- 特権失敗時はProcess / FileSystem双方を実行せず終了コード1。
- 順序と失敗時の副作用ゼロをテスト。

### 2. 閾値契約

- `And` / `Or` の両方で、両閾値無効時は常に実行可能。
- 有効閾値・無効閾値の境界テストを追加。

### 3. 診断出力境界

- `Program` からCleaner、プロセスバッチ、ファイルドライブバッチへ `TextWriter` を伝播。
- 成功・失敗・スキップを注入先へ統一。
- 実Cleaner経由のstderr注入テストを追加。
- `MemoryCleaningDependencies`で10引数の位置依存を解消。

### 4. テストカバレッジとネイティブ境界

- 実Windowsの `GlobalMemoryStatusEx` と特権名Lookupを単体テスト。
- `LookupPrivilegeValueW` を明示し、Unicode APIのエントリポイント不一致を修正。
- Process列挙と固定ドライブ列挙を非破壊で検証。
- `WindowsCacheOperations`、`WindowsProcessOperations`、`WindowsNativeProvider` をCIのクラス別カバレッジ対象へ追加。
- 非破壊ネイティブ統合スクリプトをCIで実行。

### 5. テスト重複・テスト専用ラッパー

- 32/64bitファイルキャッシュ構造体の重複テストを統合。
- README文言に依存するINI安全性テストを削除。
- 不要な `Program.LoadConfigRegions` ラッパーを削除し、設定ローダーを直接検証。
- `TextWriter`を使うため不要だった `[DoNotParallelize]` を削除。

### 6. ドメイン型と未使用コード

- `MemoryRegions` を専用のモデルファイルへ移動。
- 未使用の `FlushFixedDrive`、`TryClearProcess` ラッパーを削除。
- `MemoryCleaningDependencies` へ実行依存を集約。

### 7. 出力仕様

- `Verbose=true`: 成功および閾値未達スキップをstdout。
- 警告、サポート外スキップ、エラー: stderr。
- READMEと既定INIコメントを実装に合わせて更新。

### 8. Git上の新旧配置

- 移動元削除と移動先追加を同じステージ状態へ登録。
- CI、スクリプト、coverage設定、テスト、レビュー文書も同じステージ状態へ登録。
- GitはInfrastructure / Interopファイルをrenameとして認識。
- Git履歴とコミットは変更せず、ステージ済みスナップショットをクリーンチェックアウト相当で検証。

## 検証結果

| 項目 | 結果 |
| --- | --- |
| テスト | 168件成功、0失敗、0スキップ |
| 行カバレッジ | 79.68%（612 / 768） |
| 分岐カバレッジ | 85.88%（292 / 340） |
| `WindowsCacheOperations` 行 | 57.14% |
| `WindowsProcessOperations` 行 | 55.31% |
| フォーマット検証 | 成功 |
| 非破壊ネイティブ統合 | 成功 |

## 最終状態

実装・テスト・文書・Git登録に関する指摘は消し込み済みです。
