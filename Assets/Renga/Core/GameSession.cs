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
        private const int ComboWindow = 5;
        private readonly List<Cell> foods = new List<Cell>(FoodCount);
        private readonly IFoodRandom random;
        private readonly List<Cell> snake;
        private readonly HashSet<Cell> blocks;
        public Stage Mode { get; }
        public int Deposits { get; private set; }
        public int RowsCleared { get; private set; }
        public int ColumnsCleared { get; private set; }
        public bool DepositLimitReached => Mode == Stage.LimitedDeposits && Deposits >= 3;
        private int foodLimit = FoodCount;

        public GameSnapshot Snapshot { get; private set; }

        public GameSession(IFoodRandom random) : this(random, Stage.ScoreAttack) { }

        public GameSession(Stage mode) : this(new FoodRandom(), mode) { }

        private GameSession(IFoodRandom random, Stage mode)
        {
            Mode = mode;
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            snake = new List<Cell> { new Cell(5, 2), new Cell(4, 2), new Cell(3, 2) };
            blocks = new HashSet<Cell>();
            StageLayout.SetUp(mode, blocks, foods);
            RefreshFood();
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
            RefreshFood();
            Snapshot = new GameSnapshot(this.snake, this.blocks, foods, heading);
        }

        public int AvailableTail => snake.Count - RetainedLength;

        public TurnResult Deposit() => Deposit(AvailableTail);

        public TurnResult Deposit(int count)
        {
            var before = Snapshot;
            if (before.Status != GameStatus.Playing || DepositLimitReached || count < 1 || count > AvailableTail)
                return new TurnResult(TurnOutcome.Ignored);

            Deposits++;
            FixTailFrom(snake.Count - count);
            return FinishTurn(before.Heading, TurnOutcome.Deposited);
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
            RowsCleared += rows;
            ColumnsCleared += columns;
            return (cleared, (160 * rows + 80 * columns) * cleared);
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
            if (growing && Mode == Stage.LastFood)
                foodLimit--;
            snake.Insert(0, target);
            if (!growing)
                snake.RemoveAt(snake.Count - 1);

            return FinishTurn(direction, growing ? TurnOutcome.Grew : TurnOutcome.Moved);
        }

        private TurnResult FinishTurn(Direction heading, TurnOutcome outcome)
        {
            var before = Snapshot;
            bool filled = outcome == TurnOutcome.Grew && snake.Count + blocks.Count == BoardWidth * BoardHeight;
            var (cleared, linePoints) = filled ? (0, 0) : ClearLines();
            if (!filled)
                RefreshFood();

            // A clear on the last available turn still extends the combo.
            int turnsLeft = cleared > 0 ? ComboWindow : Math.Max(0, before.ComboTurnsLeft - 1);
            int combo = cleared > 0 ? before.ComboCount + 1 : turnsLeft > 0 ? before.ComboCount : 0;
            int points = (int)(linePoints * GameSnapshot.MultiplierFor(combo));
            if (outcome == TurnOutcome.Grew)
                points += 10;

            int turns = before.TurnCount + 1;
            var status = filled ? GameStatus.BoardFull : StageStatus(turns);
            Snapshot = new GameSnapshot(snake, blocks, foods, heading, before.Score + points,
                turns, status,
                clearedLineCount: before.ClearedLineCount + cleared, comboCount: combo, comboTurnsLeft: turnsLeft);
            return new TurnResult(filled ? TurnOutcome.BoardFilled : outcome, scoreDelta: points, clearedLines: cleared);
        }

        private GameStatus StageStatus(int turns)
        {
            bool won = Mode switch
            {
                Stage.Column => ColumnsCleared > 0,
                Stage.Timed => RowsCleared + ColumnsCleared >= 2,
                Stage.BothAxes => RowsCleared > 0 && ColumnsCleared > 0,
                Stage.LimitedDeposits or Stage.LastFood => blocks.Count == 0,
                _ => false
            };
            if (won)
                return GameStatus.StageCleared;
            if (Mode == Stage.Timed && turns >= 20)
                return GameStatus.StageFailed;
            if (Mode == Stage.LastFood && foodLimit == 0 && AvailableTail == 0)
                return GameStatus.StageFailed;
            return GameStatus.Playing;
        }

        private TurnResult Collide(CollisionReason reason)
        {
            Snapshot = new GameSnapshot(snake, blocks, foods, Snapshot.Heading,
                Snapshot.Score, Snapshot.TurnCount, GameStatus.GameOver, reason, Snapshot.ClearedLineCount,
                Snapshot.ComboCount, Snapshot.ComboTurnsLeft);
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

        private HashSet<Cell> ReachableCells()
        {
            var head = snake[0];
            var tail = snake[snake.Count - 1];
            var reached = new HashSet<Cell> { head };
            var queue = new Queue<Cell>();
            queue.Enqueue(head);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                Visit(Direction.North);
                Visit(Direction.East);
                Visit(Direction.South);
                Visit(Direction.West);

                void Visit(Direction direction)
                {
                    var next = Step(cell, direction);
                    if (!InBounds(next) || reached.Contains(next) || blocks.Contains(next))
                        return;
                    // The tail is guaranteed to vacate if entered on the very first step.
                    if (snake.Contains(next) && !(cell.Equals(head) && next.Equals(tail)))
                        return;
                    reached.Add(next);
                    queue.Enqueue(next);
                }
            }
            return reached;
        }

        private void RefreshFood()
        {
            var reached = ReachableCells();
            foods.RemoveAll(cell => !reached.Contains(cell));
            if (foods.Count == foodLimit)
                return;

            var freeCells = new List<Cell>(BoardWidth * BoardHeight - snake.Count - blocks.Count);
            for (int y = 0; y < BoardHeight; y++)
            {
                for (int x = 0; x < BoardWidth; x++)
                {
                    var cell = new Cell(x, y);
                    if (reached.Contains(cell) && !snake.Contains(cell) && !foods.Contains(cell))
                        freeCells.Add(cell);
                }
            }

            while (foods.Count < foodLimit && freeCells.Count > 0)
            {
                int index = Mode == Stage.ScoreAttack
                    ? random.NextIndex(freeCells.Count)
                    : StageLayout.FoodIndex(Mode, freeCells);
                foods.Add(freeCells[index]);
                freeCells.RemoveAt(index);
            }
        }
    }
}
