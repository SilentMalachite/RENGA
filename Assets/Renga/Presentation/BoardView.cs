using Renga.Core;
using UnityEngine.UIElements;

namespace Renga.Presentation
{
    public sealed class BoardView
    {
        private readonly VisualElement board;
        private VisualElement[,] pieces;

        public BoardView(VisualElement board) => this.board = board;

        public void Render(GameSnapshot snapshot, int selectedTail = 0)
        {
            if (pieces == null)
                Build(snapshot.Width, snapshot.Height);

            foreach (var piece in pieces)
            {
                piece.Clear();
                piece.ClearClassList();
                piece.AddToClassList("piece");
            }
            foreach (var block in snapshot.Blocks)
                Mark(block, "block");
            foreach (var food in snapshot.Foods)
                Mark(food, "food");

            for (int i = 1; i < snapshot.Snake.Count; i++)
            {
                if (i >= snapshot.Snake.Count - selectedTail)
                {
                    Mark(snapshot.Snake[i], "preview").Add(Element("inset"));
                    continue;
                }
                var segment = Mark(snapshot.Snake[i], i < 3 ? "body" : "candidate");
                if (i >= 3)
                    segment.Add(Element("stripe"));
            }

            var head = Mark(snapshot.Snake[0], "head");
            head.AddToClassList(snapshot.Heading.ToString().ToLowerInvariant());
            foreach (string position in new[] { "upper", "lower" })
            {
                var eye = Element("eye");
                eye.AddToClassList(position);
                head.Add(eye);
            }
        }

        private void Build(int width, int height)
        {
            board.Clear();
            pieces = new VisualElement[width, height];
            for (int y = height - 1; y >= 0; y--)
            {
                var row = Element("row");
                board.Add(row);
                for (int x = 0; x < width; x++)
                {
                    var cell = Element("cell");
                    cell.name = $"cell-{x}-{y}";
                    row.Add(cell);
                    pieces[x, y] = Element("piece");
                    cell.Add(pieces[x, y]);
                }
            }
        }

        private VisualElement Mark(Cell cell, string className)
        {
            var piece = pieces[cell.X, cell.Y];
            piece.AddToClassList(className);
            return piece;
        }

        private static VisualElement Element(string className)
        {
            var element = new VisualElement();
            element.AddToClassList(className);
            return element;
        }
    }
}
