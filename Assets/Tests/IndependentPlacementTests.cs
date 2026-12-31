using System.Linq;
using NUnit.Framework;

namespace NumberHardware
{
    public class IndependentPlacementTests
    {
        // T10 の図を右に回して記録した局所座標。各3文字は列・行・辺で、順に A B Y。
        // 実装の回転式や端子データから期待値を組み立てない。
        [TestCase(1, 4, "22 11S 01W 10N", "22 01W 00N 11E", "22 00N 10E 01S", "22 10E 11S 00W")]
        [TestCase(2, 4, "21 10S 00W 10N", "12 01W 00N 01E", "21 00N 10E 00S", "12 00E 01S 00W")]
        [TestCase(3, 4, "21 00S 00W 00N", "12 00W 00N 00E", "21 10N 10E 10S", "12 01E 01S 01W")]
        [TestCase(4, 5, "12 01S 01W 00N", "21 00W 00N 10E", "12 00N 00E 01S", "21 10E 10S 00W")]
        public void T10_AllAnchorsAndObstacles(int table, int columns, string n, string e, string s, string w)
        {
            var shapes = new[] { Fixture.X1, Fixture.X2, Fixture.X3, Fixture.X4 }[table - 1];
            var op = table == 1 ? Kind.ADD8 : Kind.MUL8;
            Assert.AreEqual((columns, 3), (shapes.Columns, shapes.Rows));
            for (int turn = 0; turn < 4; turn++)
            {
                var parts = new[] { n, e, s, w }[turn].Split(' ');
                int width = parts[0][0] - '0', height = parts[0][1] - '0';
                for (int x = -1; x <= columns; x++) for (int y = -1; y <= 3; y++)
                {
                    var tile = new Tile(new Cell(x, y), op, (Side)turn);
                    var print = shapes.Place(tile);
                    Assert.AreEqual((width, height), (print.W, print.H), tile.ToString());
                    var cells = from col in Enumerable.Range(x, width)
                                from row in Enumerable.Range(y, height) select new Cell(col, row);
                    CollectionAssert.AreEquivalent(cells, print.Cells);
                    foreach (var port in print.Ports)
                    {
                        int i = "ABY".IndexOf(port.Name);
                        Assert.That(i, Is.GreaterThanOrEqualTo(0));
                        Assert.AreEqual(parts[i + 1], $"{port.Cell.X - x}{port.Cell.Y - y}{port.Side}", $"{tile} {port.Name}");
                        Assert.AreEqual(i == 2, port.IsOutput);
                    }
                    bool outside = x < 0 || y < 0 || x + width > columns || y + height > 3;
                    var single = Evaluation.Of(new[] { tile }, shapes);
                    Assert.AreEqual(outside, single.Diagnostics.Any(d => d.Reason == Reason.OffBoard && d.At == tile.At));
                    for (int col = 0; col < columns; col++) for (int row = 0; row < 3; row++)
                    {
                        var cell = new Cell(col, row);
                        var blocker = new Tile(cell, Kind.DISPLAY16, Side.W);
                        var editor = new BoardEditor(shapes);
                        editor.Open(new[] { blocker });
                        bool overlap = cells.Contains(cell);
                        var expected = outside ? Refusal.OffBoard : overlap ? Refusal.Overlap : Refusal.None;
                        Assert.AreEqual(expected, editor.Place(tile), $"{tile} / {cell}");
                        Assert.AreEqual(expected == Refusal.None, editor.CanUndo);
                        editor.Undo();
                        CollectionAssert.AreEqual(new[] { blocker }, editor.Tiles);
                        var loaded = Evaluation.Of(new[] { blocker, tile }, shapes);
                        Assert.AreEqual(overlap, loaded.Diagnostics.Any(d => d.Reason == Reason.Overlap && d.At == cell));
                    }
                }
            }
        }
    }
}
