using System.Collections.Generic;
using System.Linq;

namespace Renga.Core
{
    public enum Direction { North, East, South, West }
    public enum GameStatus { Playing, GameOver, BoardFull }
    public enum CollisionReason { None, Boundary, Block, Body }

    public enum TurnOutcome { Moved, Grew, Deposited, Ignored, Collision, BoardFilled }

    public readonly struct TurnResult
    {
        public TurnOutcome Outcome { get; }
        public CollisionReason Collision { get; }
        public int ClearedLines { get; }
        public int ScoreDelta { get; }

        internal TurnResult(TurnOutcome outcome, CollisionReason collision = CollisionReason.None,
            int scoreDelta = 0, int clearedLines = 0)
        {
            Outcome = outcome;
            Collision = collision;
            ScoreDelta = scoreDelta;
            ClearedLines = clearedLines;
        }
    }

    public sealed class GameSnapshot
    {
        public int Width => GameSession.BoardWidth;
        public int Height => GameSession.BoardHeight;
        public IReadOnlyList<Cell> Snake { get; }
        public IReadOnlyCollection<Cell> Blocks { get; }
        public IReadOnlyList<Cell> Foods { get; }
        public Direction Heading { get; }
        public int Score { get; }
        public int ClearedLineCount { get; }
        public int TurnCount { get; }
        public GameStatus Status { get; }
        public CollisionReason Collision { get; }

        internal GameSnapshot(IEnumerable<Cell> snake, IEnumerable<Cell> blocks, IEnumerable<Cell> foods,
            Direction heading, int score = 0, int turnCount = 0, GameStatus status = GameStatus.Playing,
            CollisionReason collision = CollisionReason.None, int clearedLineCount = 0)
        {
            Snake = snake.ToList().AsReadOnly();
            Blocks = blocks.ToList().AsReadOnly();
            Foods = foods.ToList().AsReadOnly();
            Heading = heading;
            Score = score;
            TurnCount = turnCount;
            ClearedLineCount = clearedLineCount;
            Status = status;
            Collision = collision;
        }
    }
}
