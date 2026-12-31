using System.Collections.Generic;
using System.Linq;

namespace Renga.Core
{
    public enum Direction { North, East, South, West }
    public enum GameStatus { Playing, GameOver, BoardFull }
    public enum CollisionReason { None, Boundary, Block, Body }

    public sealed class GameSnapshot
    {
        public int Width => GameSession.BoardWidth;
        public int Height => GameSession.BoardHeight;
        public IReadOnlyList<Cell> Snake { get; }
        public IReadOnlyCollection<Cell> Blocks { get; }
        public Cell? Food { get; }
        public Direction Heading { get; } = Direction.East;
        public int Score { get; }
        public int ClearedRowCount { get; }
        public int TurnCount { get; }
        public GameStatus Status { get; } = GameStatus.Playing;
        public CollisionReason Collision { get; } = CollisionReason.None;

        internal GameSnapshot(IEnumerable<Cell> snake, IEnumerable<Cell> blocks, Cell food)
        {
            Snake = snake.ToList().AsReadOnly();
            Blocks = blocks.ToList().AsReadOnly();
            Food = food;
        }
    }
}
