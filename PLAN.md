# RENGA Implementation Plan — Unity 6 / v0.1

> 実装担当者へ：AGENTS.mdを先に読み、各タスクをチェックボックスで追跡する。利用可能なら superpowers:executing-plans を使用し、タスク単位でテスト・差分レビューを行う。サブエージェントはユーザーが許可した場合のみ使用する。

**Goal:** 伸びた尾と固定ブロックで縦横のラインを消して得点を稼ぐオリジナルのターン制2DゲームRENGAの初版を完成させる。

**Architecture:** Unity非依存のCoreに盤面・ルール・得点を閉じ込め、Unity側の入力・UIはCoreへコマンドを渡して状態を描画する。Coreの決定論的テストを先に整え、UIとEditorの検証を後から積み上げる。

**Tech Stack:** Unity 6（6000.x）、C#、2D URP、Runtime UI Toolkit、Input System、Unity Test Framework、Git、利用可能な場合はUnity CLI / Unity Pipeline。

**Spec:** AGENTS.md（特に第4節）。ゲームの仕様はAGENTS.mdを正本とする。

## 全体制約

- 12×6、初期蛇長3、餌2、四方向移動、ターン制（入力ごとに1操作）。末尾から固定する数を選び、頭から最低3マスを残す。
- 移動・固定直後に頭から4マス目以降の尾と固定ブロックで横12マス・縦6マスのラインを同時消去。重力なし。餌10点、横h行・縦v列で(160×h＋80×v)×(h＋v)点にコンボ倍率を掛ける。
- スコアアタックを初期モードとし、M12でステージ選択を追加。macOS先行、Windowsを意識。クラウド、広告、課金、ランキング、セーブ、時間制、音必須の演出を追加しない。
- CoreはUnityEngine非依存。データと描画を分離。外部依存を増やさない。
- 既存ゲームの固有素材・レベル等は持ち込まず、原創の幾何学的UIを実装する。
- 開始時にユーザーの未コミット変更を確認。プロジェクト作成・パッケージ追加・ライセンス同意等は許可を得る。完了したチェックだけにチェックを入れる。

## ファイル構成（新規・既存の状況に合わせて作成）

```text
RENGA/
  AGENTS.md
  PLAN.md
  Assets/
    Renga/
      Core/
        Renga.Core.asmdef
        Cell.cs
        GameTypes.cs
        GameSession.cs
        FoodRandom.cs
      Presentation/
        Renga.Presentation.asmdef
        RengaController.cs
        BoardView.cs
        RengaInput.cs
        UI/
          Renga.uxml
          Renga.uss
          RengaPanelSettings.asset
      Scenes/
        Main.unity
      Tests/
        EditMode/
          Renga.Core.Tests.asmdef
          GameSessionTests.cs
        PlayMode/
          Renga.PlayMode.Tests.asmdef
          RengaIntegrationTests.cs
  Packages/
  ProjectSettings/
  .gitignore
```

Unityが生成する.metaは対応するファイルとともに管理する。asmdef参照はCore←Presentation、Core←Core.Tests、Presentation/Core←PlayMode.Testsとする。Presentationとテスト用assemblyから必要なパッケージのassemblyを参照する。主要ファイル名を変更する場合は計画との対応を記録する。

## Coreのインターフェース契約

以下は実装時に維持する公開契約。Unityの言語バージョンにより同等な構文を使用してよい。

```csharp
namespace Renga.Core
{
    public enum Direction { North, East, South, West }
    public enum GameStatus { Playing, GameOver, BoardFull }
    public enum TurnOutcome { Moved, Grew, Deposited, Ignored, Collision, BoardFilled }
    public enum CollisionReason { None, Boundary, Block, Body }

    // 値等価な座標型。XとYは読み取り専用。
    public readonly struct Cell : System.IEquatable<Cell>
    {
        // public Cell(int x, int y)
        // public int X { get; }
        // public int Y { get; }
        // Equals / GetHashCode を実装する。
    }

    public interface IFoodRandom
    {
        int NextIndex(int count); // 0 <= 戻り値 < count。count > 0の場合のみ呼ぶ
    }

    // TurnResult: Outcome, Collision, ClearedLines, ScoreDelta (読み取り専用)
    // GameSnapshot: Width, Height, Snake (頭→尾), Blocks, Foods (IReadOnlyList<Cell>),
    //   Heading, Score, ClearedLineCount, TurnCount, ComboCount, ComboTurnsLeft, ComboMultiplier, Status, Collision (読み取り専用)
    // GameSession:
    //   public GameSession(IFoodRandom random)
    //   public GameSnapshot Snapshot { get; }
    //   public TurnResult Move(Direction direction)
    //   public TurnResult Deposit()
}
```

