# .NET 10 マルチターゲット対応レポート

## 現在の状態

- Visual Studio 2022（17.x）を使用するため、.NET 10 対応をいったん保留し、`TSpread/TSpread.csproj` と `TSpread.Tests/TSpread.Tests.csproj` を `net9.0-windows;net48` に変更しました。
- 変更後、Visual Studio でのソリューションビルドは成功しました。テストは未実施です。

## .NET 10 対応時の履歴

## 変更内容

- `TSpread/TSpread.csproj` と `TSpread.Tests/TSpread.Tests.csproj` を SDK スタイルに変換し、`TargetFrameworks` を `net10.0-windows;net48` に設定しました。
- 両プロジェクトで Windows Forms を有効にし、テスト用アプリの `WinExe`、C# 7.3、プロジェクト参照、フォームのデザイナー設定を維持しました。
- ビルドの再実行にあたり、プロジェクトファイルは変更していません。

## 検証状況

- .NET 10 SDK はインストール済みです。SDK を固定する `global.json` は見つかっていません。
- 再実行でも IDE ビルドは .NET SDK `9.0.321` を使用し、`NETSDK1209` で失敗しました。
- `TSpread.Tests.csproj` の検証では、標準ライブラリの型を解決できないエラー (`CS0246`、`CS0518`) が報告されました。
- CLI ビルドはキャンセルされたため、両ターゲットのビルド成功は未確認です。テストは未実施です。

## 次の手順

- IDE で `net10.0-windows` をビルドするには Visual Studio 18.0（Visual Studio 2026）以降を使用してください。Visual Studio 2022 は 17.x です。
- CLI の場合はソリューションのディレクトリで `dotnet --version` が `10.0.x` を示すことを確認し、`dotnet build .\TSpread.sln` を実行してください。