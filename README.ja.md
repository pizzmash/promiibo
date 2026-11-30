# ProMiibo

**純正のNintendo Switch 2 Proコントローラーを、WindowsのUSB NFCリーダーライターとして使うツールです。** 手元のamiiboバックアップを白紙のNTAG215のUIDに合わせて準備し、書き込みから読み戻し照合まで行います。専用リーダーやスマートフォンを用意する必要はありません。

![対応OS: Windows 11 x64](https://img.shields.io/badge/Windows_11-x64-0078D4) ![接続方式: USB](https://img.shields.io/badge/USB-NTAG215-286B57) [![ライセンス: MIT](https://img.shields.io/badge/license-MIT-555555)](LICENSE)

[English](README.md) · **日本語**　|　[使い方](#使い方) · [Windows版の入手](#windows版の入手) · [ソースからビルド](#ソースからビルド) · [開発への参加](CONTRIBUTING.md)

## Windows版の入手

GitHubにログインし、**Windows CLI** の一覧からmainブランチで成功した実行を開きます。**Artifacts** の **ProMiibo-windows-cli** をダウンロードしてください。ZIPとその中の配布用ZIPを順に展開し、同梱の `amiitool` フォルダーと同じ場所にある **ProMiibo.exe** を起動します。[GitHub ActionsでWindows版を入手](https://github.com/pizzmash/promiibo/actions/workflows/windows.yml?query=branch%3Amain)

## 使い方

| 用意するもの | 条件 |
| --- | --- |
| PCとコントローラー | Windows 11 x64、純正の **Nintendo Switch 2 Proコントローラー** 1台、データ転送対応USBケーブル。NFC書き込みはUSB接続のみです。初代Switch Proコントローラーは対象外です。 |
| タグ | 対応する白紙状態の未使用NTAG215を1枚。アプリが書き込み前に白紙状態を確認します。 |
| ファイル | ご自身が正当に利用できる160バイトの結合鍵ファイルと、540バイトのamiibo BIN。どちらも利用者が用意します。 |

> [!IMPORTANT]
> 一度書き込むと、そのタグは選んだamiibo専用になります。永久ロックされる領域があるため、実行前にBINを確認してください。途中で止まった場合は、同じPC・タグ・入力ファイルで保存済みの進捗を確認できます。

1. コントローラーをUSB接続し、**「Check USB」**を押します。鍵とBINを選び、**「Verify files」**で入力データをオフラインで認証します。
2. 白紙タグをコントローラー中央のNFCタッチポイントに置きます。**「Check before writing」**では、タグを変更せずに、そのUID向けのデータを準備できるか確認できます。
3. **「Write amiibo」**を押し、確認画面の内容を読んで実行します。書き込みと読み戻し照合の完了が表示されるまで、タグを動かさないでください。
4. Switch 2の**「設定」→「amiibo」→「オーナーとニックネームの登録」**でタグをかざします。認識だけを確かめたい場合は、Miiの案内が出た時点でキャンセルできます。[任天堂のamiibo操作ガイド](https://support.nintendo.com/jp/switch2/accessory/amiibo/index.html)

![ProMiiboのWindows画面。USB接続状態、鍵とBINの選択欄、NFC操作ボタン、詳細ログを表示](docs/images/promiibo-windows-en.png)

**動作確認の範囲**　純正プロコン2（ファームウェア2.1.4）をUSB接続し、段階別ツールで書き込んだタグ1枚をSwitch 2本体が認識しました。同じ処理をまとめたGUIは合成データで通し試験済みです。新品タグへのGUIでの通し書き込み、オーナー登録の書き戻し、ゲーム内での利用は未検証です。[実機検証の記録](docs/progress.md)

## ソースからビルド

リポジトリのルートで **Windows PowerShell** を開き、次のコマンドを実行します。Windowsの64ビット版.NET Framework 4.xコンパイラーとWindows Runtimeメタデータを使います。

```powershell
# GUIとCLIをビルドし、実機不要のテストを実行
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\test.ps1

# amiitool r2の配布物を検証し、統合テストを実行してZIPを作成
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\package.ps1
```

出力は **`dist/ProMiibo-windows-cli.zip`** です。このZIPにはGUIの `ProMiibo.exe` と検証用の `ProMiibo.Cli.exe` の両方が入っています。パッケージ作成時に検証ツールが手元になければ、上流から取得して固定のSHA-256と照合します。[Windows用の自動ビルド](.github/workflows/windows.yml)でも同じZIPを作成します。

<details>
<summary><strong>CLIで接続と白紙タグを診断する</strong></summary>

展開したZIPのフォルダーで実行します。最初はタグを置かず、最後のコマンドの前に白紙タグを置いてください。いずれもタグの内容は変更しません。

```powershell
.\ProMiibo.Cli.exe scan          # 対象USBデバイスを列挙
.\ProMiibo.Cli.exe probe         # ファームウェア情報を取得
.\ProMiibo.Cli.exe check-blank   # 白紙状態を確認し、2回の読み取り結果を照合
```

コントローラーが見つかってもファームウェア情報を取得できない場合は、USBインターフェース `MI_01` のドライバー表示を確認してください。コマンド通信にはこのインターフェースのWinUSBを使います。診断ログではUID・鍵・タグの中身を伏せています。[実機テストとトラブルシューティング](docs/testing.md)

</details>

## プロジェクトガイド

| 目的 | ドキュメント |
| --- | --- |
| 仕様と調査の根拠を読む | [技術調査](docs/research.md) · [USBプロトコル](docs/protocol.md) |
| 開発に参加する | [設計](docs/architecture.md) · [テストガイド](docs/testing.md) · [コントリビューションガイド](CONTRIBUTING.md) |
| 問題を報告する | [不具合報告テンプレート](.github/ISSUE_TEMPLATE/bug.md) · [実機報告テンプレート](.github/ISSUE_TEMPLATE/hardware.md) · [脆弱性の非公開報告](SECURITY.md) |
| ライセンスを確認する | [MIT License](LICENSE) · [amiitoolなど第三者ソフトウェアの表記](THIRD_PARTY_NOTICES.md) |

ProMiiboは任天堂と提携していない非公式プロジェクトです。鍵やamiiboデータはリポジトリと配布物に含めていません。Issue本文や添付ファイルにも掲載しないでください。
