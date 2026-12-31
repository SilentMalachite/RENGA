using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Renga.Core.Tests")]

namespace Renga.Core
{
    public sealed class GameSession
    {
        internal const int BoardWidth = 12;
        internal const int BoardHeight = 12;

        private readonly IFoodRandom random;
        private readonly List<Cell> snake;
        private readonly HashSet<Cell> blocks;
        public GameSnapshot Snapshot { get; private set; }

        public GameSession(IFoodRandom random)
        {
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            snake = new List<Cell> { new Cell(5, 5), new Cell(4, 5), new Cell(3, 5) };
            blocks = new HashSet<Cell>();
            Snapshot = new GameSnapshot(snake, blocks, ChooseFood(), Direction.East);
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
            Snapshot = new GameSnapshot(this.snake, this.blocks, food, heading);
        }

        public TurnResult Deposit()
        {
            const int retainedLength = 3;
            var before = Snapshot;
            if (before.Status != GameStatus.Playing || snake.Count <= retainedLength)
                return new TurnResult(TurnOutcome.Ignored);

            for (int i = retainedLength; i < snake.Count; i++)
                blocks.Add(snake[i]);
            snake.RemoveRange(retainedLength, snake.Count - retainedLength);

            var rowCounts = new int[BoardHeight];
            foreach (var block in blocks)
                rowCounts[block.Y]++;

            int cleared = 0;
            for (int y = 0; y < BoardHeight; y++)
            {
                if (rowCounts[y] == BoardWidth)
                    cleared++;
            }
            if (cleared > 0)
                blocks.RemoveWhere(block => rowCounts[block.Y] == BoardWidth);

            int points = 100 * cleared * cleared;
            Snapshot = new GameSnapshot(snake, blocks, before.Food, before.Heading,
                before.Score + points, before.TurnCount + 1, clearedRowCount: before.ClearedRowCount + cleared);
            return new TurnResult(TurnOutcome.Deposited, scoreDelta: points, clearedRows: cleared);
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

            bool growing = before.Food.HasValue && target.Equals(before.Food.Value);
            if (!InBounds(target))
                return Collide(CollisionReason.Boundary);
            if (blocks.Contains(target))
                return Collide(CollisionReason.Block);
            if (snake.Contains(target) && (growing || !target.Equals(snake[snake.Count - 1])))
                return Collide(CollisionReason.Body);

            snake.Insert(0, target);
            if (!growing)
                snake.RemoveAt(snake.Count - 1);

            var food = growing ? ChooseFood() : before.Food;
            int points = growing ? 10 : 0;
            var status = food.HasValue ? GameStatus.Playing : GameStatus.BoardFull;
            Snapshot = new GameSnapshot(snake, blocks, food, direction, before.Score + points,
                before.TurnCount + 1, status, clearedRowCount: before.ClearedRowCount);

            var outcome = growing ? TurnOutcome.Grew : TurnOutcome.Moved;
            if (status == GameStatus.BoardFull)
                outcome = TurnOutcome.BoardFilled;
            return new TurnResult(outcome, scoreDelta: points);
        }

        private TurnResult Collide(CollisionReason reason)
        {
            Snapshot = new GameSnapshot(snake, blocks, Snapshot.Food, Snapshot.Heading,
                Snapshot.Score, Snapshot.TurnCount, GameStatus.GameOver, reason, Snapshot.ClearedRowCount);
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

        private Cell? ChooseFood()
        {
            var freeCells = new List<Cell>(BoardWidth * BoardHeight - snake.Count - blocks.Count);
            for (int y = 0; y < BoardHeight; y++)
            {
                for (int x = 0; x < BoardWidth; x++)
                {
                    var cell = new Cell(x, y);
                    if (!snake.Contains(cell) && !blocks.Contains(cell))
                        freeCells.Add(cell);
                }
            }

            return freeCells.Count == 0 ? (Cell?)null : freeCells[random.NextIndex(freeCells.Count)];
        }
    }
}