GameSessionは生成時に標準の新規ゲームを開始。リスタートは新しいGameSessionの生成で行う。テスト用の任意状態はCore assembly内部の検証付き初期化手段で構築し、テストassemblyにのみInternalsVisibleToで公開する。公開APIから任意状態を変更する裏口は作らない。長さ3以上、蛇の連続性と重複なし、座標範囲、ブロック・餌との非重複を検証する。スナップショットはコピーまたは変更不能なコレクションとして渡す。インデックス選択前に空きセルをy昇順、次いでx昇順に列挙して同じシードで再現できるようにする。

## 検証の共通手順

プロジェクトルートで適用。使用中のUnity CLI/パッケージ版で各コマンドのhelpを確認し、公式スキルの指示を優先する。

```bash
git status --short
unity --version
unity status --until-ready
unity command console status --caller plugin --skill unity-pipeline
unity command test run --mode editor --caller plugin --skill unity-pipeline
unity command test run --mode playmode --async-tests true --caller plugin --skill unity-pipeline
unity command test status --detail failures --caller plugin --skill unity-pipeline
```

テスト前に必要なら `unity recompile` を実行して成功を確認する。Play Modeテストは完了までstatusを確認する。接続できない場合はUnity Test Runner GUIで検証可能だが、直接接続が不成功であることは報告し、ユーザーが同意するまでは別Editorを起動するなどの代替操作を勝手に行わない。コンソールの既存ログを消去しない。結果は各タスク末尾に実績として記録する。

---

## M0 — プロジェクト基盤

**成果:** Unity 6の空プロジェクトでCore、Presentation、テストassemblyがコンパイルできる。

**Files:** AGENTS.md、PLAN.md、.gitignore、Packages/manifest.json（パッケージ管理経由）、ProjectSettings/ProjectVersion.txt（Unity生成）、各asmdef。

- [x] 既存プロジェクトの有無、Unity Editor版、作業対象ルート、Gitの状態を確認する。新規ならUnity HubでRENGAの2D URPプロジェクトを作成する案を提示し、許可後に作成する。既存ならその版・設定を尊重する。
- [x] 公式Input SystemとTest Frameworkの有無・対応バージョンを確認し、必要なものを許可後にPackage Managerまたは公式CLIで追加する。
- [x] 直接操作が必要なら、公式Unity Pipelineの導入許可を得てインストールし、対象Editorがreadyになることを確認する。
- [x] Assets/Renga以下のディレクトリとasmdefを作成する。CoreはNo Engine Referencesを有効化し、テストassemblyを正しく分類する。
- [x] 健全性テストとしてEdit Modeで単純なNUnit Assertが実行できることを確認する。不要になった仮テストは次のタスクでルールテストに置き換える。
- [x] Unity生成物がGit対象外、Assetsと.metaが対象内であることを確認。復元点を確保し、許可があればコミットする。

**受入条件:** コンパイルエラー0、Edit Modeテスト実行可能、利用Unity版が記録済み。

**実績:** 2026-12-31 環境確認済み。既存のRENGAルートでUnity 6000.7.0f1（URP 2D 17.7.0）、Input System 6.7.0、Test Framework 1.9.0、Pipeline 1.2.0を確認。Unity CLI 1.4.0で対象Editorはready。コンパイル失敗なし、エラー0件、既存のMetalシェーダー警告1件（PathTracing.hlsl:244）。

同日、Gitを初期化し、既存プロジェクトをローカルに保存（387aaf1）。4つのasmdefを作成し、一時コードで全4 DLLの生成とPlay Modeの参照確認（1/1成功）を検証。一時コード削除後の再コンパイル成功、Edit ModeのAssemblySmokeTestsは1/1成功、コンソールエラー0件。空のCore・Presentation・Play Modeは実装までUnityがコンパイルを省略するため、削除直後に警告3件。生成物の除外、.metaの対応、参照方向を確認。M1で健全性テストをルールテストに置き換える。

## M1 — 盤面と新規ゲーム

**Files:** Cell.cs、GameTypes.cs、GameSession.cs、FoodRandom.cs、GameSessionTests.cs。

**Interfaces:** Cellの値等価、IFoodRandom、GameSnapshot、GameSessionのコンストラクターとSnapshot。

- [x] 以下のテストを記述し、未実装で失敗することを確認する。
  - NewGame_HasExpectedInitialState: 12×6、蛇(5,2),(4,2),(3,2)、東、餌2、固定0、得点0、消去0、ターン0、Playing。
  - Food_NeverOverlapsOccupiedCells: 空き69マスを順番に選ばせ、盤面内かつ蛇と重複しないこと。
  - Snapshot_CannotMutateSession: 取得した状態を通じて内部の蛇・ブロックを変更できないこと。
  - Cell_ValueEquality: 同じ座標の値等価と辞書/集合の重複排除。
- [x] 最小実装。空き候補は以下の順で列挙する。SnakeはList<Cell>、BlocksはHashSet<Cell>等で管理し公開時に保護する。

