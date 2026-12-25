# RamCleaner

Windows のメモリとファイルシステムキャッシュをコマンドラインからクリーニングするツールです。管理者権限で実行してください。

## 概要

RamCleaner は、Windows のメモリ使用量を抑えるために、メモリキャッシュや一時的に保持されるシステム資源を対象にクリーニングを行います。

実行ファイルと同じフォルダーにある `RamCleaner.ini` を読み込み、`[Memory]` セクションの設定に従って対象を選択します。

```text
RamCleaner.exe
RamCleaner.exe --config C:\Tools\RamCleaner.ini
RamCleaner.exe --config C:\Tools\RamCleaner.ini --dry-run
```

## ビルド

```powershell
dotnet build
```

## Publish ビルド

```powershell
.\publish.bat
```

既定では `Release` 構成、`win-x64`、フレームワーク依存の成果物を
`publish\RamCleaner` に出力します。引数で構成とランタイムを変更できます。

```powershell
.\publish.bat Release win-arm64
```

## 実行方法

```text
RamCleaner.exe [オプション]
```

- オプションを指定しない場合は、実行ファイルと同じフォルダーにある `RamCleaner.ini` を使用します。
- `--config <path>` を指定すると、別の INI ファイルを使用できます。
- `--dry-run` を指定すると、設定を検証するだけで特権変更やメモリクリーニングを実行しません。
- 実行対象は常に INI の `[Memory]` 設定から読み取ります。
- `--help` または `-h` は単独指定時のみヘルプを表示します。他の引数と混在させると終了コード `2` です。

## INI 設定

```ini
[Memory]
; yesまたはtrueにした項目だけが実行対象です。
WorkingSet=true
SystemFileCache=true
StandbyPriority0List=true
StandbyList=false
ModifiedPageList=false
CombineMemoryLists=true
RegistryCache=true
ModifiedFileCache=false
ProcessWorkingSet=false

; UsagePercentThreshold: システムのメモリ使用率がこの値%以上のときだけ実行します。
; 0 を指定するとこの条件は無効です。
UsagePercentThreshold=80

; UsedMemoryThreshold: 現在使用中の物理メモリ量がこの値以上のときだけ実行します。
; 例: 4GB, 4096MB, 4294967296, 1073741824
; 0 を指定するとこの条件は無効です。
UsedMemoryThreshold=4GB

; ThresholdMode: 閾値条件の結合方法。
; AND = 2つの条件をともに満たすときのみ実行。
; OR  = どちらか一方でも満たせば実行。
ThresholdMode=AND

[General]
Verbose=true
Strict=false
```

- `true/false`、`yes/no`、`1/0` のいずれも使用できます。
- `UsagePercentThreshold` はメモリ使用率がこの値以上のときだけ実行します。
- `UsedMemoryThreshold` は現在使用中の物理メモリ量がこの値以上のときだけ実行します。
- `ThresholdMode` は `AND` / `OR` を指定できます。
- どちらも `0` の場合は閾値制限なしで実行します。
- 両方を指定した場合は、`AND` なら両方を満たし、`OR` ならどちらか一方でも満たせば実行します。
- 未指定または設定ファイルがない場合は、対応する種別を実行しません。
- 未知キー、重複セクション、セクション外の値、形式不正な行、不正な設定値は標準エラーへ警告を表示します。不正な設定値は対応する既定値へフォールバックします。
- `[General] Strict=true` を指定すると、未知キー、重複キー、重複セクション、形式不正な行、不正な設定値を設定エラーとして扱い、終了コード `1` を返します。
- `Verbose=true` の通常メッセージは標準出力へ表示します。警告、サポート外判定、設定エラー、処理エラーは標準エラーへ表示します。

### 既定の設定

既定の `RamCleaner.ini` では、すべての種別が `false` です。実行対象は、`true` または `yes` にした項目だけです。

## コマンドラインオプション

- `--config <path>`: 使用する INI ファイルを指定します。
- `--dry-run`: メモリクリーニングと特権変更を行わずに設定を検証します。
- `--help`, `-h`: ヘルプを表示します。

## 終了コード

- `0`: 正常終了、または閾値未達によるスキップ
- `1`: 設定ファイルの欠落・読み取りエラー、有効な実行対象なし、またはメモリクリーニング処理中のエラー
- `2`: 不明な引数または引数不足

## 使用例

```text
RamCleaner.exe
RamCleaner.exe --config C:\Tools\RamCleaner.ini
```

## 注意事項

- Standby list と Modified page list は、システム応答の低下や一時的なフリーズを起こす可能性があります。
- Modified file cache はディスク I/O を発生させる可能性があります。本番環境では事前に影響を確認してください。
- 対応 OS より古い環境では、Registry cache と Combine memory lists はスキップされます。
- 各種別の NTSTATUS または Win32 エラーは標準エラーへ表示され、他の種別の実行は可能な範囲で継続します。

## ネイティブ統合検証

MSTest は実 Windows APIへ依存しない単体テストと、`NativeIntegration` カテゴリを選択実行できます。CI は両カテゴリを個別に実行した後、全件カバレッジを検証します。

```powershell
dotnet test .\RamCleaner.Tests\RamCleaner.Tests.csproj --filter "TestCategory!=NativeIntegration"
dotnet test .\RamCleaner.Tests\RamCleaner.Tests.csproj --filter "TestCategory=NativeIntegration"
```

通常のCIでは破壊的なネイティブクリーニングを実行しません。安全な実Windows統合テストは `NativeIntegration` カテゴリ、特権の検証は明示確認付きスクリプトで行います。実Windows環境で確認する場合は、管理者権限のPowerShellで次を実行します。

```powershell
dotnet build .\RamCleaner.slnx --configuration Release
powershell -ExecutionPolicy Bypass -File .\scripts\run-native-integration.ps1 `
  -Confirmation "I understand this is an opt-in native integration check"
```

スクリプトは閾値に到達しない設定を使用し、メモリ状態取得と閾値判定のみを検証します。実際のクリーニング種別を有効にする手動検証は、影響範囲を確認した管理者端末でのみ実施してください。

ネイティブ `WorkingSet` 実行経路のみを明示的に検証する場合は、次の確認文字列を指定します。

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\run-native-integration.ps1 `
  -Confirmation "I understand this is an opt-in native integration check" `
  -RunCleaning `
  -CleaningConfirmation "I understand this will run native WorkingSet cleaning"
```

`-RunCleaning` を指定した場合、スクリプトは閾値を無効化し、実際にネイティブ `WorkingSet` 操作を実行します。影響を理解した管理者端末でのみ使用してください。スクリプトはWindows以外では開始時に停止し、破壊的モードには2つの確認文字列が必要です。

## ライセンス

RamCleaner は自由に利用できますが、不具合や損害について作者は責任を負いません。
