<!-- File: docs/SETUP.md -->
# RemoteKeys セットアップ手順

## 1. ファイアウォールの規則（初回だけ・管理者権限が必要）

スマホからPCのポート8765につなげるようにします。プライベートネットワークだけを許可し、プログラム単位ではなくポート単位で作ります（実行ファイルを移しても規則が壊れないようにするため。仕様9章）。

1. スタートボタンを右クリックし、「ターミナル（管理者）」を開く
2. 次のコマンドを貼り付けて実行する

    New-NetFirewallRule -DisplayName "RemoteKeys (TCP 8765)" -Direction Inbound -Protocol TCP -LocalPort 8765 -Action Allow -Profile Private

3. 確認する（`Enabled` が `True`、`Profile` が `Private` と表示されればよい）

    Get-NetFirewallRule -DisplayName "RemoteKeys (TCP 8765)" | Select-Object DisplayName, Enabled, Profile

- `settings.json` の `Port` を変えた場合は、上の `8765` も同じ番号にして作り直す
- 使うネットワーク（イーサネット、Tailscale）がプライベートとして扱われているかは、次で確かめられる（`NetworkCategory` が `Private` ならよい）

    Get-NetConnectionProfile | Select-Object InterfaceAlias, NetworkCategory

## 2. 実行ファイルの作成と置き場所

リポジトリの最上位（`D:\Project\RemoteKeys`）で次を実行する。動いている場合は、先にトレイの「終了」で終わらせておく。

    dotnet publish src\RemoteKeys -c Release -o "$env:LOCALAPPDATA\Programs\RemoteKeys"

作った `RemoteKeys.exe` を一度起動すると、次からはログオン時に自動で起動する。

## 3. スマホの登録

1. トレイのアイコンを右クリックし、「接続用QRコードを表示」を選ぶ
2. 使うブラウザでQRコードを読み取る（ブラウザごとに登録が必要。仕様9章）
3. 開いたページをブックマークしておく