```text
for y = 0..5:
  for x = 0..11:
    if (x,y) is reachable from head and not in Snake, Blocks or Foods:
      add to freeCells
while Foods.Count < 2 and freeCells.Count > 0:
  index = random.NextIndex(freeCells.Count)
  add freeCells[index] to Foods
  remove freeCells[index] from freeCells
```

- [x] 上記テストを実行し全件成功させる。初期状態の3セル、餌2、成長・固定に必要な不変条件を確認する。
- [x] 差分レビュー・実績更新。許可があればコミット。

**受入条件:** 新規ゲームの状態が再現可能で、UIなしで検証できる。

**実績:** 2026-12-31 M0の健全性テストをGameSessionTestsに置換。実装前はIFoodRandom未定義（CS0246）でテストのコンパイルが失敗。実装後は再コンパイル成功、Edit Mode全4件成功。初期状態、変更前の空き141マスすべての選択順、スナップショットの変更防止、座標の値等価を確認。最終コンソールはエラー・警告とも0件。CoreのUnity非依存、変更範囲、.metaの対応をレビュー済み。

## M2 — 移動、成長、衝突

**Files:** GameSession.cs、GameTypes.cs、GameSessionTests.cs。

**Interfaces:** Move(Direction) → TurnResult、Status、Collision、ScoreDelta。

- [x] 失敗するテストを書く。すべてそれぞれ初期状態または妥当なテスト用状態から開始する。

| テスト | 事前状態 / 操作 | 期待 |
|---|---|---|
| Move_UpdatesSnakeAndTurn | 初期状態、餌は進行先以外、東 | 頭(6,2)、尾(4,2)、長3、ターン1 |
| Move_RejectsReverse | 初期状態、西 | Ignored、全状態不変 |
| Food_GrowsAndScores | 餌(6,2)、東 | 長4、+10点、ターン1、空きへ新しい餌 |
| Collision_Boundary | 頭(11,2)、東 | GameOver、Boundary、盤面・ターン・向き・得点保持 |
| Collision_Block | 初期頭の北(5,3)に固定ブロック、北 | GameOver、Block、移動なし |
| Collision_Body | 蛇[(5,2),(5,1),(4,1),(4,2),(4,3)]、北向きで西 | GameOver、Body |
| Move_AllowsVacatingTail | 蛇[(5,2),(5,1),(4,1),(4,2)]、北向き、西、餌は別 | 頭(4,2)、重複なし、長4 |
| BoardFull_EndsWhenNoFoodSpace | 蛇が盤面を1セル（隣接餌）以外すべて占有する妥当な経路、餌へ移動 | BoardFull、餌なし、+10、ターン+1 |
| Ended_IgnoresCommands | 終了後にMove | Ignored、不変 |

- [x] 逆入力・終端を最初に処理し、移動先の衝突判定を更新前に実施する。

```text
if status != Playing or direction == opposite(heading): return Ignored
target = head + directionVector
growing = food == target
if target outside board: return collision(Boundary)
if target in blocks: return collision(Block)
if target in snake and not (not growing and target == tail):
    return collision(Body)
insert target as head
if not growing: remove last
heading = direction
turnCount++
if growing: score += 10
if growing and board is full: return BoardFilled without food
resolve lines using tail and blocks
if growing: spawn food from free cells after clearing
return outcome with delta
```

- [x] 全Edit Modeテストを再実行し、成長・自動消去がない移動では蛇長一定、失敗時のスナップショットが規定どおりであることを確認する。
- [x] 差分レビュー・実績更新。許可があればコミット。

**受入条件:** フレーム時間やUnity参照なしで、移動・成長・すべての衝突規則が確定する。

**実績:** 2026-12-31 実装前にM2の9件が未実装で失敗し、M1の4件は成功。実装後は再コンパイルとEdit Mode全13件が成功。最終コンソールはエラー・警告とも0件。逆入力、退く尾への移動、成長と再配置、3種の衝突時の状態保持、満杯クリアと終了後の入力を確認。テスト用初期化の検証と公開範囲、CoreのUnity非依存、差分をレビュー済み。

## M3 — 胴体固定とライン消去

**Files:** GameSession.cs、GameTypes.cs、GameSessionTests.cs。

**Interfaces:** Deposit() → TurnResult。前タスクのSnapshot契約を利用する。

- [x] 以下のテストを追加し、未実装の段階で失敗を確認する。

