using System;
using System.Collections.Generic;

namespace Renga.Core
{
    public sealed class GameSession
    {
        internal const int BoardWidth = 12;
        internal const int BoardHeight = 12;

        public GameSnapshot Snapshot { get; }

        public GameSession(IFoodRandom random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            var snake = new List<Cell> { new Cell(5, 5), new Cell(4, 5), new Cell(3, 5) };
            var blocks = new HashSet<Cell>();
            var freeCells = new List<Cell>(BoardWidth * BoardHeight - snake.Count);
            for (int y = 0; y < BoardHeight; y++)
            {
                for (int x = 0; x < BoardWidth; x++)
                {
                    var cell = new Cell(x, y);
                    if (!snake.Contains(cell) && !blocks.Contains(cell))
                        freeCells.Add(cell);
                }
            }

            var food = freeCells[random.NextIndex(freeCells.Count)];
            Snapshot = new GameSnapshot(snake, blocks, food);
        }
    }
}
