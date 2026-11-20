# RamCleaner

Windows のメモリとファイルシステムキャッシュをコマンドラインからクリーニングするツールです。管理者権限で実行してください。

## 概要

RamCleaner は、Windows のメモリ使用量を抑えるために、メモリキャッシュや一時的に保持されるシステム資源を対象にクリーニングを行います。

実行ファイルと同じフォルダーにある `RamCleaner.ini` を読み込み、`[Memory]` セクションの設定に従って対象を選択します。

```text
RamCleaner.exe
RamCleaner.exe --config C:\Tools\RamCleaner.ini
```

## ビルド

```powershell
dotnet build
```

## 実行方法

```text
RamCleaner.exe [オプション]
```

- オプションを指定しない場合は、実行ファイルと同じフォルダーにある `RamCleaner.ini` を使用します。
- `--config <path>` を指定すると、別の INI ファイルを使用できます。
- 実行対象は常に INI の `[Memory]` 設定から読み取ります。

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
```

- `true/false`、`yes/no`、`1/0` のいずれも使用できます。
- `UsagePercentThreshold` はメモリ使用率がこの値以上のときだけ実行します。
- `UsedMemoryThreshold` は現在使用中の物理メモリ量がこの値以上のときだけ実行します。
- `ThresholdMode` は `AND` / `OR` を指定できます。
- どちらも `0` の場合は閾値制限なしで実行します。
- 両方を指定した場合は、`AND` なら両方を満たし、`OR` ならどちらか一方でも満たせば実行します。
- 未指定または設定ファイルがない場合は、対応する種別を実行しません。

### 既定の設定

既定の `RamCleaner.ini` では、すべての種別が `false` です。実行対象は、`true` または `yes` にした項目だけです。

## コマンドラインオプション

- `--config <path>`: 使用する INI ファイルを指定します。
- `--help`, `-h`: ヘルプを表示します。

## 終了コード

- `0`: 正常終了、または閾値未達によるスキップ
- `1`: メモリクリーニング処理中のエラー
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

## ライセンス

RamCleaner は自由に利用できますが、不具合や損害について作者は責任を負いません。