| テスト | 事前状態 / 操作 | 期待 |
|---|---|---|
| Deposit_KeepsFirstThree | 長7、Space相当 | 先頭3・向き保持、尾側4セル固定、1ターン、得点不変 |
| Deposit_MinLengthIgnored | 長3、Deposit | Ignored、ターン・盤面不変 |
| Deposit_FoodUnchanged | 長4以上、固定後も餌に到達可能 | 餌位置不変 |
| Clear_OneFullRow | 固定済み(0..10,0)、蛇[(11,3),(11,2),(11,1),(11,0)] | Depositで行0が空に、+160、ライン数+1 |
| Clear_TwoRowsTogether | 固定済みx=0..10のy=0,1、蛇[(11,4),(11,3),(11,2),(11,1),(11,0)] | 2行同時に消去、+640、ライン数+2、1ターン |
| Clear_FullColumns | 固定で縦1列または2列を完成 | 80点または320点、1ターン |
| Clear_CrossingLinesTogether | 固定で縦横各1本を完成 | 交差を含む17マスを消去、480点、2ライン |
| Clear_NoGravity | 上記1行テストに固定セル(0,2)追加 | (0,2)はその場、(0,1)へ移動しない |
| Clear_SnakeAndFoodAreNotBlocks | 行が先頭3マスの一部・餌を含めて埋まる | 消去なし |
| Clear_IncompleteRowStays | 1セル以上空きが残る行 | 固定ブロックを保持 |
| Deposit_EndedIgnored | 終了状態でDeposit | Ignored、全状態不変 |

- [x] 実装は移動または固定→全行・全列の判定→同時消去→加点を1アクションにまとめる。

```text
if status != Playing or snake.Count <= 3: return Ignored
for each cell in snake after first three: blocks.Add(cell)
remove those tail cells from snake
# Shared with successful moves
eligible = blocks plus snake cells after the first three
rows = all y where every x is eligible
columns = all x where every y is eligible
if any tail cell is on a completed line:
    convert the tail from the first such cell onward to blocks
remove each block where its y is in rows or its x is in columns
lines = rows.Count + columns.Count
linePoints = (160 * rows.Count + 80 * columns.Count) * lines * comboMultiplier
score += scoreDelta
clearedLineCount += lines
turnCount++
return Deposited with cleared lines and score delta
```

- [x] Edit Mode全件を実行。固定候補だけが固定化され、餌と残した蛇が影響を受けないことを確認する。
- [x] 差分レビュー・実績更新。許可があればコミット。

**受入条件:** 蛇を配置手段とする独自ループがCoreだけで完結する。

**実績:** 2026-12-31 固定処理の実装前に新規9件と固定の確認を追加した盤面満杯テスト1件の失敗を確認。実装後は再コンパイル成功、Edit Mode全22件成功、最終コンソールのエラー・警告とも0件。先頭3マスと餌の保持、固定後の衝突、1行100点・2行同時400点、落下なし、移動・衝突後の消去行数保持を確認。差分レビューで重大な問題なし。

## M4 — Unity画面と描画

**Files:** RengaController.cs、BoardView.cs、Renga.uxml、Renga.uss、RengaPanelSettings.asset、Main.unity、RengaIntegrationTests.cs。

**Interfaces:** BoardView.Render(GameSnapshot snapshot)、RengaControllerはGameSessionを保持し読み取り専用の現在状態を公開する。

- [x] UI Toolkitで日本語のHUD（得点、消去ライン数、ターン、蛇長、固定可能数、状態、操作ヒント）と中央の盤面コンテナを定義する。盤面は6行×12列とし、各セルを正方形に保つ。
- [x] BoardViewは72個のセルを初期構築し、各セルのクラスをsnapshotで更新する。描画は上の行からy=5→0、x=0→11。ヘッド方向マーカー、保持胴体、固定候補、餌、ブロック、空きの状態を区別する。
- [x] RengaControllerの初期化でGameSessionを生成し、描画を1回呼ぶ。スナップショット以外から盤面を推論しない。
- [x] Play Modeテストに MainScene_Renders72Cells、HUD_ReflectsInitialState、Board_CellMappingIsCorrect を追加し、初期状態と座標原点を確認する。Coreのテストも再実行する。
- [x] Unity EditorでMainシーンにUIDocumentとPanelSettings、RengaControllerを接続し、シーンを保存する。1280×720とウィンドウリサイズで文字・盤面が見切れないこと、日本語文字が欠けないことを確認する。
- [x] 差分レビュー・実績更新。許可があればコミット。

**受入条件:** Unity上に正しい初期盤面・HUDが表示され、固定候補を色以外でも識別できる。

**実績:** 2026-12-31 MainシーンにUIDocument、RengaPanelSettings、RengaControllerを接続。Renga.tssでUnity標準テーマを読み込み、OSの日本語フォントを使用（フォント同梱なし）。初回のPlay Modeでレイアウト2件が失敗。PanelSettingsの参照をシーンに保存し直し、Edit Mode 22/22、Play Mode 4/4成功。固定候補の斜線と固定後の描画更新も検証。最終コンソールはエラー・警告とも0件。macOSのGameビューで1280×720と639×377の盤面・日本語HUDを確認。Windowsは未確認。操作はM5で接続。

