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

            public FixedRandom(int index) => this.index = index;

            public int NextIndex(int count)
            {
                Assert.That(count, Is.EqualTo(141));
                return index;
            }
        }

        [Test]
        public void NewGame_HasExpectedInitialState()
        {
            var state = new GameSession(new FixedRandom(0)).Snapshot;

            Assert.That(state.Width, Is.EqualTo(12));
            Assert.That(state.Height, Is.EqualTo(12));
            Assert.That(state.Snake, Is.EqualTo(new[] { new Cell(5, 5), new Cell(4, 5), new Cell(3, 5) }));
            Assert.That(state.Heading, Is.EqualTo(Direction.East));
            Assert.That(state.Blocks, Is.Empty);
            Assert.That(state.Food, Is.EqualTo(new Cell(0, 0)));
            Assert.That(state.Score, Is.Zero);
            Assert.That(state.ClearedRowCount, Is.Zero);
            Assert.That(state.TurnCount, Is.Zero);
            Assert.That(state.Status, Is.EqualTo(GameStatus.Playing));
            Assert.That(state.Collision, Is.EqualTo(CollisionReason.None));
        }

        [Test]
        public void Food_NeverOverlapsOccupiedCells()
        {
            for (int index = 0; index < 141; index++)
            {
                var state = new GameSession(new FixedRandom(index)).Snapshot;
                // The initial snake occupies row-major positions 63 through 65.
                int position = index < 63 ? index : index + 3;
                Assert.That(state.Food, Is.EqualTo(new Cell(position % 12, position / 12)), $"Index {index}");
            }
        }

        [Test]
        public void Snapshot_CannotMutateSession()
        {
            var session = new GameSession(new FixedRandom(0));
            var state = session.Snapshot;
            if (state.Snake is IList<Cell> snake)
                Assert.Throws<NotSupportedException>(() => snake[0] = new Cell(1, 1));
            if (state.Blocks is ICollection<Cell> blocks)
                Assert.Throws<NotSupportedException>(() => blocks.Add(new Cell(2, 2)));

            Assert.That(session.Snapshot.Snake[0], Is.EqualTo(new Cell(5, 5)));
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
    }
}
