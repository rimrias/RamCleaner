# プロジェクトレビュー結果

最終確認日: 2026-11-27

## 検証結果

| 項目 | 結果 |
| --- | --- |
| テスト | 163件成功、0件失敗、0件スキップ |
| 行カバレッジ | 76.09%（541 / 711） |
| 分岐カバレッジ | 81.52%（256 / 314） |
| カバレッジ収集 | Coberturaレポート生成成功 |
| `dotnet format --verify-no-changes` | 差分なし |

## 対応済み項目

### 保守性

- プロセス開始時刻を取得できない候補を、fail-closedでスキップ
- プロセス再利用時に `EmptyWorkingSet` を実行しない経路を維持
- 設定領域の変換からコンソール出力副作用を除去
- CLI設定読込処理を [CliConfigurationLoader.cs](./RamCleaner/src/Core/CliConfigurationLoader.cs)へ分離
- 領域キー定義を [MemoryRegionConfiguration.cs](./RamCleaner/src/Core/MemoryRegionConfiguration.cs)へ集約
- 新しい閾値キー優先と旧キー無効時の挙動をテスト
- CLI出力を `TextWriter`として注入可能にし、ヘルプ・エラー・スキップ経路をテスト可能に変更
- 実行対象なしのエラーが標準エラーへ1回だけ出る回帰テストを追加
- ネイティブ統合スクリプトの冗長な条件分岐を削除
- ビルドバージョンを静的で再現可能な値へ変更
- テストのリポジトリ参照を成果物位置に依存しない探索へ変更

### 可読性

- 本番経路では不要な `TryParseArgs`互換ラッパーを削除
- `ThresholdMode`を専用ファイルへ移動
- テスト用のフェイクと安全なSafeFileHandle生成を整理
- 旧/new設定キーの優先関係をコードとテストに明示

### テストカバレッジ

- 権限付与失敗時に全クリーニング操作を実行しないことを検証
- 32bit / 64bitでネイティブバッファ長を検証
- ネイティブ失敗、メモリ状態取得、レジストリキャッシュ、ファイルフラッシュ、プロセス処理のテストを維持
- CIに `CliConfigurationLoader`、`SystemMemoryHelper`、`PrivilegeManager`のクラス別しきい値を追加
- ソース生成物の除外設定を [coverage.runsettings](./RamCleaner.Tests/coverage.runsettings)へ追加
- Windowsの破壊的クリーニングを実行しない安全なネイティブ確認を [ci.yml](./.github/workflows/ci.yml)へ追加

## 検証コマンド

```powershell
dotnet format RamCleaner.slnx --verify-no-changes --no-restore --verbosity minimal
dotnet test RamCleaner.slnx --configuration Release --no-restore --nologo
```

## テスト項目拡充内容

- ヘルプ、ヘルプ混在引数、設定エラー、閾値スキップ、例外、複合クリーニングをCLI出力経路で検証
- プロセス失敗時にも他のクリーニング領域が継続されることを検証
- 不正なゼロ・負のプロセスIDと保護プロセス名の大文字小文字を検証
- 固定ドライブの空バッチとドライブ処理失敗を検証
- INIのセクション外値、空キー、重複セクション、メモリサイズのB/K/KB/M/MB別名を検証
- 特権のLookup・Adjust成功経路とネイティブ構造体を検証
- EmptyWorkingSet成功、Flush成功、全メモリリスト種別の情報クラスを検証
- 負のプロセスIDを処理対象から除外するガードを追加
- 各メモリリスト領域が正しいネイティブコマンドを渡すことを検証
- 領域処理中の失敗が後続処理を継続し、最終結果を失敗へ集約することを検証
- RegistryCache / CombineMemoryListsのサポートあり・なし両経路を検証
- ModifiedFileCache失敗を領域失敗へ集約することを検証
- 特権Adjustの部分割り当て失敗とLookup成功を検証
- ファイルキャッシュのネイティブ失敗と32/64bit構造体長を検証
- 未知メモリ領域フラグとプロセス領域除外マスクを検証
- 負の閾値と片方無効の閾値を正しく扱う境界テストを追加
- 無効閾値が `OR` モードで常に真になる不具合を修正
- Strictモードで未知キー・重複キーを拒否するテストを追加
- コメント、空白、ゼロ値、メモリサイズ別名を追加検証
- ネイティブドライブフラッシュ引数、レジストリ情報クラス、結合メモリ情報クラスを検証

## 残項目

残項目なし。