**M4 表示修正:** macOSでヒラギノ使用時に日本語の文字間隔と折り返しが崩れる現象を再現。画面内の文字描画をStandardに指定し、説明文の高さと全ラベルの表示範囲を確認する回帰テストを追加。Edit Mode 22/22、Play Mode 5/5成功。726×468と2560×1440で表示を確認し、再生し直しても正常。最終コンソールのエラー・警告は0件。

## M5 — 入力・終了・リスタート

**Files:** RengaInput.cs、RengaController.cs、BoardView.cs、Renga.uxml、Renga.uss、RengaIntegrationTests.cs。

**Interfaces:** RengaController.TryMove(Direction)、TryDeposit()、OpenRestartConfirmation()、ConfirmRestart()、CancelRestart()。入力アダプターはControllerを呼び、複数キー同時入力の優先順位を固定する。

- [x] Input Systemの押下エッジを利用。例えばKeyboard.currentのwasPressedThisFrameで矢印/WASD/Space/R/Enter/Escを読み、1フレーム最大1コマンドとする。キーの優先順位は確認中Enter→Esc、それ以外R→Space→北→東→南→西。同一方向の別キー同時押しも1操作とする。フォーカス喪失中はゲーム入力を処理しない。
- [x] Controllerに入力処理を集約し、ルール適用後にモデルを再描画する。無効な固定、餌取得、ライン消去、衝突理由は状態ラベルに分かりやすく示す。時間だけでモデルを変更しない。
- [x] GameOver/BoardFullは終了表示とスコアを出し、移動・固定を受理しない。Rで確認を開く。確認中はEnter/Escだけを処理し、確定時は新しいGameSessionを作り描画、キャンセル時は状態保持。
- [x] Play Mode統合テスト MoveCommand_UpdatesBoardAndHUD、DepositCommand_ReflectsFixedCells、Restart_CancelPreservesState、Restart_ConfirmResets、Ended_InputDoesNotChangeBoard を追加して検証する。Coreを含めた全テストを実行。
- [x] 実際のキーボードで単発押下、無入力10秒、長押し2秒、逆方向、Space、R/Esc/Enterを確認する。無入力・長押しで不要な追加ターンが発生しないことを記録する。
- [x] 差分レビュー・実績更新。許可があればコミット。

**受入条件:** 一連のゲームプレイが開始から終了・再開までキーボードで完結する。

**実績:** 2026-12-31 Input System、状態表示、終了・再開確認を実装。既存のBoardViewを再利用。Edit Mode 22/22、Play Mode 10/10成功。macOSのGameビューでOS経由のキー操作を自動実行。無入力10秒以上で0ターン、逆方向・長さ3の固定と下キー約2秒長押しを続けて計1ターン。単発移動、餌取得（10点）、Space固定、R確認中の入力抑止、Esc復帰、壁衝突、RとEnterでの初期化を確認。盤面満杯はCoreで検証し、実プレイでの到達は未確認。最終コンソールのエラー・警告は0件。差分レビュー済み。

**盤面変更:** ユーザー承認により12列×6行（72マス）に変更。初期位置は頭(5,2)、胴(4,2)、尾(3,2)。正方形の各マスと横12マスの消去条件を維持。上下端の衝突を追加検証し、Edit Mode 24/24、Play Mode 10/10成功。テスト後のシーン復元中に再生を開始したため一度復元エラーが発生。Mainを開き直しEdit Mode再実行と復元完了後に再生し、表示・北への移動・再開を確認。最終コンソールのエラー・警告は0件。

**縦横のライン消去:** ユーザー承認により縦6マスの消去と同時消去の得点計算を追加。実装前は新規3件が失敗し、実装後はEdit Mode 27/27、Play Mode 11/11成功。交差時に17マスを消して2ライン・300点となり、他のブロックは残ることを確認。統合テストでは餌6個の60点に縦1列の50点を加え、HUDが110点・1ラインになることを確認。Gameビューで遊び方と消去ライン数を確認。最終コンソールのエラー・警告は0件。

**尾の自動消去:** 移動後、先頭3マスを除く尾を固定ブロックと合わせて判定。分断時は最初の消去位置から先の残りを固定。満杯クリアを優先し、通常は消去後に餌を再配置。Edit Mode 30/30、Play Mode 11/11成功。尾とブロックの混合、切断、退く末尾の除外、餌と横消去の同時加点、Spaceなしの縦消去とHUDを確認。Gameビューで遊び方を確認し、最終コンソールのエラー・警告は0件。

## M6 — 初版の遊びやすさ・ビルド・最終検証

**Files:** Main.unity、Renga.uxml、Renga.uss、BoardView.cs、ビルド設定、PLAN.md（実績）。

