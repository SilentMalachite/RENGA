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
        private FontAsset font;

        private string message = "入力待ち";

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

            board = new BoardView(screen.Q("board"));
            session ??= new GameSession(new FoodRandom());
            Render();
        }

        private void Update() => RengaInput.Poll(this);

        public void TryMove(Direction direction)
        {
            if (IsSelectingTail || IsConfirmingRestart || Snapshot.Status != GameStatus.Playing)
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
            if (IsConfirmingRestart || Snapshot.Status != GameStatus.Playing)
                return;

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
            if (IsSelectingTail)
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
                StartGame(new FoodRandom());
        }

        internal void StartGame(IFoodRandom random)
        {
            session = new GameSession(random);
            selectedTail = 0;
            IsConfirmingRestart = false;
            message = "入力待ち";
            Render();
        }

        private void RenderDialog()
        {
            bool ended = Snapshot.Status != GameStatus.Playing;
            screen.Q("overlay").visible = IsConfirmingRestart || ended;
            screen.Q<Label>("dialog-title").text = IsConfirmingRestart
                ? "やり直しますか？"
                : Snapshot.Status == GameStatus.BoardFull ? "盤面クリア！" : "ゲームオーバー";
            screen.Q<Label>("dialog-detail").text = IsConfirmingRestart
                ? "現在の得点と盤面がリセットされます。"
                : $"{message}　得点 {Snapshot.Score}点";
            screen.Q<Label>("dialog-keys").text = IsConfirmingRestart
                ? "Enter  でやり直す　　Esc  で戻る"
                : "R  でやり直す";
        }

        private void Render()
        {
            var state = Snapshot;
            board.Render(state, selectedTail);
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

        private void OnDestroy()
        {
            if (font)
                Destroy(font);
        }
    }
}
