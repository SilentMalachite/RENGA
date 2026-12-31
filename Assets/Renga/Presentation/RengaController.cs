using Renga.Core;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Renga.PlayMode.Tests")]

namespace Renga.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class RengaController : MonoBehaviour
    {
        private GameSession session;
        private VisualElement screen;
        private BoardView board;
        // UI Toolkit can retain text materials across Main scene reloads.
        private static FontAsset font;

        private string message = "入力待ち";

        private static readonly string[] Goals =
        {
            "スコアアタック", "縦を1列消す", "20ターン以内に2ライン消す",
            "縦と横を各1回消す", "固定3回以内で全ブロックを消す", "餌の補充なしで全ブロックを消す"
        };
        private int menuIndex;
        internal bool IsChoosingMode { get; private set; }
        internal Stage Mode => session.Mode;
        private int selectedTail;
        internal bool IsSelectingTail => selectedTail > 0;
        public bool IsConfirmingRestart { get; private set; }
        public GameSnapshot Snapshot => session.Snapshot;

        private void OnEnable()
        {
            screen = GetComponent<UIDocument>().rootVisualElement.Q("screen");
            // Advanced text can overestimate glyph advances with the dynamic Hiragino font.
            screen.style.unityTextGenerator = TextGeneratorType.Standard;
            if (!font)
            {
#if UNITY_WEBGL
                font = FontAsset.CreateFontAsset(Resources.Load<Font>("ZenMaruGothic-Medium"));
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                font = FontAsset.CreateFontAsset("Yu Gothic", "Medium", 64);
#else
                font = FontAsset.CreateFontAsset("Hiragino Sans", "W5", 64);
#endif
            }
            if (font)
                screen.style.unityFontDefinition = FontDefinition.FromSDFFont(font);

            var menu = screen.Q("modes");
            for (int i = 0; i < Goals.Length; i++)
                ((Label)menu[i]).text = i == 0 ? Goals[i] : $"{i:00}　{Goals[i]}";
            board = new BoardView(screen.Q("board"));
            session ??= new GameSession(new FoodRandom());
            Render();
        }

        private void Update() => RengaInput.Poll(this);

        public void TryMove(Direction direction)
        {
            if (IsChoosingMode || IsSelectingTail || IsConfirmingRestart || Snapshot.Status != GameStatus.Playing)
                return;

            var result = session.Move(direction);
            if (result.Outcome == TurnOutcome.Ignored)
                return;

            message = result.Outcome switch
            {
                TurnOutcome.Collision => CollisionMessage(direction, result.Collision),
                TurnOutcome.BoardFilled => "盤面クリア！",
                _ when result.ClearedLines > 0 => LineMessage(result),
                TurnOutcome.Grew => $"餌を獲得 ＋{result.ScoreDelta}点",
                _ => "入力待ち"
            };
            Render();
        }

        private static string LineMessage(TurnResult result)
        {
            string food = result.Outcome == TurnOutcome.Grew ? "餌と" : "";
            return $"{food}{result.ClearedLines}ライン消去 ＋{result.ScoreDelta}点";
        }

        private static string CollisionMessage(Direction direction, CollisionReason reason)
        {
            string side = direction switch
            {
                Direction.North => "上",
                Direction.East => "右",
                Direction.South => "下",
                _ => "左"
            };
            string obstacle = reason switch
            {
                CollisionReason.Boundary => "壁",
                CollisionReason.Block => "ブロック",
                _ => "胴体"
            };
            return $"{side}の{obstacle}に衝突";
        }

        public void TryDeposit()
        {
            if (IsChoosingMode || IsConfirmingRestart || Snapshot.Status != GameStatus.Playing)
                return;

            if (session.DepositLimitReached)
            {
                message = "固定は3回まで";
                Render();
                return;
            }

            if (!IsSelectingTail && session.AvailableTail > 1)
            {
                selectedTail = session.AvailableTail;
                Render();
                return;
            }

            int count = IsSelectingTail ? selectedTail : session.AvailableTail;
            selectedTail = 0;
            var result = session.Deposit(count);
            if (result.Outcome == TurnOutcome.Ignored)
                message = "長さ4から固定可能";
            else if (result.ClearedLines > 0)
                message = LineMessage(result);
            else
                message = $"{count}マス固定";
            Render();
        }

        internal void AdjustTail(int delta)
        {
            if (!IsSelectingTail)
                return;
            selectedTail = Mathf.Clamp(selectedTail + delta, 1, session.AvailableTail);
            Render();
        }

        internal void CancelDeposit()
        {
            selectedTail = 0;
            Render();
        }

        public void OpenRestartConfirmation()
        {
            if (IsSelectingTail || IsChoosingMode)
                return;
            IsConfirmingRestart = true;
            RenderDialog();
        }

        public void CancelRestart()
        {
            IsConfirmingRestart = false;
            RenderDialog();
        }

        public void ConfirmRestart()
        {
            if (IsConfirmingRestart)
                StartSession(new GameSession(Mode));
        }

        internal void OpenModes()
        {
            if (IsSelectingTail || IsConfirmingRestart)
                return;
            menuIndex = (int)Mode;
            IsChoosingMode = true;
            RenderDialog();
        }

        internal void BrowseModes(int delta)
        {
            menuIndex = (menuIndex + delta + Goals.Length) % Goals.Length;
            RenderDialog();
        }

        internal void CloseModes(bool start)
        {
            IsChoosingMode = false;
            if (start)
                StartSession(new GameSession((Stage)menuIndex));
            else
                RenderDialog();
        }

        internal void AdvanceStage()
        {
            if (Snapshot.Status != GameStatus.StageCleared)
                return;
            if (Mode == Stage.LastFood)
                OpenModes();
            else
                StartSession(new GameSession(Mode + 1));
        }

        internal void StartGame(IFoodRandom random) => StartSession(new GameSession(random));

        private void StartSession(GameSession game)
        {
            session = game;
            selectedTail = 0;
            IsConfirmingRestart = false;
            message = "入力待ち";
            Render();
        }

        private string Progress() => Mode switch
        {
            Stage.Timed => $"{Snapshot.ClearedLineCount}/2 本　残り{20 - Snapshot.TurnCount}手",
            Stage.BothAxes => $"縦 {session.ColumnsCleared}　横 {session.RowsCleared}",
            Stage.LimitedDeposits => $"固定 {session.Deposits}/3　残り{Snapshot.Blocks.Count}個",
            Stage.LastFood => $"残り{Snapshot.Blocks.Count}個",
            _ => ""
        };

        private void RenderDialog()
        {
            var status = Snapshot.Status;
            screen.Q("overlay").visible = IsChoosingMode || IsConfirmingRestart || status != GameStatus.Playing;
            screen.Q("dialog").EnableInClassList("choosing", IsChoosingMode);
            var title = screen.Q<Label>("dialog-title");
            var detail = screen.Q<Label>("dialog-detail");
            var keys = screen.Q<Label>("dialog-keys");
            if (IsChoosingMode)
            {
                title.text = "モード選択";
                detail.text = "選んだモードを最初から始めます";
                keys.text = "↑ ↓  選択　 Enter  開始　 Esc  戻る";
                var menu = screen.Q("modes");
                for (int i = 0; i < Goals.Length; i++)
                    menu[i].EnableInClassList("chosen", i == menuIndex);
                return;
            }
            if (IsConfirmingRestart)
            {
                title.text = "やり直しますか？";
                detail.text = "現在の得点と盤面がリセットされます。";
                keys.text = "Enter  でやり直す　　Esc  で戻る";
                return;
            }
            bool clear = status == GameStatus.StageCleared;
            title.text = status switch
            {
                GameStatus.StageCleared => Mode == Stage.LastFood ? "最終ステージクリア！" : "ステージクリア！",
                GameStatus.StageFailed => "チャレンジ終了",
                GameStatus.BoardFull => "盤面クリア！",
                _ => "ゲームオーバー"
            };
            detail.text = clear ? $"{Snapshot.TurnCount}ターン　得点 {Snapshot.Score}点"
                : status == GameStatus.StageFailed ? (Mode == Stage.Timed ? "20ターン経過しました" : "餌と尾を使い切りました")
                : $"{message}　得点 {Snapshot.Score}点";
            keys.text = clear ? (Mode == Stage.LastFood ? "Enter  モード選択　 R  再挑戦" : "Enter  次の面　 R  再挑戦　 M  選択")
                : "R  やり直す　 M  モード選択";
        }

        private void Render()
        {
            var state = Snapshot;
            board.Render(state, selectedTail);
            screen.Q<Label>("goal").text = Mode == Stage.ScoreAttack
                ? Goals[0] : $"{(int)Mode:00}　{Goals[(int)Mode]}";
            screen.Q<Label>("progress").text = Progress();
            screen.EnableInClassList("selecting", IsSelectingTail);
            screen.Q<Label>("score").text = state.Score.ToString();
            bool active = state.ComboTurnsLeft > 0;
            screen.Q("combo-bar").EnableInClassList("active", active);
            screen.Q<Label>("combo").text = active
                ? $"{state.ComboCount}コンボ　×{state.ComboMultiplier:0.#}"
                : "5ターン以内に続けて消すとコンボ";
            screen.Q<Label>("combo-time").text = active ? $"残り {state.ComboTurnsLeft} ターン" : "";
            screen.Q<Label>("lines").text = state.ClearedLineCount.ToString();
            screen.Q<Label>("turns").text = state.TurnCount.ToString();
            screen.Q<Label>("length").text = state.Snake.Count.ToString();
            screen.Q<Label>("available").text = session.AvailableTail.ToString();
            screen.Q<Label>("status").text = IsSelectingTail
                ? $"尾を{selectedTail}マス固定" : message;
            RenderDialog();
        }

        private void OnApplicationQuit()
        {
            if (font)
                Destroy(font);
        }
    }
}