- [x] 3回以上のプレイを行い、少なくとも移動→餌→成長→固定がつながることを確認する。ライン消去は決定論的なCore/統合テストでも必ず確認する。操作や固定候補を理解しにくい場合は仕様を変えず表示で改善する。
- [x] 画面サイズ、フォーカス復帰、色の識別、方向マーカー、日本語の表示、音なしで全情報が得られることを確認する。演出は短い視覚フィードバックに限定し、ターン規則に影響させない。
- [x] 全Edit Mode・Play Modeテストを実行し結果を記録する。コンソールに未解決の例外やコンパイルエラーがないことを確認する。
- [x] Mainシーンをビルド対象に登録する。許可のあるローカル出力先でmacOSビルドを作り起動する。署名・配布・外部公開は行わない。
- [x] Windowsについては手元の対応Editorモジュールと環境で可能な場合だけビルド・実機動作を検証する。未導入モジュールの無断追加はしない。未検証なら明記。
- [x] Git差分、.meta、生成物の除外、不要な仮コード、追加パッケージ、ライセンス情報を点検する。成果と既知の問題を日本語で報告する。
- [x] PLAN.mdに各タスクの検証実績を残し、許可があれば初版のコミットを作成する。

**受入条件:** AGENTS.md第7節に適合。macOSで操作可能なv0.1ビルド、テスト結果と未検証事項の明示。

**実績:** 2026-12-31 RENGA v0.1。Mainのみを起動シーンに設定し、初期1280×720、リサイズ可能なウィンドウ、識別子com.DefaultCompany.RENGAに変更。尾の開始位置とSpaceの説明を更新。最初の説明文は高さテストで失敗したため、凡例に分けて修正。Edit Mode 30/30、修正後のPlay Mode 11/11成功。最終Editorコンソールにエラーなし。

- macOSのUnity Editorで3回、コントローラーを通して移動、餌取得、成長、固定を実行。餌(3,1)、(8,0)、(5,5)でそれぞれ4、6、4ターン、10点、長さ3、固定1を確認。縦横と自動消去はテストで確認。日本語、頭の向き、尾の斜線、固定の形状を音なしで確認。フォーカスを外して戻すまで0ターンを保持し、右入力で1ターンに進んだ。
- Builds/macOS/RENGA.app（Apple Silicon）とBuilds/Windows/RENGA.exe（x64）をローカルビルド。エラーは両方0。既存のcom.unity.ai.inferenceのシェーダー警告はmacOS 145件、Windows 258件。macOSで起動し、Player.logでMetalの1280×720描画開始を確認。画面操作ツールが変更前の識別子を参照したため、単体アプリの表示とキー操作は未確認。Windows実機は未検証。
- Git差分、Assetsと.meta、生成物の除外、テスト用コードの分離を確認。追加パッケージなし。図形は自作、UIはUnity標準テーマ、文字はOSのヒラギノまたは游ゴシックを参照。外部フォントファイル・画像・音源の同梱なし。配布用署名・公開なし。M6のローカルコミットは1542e7c。

---

## M7 — Web版の実装・ビルド・ローカル検証

- [x] 12×6のルールとキー操作を維持し、PCブラウザで画面に合わせて表示する。Web用テンプレートと日本語フォントを追加。
- [x] WebGLを選択したEditorでEdit Mode・Play Modeを実行。
- [x] MainからWeb版をビルドし、ローカルHTTPで日本語HUD、盤面、リサイズ、操作、再開を確認。
- [x] 差分、生成物、ライセンスとエラーを確認。外部公開なし。

**実績** 2026-12-31、Edit Mode 30/30、Play Mode 11/11成功。Webビルド成功（18,760,452バイト、エラー0件、既存のcom.unity.ai.inferenceのシェーダー警告153件）。Unityコンソールの現在のエラーは0件。

macOSのChrome 159（ヘッドレス）で1280×720と800×500を確認。日本語・蛇・餌・12×6盤面を表示し、待機中の静止、矢印とWASD系の移動、長押しで1ターン、餌で10点、Spaceで尾1マスを固定、RとEscで復帰、Enterで初期化、壁衝突後の再開を検証。ブラウザエラーなし。App UIの既定設定を自動生成する警告あり。ライン消去はUnityテストで検証。別ブラウザ、モバイル、外部配信は未検証。

**M7 警告修正（2026-12-31）** ゲームで使っていない `com.unity.ai.inference` 2.6.1をUnity Package Managerで削除。依存先の `com.unity.dt.app-ui` 2.3.3も外れた。AI Assistant本体は維持。オプションのAsset Knowledgeを有効にすると推論パッケージが再度必要になる。

Edit Mode 30/30、Play Mode 11/11成功。Web再ビルドは16,681,036バイト、警告・エラーともに0件。Unity EditorとmacOSのChrome 159（ヘッドレス）でも警告・エラー0件。日本語表示、リサイズ、待機、長押し、餌取得、尾の固定、再開確認とキャンセル、壁衝突後の再開を確認。差分レビュー済み。デスクトップ版は今回再ビルドしていない。

