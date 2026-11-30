# ProMiibo

純正Nintendo Switch 2 ProコントローラーでNTAG215を読み書きすることを目指す、Windows 11 x64向けの非公式プロジェクトです。任天堂との提携関係はありません。正当に利用できるデータのみを対象とします。

Windows版にはGUIと検証用CLIがあります。コントローラー列挙、ファームウェア照会、NFC状態照会を実装しています。USB実機1台（ファームウェア2.1.4）で両方の照会に対する応答を確認しました。未使用タグの135ページ読み取り、通常ページ06への書き込みと復元を実機で確認しました。通常領域126ページを書き込んだ状態でSwitch 2は「amiiboではありません。」と表示しました。復元後は全540バイトの読み戻しが試験前と一致しました。BLEでのNFC通信と最終設定後のamiibo利用は未検証です。GUIではファイル検証、白紙タグに合わせた書き込み前の照合、通常ページの可逆試験が利用できます。

## Windows画面からの操作

配布ZIPをすべて展開し、ProMiibo.exeを起動します。鍵と正当に入手した540バイトのBINを選び「ファイルを検証」を押してください。「書き込み前の照合」はUSB接続と白紙タグが必要です。対象UIDで再認証し、タグへの変更なしで結果を表示します。「白紙タグで書き込み試験」は通常ページ06への実書き込みと復元を伴います。

## 初回の実機確認

ソース一式がある場合は、純正コントローラー1台をデータ転送対応USBケーブルで直結し、タグを離した状態で次を実行してください。ペアリングやボタン操作は不要です。

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1
powershell -ExecutionPolicy Bypass -File .\scripts\hardware-test.ps1
```

配布用CLIのZIPを使用する場合は展開し、PowerShellで以下を実行します。

```powershell
.\ProMiibo.Cli.exe scan
.\ProMiibo.Cli.exe status
```

scanはWindows上に存在するUSBデバイスからVID 057E・PID 2069を探します。statusはファームウェア照会が成功した場合にNFC状態を照会します。コマンド通信にはMI_01のWinUSBドライバーが必要です。初回は現在のドライバー構成で取得した結果を共有してください。スクリプトで生成したlogs内のログには、コマンド、応答ヘッダー、時刻、エラーが記録されます。

## ファイル検証とビルド

verifyは利用者が指定する鍵・540バイトのダンプと配布ZIP同梱のWindows版amiitool r2を使って、タグに触れずにファイルを検証します。書式とUIDチェックバイトを確認し、amiitoolの認証結果を表示します。復号データは保存しません。鍵とダンプは利用者が用意します。

```powershell
.\dist\ProMiibo.Cli.exe verify "D:\private\key_retail.bin" "D:\private\tag.bin"
powershell -ExecutionPolicy Bypass -File .\scripts\test.ps1
```

ビルドにはWindowsの64ビット.NET Framework 4.xコンパイラーを使います。出力先はdistです。[調査結果](docs/research.md)・[進捗](docs/progress.md)・[実機検証項目](docs/testing.md)も参照してください。

Switch 2 Proコントローラーは、Switch 2本体との有線通信中もamiiboを利用できます。WindowsでのUSB状態照会は9回とも同じ応答でした。現在はUSBでのNFC初期化とタグ探索手順の特定を優先しています。BLE広告の検出は任意です。[任天堂の機種別案内](https://support.nintendo.com/jp/switch2/accessory/controller/pro-controller/index.html)

USBでタグ探索を試すには、未使用のNTAG215をコントローラー中央のロゴに当てたまま、PowerShellで `.\dist\ProMiibo.Cli.exe discover` を実行してください。

読み取り検証用の `inspect` は、タグ検出後に135ページの読み取りを要求し、UIDの一致とメモリ構造を確認します。UIDと読み取ったページ内容は保存しません。USB接続の実機でamiibo 1個から540バイトを取得し、UIDとチェックバイトを照合しました。未使用タグは検出できましたが、ページ読み取りは状態07 48で停止しました。

未使用タグの実験では `inspect-blank` を使います。amiibo用パスワードを使用しない読み取りを指定し、同じ135ページを要求します。

ファームウェア2.1.4で、未使用タグの135ページの読み取りに成功しました。`check-blank` はタグ探索と読み取りを2回行い、内容の一致、ロック・保護設定、ユーザー領域が空の形式と一致するかを確認します。タグは変更しません。

`probe-prepare` は未使用タグのUIDを指定し、ページ03の読み取り結果と前後の全ページの一致を確認します。

`test-page06` は未使用タグ専用の実書き込み試験です。通常ページ06の4バイトを書き換えて全体を検証し、元に戻して再照合します。単一ページは復元後に全540バイトが一致しました。2ページを対象とする `test-pages06-07` も実機で復元後に全540バイトが一致しました。中断した場合は、同じPCと同じタグで再実行して復旧状態を確認します。[実機試験手順](docs/testing.md)
