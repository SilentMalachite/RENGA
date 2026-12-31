using System.Collections;
using NUnit.Framework;
using Renga.Core;
using Renga.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Renga.PlayMode.Tests
{
    public class RengaIntegrationTests
    {
        private RengaController controller;
        private VisualElement root;
        private VisualElement board;

        [UnitySetUp]
        public IEnumerator LoadMain()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Renga/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("Main");
#endif
            yield return null;
            controller = Object.FindAnyObjectByType<RengaController>();
            root = controller.GetComponent<UIDocument>().rootVisualElement;
            board = root.Q("board");
        }

        [UnityTest]
        public IEnumerator ModeMenu_CancelsRestartsAndAdvances()
        {
            var before = controller.Snapshot;
            controller.OpenModes();
            controller.TryMove(Direction.East);
            controller.BrowseModes(1);
            yield return null;
            Assert.That(root.Q("modes").childCount, Is.EqualTo(6));
            controller.CloseModes(false);
            yield return null;
            Assert.That(controller.Snapshot, Is.SameAs(before));
            controller.OpenModes();
            controller.BrowseModes(1);
            controller.CloseModes(true);
            yield return null;
            var initial = controller.Snapshot;
            controller.TryMove(Direction.North);
            controller.OpenRestartConfirmation();
            controller.ConfirmRestart();
            Assert.That(controller.Snapshot.Foods, Is.EqualTo(initial.Foods));
            Assert.That(controller.Snapshot.Blocks, Is.EquivalentTo(initial.Blocks));
            controller.TryMove(Direction.North);
            for (int i = 0; i < 5; i++)
                controller.TryMove(Direction.East);
            yield return null;
            Assert.That(root.Q<Label>("dialog-title").text, Does.Contain("クリア"));
            controller.AdvanceStage();
            yield return null;
            Assert.That(controller.Mode, Is.EqualTo(Stage.Timed));
            Assert.That(controller.Snapshot.TurnCount, Is.Zero);
            Assert.That(root.Q<Label>("goal").text, Does.Contain("20ターン"));
            Assert.That(root.Q<Label>("progress").text, Does.Contain("残り20手"));
        }

        [Test]
        public void MainScene_Renders72Cells()
        {
            Assert.That(board.childCount, Is.EqualTo(6));
            foreach (var row in board.Children())
                Assert.That(row.childCount, Is.EqualTo(12));
            Assert.That(board.worldBound.width, Is.GreaterThan(0));
            Assert.That(board.contentRect.width, Is.EqualTo(2 * board.contentRect.height).Within(1));
            var cell = board[0][0].worldBound;
            Assert.That(cell.width, Is.GreaterThan(0));
            Assert.That(cell.width, Is.EqualTo(cell.height).Within(1));
            Assert.That(board.Query(className: "head").ToList().Count, Is.EqualTo(1));
            Assert.That(board.Query(className: "body").ToList().Count, Is.EqualTo(2));
            Assert.That(board.Query(className: "food").ToList().Count, Is.EqualTo(2));
        }

        [Test]
        public void HUD_ReflectsInitialState()
        {
            Assert.That(root.Q<Label>("score").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("lines").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("turns").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("length").text, Is.EqualTo("3"));
            Assert.That(root.Q<Label>("available").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("status").text, Is.EqualTo("入力待ち"));
        }

        [Test]
        public void HUD_JapaneseLabelsFitInsideScreen()
        {
            var bounds = root.Q("screen").worldBound;
            var guide = root.Q<Label>(className: "guide");
            Assert.That(guide.worldBound.height, Is.GreaterThan(0));
            Assert.That(guide.worldBound.height, Is.LessThan(guide.resolvedStyle.fontSize * 6));
            foreach (var label in root.Query<Label>().ToList())
            {
                var rect = label.worldBound;
                Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(bounds.xMin), label.text);
                Assert.That(rect.xMax, Is.LessThanOrEqualTo(bounds.xMax), label.text);
                Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(bounds.yMin), label.text);
                Assert.That(rect.yMax, Is.LessThanOrEqualTo(bounds.yMax), label.text);
            }
        }

        [Test]
        public void Board_CellMappingIsCorrect()
        {
            Assert.That(board[0][0].name, Is.EqualTo("cell-0-5"));
            Assert.That(board[5][11].name, Is.EqualTo("cell-11-0"));
            Assert.That(board[0][0].worldBound.y, Is.LessThan(board[5][0].worldBound.y));
            Assert.That(board[3][5].Q(className: "head").ClassListContains("east"), Is.True);
            Assert.That(board[3][4].Q(className: "body"), Is.Not.Null);
            Assert.That(board[3][3].Q(className: "body"), Is.Not.Null);
            foreach (var food in controller.Snapshot.Foods)
                Assert.That(board[5 - food.Y][food.X].Q(className: "food"), Is.Not.Null);
        }

        private sealed class FoodAhead : IFoodRandom
        {
            public int NextIndex(int count) => count == 69 ? 27 : 0;
        }

        [Test]
        public void Board_RendersCandidateThenBlockWithoutRebuildingCells()
        {
            var game = new GameSession(new FoodAhead());
            var grid = new VisualElement();
            var view = new BoardView(grid);
            game.Move(Direction.East);
            view.Render(game.Snapshot);
            var tail = grid[3][3];
            Assert.That(tail.Q(className: "candidate").Q(className: "stripe"), Is.Not.Null);
            game.Deposit();
            view.Render(game.Snapshot);
            Assert.That(grid[3][3], Is.SameAs(tail));
            Assert.That(tail.Q(className: "block"), Is.Not.Null);
            Assert.That(tail.Q(className: "stripe"), Is.Null);
        }

        [Test]
        public void MoveCommand_UpdatesBoardAndHUD()
        {
            controller.StartGame(new FoodAhead());
            controller.TryDeposit();
            Assert.That(root.Q<Label>("status").text, Does.Contain("長さ4"));
            Assert.That(board[3][6].Q(className: "food"), Is.Not.Null);
            controller.TryMove(Direction.East);
            Assert.That(board[5][0].Q(className: "food"), Is.Not.Null);
            Assert.That(board[5][1].Q(className: "food"), Is.Not.Null);
            Assert.That(board[3][6].Q(className: "food"), Is.Null);
            Assert.That(board[3][6].Q(className: "head"), Is.Not.Null);
            Assert.That(board[3][3].Q(className: "candidate"), Is.Not.Null);
            Assert.That(root.Q<Label>("turns").text, Is.EqualTo("1"));
            Assert.That(root.Q<Label>("score").text, Is.EqualTo("10"));
            Assert.That(root.Q<Label>("length").text, Is.EqualTo("4"));
            Assert.That(root.Q<Label>("available").text, Is.EqualTo("1"));
        }

        [Test]
        public void DepositCommand_ReflectsFixedCells()
        {
            controller.StartGame(new FoodAhead());
            controller.TryMove(Direction.East);
            controller.TryDeposit();
            Assert.That(board[3][3].Q(className: "block"), Is.Not.Null);
            Assert.That(board.Q(className: "candidate"), Is.Null);
            Assert.That(root.Q<Label>("available").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("turns").text, Is.EqualTo("2"));
            Assert.That(root.Q<Label>("status").text, Does.Contain("1マス固定"));
        }

        private sealed class ConsecutiveFood : IFoodRandom
        {
            public int NextIndex(int count) => 27;
        }

        [UnityTest]
        public IEnumerator TailPreview_CancelAndConfirmOnlyChangeSelectedCells()
        {
            controller.StartGame(new ConsecutiveFood());
            controller.TryMove(Direction.East);
            controller.TryMove(Direction.East);
            var before = controller.Snapshot;
            controller.TryDeposit();
            controller.AdjustTail(1);
            yield return null;
            Assert.That(root.Q("tail-controls").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(root.Q("move-controls").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(board.Query(className: "preview").ToList().Count, Is.EqualTo(2));
            controller.AdjustTail(-1);
            controller.AdjustTail(-1);
            controller.TryMove(Direction.North);
            controller.OpenRestartConfirmation();
            Assert.That(controller.IsConfirmingRestart, Is.False);
            Assert.That(board[3][3].Q(className: "preview"), Is.Not.Null);
            Assert.That(board[3][4].Q(className: "candidate"), Is.Not.Null);
            Assert.That(controller.Snapshot, Is.SameAs(before));
            controller.CancelDeposit();
            Assert.That(controller.Snapshot, Is.SameAs(before));
            Assert.That(board.Q(className: "preview"), Is.Null);
            Assert.That(root.Q<Label>("status").text, Does.Contain("餌を獲得"));

            controller.TryDeposit();
            controller.AdjustTail(-1);
            controller.TryDeposit();
            Assert.That(controller.IsSelectingTail, Is.False);
            Assert.That(board[3][3].Q(className: "block"), Is.Not.Null);
            Assert.That(board[3][4].Q(className: "candidate"), Is.Not.Null);
            Assert.That(root.Q<Label>("available").text, Is.EqualTo("1"));
            Assert.That(controller.Snapshot.TurnCount, Is.EqualTo(3));
            Assert.That(controller.Snapshot.Score, Is.EqualTo(20));
        }

        private sealed class ColumnFood : IFoodRandom
        {
            // Keep the second food at (11,5) while collecting (6,1)..(6,5) and (7,5).
            private readonly int[] indices = { 18, 67, 26, 37, 48, 59, 59, 0 };
            private int next;
            public int NextIndex(int count) => indices[next++];
        }

        [Test]
        public void MoveCommand_AutoClearsColumnAndUpdatesHUD()
        {
            controller.StartGame(new ColumnFood());
            controller.TryMove(Direction.South);
            controller.TryMove(Direction.South);
            controller.TryMove(Direction.East);
            for (int i = 0; i < 5; i++)
                controller.TryMove(Direction.North);
            controller.TryMove(Direction.East);
            controller.TryMove(Direction.East);
            Assert.That(board.Query(className: "candidate").ToList().Count, Is.EqualTo(6));
            Assert.That(controller.Snapshot.ClearedLineCount, Is.Zero);
            controller.TryMove(Direction.East);
            Assert.That(controller.Snapshot.TurnCount, Is.EqualTo(11));
            Assert.That(root.Q<Label>("length").text, Is.EqualTo("3"));
            Assert.That(board.Q(className: "candidate"), Is.Null);
            Assert.That(board.Q(className: "block"), Is.Null);
            Assert.That(root.Q<Label>("score").text, Is.EqualTo("140"));
            Assert.That(root.Q<Label>("lines").text, Is.EqualTo("1"));
            Assert.That(root.Q<Label>("status").text, Does.Contain("1ライン消去"));
            Assert.That(root.Q<Label>("status").text, Does.Contain("80点"));
            Assert.That(root.Q<Label>("combo").text, Is.EqualTo("1コンボ　×1"));
            Assert.That(root.Q<Label>("combo-time").text, Is.EqualTo("残り 5 ターン"));
            controller.OpenRestartConfirmation();
            controller.CancelRestart();
            Assert.That(controller.Snapshot.ComboTurnsLeft, Is.EqualTo(5));
            controller.TryMove(Direction.South);
            Assert.That(root.Q<Label>("combo-time").text, Is.EqualTo("残り 4 ターン"));
            controller.OpenRestartConfirmation();
            controller.ConfirmRestart();
            Assert.That(controller.Snapshot.ComboCount, Is.Zero);
            Assert.That(root.Q<Label>("combo-time").text, Is.Empty);
            Assert.That(root.Q("combo-bar").ClassListContains("active"), Is.False);
        }

        [UnityTest]
        public IEnumerator Restart_CancelPreservesState()
        {
            controller.StartGame(new FoodAhead());
            controller.TryMove(Direction.East);
            var before = controller.Snapshot;
            controller.OpenRestartConfirmation();
            yield return null;
            Assert.That(root.Q("overlay").visible, Is.True);
            controller.TryDeposit();
            controller.TryMove(Direction.North);
            controller.CancelRestart();
            yield return null;
            Assert.That(root.Q("overlay").visible, Is.False);
            Assert.That(controller.Snapshot, Is.SameAs(before));
            Assert.That(board[3][3].Q(className: "candidate"), Is.Not.Null);
        }

        [Test]
        public void Restart_ConfirmResets()
        {
            controller.StartGame(new FoodAhead());
            controller.TryMove(Direction.East);
            controller.TryDeposit();
            controller.OpenRestartConfirmation();
            controller.ConfirmRestart();
            Assert.That(controller.IsConfirmingRestart, Is.False);
            Assert.That(board.Query(className: "food").ToList().Count, Is.EqualTo(2));
            Assert.That(controller.Snapshot.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(controller.Snapshot.Blocks, Is.Empty);
            Assert.That(board.Q(className: "block"), Is.Null);
            Assert.That(board[3][5].Q(className: "head"), Is.Not.Null);
            Assert.That(root.Q<Label>("score").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("turns").text, Is.EqualTo("0"));
        }

        [Test]
        public void Ended_InputDoesNotChangeBoard()
        {
            controller.StartGame(new FoodAhead());
            for (int i = 0; i < 7; i++)
                controller.TryMove(Direction.East);
            var ended = controller.Snapshot;
            Assert.That(ended.Status, Is.EqualTo(GameStatus.GameOver));
            controller.TryDeposit();
            controller.TryMove(Direction.North);
            controller.OpenRestartConfirmation();
            controller.CancelRestart();
            Assert.That(controller.Snapshot, Is.SameAs(ended));
            Assert.That(board[3][11].Q(className: "head"), Is.Not.Null);
            Assert.That(root.Q<Label>("dialog-title").text, Is.EqualTo("ゲームオーバー"));
            Assert.That(root.Q<Label>("dialog-detail").text, Does.Contain("右の壁に衝突"));
            Assert.That(root.Q<Label>("dialog-detail").text, Does.Contain("10点"));
        }
    }
}
