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

        [Test]
        public void MainScene_Renders144Cells()
        {
            Assert.That(board.childCount, Is.EqualTo(12));
            foreach (var row in board.Children())
                Assert.That(row.childCount, Is.EqualTo(12));
            Assert.That(board.worldBound.width, Is.GreaterThan(0));
            Assert.That(board.worldBound.width, Is.EqualTo(board.worldBound.height).Within(1));
            Assert.That(board.Query(className: "head").ToList().Count, Is.EqualTo(1));
            Assert.That(board.Query(className: "body").ToList().Count, Is.EqualTo(2));
            Assert.That(board.Query(className: "food").ToList().Count, Is.EqualTo(1));
        }

        [Test]
        public void HUD_ReflectsInitialState()
        {
            Assert.That(root.Q<Label>("score").text, Is.EqualTo("0"));
            Assert.That(root.Q<Label>("rows").text, Is.EqualTo("0"));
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
            Assert.That(board[0][0].name, Is.EqualTo("cell-0-11"));
            Assert.That(board[11][11].name, Is.EqualTo("cell-11-0"));
            Assert.That(board[0][0].worldBound.y, Is.LessThan(board[11][0].worldBound.y));
            Assert.That(board[6][5].Q(className: "head").ClassListContains("east"), Is.True);
            Assert.That(board[6][4].Q(className: "body"), Is.Not.Null);
            Assert.That(board[6][3].Q(className: "body"), Is.Not.Null);
            var food = controller.Snapshot.Food.Value;
            Assert.That(board[11 - food.Y][food.X].Q(className: "food"), Is.Not.Null);
        }

        private sealed class FoodAhead : IFoodRandom
        {
            public int NextIndex(int count) => count == 141 ? 63 : 0;
        }

        [Test]
        public void Board_RendersCandidateThenBlockWithoutRebuildingCells()
        {
            var game = new GameSession(new FoodAhead());
            var grid = new VisualElement();
            var view = new BoardView(grid);
            game.Move(Direction.East);
            view.Render(game.Snapshot);
            var tail = grid[6][3];
            Assert.That(tail.Q(className: "candidate").Q(className: "stripe"), Is.Not.Null);
            game.Deposit();
            view.Render(game.Snapshot);
            Assert.That(grid[6][3], Is.SameAs(tail));
            Assert.That(tail.Q(className: "block"), Is.Not.Null);
            Assert.That(tail.Q(className: "stripe"), Is.Null);
        }
    }
}