**再現手順** Unity 6000.7.0f1のWebでMainを選び、テンプレートRENGA、Gzip、Decompression Fallback有効で `Builds/Web` に出力する。ルートから `python3 -m http.server 55553 --bind 127.0.0.1 --directory Builds/Web` を実行し、http://127.0.0.1:55553/ を開く。

**フォント** [Zen Maru Gothic Medium](https://github.com/google/fonts/tree/main/ofl/zenmarugothic)（Copyright 2021 The Zen Maru Gothic Project Authors、SIL OFL 1.1）を無改変で使用。Resourcesに配置するため、デスクトップ版を再ビルドする際にも含まれる。利用条件は `Assets/StreamingAssets/ZenMaruGothic-OFL.txt` に同梱。

---

## M8 — 尾の部分固定とプレビュー

- [x] GameSession.Deposit(count)で末尾から指定数を固定。範囲外の入力では状態を保持する。全固定と自動消去のルールは維持。
- [x] 固定可能数が2以上ならSpaceで全選択し、盤面とHUDに反映。左右またはA/Dで調整、SpaceまたはEnterで確定、Escで取消。候補1マスは従来どおり即固定。
- [x] Edit Mode・Play Mode、Webビルド、Chromeでのプレビュー・取消・確定と差分レビュー。

**実績** 2026-12-31、Edit Mode 31/31、Play Mode 12/12成功。Webビルドは16,680,842バイト。Unity、ビルド、Chrome 159の警告・エラーは0件。Chromeで餌3個を取得し、選択数を3→2→1→2と変更。移動とRの抑止、Escで選択前と同じ表示に復帰、Enterで末尾2マスのみ固定、残り1マスをSpaceで即固定する動作を確認。デスクトップ版は未ビルド。

---

## M9 — 餌を2個配置

- [x] 初期化・再開時に重複のない餌2個を配置し、盤面に表示。どちらも10点、成長は1マス。
- [x] 食べなかった餌は移動させず、消去後に不足分のみ補充。残り1マスでは餌1個で続行し、満杯時は従来どおりクリア。
- [x] Edit Mode・Play Mode、Webビルド、Chromeでの取得・補充・部分固定・再開と差分レビュー。

**実績** 2026-12-31、Edit Mode 32/32、Play Mode 12/12成功。Webビルド16,704,701バイト。Unity・ビルド・Chrome 159の警告とエラーは0件。Chromeで餌を3回取得し、もう1個の位置保持と補充、部分固定、取消、再開後の2個表示を確認。初回は検証スクリプトが固定ブロックを餌と誤認したため、餌の色で判定して再実行し成功。満杯判定はCoreで検証。デスクトップ版は未ビルド。

---

## M10 — 連続消去コンボ

- [x] 移動と固定の得点処理を共通化。5ターン以内の再消去でライン得点に1→1.5→2→3→5倍を適用。5倍が上限。餌の得点は常に10点。
- [x] 同時消去は1回。消去のない有効な5ターン経過で終了。盤面下にコンボ数・倍率・残りターンを表示。
- [x] 期限の境界、倍率上限、同時消去、餌との合算、無効操作、再開、HUDを検証。Webビルド・Chrome確認と差分レビュー。

**実績** 2026-12-31、Edit Mode 36/36、Play Mode 12/12成功。Webビルド16,706,697バイト。Unity、ビルド、Chrome 159で警告・エラー0件。Coreで6連続消去と5・6ターン目の倍率差を確認。Chromeで餌6個と縦1ラインで110点、1コンボ・残り5ターンの表示、再開取消で維持、再開確定で初期化を確認。2コンボ以上はCoreテストで検証。デスクトップ版は未ビルド。

---

## M11 — 得点バランスと餌の到達性

- [x] 横160点、縦80点に変更。餌10点、同時消去とコンボの倍率は維持。遊び方と得点テストを更新。
- [x] 頭から幅優先探索して餌の候補を絞る。移動・固定後も経路を再確認し、到達できる餌は保持。補充できなくても満杯と混同しない。
- [x] 閉鎖区画、固定による通路の遮断、置き場所不足、得点と既存ルールのテスト、Webビルド、Chromeでの動作と差分を確認。

**実績** 2026-12-31、Edit Mode 39/39、Play Mode 12/12成功。Webビルド16,686,865バイト。Unity、ビルド、Chrome 159で警告・エラー0件。Play Modeで餌6個と縦1列の140点を確認。Chromeで6回の取得後に経路と餌の保持を確認し、さらに餌と縦1列を同時に消して合計150点、コンボ表示と再開を確認。固定による孤立はCoreで検証。デスクトップ版は未ビルド。

---

## M12 — ステージクリアモード

- [x] Coreに固定配置、再現可能な餌、方向別の消去回数、固定回数、クリア・失敗判定を追加。全5面の目標はAGENTS.md参照。
- [x] Mキーで選択、Escで復帰。HUDに目標・進捗、終了時に再挑戦・次の面を表示。スコアアタックを維持。
- [x] 5面の解答、20手目の境界、4回目の固定禁止、餌の制限、モード切替と再開、Web版の操作、差分を検証。

**実績** 2026-12-31、Mでモードを選択する全5面を追加。第3面はユーザー合意により縦横を各1回消す。初期テストの第2・4面の手順を修正し、シーン再読込時の描画例外は日本語フォントを実行中共有して終了時に破棄する変更で解消。Edit Mode 47/47、Play Mode 13/13成功。Webビルド16,688,394バイト。Unity、ビルド、Chrome 159で最終警告・エラー0件。Chromeで5面すべてを順にクリアし、選択取消、再挑戦、次面への遷移、最終面から選択画面を経てスコアアタックへ戻る操作を確認。デスクトップ版は未ビルド。

---

## M12 デスクトップ版の再ビルド

**実績** Web版と同じMainシーンから、macOS（Apple Silicon）版を `Builds/M12/macOS/RENGA.app`、Windows（x64）版を `Builds/M12/Windows/RENGA.exe` に出力。両方のBuildReportで警告・エラー0件。ステージ処理とフォントライセンスの同梱、既存Web版のビルドファイルが変更されていないことを確認。macOSは起動とMetalの1280×720描画開始まで確認。Macビルド時のEditorログにはGameAssembly.dSYMが見つからずUnity Cloud Diagnosticsへのシンボル送信に失敗した記録あり。Windows実機での起動、両版の手動プレイ、テストスイートの再実行は未実施。

---

## GitHub公開準備

**実績** M12の動作確認後、[README](README.md)、[開発ガイド](CONTRIBUTING.md)、[変更履歴](CHANGELOG.md)、不具合報告・プルリクエスト用テンプレートを追加。独自部分に[Apache License 2.0](LICENSE)を採用し、同梱フォントとUnityテンプレートの出典・利用条件を[第三者ライセンス一覧](THIRD_PARTY_NOTICES.md)に記載。ゲーム本体の変更や外部公開は行っていない。

---

## v0.1 公開

**実績** 2026-12-31、[GitHub Releases](https://github.com/SilentMalachite/RENGA/releases/tag/v0.1) にmacOS（Apple Silicon）版、Windows（x64）版とSHA256SUMS.txtを公開。3ファイルのSHA-256がGitHub側と一致。展開後のmacOS版のアドホック署名を確認。Developer ID署名・公証、Windows実機検証は未実施。[GitHub Pages](https://silentmalachite.github.io/RENGA/) は gh-pages ブランチから配信。Chrome 159で公開版の全5面を操作し、クリア画面はローカル版と一致。ブラウザーの警告・エラー0件。

---

## 初版後に検討する機能（現時点では実装対象外）

- ターンのUndo。
- 盤面サイズや難易度の選択、目標ライン数、追加のチャレンジ。
- 効果音・BGM・カラーテーマ、タッチ操作、ゲームパッド対応。
- Windows向け実機検証や配布。いずれも初版が成立してから優先順位を決める。

## 初回ハンドオフ

CodexでUnityプロジェクトのルートを開き、次のように依頼する。

> AGENTS.mdとPLAN.mdを読んでください。まずM0の環境確認だけを行い、既存プロジェクト、Unityのバージョン、必要なパッケージ、Git、Unity Editor接続の状態を報告してください。環境変更が必要なら先に承認を求めてください。準備完了後はM1から一つずつ実装し、各マイルストーンのテスト結果と差分を報告してください。ユーザーの確認なしに全マイルストーンを一括実装しないでください。

## 進捗記録

| マイルストーン | 状態 |
|---|---|
| M0 基盤 | 完了（c20fa40） |
| M1 盤面・初期化 | 完了（6e2c0a4） |
| M2 移動・成長・衝突 | 完了（1cbfb4d） |
| M3 固定・ライン消去 | 完了（fb6e0a7） |
| M4 UI表示 | 完了（47c0902） |
| M5 入力・終了・再開 | 完了（288752a） |
| M6 ビルド・検証 | ビルド済み・単体操作未確認（1542e7c） |
| M7 Web版 | 完了（02ed4e5、警告修正 bf09298） |
| M8 部分固定・プレビュー | 完了（0d837a1） |
| M9 餌2個 | 完了（078270a） |
| M10 連続消去コンボ | 完了（2c300ff） |
| M11 得点調整・餌の到達性 | 完了（6faa648） |
| M12 ステージモード | 完了（61c10ea） |
