using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Renga.Core.Tests")]

namespace Renga.Core
{
    public sealed class GameSession
    {
        internal const int BoardWidth = 12;
        internal const int BoardHeight = 6;

        private const int RetainedLength = 3;
        private const int FoodCount = 2;
        private readonly List<Cell> foods = new List<Cell>(FoodCount);
        private readonly IFoodRandom random;
        private readonly List<Cell> snake;
        private readonly HashSet<Cell> blocks;
        public GameSnapshot Snapshot { get; private set; }

        public GameSession(IFoodRandom random)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            snake = new List<Cell> { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2) };
            blocks = new HashSet<Cell>();
            RefillFood();
            Snapshot = new GameSnapshot(snake, blocks, foods, Direction.East);
        }

        internal GameSession(IFoodRandom random, IEnumerable<Cell> snake, Direction heading, Cell food,
            IEnumerable<Cell> blocks = null)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            this.snake = new List<Cell>(snake);
            this.blocks = new HashSet<Cell>();
            if (this.snake.Count < 3 || !Step(this.snake[1], heading).Equals(this.snake[0]))
                throw new ArgumentException("Invalid snake length or heading.", nameof(snake));

            var occupied = new HashSet<Cell>();
            for (int i = 0; i < this.snake.Count; i++)
            {
                var cell = this.snake[i];
                if (!InBounds(cell) || !occupied.Add(cell))
                    throw new ArgumentException("Invalid snake cell.", nameof(snake));
                if (i == 0)
                    continue;
                var previous = this.snake[i - 1];
                if (Math.Abs(previous.X - cell.X) + Math.Abs(previous.Y - cell.Y) != 1)
                    throw new ArgumentException("Disconnected snake.", nameof(snake));
            }

            foreach (var cell in blocks ?? Array.Empty<Cell>())
            {
                if (!InBounds(cell) || !occupied.Add(cell))
                    throw new ArgumentException("Invalid block.", nameof(blocks));
                this.blocks.Add(cell);
            }

            if (!InBounds(food) || occupied.Contains(food))
                throw new ArgumentException("Invalid food.", nameof(food));
            foods.Add(food);
            RefillFood();
            Snapshot = new GameSnapshot(this.snake, this.blocks, foods, heading);
        }

        public int AvailableTail => snake.Count - RetainedLength;

        public TurnResult Deposit() => Deposit(AvailableTail);

        public TurnResult Deposit(int count)
        {
            var before = Snapshot;
            if (before.Status != GameStatus.Playing || count < 1 || count > AvailableTail)
                return new TurnResult(TurnOutcome.Ignored);

            FixTailFrom(snake.Count - count);
            var (cleared, points) = ClearLines();
            RefillFood();
            Snapshot = new GameSnapshot(snake, blocks, foods, before.Heading,
                before.Score + points, before.TurnCount + 1, clearedLineCount: before.ClearedLineCount + cleared);
            return new TurnResult(TurnOutcome.Deposited, scoreDelta: points, clearedLines: cleared);
        }

        private void FixTailFrom(int index)
        {
            for (int i = index; i < snake.Count; i++)
                blocks.Add(snake[i]);
            snake.RemoveRange(index, snake.Count - index);
        }

        private (int lines, int points) ClearLines()
        {
            if (blocks.Count + snake.Count - RetainedLength < BoardHeight)
                return (0, 0);

            var rowCounts = new int[BoardHeight];
            var columnCounts = new int[BoardWidth];
            int rows = 0;
            int columns = 0;
            void Count(Cell cell)
            {
                if (++rowCounts[cell.Y] == BoardWidth)
                    rows++;
                if (++columnCounts[cell.X] == BoardHeight)
                    columns++;
            }

            foreach (var block in blocks)
                Count(block);
            for (int i = RetainedLength; i < snake.Count; i++)
                Count(snake[i]);

            int cleared = rows + columns;
            if (cleared == 0)
                return (0, 0);

            bool OnLine(Cell cell) => rowCounts[cell.Y] == BoardWidth || columnCounts[cell.X] == BoardHeight;

            // Keep the connected prefix. Remove all completed lines from the suffix and blocks together.
            int cut = snake.FindIndex(RetainedLength, OnLine);
            if (cut >= 0)
                FixTailFrom(cut);
            blocks.RemoveWhere(OnLine);
            return (cleared, (100 * rows + 50 * columns) * cleared);
        }

        public TurnResult Move(Direction direction)
        {
            var before = Snapshot;
            if (before.Status != GameStatus.Playing)
                return new TurnResult(TurnOutcome.Ignored);

            var target = Step(snake[0], direction);
            // The neck is always one step opposite the heading.
            if (target.Equals(snake[1]))
                return new TurnResult(TurnOutcome.Ignored);

            if (!InBounds(target))
                return Collide(CollisionReason.Boundary);
            if (blocks.Contains(target))
                return Collide(CollisionReason.Block);
            if (snake.Contains(target) && !target.Equals(snake[snake.Count - 1]))
                return Collide(CollisionReason.Body);

            bool growing = foods.Remove(target);
            snake.Insert(0, target);
            if (!growing)
                snake.RemoveAt(snake.Count - 1);

            bool filled = growing && snake.Count + blocks.Count == BoardWidth * BoardHeight;
            var (cleared, linePoints) = filled ? (0, 0) : ClearLines();
            if (!filled)
                RefillFood();
            int points = linePoints + (growing ? 10 : 0);
            var status = filled ? GameStatus.BoardFull : GameStatus.Playing;
            Snapshot = new GameSnapshot(snake, blocks, foods, direction, before.Score + points,
                before.TurnCount + 1, status, clearedLineCount: before.ClearedLineCount + cleared);

            var outcome = growing ? TurnOutcome.Grew : TurnOutcome.Moved;
            if (status == GameStatus.BoardFull)
                outcome = TurnOutcome.BoardFilled;
            return new TurnResult(outcome, scoreDelta: points, clearedLines: cleared);
        }

        private TurnResult Collide(CollisionReason reason)
        {
            Snapshot = new GameSnapshot(snake, blocks, foods, Snapshot.Heading,
                Snapshot.Score, Snapshot.TurnCount, GameStatus.GameOver, reason, Snapshot.ClearedLineCount);
            return new TurnResult(TurnOutcome.Collision, reason);
        }

        private static Cell Step(Cell cell, Direction direction) => direction switch
        {
            Direction.North => new Cell(cell.X, cell.Y + 1),
            Direction.East => new Cell(cell.X + 1, cell.Y),
            Direction.South => new Cell(cell.X, cell.Y - 1),
            Direction.West => new Cell(cell.X - 1, cell.Y),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

        private static bool InBounds(Cell cell) =>
            cell.X >= 0 && cell.X < BoardWidth && cell.Y >= 0 && cell.Y < BoardHeight;

        private void RefillFood()
        {
            if (foods.Count == FoodCount)
                return;

            var freeCells = new List<Cell>(BoardWidth * BoardHeight - snake.Count - blocks.Count);
            for (int y = 0; y < BoardHeight; y++)
            {
                for (int x = 0; x < BoardWidth; x++)
                {
                    var cell = new Cell(x, y);
                    if (!snake.Contains(cell) && !blocks.Contains(cell) && !foods.Contains(cell))
                        freeCells.Add(cell);
                }
            }

            while (foods.Count < FoodCount && freeCells.Count > 0)
            {
                int index = random.NextIndex(freeCells.Count);
                foods.Add(freeCells[index]);
                freeCells.RemoveAt(index);
            }
        }
    }
}
