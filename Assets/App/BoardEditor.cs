using System;
using System.Collections.Generic;
using System.Linq;

namespace NumberHardware
{
    public enum Refusal { None, OffBoard, Overlap, ValueOutOfRange, NoTile }

    /// <summary>盤の編集と履歴。断った操作では、盤も履歴も変わらない。</summary>
    public sealed class BoardEditor
    {
        readonly Stack<Tile[]> undo = new Stack<Tile[]>(), redo = new Stack<Tile[]>();
        public readonly Shapes Shapes;
        public IReadOnlyList<Tile> Tiles { get; private set; } = Array.Empty<Tile>();
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public BoardEditor(Shapes shapes) => Shapes = shapes;

        public Tile? At(Cell cell)
        {
            foreach (var tile in Tiles) if (Shapes.Place(tile).Cells.Contains(cell)) return tile;
            return null;
        }

        public Refusal Place(Tile tile) => Change(null, tile);
        public Refusal Move(Tile tile, Cell to) => Change(tile, new Tile(to, tile.Kind, tile.Facing, tile.Value));
        public Refusal Rotate(Tile tile, int turns) => Change(tile, new Tile(tile.At, tile.Kind, (Side)((((int)tile.Facing + turns) % 4 + 4) % 4), tile.Value));
        public Refusal SetValue(Tile tile, int value) => Change(tile, new Tile(tile.At, tile.Kind, tile.Facing, value));
        public Refusal Remove(Tile tile) => Change(tile, null);

        /// <summary>盤を開く。履歴は空になる。</summary>
        public void Open(IEnumerable<Tile> tiles)
        {
            Tiles = tiles.ToArray();
            undo.Clear();
            redo.Clear();
        }

        public void Undo() => Step(undo, redo);
        public void Redo() => Step(redo, undo);

        void Step(Stack<Tile[]> from, Stack<Tile[]> to)
        {
            if (from.Count == 0) return;
            to.Push(Tiles.ToArray());
            Tiles = from.Pop();
        }

        Refusal Change(Tile? old, Tile? next)
        {
            var tiles = Tiles.ToList();
            int index = old is Tile o ? tiles.IndexOf(o) : tiles.Count;
            if (index < 0) return Refusal.NoTile;
            if (old.HasValue) tiles.RemoveAt(index);
            if (next is Tile n)
            {
                if (n.Value < Int8.Min || n.Value > Int8.Max) return Refusal.ValueOutOfRange;
                // 値だけの変更は、読み込んだ盤にすでにある重なりのせいで断らない
                if (!(old is Tile was) || was.At != n.At || was.Facing != n.Facing)
                {
                    var cells = Shapes.Place(n).Cells;
                    if (!cells.All(Shapes.Contains)) return Refusal.OffBoard;
                    if (tiles.Any(t => Shapes.Place(t).Cells.Intersect(cells).Any())) return Refusal.Overlap;
                }
                tiles.Insert(index, n);
            }
            if (tiles.SequenceEqual(Tiles)) return Refusal.None;
            undo.Push(Tiles.ToArray());
            redo.Clear();
            Tiles = tiles.ToArray();
            return Refusal.None;
        }
    }
}
