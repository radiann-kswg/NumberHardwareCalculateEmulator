using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace NumberHardware
{
    /// <summary>盤を真上から見た図。盤と評価の結果を受け取って描き直す。</summary>
    public sealed class BoardView
    {
        static readonly Color Line = new Color32(31, 92, 153, 255), Over = new Color32(150, 60, 0, 255), Idle = new Color32(120, 140, 162, 255);
        const float Head = 22, Side = 24, Gap = 6;

        readonly VisualElement root;
        float size;

        public BoardView(VisualElement root) => this.root = root;

        /// <summary>位置のあるます。盤の外なら、盤に無いますを返す。</summary>
        public Cell CellAt(Vector2 at) => new Cell(Mathf.FloorToInt((at.x - Side) / (size + Gap)), Mathf.FloorToInt((at.y - Head) / (size + Gap)));

        Rect Area(Cell at, int w = 1, int h = 1) => new Rect(Side + at.X * (size + Gap), Head + at.Y * (size + Gap), w * (size + Gap) - Gap, h * (size + Gap) - Gap);

        static Vector2 Out(NumberHardware.Side side) => side switch
        {
            NumberHardware.Side.N => Vector2.down, NumberHardware.Side.E => Vector2.right, NumberHardware.Side.S => Vector2.up, _ => Vector2.left
        };

        // ますの辺の中央。隣のますとのすき間の真ん中に置く
        Vector2 Edge(Cell cell, NumberHardware.Side side) => Area(cell).center + Out(side) * (size + Gap) / 2;

        static T Put<T>(VisualElement parent, T element, Rect rect, string style) where T : VisualElement
        {
            element.AddToClassList(style);
            element.style.left = rect.x;
            element.style.top = rect.y;
            element.style.width = rect.width;
            element.style.height = rect.height;
            parent.Add(element);
            return element;
        }

        static Label Text(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        public void Draw(Shapes shapes, IReadOnlyList<Tile> tiles, Evaluation result, Tile? selected, Cell cursor)
        {
            root.Clear();
            var space = root.contentRect;
            if (float.IsNaN(space.width) || space.width < 1) return;
            size = Mathf.Floor(Mathf.Min((space.width - Side) / shapes.Columns, (space.height - Head) / shapes.Rows) - Gap);

            for (int x = 0; x < shapes.Columns; x++) Put(root, new Label(new Cell(x, 0).ToString().Substring(0, 1)), new Rect(Area(new Cell(x, 0)).x, 0, size, Head), "axis");
            for (int y = 0; y < shapes.Rows; y++) Put(root, new Label((y + 1).ToString()), new Rect(0, Area(new Cell(0, y)).y, Side, size), "axis");
            for (int y = 0; y < shapes.Rows; y++) for (int x = 0; x < shapes.Columns; x++) Put(root, new VisualElement(), Area(new Cell(x, y)), "cell");

            var bad = result.Diagnostics.Where(d => d.At.HasValue).Select(d => d.At.Value).ToHashSet();
            foreach (var tile in tiles) DrawTile(shapes, tile, result, selected);
            foreach (var tile in tiles) if (shapes.Place(tile).Cells.Any(bad.Contains)) Ring(shapes, tile, true);
            if (selected is Tile chosen) Ring(shapes, chosen, false);
            if (shapes.Contains(cursor) && !(selected is Tile held && shapes.Place(held).Cells.Contains(cursor)))
                Put(root, new VisualElement { pickingMode = PickingMode.Ignore }, Area(cursor), "ring").AddToClassList("ring--here");
            if (size < 100) { DrawFaults(result); return; } // 小さいますでは、値は選んだタイルの欄で読む

            foreach (var link in result.Links)
            {
                var shown = Shown.Of(result.Signals[(tiles.First(t => shapes.Place(t).Cells.Contains(link.From.Cell)).At, link.From.Name)]);
                bool ov = shown.Mark == Mark.Overflow;
                var box = Put(root, new VisualElement { pickingMode = PickingMode.Ignore }, Around(Edge(link.From.Cell, link.From.Side), 58, 36), "edge");
                box.EnableInClassList("edge--ov", ov);
                Text(box, ov ? shown.Dec + " OV" : shown.Dec, "edge__dec");
                Text(box, shown.Word, "edge__word");
            }
            DrawFaults(result);
        }

        static Rect Around(Vector2 center, float w, float h) => new Rect(center.x - w / 2, center.y - h / 2, w, h);

        void DrawFaults(Evaluation result)
        {
            foreach (var d in result.Diagnostics)
                if (d.At is Cell at && d.Side is NumberHardware.Side side)
                {
                    var mark = Put(root, new VisualElement { pickingMode = PickingMode.Ignore }, Around(Area(at).center + Out(side) * (size / 2 - 11), 20, 20), "edge");
                    mark.AddToClassList("edge--bad");
                    Text(mark, "×", "edge__dec");
                }
        }

        void DrawTile(Shapes shapes, Tile tile, Evaluation result, Tile? selected)
        {
            var print = shapes.Place(tile);
            var area = Area(tile.At, print.W, print.H);
            var box = Put(root, new VisualElement(), area, "tile");
            box.EnableInClassList("tile--selected", selected.Equals(tile));

            // 線は枠の外側の寸法で描くので、枠を持たない子に任せる
            var wires = Put(box, new VisualElement { pickingMode = PickingMode.Ignore }, new Rect(0, 0, area.width, area.height), "axis");
            var hub = new Vector2(area.width / 2, area.height / 2);
            var ends = print.Ports.Select(p => (end: Area(p.Cell).center + Out(p.Side) * size / 2 - area.position, p.IsOutput, mark: Display.Port(result, tile, p.Name).Mark)).ToArray();
            wires.generateVisualContent += context =>
            {
                var pen = context.painter2D;
                foreach (var (end, isOutput, mark) in ends)
                {
                    // 桁あふれは色のほかに太さと破線でも見分ける
                    bool ov = mark == Mark.Overflow;
                    pen.strokeColor = pen.fillColor = ov ? Over : mark == Mark.Ok ? Line : Idle;
                    pen.lineWidth = ov ? 6 : 4;
                    pen.SetDashPattern(ov ? new float[] { 9, 5 } : Array.Empty<float>());
                    pen.BeginPath();
                    pen.MoveTo(hub);
                    pen.LineTo(end);
                    pen.Stroke();
                    var way = (isOutput ? end - hub : hub - end).normalized;
                    var side = new Vector2(-way.y, way.x);
                    var tip = Vector2.Lerp(hub, end, tile.Kind == Kind.CONST8 || tile.Kind == Kind.DISPLAY16 ? 0.64f : 0.55f) + way * 9;
                    pen.BeginPath();
                    pen.MoveTo(tip);
                    pen.LineTo(tip - way * 16 + side * 9);
                    pen.LineTo(tip - way * 16 - side * 9);
                    pen.ClosePath();
                    pen.Fill();
                }
                if (tile.Kind == Kind.CONST8 || tile.Kind == Kind.DISPLAY16) return;
                bool operation = tile.Kind == Kind.ADD8 || tile.Kind == Kind.MUL8;
                pen.SetDashPattern(Array.Empty<float>());
                pen.lineWidth = 2;
                pen.strokeColor = Line;
                pen.fillColor = operation ? Color.white : Line;
                pen.BeginPath();
                pen.Arc(hub, operation ? Mathf.Min(24, size * 0.2f) : 6, 0, 360);
                pen.Fill();
                pen.Stroke();
            };

            if (size >= 100 || tile.Kind != Kind.DISPLAY16) Text(box, tile.Kind + (shapes.IsProvisional(tile.Kind) ? "（仮）" : ""), "tile__name");
            if (tile.Kind == Kind.ADD8 || tile.Kind == Kind.MUL8)
            {
                Center(box, tile.Kind == Kind.ADD8 ? "+" : "×", Around(hub, 48, 40));
                if (size >= 140) Text(box, string.Join("\n", Display.Observed(result, tile).Select(r => r.name + " " + r.text)).Replace("（", "\n").Replace("）", ""), "tile__seen");
            }
            if (tile.Kind == Kind.CONST8) Center(box, tile.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), Around(hub, 60, 36)).AddToClassList("tile__const");
            if (tile.Kind == Kind.DISPLAY16)
            {
                var shown = Display.Port(result, tile, "A");
                var lcd = Put(box, new VisualElement { pickingMode = PickingMode.Ignore }, Around(hub, Mathf.Min(96, size - 8), Mathf.Min(72, size - 22)), "tile__lcd");
                lcd.EnableInClassList("tile__lcd--ov", shown.Mark == Mark.Overflow);
                lcd.EnableInClassList("tile__lcd--err", shown.Mark == Mark.Error);
                Text(lcd, shown.Dec, "tile__lcd-dec");
                Text(lcd, shown.Mark == Mark.None ? "" : shown.Mark == Mark.Error ? "" : shown.Hex + " " + shown.MarkText, "tile__lcd-hex");
            }
        }

        // 選択と誤りの枠。タイルの中身をずらさないように、上に重ねる
        void Ring(Shapes shapes, Tile tile, bool isBad)
        {
            var print = shapes.Place(tile);
            Put(root, new VisualElement { pickingMode = PickingMode.Ignore }, Area(tile.At, print.W, print.H), "ring").AddToClassList(isBad ? "ring--bad" : "ring--here");
        }

        static Label Center(VisualElement box, string text, Rect rect) => Put(box, new Label(text) { pickingMode = PickingMode.Ignore }, rect, "tile__center");
    }
}
