# プロジェクトレビュー対応結果

確認日: 2026-11-27

## 対応済み項目

### 1. 特権付与の既定動作

- `MemoryCleaningDependencies.EnablePrivilegesOrDefault` は未指定時に実際の特権付与へフォールバック。
- 特権付与は全Cleaner実行前のオーケストレーション層に集約。
- テストでは特権成功・失敗と実行順序を検証。

### 2. PID再利用診断の出力統一

- PID再利用時のスキップ診断を `this.error.WriteLine`へ統一。
- `Console.Error` へ直接出力する分岐を除去。

### 3. ネイティブ特権統合

- 統合スクリプトへ `-VerifyNativePrivileges`を追加。
- 実Windowsで `LookupPrivilegeValueW` と `AdjustTokenPrivileges` を検証。
- 破壊的クリーニングを実行せず、通常の統合確認とは分離。

### 4. Cleaner責務

- `FileSystemCacheCleaner`から特権付与処理を除去。
- 特権を受けるCleanerオーバーロードを削除。
- Cleanerは領域処理と診断出力に限定。

### 5. テスト構成

- ネイティブtest doubleを [NativeTestDoubles.cs](./RamCleaner.Tests/src/TestSupport/NativeTestDoubles.cs)へ移動。
- ネイティブプロバイダー専用テストから重複fake定義を削除。
- 固定ドライブ列挙テストで、少なくとも1件以上の固定ドライブ観測を確認。

### 6. CIカバレッジ

- Windows adapterの行ゲートに加え、分岐ゲートを追加。
- `IniFileReader`、`WindowsCacheOperations`、`WindowsProcessOperations`の分岐基準を設定。

## 検証結果

| 項目 | 結果 |
| --- | --- |
| テスト | 168件成功、0失敗、0スキップ |
| 行カバレッジ | 82.73%（623 / 753） |
| 分岐カバレッジ | 86.18%（293 / 340） |
| `dotnet format --verify-no-changes` | 成功 |
| 特権Lookup/Adjust統合 | 成功 |
| 通常の非破壊ネイティブ統合 | 成功 |
| `git diff --cached --check` | 成功 |

実行コマンド:

```powershell
dotnet test RamCleaner.slnx --configuration Release `
  --settings RamCleaner.Tests/coverage.runsettings `
  --collect:"XPlat Code Coverage"

dotnet format RamCleaner.slnx --verify-no-changes --no-restore --verbosity minimal

pwsh -ExecutionPolicy Bypass -File .\scripts\run-native-integration.ps1 `
  -Confirmation "I understand this is an opt-in native integration check" `
  -VerifyNativePrivileges
```

## 残項目

残項目なし。
