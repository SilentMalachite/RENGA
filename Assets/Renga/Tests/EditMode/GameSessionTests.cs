using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Renga.Core.Tests
{
    public class GameSessionTests
    {
        private sealed class FixedRandom : IFoodRandom
        {
            private readonly int index;

            public List<int> Counts { get; } = new List<int>();

            public FixedRandom(int index) => this.index = index;

            public int NextIndex(int count)
            {
                Counts.Add(count);
                return Counts.Count == 1 ? index : 0;
            }
        }

        private static void Play(GameSession game, string moves)
        {
            foreach (char key in moves)
            {
                var result = key == ' ' ? game.Deposit() : game.Move(key switch
                {
                    'w' => Direction.North, 's' => Direction.South,
                    'a' => Direction.West, 'd' => Direction.East,
                    _ => throw new ArgumentException(nameof(moves))
                });
                Assert.That(result.Outcome, Is.Not.EqualTo(TurnOutcome.Collision), moves);
                Assert.That(result.Outcome, Is.Not.EqualTo(TurnOutcome.Ignored), moves);
            }
        }

        [TestCase(Stage.Column, "wddddd")]
        [TestCase(Stage.Timed, "dddsdddw")]
        [TestCase(Stage.BothAxes, "dddwawawaa")]
        [TestCase(Stage.LimitedDeposits, "ddds saaaaw wwwddddw")]
        [TestCase(Stage.LastFood, "sddwwwddds")]
        public void Stage_WinningRouteStopsInput(Stage mode, string moves)
        {
            var game = new GameSession(mode);
            Assert.That(game.Snapshot.Foods.Count, Is.EqualTo(2));
            Play(game, moves);
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.StageCleared));
            if (mode == Stage.BothAxes)
            {
                Assert.That(game.ColumnsCleared, Is.EqualTo(1));
                Assert.That(game.RowsCleared, Is.EqualTo(1));
            }
            if (mode == Stage.LimitedDeposits || mode == Stage.LastFood)
                Assert.That(game.Snapshot.Blocks, Is.Empty);
            AssertIgnored(game, Direction.North);
            AssertDepositIgnored(game);
        }

        [Test]
        public void TimedStage_LastTurnCanWinOrExpire()
        {
            var game = new GameSession(Stage.Timed);
            Play(game, "dddw" + "wasdwasd" + "sasd" + "dddw");
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(20));
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.StageCleared));
            game = new GameSession(Stage.Timed);
            Play(game, "wasdwasdwasdwasdwasd");
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.StageFailed));
            AssertIgnored(game, Direction.North);
        }

        [Test]
        public void LimitedStage_RejectsFourthDeposit()
        {
            var game = new GameSession(Stage.LimitedDeposits);
            Play(game, "ddd ssaaaaw wwwdd ddddw");
            Assert.That(game.Deposits, Is.EqualTo(3));
            Assert.That(game.AvailableTail, Is.GreaterThan(0));
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.Playing));
            AssertDepositIgnored(game);
        }

        [Test]
        public void LastFoodStage_DoesNotReplaceEatenFood()
        {
            var game = new GameSession(Stage.LastFood);
            Play(game, "sd");
            Assert.That(game.Snapshot.Foods.Count, Is.EqualTo(1));
            Play(game, " dww");
            Assert.That(game.Snapshot.Foods.Count, Is.EqualTo(1));
            Play(game, "wd ");
            Assert.That(game.Snapshot.Foods, Is.Empty);
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.StageFailed));
        }

        [Test]
        public void NewGame_HasExpectedInitialState()
        {
            var state = new GameSession(new FixedRandom(0)).Snapshot;

            Assert.That(state.Width, Is.EqualTo(12));
            Assert.That(state.Height, Is.EqualTo(6));
            Assert.That(state.Snake, Is.EqualTo(new[] { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2) }));
            Assert.That(state.Heading, Is.EqualTo(Direction.East));
            Assert.That(state.Blocks, Is.Empty);
            Assert.That(state.Foods, Is.EqualTo(new[] { new Cell(0, 0), new Cell(1, 0) }));
            Assert.That(state.Score, Is.Zero);
            Assert.That(state.ClearedLineCount, Is.Zero);
            Assert.That(state.TurnCount, Is.Zero);
            Assert.That(state.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(state.Collision, Is.EqualTo(CollisionReason.None));
        }

        [Test]
        public void Food_NeverOverlapsOccupiedCells()
        {
            for (int index = 0; index < 69; index++)
            {
                var random = new FixedRandom(index);
                var state = new GameSession(random).Snapshot;
                Assert.That(random.Counts, Is.EqualTo(new[] { 69, 68 }));
                Assert.That(state.Foods.Count, Is.EqualTo(2));
                Assert.That(state.Foods[1], Is.EqualTo(new Cell(index == 0 ? 1 : 0, 0)));
                // The initial snake occupies row-major positions 27 through 29.
                int position = index < 27 ? index : index + 3;
                Assert.That(state.Foods[0], Is.EqualTo(new Cell(position % 12, position / 12)), $"Index {index}");
            }
        }

        [Test]
        public void Food_ExcludesSealedCornerAndKeepsReachableFood()
        {
            var blocks = new[] { new Cell(1, 0), new Cell(0, 1) };
            var game = new GameSession(new FixedRandom(0), InitialSnake, Direction.East, new Cell(6, 2), blocks);
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(6, 2), new Cell(2, 0) }));
            game.Move(Direction.East);
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(2, 0), new Cell(3, 0) }));
        }

        [Test]
        public void Food_DepositClosesTailRouteAndRelocatesOnlyIsolatedFood()
        {
            var snake = new[] { new Cell(1, 1), new Cell(2, 1), new Cell(2, 0), new Cell(1, 0) };
            var blocks = new[] { new Cell(0, 1) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.West, new Cell(0, 0), blocks);
            var before = game.Snapshot;
            Assert.That(before.Foods, Is.EqualTo(new[] { new Cell(0, 0), new Cell(3, 0) }));
            game.Deposit();
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(3, 0), new Cell(4, 0) }));
            Assert.That(game.Snapshot.Score, Is.Zero);
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
        }

        [Test]
        public void Food_OnlyReachableCellThenDeadEndDoesNotAwardBoardFull()
        {
            var snake = new[] { new Cell(1, 0), new Cell(2, 0), new Cell(3, 0) };
            var blocks = new[] { new Cell(0, 1), new Cell(1, 1) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.West, new Cell(0, 0), blocks);
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(0, 0) }));
            var result = game.Move(Direction.West);
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Grew));
            Assert.That(game.Snapshot.Foods, Is.Empty);
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.Playing));
            AssertCollision(game, Direction.North, CollisionReason.Block);
        }

        [Test]
        public void Snapshot_CannotMutateSession()
        {
            var session = new GameSession(new FixedRandom(0));
            var state = session.Snapshot;
            if (state.Snake is IList<Cell> snake)
                Assert.Throws<NotSupportedException>(() => snake[0] = new Cell(1, 1));
            if (state.Foods is IList<Cell> foods)
                Assert.Throws<NotSupportedException>(() => foods[0] = new Cell(1, 1));
            if (state.Blocks is ICollection<Cell> blocks)
                Assert.Throws<NotSupportedException>(() => blocks.Add(new Cell(2, 2)));

            Assert.That(session.Snapshot.Snake[0], Is.EqualTo(new Cell(5, 2)));
            Assert.That(session.Snapshot.Blocks, Is.Empty);
        }

        [Test]
        public void Cell_ValueEquality()
        {
            var cell = new Cell(2, 7);
            Assert.That(cell.X, Is.EqualTo(2));
            Assert.That(cell.Y, Is.EqualTo(7));
            var cells = new HashSet<Cell> { cell, new Cell(2, 7), new Cell(2, 6), new Cell(3, 7) };
            Assert.That(cells.Count, Is.EqualTo(3));
            Assert.That(cells.Contains(new Cell(2, 7)), Is.True);
        }

        private static readonly Cell[] InitialSnake = { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2) };

        [Test]
        public void Move_UpdatesSnakeAndTurn()
        {
            var game = new GameSession(new FixedRandom(0));
            var before = game.Snapshot;
            var result = game.Move(Direction.East);

            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Moved));
            Assert.That(result.ScoreDelta, Is.Zero);
            Assert.That(game.Snapshot.Snake, Is.EqualTo(new[] { new Cell(6, 2), new Cell(5, 2), new Cell(4, 2) }));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(before.Foods));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            Assert.That(before.Snake, Is.EqualTo(InitialSnake));
            Assert.That(game.Move(Direction.South).Outcome, Is.EqualTo(TurnOutcome.Moved));
            Assert.That(game.Snapshot.Snake[0], Is.EqualTo(new Cell(6, 1)));
            Assert.That(game.Snapshot.Heading, Is.EqualTo(Direction.South));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(2));
        }

        private static void AssertIgnored(GameSession game, Direction direction)
        {
            var before = game.Snapshot;
            var result = game.Move(direction);
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Ignored));
            Assert.That(result.ScoreDelta, Is.Zero);
            Assert.That(game.Snapshot, Is.SameAs(before));
        }

        [Test]
        public void Move_RejectsReverse()
        {
            var game = new GameSession(new FixedRandom(0));
            AssertIgnored(game, Direction.West);
            game.Move(Direction.North);
            AssertIgnored(game, Direction.South);
        }

        [Test]
        public void Food_GrowsAndScores()
        {
            var game = new GameSession(new FoodRandom(42), InitialSnake, Direction.East, new Cell(6, 2));
            var result = game.Move(Direction.East);
            var state = game.Snapshot;
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Grew));
            Assert.That(result.ScoreDelta, Is.EqualTo(10));
            Assert.That(state.Score, Is.EqualTo(10));
            Assert.That(state.TurnCount, Is.EqualTo(1));
            Assert.That(state.Snake, Is.EqualTo(new[] { new Cell(6, 2), new Cell(5, 2), new Cell(4, 2), new Cell(3, 2) }));
            Assert.That(state.Foods.Count, Is.EqualTo(2));
            Assert.That(state.Foods, Is.Unique);
            foreach (var food in state.Foods)
                Assert.That(state.Snake, Has.No.Member(food));
            Assert.That(state.Status, Is.EqualTo(GameStatus.Playing));
        }

        [Test]
        public void Food_EatingSecondPreservesFirstAndRefillsOnlyOne()
        {
            var random = new FixedRandom(27);
            var game = new GameSession(random, InitialSnake, Direction.East, new Cell(11, 5));
            var before = game.Snapshot;
            Assert.That(before.Foods[1], Is.EqualTo(new Cell(6, 2)));
            var result = game.Move(Direction.East);
            Assert.That(result.ScoreDelta, Is.EqualTo(10));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(11, 5), new Cell(0, 0) }));
            Assert.That(before.Foods[1], Is.EqualTo(new Cell(6, 2)));
            game.Deposit();
            game.Move(Direction.North);
            Assert.That(random.Counts, Is.EqualTo(new[] { 68, 67 }));
        }

        private static void AssertCollision(GameSession game, Direction direction, CollisionReason reason)
        {
            var before = game.Snapshot;
            var result = game.Move(direction);
            var after = game.Snapshot;
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Collision));
            Assert.That(result.Collision, Is.EqualTo(reason));
            Assert.That(result.ScoreDelta, Is.Zero);
            Assert.That(after.Status, Is.EqualTo(GameStatus.GameOver));
            Assert.That(after.Collision, Is.EqualTo(reason));
            Assert.That(after.Snake, Is.EqualTo(before.Snake));
            Assert.That(after.Blocks, Is.EquivalentTo(before.Blocks));
            Assert.That(after.Heading, Is.EqualTo(before.Heading));
            Assert.That(after.Foods, Is.EqualTo(before.Foods));
            Assert.That(after.Score, Is.EqualTo(before.Score));
            Assert.That(after.TurnCount, Is.EqualTo(before.TurnCount));
            Assert.That(before.Status, Is.EqualTo(GameStatus.Playing));
        }

        [Test]
        public void Collision_Boundary()
        {
            var game = new GameSession(new FoodRandom(42), InitialSnake, Direction.East, new Cell(6, 2));
            for (int i = 0; i < 6; i++)
                game.Move(Direction.East);
            Assert.That(game.Snapshot.Snake[0], Is.EqualTo(new Cell(11, 2)));
            AssertCollision(game, Direction.East, CollisionReason.Boundary);
        }

        [TestCase(Direction.North, 3, 5)]
        [TestCase(Direction.South, 2, 0)]
        public void Collision_VerticalBoundary(Direction direction, int steps, int edge)
        {
            var game = new GameSession(new FixedRandom(0));
            for (int i = 0; i < steps; i++)
                Assert.That(game.Move(direction).Outcome, Is.EqualTo(TurnOutcome.Moved));
            Assert.That(game.Snapshot.Snake[0], Is.EqualTo(new Cell(5, edge)));
            AssertCollision(game, direction, CollisionReason.Boundary);
        }

        [Test]
        public void Collision_Block()
        {
            var game = new GameSession(new FixedRandom(0), InitialSnake, Direction.East, new Cell(0, 0),
                new[] { new Cell(5, 3) });
            AssertCollision(game, Direction.North, CollisionReason.Block);
        }

        [Test]
        public void Collision_Body()
        {
            var snake = new[] { new Cell(5, 2), new Cell(5, 1), new Cell(4, 1), new Cell(4, 2), new Cell(4, 3) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(0, 0));
            AssertCollision(game, Direction.West, CollisionReason.Body);
        }

        [Test]
        public void Move_AllowsVacatingTail()
        {
            var snake = new[] { new Cell(5, 2), new Cell(5, 1), new Cell(4, 1), new Cell(4, 2) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(0, 0));
            Assert.That(game.Move(Direction.West).Outcome, Is.EqualTo(TurnOutcome.Moved));
            Assert.That(game.Snapshot.Snake, Is.EqualTo(new[] { snake[3], snake[0], snake[1], snake[2] }));
        }

        [Test]
        public void BoardFull_EndsWhenNoFoodSpace()
        {
            var snake = new List<Cell>();
            for (int y = 0; y < 6; y++)
                for (int x = 0; x < 12; x++)
                    snake.Add(new Cell(y % 2 == 0 ? x : 11 - x, y));

            var food = snake[0];
            snake.RemoveAt(0);
            var game = new GameSession(new FixedRandom(0), snake, Direction.West, food);
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { food }));
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.Playing));
            var result = game.Move(Direction.West);
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.BoardFilled));
            Assert.That(result.ScoreDelta, Is.EqualTo(10));
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.BoardFull));
            Assert.That(game.Snapshot.Snake.Count, Is.EqualTo(72));
            Assert.That(game.Snapshot.Foods, Is.Empty);
            Assert.That(game.Snapshot.Score, Is.EqualTo(10));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            AssertIgnored(game, Direction.North);
            AssertDepositIgnored(game);
        }

        [Test]
        public void Ended_IgnoresCommands()
        {
            var game = new GameSession(new FixedRandom(0));
            for (int i = 0; i < 7; i++)
                game.Move(Direction.East);
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.GameOver));
            AssertIgnored(game, Direction.North);
        }

        [Test]
        public void Move_MixedColumnClearsAndDetachedTailBecomesBlocks()
        {
            var snake = new[] { new Cell(4, 2), new Cell(3, 2), new Cell(2, 2),
                new Cell(1, 2), new Cell(1, 1), new Cell(0, 1) };
            var blocks = new[] { new Cell(2, 0), new Cell(2, 1), new Cell(2, 3), new Cell(2, 4), new Cell(2, 5) };
            var food = new Cell(11, 5);
            var game = new GameSession(new FixedRandom(0), snake, Direction.East, food, blocks);
            var before = game.Snapshot;

            var result = game.Move(Direction.East);

            Assert.That(result.ClearedLines, Is.EqualTo(1));
            Assert.That(result.ScoreDelta, Is.EqualTo(80));
            Assert.That(game.Snapshot.Snake, Is.EqualTo(InitialSnake));
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { new Cell(1, 2), new Cell(1, 1) }));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(before.Foods));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            AssertDepositIgnored(game);
        }

        [Test]
        public void Move_GrowthClearsTailRowBeforeFoodRespawns()
        {
            var snake = new List<Cell> { new Cell(0, 2), new Cell(0, 1) };
            for (int x = 0; x < 12; x++)
                snake.Add(new Cell(x, 0));
            var game = new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(0, 3));

            var result = game.Move(Direction.North);

            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Grew));
            Assert.That(result.ClearedLines, Is.EqualTo(1));
            Assert.That(result.ScoreDelta, Is.EqualTo(170));
            Assert.That(game.Snapshot.Score, Is.EqualTo(170));
            Assert.That(game.Snapshot.Snake.Count, Is.EqualTo(3));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(new[] { new Cell(1, 1), new Cell(0, 0) }));
            Assert.That(game.Snapshot.Blocks, Is.Empty);
        }

        [Test]
        public void Move_LeavingTailDoesNotCompleteRow()
        {
            var snake = new List<Cell> { new Cell(0, 2), new Cell(0, 1) };
            for (int x = 0; x < 12; x++)
                snake.Add(new Cell(x, 0));
            var game = new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(8, 5));
            Assert.That(game.Move(Direction.North).ClearedLines, Is.Zero);
            Assert.That(game.Snapshot.Snake.Count, Is.EqualTo(14));
            Assert.That(game.Snapshot.Blocks, Is.Empty);
        }

        [Test]
        public void Deposit_KeepsFirstThree()
        {
            var snake = new[] { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2),
                new Cell(3, 1), new Cell(3, 0), new Cell(4, 0), new Cell(5, 0) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.East, new Cell(0, 0));
            var before = game.Snapshot;
            var result = game.Deposit();

            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Deposited));
            Assert.That(result.ScoreDelta, Is.Zero);
            Assert.That(result.ClearedLines, Is.Zero);
            Assert.That(game.Snapshot.Snake, Is.EqualTo(InitialSnake));
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { snake[3], snake[4], snake[5], snake[6] }));
            Assert.That(game.Snapshot.Heading, Is.EqualTo(Direction.East));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            Assert.That(game.Snapshot.Score, Is.Zero);
            Assert.That(before.Snake, Is.EqualTo(snake));
            Assert.That(before.Blocks, Is.Empty);
            game.Move(Direction.South);
            AssertCollision(game, Direction.South, CollisionReason.Block);
        }

        [Test]
        public void Deposit_PartialFixesOnlyLastSegmentsInSnakeOrder()
        {
            var snake = new[] { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2),
                new Cell(3, 1), new Cell(3, 0), new Cell(4, 0) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.East, new Cell(0, 0));
            var before = game.Snapshot;
            foreach (int invalid in new[] { -1, 0, 4 })
            {
                Assert.That(game.Deposit(invalid).Outcome, Is.EqualTo(TurnOutcome.Ignored));
                Assert.That(game.Snapshot, Is.SameAs(before));
            }

            Assert.That(game.Deposit(2).Outcome, Is.EqualTo(TurnOutcome.Deposited));
            Assert.That(game.Snapshot.Snake, Is.EqualTo(new[] { snake[0], snake[1], snake[2], snake[3] }));
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { snake[4], snake[5] }));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(before.Foods));
            Assert.That(game.Snapshot.Heading, Is.EqualTo(before.Heading));
            Assert.That(game.Snapshot.Score, Is.Zero);
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            Assert.That(game.AvailableTail, Is.EqualTo(1));
            Assert.That(game.Deposit(2).Outcome, Is.EqualTo(TurnOutcome.Ignored));
            Assert.That(game.Move(Direction.East).Outcome, Is.EqualTo(TurnOutcome.Moved));
            Assert.That(game.Snapshot.Blocks.Count, Is.EqualTo(2));
        }

        private static void AssertDepositIgnored(GameSession game)
        {
            var before = game.Snapshot;
            var result = game.Deposit();
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Ignored));
            Assert.That(result.ScoreDelta, Is.Zero);
            Assert.That(result.ClearedLines, Is.Zero);
            Assert.That(game.Snapshot, Is.SameAs(before));
        }

        [Test]
        public void Deposit_MinLengthIgnored()
        {
            AssertDepositIgnored(new GameSession(new FixedRandom(0)));
        }

        [Test]
        public void Deposit_FoodUnchanged()
        {
            var game = new GameSession(new FoodRandom(42), InitialSnake, Direction.East, new Cell(6, 2));
            game.Move(Direction.East);
            var food = game.Snapshot.Foods;

            Assert.That(game.Deposit().Outcome, Is.EqualTo(TurnOutcome.Deposited));
            Assert.That(game.Snapshot.Foods, Is.EqualTo(food));
            Assert.That(game.Snapshot.Score, Is.EqualTo(10));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(2));
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { new Cell(3, 2) }));
        }

        private static GameSession RowGame(int rows, int filledColumns = 11, Cell? extraBlock = null)
        {
            var blocks = new List<Cell>();
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < filledColumns; x++)
                    blocks.Add(new Cell(x, y));
            if (extraBlock.HasValue)
                blocks.Add(extraBlock.Value);

            var snake = new List<Cell>();
            for (int y = rows + 2; y >= 0; y--)
                snake.Add(new Cell(11, y));
            return new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(0, 5), blocks);
        }

        private sealed class ComboFood : IFoodRandom
        {
            private int next;
            // Keep one food at the far corner. The first reachable cell is straight ahead.
            public int NextIndex(int count) => next++ == 0 ? count - 1 : 0;
        }

        private static GameSession ComboGame(IFoodRandom random, params int[] columns)
        {
            var blocks = new List<Cell>();
            foreach (int x in columns)
                for (int y = 1; y < 6; y++)
                    blocks.Add(new Cell(x, y));
            var snake = new[] { new Cell(3, 0), new Cell(2, 0), new Cell(1, 0) };
            return new GameSession(random, snake, Direction.East, new Cell(4, 0), blocks);
        }

        [Test]
        public void Combo_MultipliesLinesOnlyAndCapsAtFiveTimes()
        {
            var game = ComboGame(new ComboFood(), 1, 2, 3, 4, 5, 6);
            int[] expected = { 90, 130, 170, 250, 410, 410 };
            int total = 0;
            for (int i = 0; i < expected.Length; i++)
            {
                var result = game.Move(Direction.East);
                total += expected[i];
                Assert.That(result.ScoreDelta, Is.EqualTo(expected[i]));
                Assert.That(game.Snapshot.Score, Is.EqualTo(total));
                Assert.That(game.Snapshot.ComboCount, Is.EqualTo(i + 1));
                Assert.That(game.Snapshot.ComboTurnsLeft, Is.EqualTo(5));
            }
        }

        [TestCase(5, 2, 130)]
        [TestCase(6, 1, 90)]
        public void Combo_ExpiresAfterFiveMisses(int gap, int expectedCombo, int points)
        {
            // The next food is at (4 + gap, 0), three cells ahead of the next column.
            var game = ComboGame(new FixedRandom(gap - 1), 1, 1 + gap);
            game.Move(Direction.East);
            AssertIgnored(game, Direction.West);
            AssertDepositIgnored(game);
            for (int i = 1; i < gap; i++)
                game.Move(Direction.East);
            Assert.That(game.Snapshot.ComboTurnsLeft, Is.EqualTo(6 - gap));
            Assert.That(game.Snapshot.ComboCount, Is.EqualTo(gap == 5 ? 1 : 0));
            var result = game.Move(Direction.East);
            Assert.That(result.ScoreDelta, Is.EqualTo(points));
            Assert.That(game.Snapshot.ComboCount, Is.EqualTo(expectedCombo));
            Assert.That(game.Snapshot.ComboTurnsLeft, Is.EqualTo(5));
        }

        [Test]
        public void Combo_DepositCostsOneTurnAndCollisionCostsNone()
        {
            var game = ComboGame(new FixedRandom(0), 1);
            game.Move(Direction.East);
            game.Move(Direction.East);
            Assert.That(game.Deposit().Outcome, Is.EqualTo(TurnOutcome.Deposited));
            Assert.That(game.Snapshot.ComboTurnsLeft, Is.EqualTo(3));
            AssertCollision(game, Direction.South, CollisionReason.Boundary);
            Assert.That(game.Snapshot.ComboTurnsLeft, Is.EqualTo(3));
            Assert.That(game.Snapshot.ComboCount, Is.EqualTo(1));
        }

        [Test]
        public void Clear_OneFullRow()
        {
            var game = RowGame(1);
            var result = game.Deposit();
            Assert.That(result.ClearedLines, Is.EqualTo(1));
            Assert.That(result.ScoreDelta, Is.EqualTo(160));
            Assert.That(game.Snapshot.Blocks, Is.Empty);
            Assert.That(game.Snapshot.Score, Is.EqualTo(160));
            Assert.That(game.Snapshot.ClearedLineCount, Is.EqualTo(1));
            Assert.That(game.Snapshot.Heading, Is.EqualTo(Direction.North));
            Assert.That(game.Move(Direction.North).Outcome, Is.EqualTo(TurnOutcome.Moved));
            AssertCollision(game, Direction.East, CollisionReason.Boundary);
            Assert.That(game.Snapshot.ClearedLineCount, Is.EqualTo(1));
        }

        [Test]
        public void Clear_TwoRowsTogether()
        {
            var game = RowGame(2);
            var result = game.Deposit();
            Assert.That(result.Outcome, Is.EqualTo(TurnOutcome.Deposited));
            Assert.That(result.ClearedLines, Is.EqualTo(2));
            Assert.That(result.ScoreDelta, Is.EqualTo(640));
            Assert.That(game.Snapshot.ClearedLineCount, Is.EqualTo(2));
            Assert.That(game.Snapshot.Score, Is.EqualTo(640));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            Assert.That(game.Snapshot.Blocks, Is.Empty);
            Assert.That(game.Snapshot.Snake, Is.EqualTo(new[] { new Cell(11, 4), new Cell(11, 3), new Cell(11, 2) }));
        }

        [TestCase(1, 80)]
        [TestCase(2, 320)]
        public void Clear_FullColumns(int columns, int points)
        {
            var blocks = new List<Cell>();
            for (int x = 0; x < columns; x++)
                for (int y = 1; y < 6; y++)
                    blocks.Add(new Cell(x, y));

            var snake = new List<Cell>();
            for (int x = columns + 2; x >= 0; x--)
                snake.Add(new Cell(x, 0));
            var game = new GameSession(new FixedRandom(0), snake, Direction.East, new Cell(11, 5), blocks);
            var result = game.Deposit();

            Assert.That(result.ScoreDelta, Is.EqualTo(points));
            Assert.That(result.ClearedLines, Is.EqualTo(columns));
            Assert.That(game.Snapshot.ClearedLineCount, Is.EqualTo(columns));
            Assert.That(game.Snapshot.Blocks, Is.Empty);
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
        }

        [Test]
        public void Clear_CrossingLinesTogether()
        {
            var survivor = new Cell(4, 3);
            var blocks = new List<Cell> { survivor };
            for (int x = 2; x < 12; x++)
                blocks.Add(new Cell(x, 0));
            for (int y = 1; y < 6; y++)
                blocks.Add(new Cell(0, y));

            var snake = new[] { new Cell(3, 1), new Cell(2, 1), new Cell(1, 1), new Cell(1, 0), new Cell(0, 0) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.East, new Cell(11, 5), blocks);
            var result = game.Deposit();

            Assert.That(result.ScoreDelta, Is.EqualTo(480));
            Assert.That(game.Snapshot.ComboCount, Is.EqualTo(1));
            Assert.That(result.ClearedLines, Is.EqualTo(2));
            Assert.That(game.Snapshot.Score, Is.EqualTo(480));
            Assert.That(game.Snapshot.ClearedLineCount, Is.EqualTo(2));
            Assert.That(game.Snapshot.TurnCount, Is.EqualTo(1));
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { survivor }));
        }

        [Test]
        public void Clear_NoGravity()
        {
            var above = new Cell(0, 2);
            var game = RowGame(1, extraBlock: above);
            game.Deposit();
            Assert.That(game.Snapshot.Blocks, Is.EquivalentTo(new[] { above }));
        }

        [Test]
        public void Clear_SnakeAndFoodAreNotBlocks()
        {
            var blocks = new List<Cell>();
            for (int x = 0; x < 9; x++)
                blocks.Add(new Cell(x, 0));
            var snake = new[] { new Cell(10, 2), new Cell(10, 1), new Cell(10, 0), new Cell(9, 0) };
            var game = new GameSession(new FixedRandom(0), snake, Direction.North, new Cell(11, 0), blocks);
            Assert.That(game.Deposit().ClearedLines, Is.Zero);
            Assert.That(game.Snapshot.Blocks.Count, Is.EqualTo(10));
            Assert.That(game.Snapshot.Score, Is.Zero);
        }

        [Test]
        public void Clear_IncompleteRowStays()
        {
            var game = RowGame(1, filledColumns: 10);
            Assert.That(game.Deposit().ClearedLines, Is.Zero);
            Assert.That(game.Snapshot.Blocks.Count, Is.EqualTo(11));
            Assert.That(game.Snapshot.Blocks, Has.Member(new Cell(11, 0)));
        }

        [Test]
        public void Deposit_EndedIgnored()
        {
            var game = RowGame(1);
            game.Move(Direction.East);
            Assert.That(game.Snapshot.Status, Is.EqualTo(GameStatus.GameOver));
            AssertDepositIgnored(game);
        }
    }
}
