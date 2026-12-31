# RENGAの開発と貢献

## 開発環境

[指定バージョンのUnity](ProjectSettings/ProjectVersion.txt) でリポジトリのルートを開き、Package Managerの依存関係の解決を待ちます。[メインシーン](Assets/Renga/Scenes/Main.unity)を再生するとスコアアタックが始まります。[操作方法](README.md)も参照してください。

| 場所 | 役割 |
| --- | --- |
| [Core](Assets/Renga/Core/) | Unityに依存しないC#のルール。GameSession が1手を処理し、Stage が各面を定義 |
| [Presentation](Assets/Renga/Presentation/) | Input Systemによる入力とUI Toolkitによる盤面・HUDの表示 |
| [Tests](Assets/Renga/Tests/) | ルールの単体テストと入力・表示の統合テスト |
| [WebGLTemplates/RENGA](Assets/WebGLTemplates/RENGA/) | Web版の読み込み画面とゲームの表示領域 |

## テスト

Unityで **Window → General → Test Runner** を開き、次のテストを各タブで実行します。

1. **EditMode** で [Renga.Core.Tests](Assets/Renga/Tests/EditMode/) を実行し、移動、固定、消去、餌、各面のクリア条件などを確認します。
2. **PlayMode** で [Renga.PlayMode.Tests](Assets/Renga/Tests/PlayMode/) を実行し、入力と画面表示の連携を確認します。
3. Consoleのエラーを確認します。表示を変更した場合は、Gameビューのサイズを変えて日本語、盤面、固定範囲の枠を確認してください。

<a id="web-build"></a>
## Web版のビルドと起動

1. Unity Hubで対象Editorに **Web Build Support** モジュールを追加します。導入済みなら省略できます。
2. Unityの **File → Build Profiles** でWebを選び、必要に応じて **Switch Platform** を実行します。Scene Listで `Assets/Renga/Scenes/Main.unity` が先頭の有効なシーンになっていることを確認します。
3. WebのPlayer Settingsでテンプレートが `RENGA`、Compression Formatが `Gzip`、Decompression Fallbackが有効になっていることを確認します。
4. **Build** を選び、リポジトリ直下の `Builds/Web` に出力します。
5. Python 3が使える環境で、リポジトリのルートから次のコマンドを実行します。

```sh
python3 -m http.server 55553 --bind 127.0.0.1 --directory Builds/Web
```

[ローカルのゲーム画面](http://127.0.0.1:55553/)を開いてゲーム内をクリックし、矢印キーでの移動とMキーでのモード選択を確認します。サーバーはターミナルで Ctrl+C を押すと停止できます。

## 変更を提案する

- 不具合の報告には、プレイ環境、モードや面、再現できるキー操作、期待した結果と実際の結果を添えてください。
- ルールや配点の変更は、実装前に目的と影響を相談してください。合意した変更は[仕様](AGENTS.md)と[実装計画](PLAN.md)にも反映します。
- 修正内容に応じて再現テストを追加し、プルリクエストには実行したテストの結果と未確認の環境を記載してください。
- Unityのアセットは対応する `.meta` と一緒に管理します。`Library/`、`Temp/`、`Builds/` などの生成物や無関係な設定変更は含めません。
- 第三者の素材を追加するときは利用条件を確認し、出典とライセンスを[第三者ライセンス一覧](THIRD_PARTY_NOTICES.md)に記録してください。
