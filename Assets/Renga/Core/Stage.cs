using System.Collections.Generic;

namespace Renga.Core
{
    public enum Stage { ScoreAttack, Column, Timed, BothAxes, LimitedDeposits, LastFood }

    internal static class StageLayout
    {
        internal static void SetUp(Stage stage, HashSet<Cell> blocks, List<Cell> foods)
        {
            void Column(int x, int opening)
            {
                for (int y = 0; y < GameSession.BoardHeight; y++)
                    if (y != opening)
                        blocks.Add(new Cell(x, y));
                foods.Add(new Cell(x, opening));
            }

            switch (stage)
            {
                case Stage.Column:
                    Column(7, 3);
                    foods.Add(new Cell(2, 1));
                    break;
                case Stage.Timed:
                    Column(6, 2);
                    Column(9, 1);
                    break;
                case Stage.BothAxes:
                    Column(6, 2);
                    for (int x = 0; x < GameSession.BoardWidth; x++)
                        if (x != 7)
                            blocks.Add(new Cell(x, 4));
                    foods.Add(new Cell(7, 3));
                    break;
                case Stage.LimitedDeposits:
                    for (int y = 1; y < GameSession.BoardHeight; y += 2)
                        blocks.Add(new Cell(6, y));
                    foods.Add(new Cell(6, 2));
                    foods.Add(new Cell(6, 0));
                    break;
                case Stage.LastFood:
                    Column(6, 1);
                    Column(8, 4);
                    break;
            }
        }

        // Use a fixed order so that replaying the same moves reproduces the puzzle.
        internal static int FoodIndex(Stage stage, List<Cell> free)
        {
            var preferred = stage switch
            {
                Stage.BothAxes => new Cell(7, 4),
                Stage.LimitedDeposits => new Cell(6, 4),
                _ => free[free.Count - 1]
            };
            int index = free.IndexOf(preferred);
            return index >= 0 ? index : free.Count - 1;
        }
    }
}
