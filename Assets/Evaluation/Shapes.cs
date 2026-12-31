using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NumberHardware
{
    /// <summary>盤に置いたタイルの端子。Cell は端子があるます、Side は端子が向く辺。</summary>
    public readonly struct Port
    {
        public readonly string Name;
        public readonly bool IsOutput;
        public readonly Cell Cell;
        public readonly Side Side;
        public Port(string name, bool isOutput, Cell cell, Side side) { Name = name; IsOutput = isOutput; Cell = cell; Side = side; }
        public override string ToString() => $"{Cell}.{Side}.{Name}";
    }

    /// <summary>タイルが占めるますと端子。盤の中にあるかは問わない。</summary>
    public sealed class Footprint
    {
        public readonly int W, H;
        public readonly IReadOnlyList<Cell> Cells;
        public readonly IReadOnlyList<Port> Ports;
        internal Footprint(int w, int h, IReadOnlyList<Cell> cells, IReadOnlyList<Port> ports) { W = w; H = h; Cells = cells; Ports = ports; }
    }

    /// <summary>形の表。盤の大きさと、種別ごとの向き N での寸法・端子・「仮」の印。</summary>
    public sealed class Shapes
    {
        sealed class Shape { public int W, H; public bool Provisional; public Port[] Ports; }

        // 端子の名前と入出力は評価のコードが決める。表で変えられるのは位置だけ。
        static readonly Dictionary<Kind, string> Terminals = new Dictionary<Kind, string>
        {
            [Kind.CONST8] = "Y out", [Kind.ADD8] = "A in,B in,Y out", [Kind.MUL8] = "A in,B in,Y out",
            [Kind.SPLIT] = "A in,Y1 out,Y2 out", [Kind.WIRE] = "A in,Y out", [Kind.LEFT] = "A in,Y out",
            [Kind.RIGHT] = "A in,Y out", [Kind.DISPLAY16] = "A in"
        };

        readonly Dictionary<Kind, Shape> kinds = new Dictionary<Kind, Shape>();
        public string Version { get; private set; }
        public int Columns { get; private set; }
        public int Rows { get; private set; }

        public bool IsProvisional(Kind kind) => kinds[kind].Provisional;
        public bool Contains(Cell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Columns && cell.Y < Rows;
        public Footprint Place(Tile tile) => Place(tile.Kind, tile.At, tile.Facing);

        public Footprint Place(Kind kind, Cell at, Side facing)
        {
            var shape = kinds[kind];
            int w = shape.W, h = shape.H;
            var ports = shape.Ports;
            for (int turn = 0; turn < (int)facing; turn++)
            {
                int depth = h;
                ports = Array.ConvertAll(ports, p => new Port(p.Name, p.IsOutput, new Cell(depth - 1 - p.Cell.Y, p.Cell.X), (Side)(((int)p.Side + 1) % 4)));
                (w, h) = (h, w);
            }
            var cells = new List<Cell>();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) cells.Add(new Cell(at.X + x, at.Y + y));
            return new Footprint(w, h, cells,
                Array.ConvertAll(ports, p => new Port(p.Name, p.IsOutput, new Cell(at.X + p.Cell.X, at.Y + p.Cell.Y), p.Side)));
        }

        /// <summary>表を読んで検査する。通らなければ理由つきの FormatException。</summary>
        public static Shapes Parse(string json)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
                var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                Require(!reader.Read(), "表の後に余分な内容がある");
                return Read(root);
            }
            catch (Exception e) when (!(e is FormatException)) { throw new FormatException("形の表を読めない: " + e.Message, e); }
        }

        static Shapes Read(JObject root)
        {
            Require(root["version"]?.Type == JTokenType.String, "版が文字列でない");
            var table = new Shapes { Version = (string)root["version"], Columns = Integer(root["columns"]), Rows = Integer(root["rows"]) };
            Require(!string.IsNullOrEmpty(table.Version), "版が無い");
            Require(table.Columns >= 1 && table.Columns <= 26 && table.Rows >= 1 && table.Rows <= 99, "盤の列数か行数が範囲の外");
            foreach (var entry in (JObject)root["kinds"])
            {
                Require(Terminals.Keys.Any(k => k.ToString() == entry.Key), "知らない種別 " + entry.Key);
                var kind = (Kind)Enum.Parse(typeof(Kind), entry.Key);
                Require(entry.Value["provisional"]?.Type == JTokenType.Boolean, kind + " の仮表示が真偽値でない");
                Require(entry.Value["ports"] is JArray, kind + " の端子が配列でない");
                var shape = new Shape { W = Integer(entry.Value["w"]), H = Integer(entry.Value["h"]), Provisional = (bool)entry.Value["provisional"] };
                Require(shape.W >= 1 && shape.H >= 1, kind + " の寸法が 1 より小さい");
                shape.Ports = entry.Value["ports"].Select(p =>
                {
                    Require(p is JArray row && row.Count == 5, kind + " の端子は 5 項目が必要");
                    string side = (string)p[4];
                    Require(side == "N" || side == "E" || side == "S" || side == "W", kind + " の端子の辺");
                    return new Port((string)p[0], (string)p[1] == "out", new Cell(Integer(p[2]), Integer(p[3])), (Side)Enum.Parse(typeof(Side), side));
                }).ToArray();
                var names = entry.Value["ports"].Select(p => p[0] + " " + p[1]).OrderBy(s => s, StringComparer.Ordinal);
                Require(string.Join(",", names) == Terminals[kind], kind + " の端子名か入出力が違う");
                foreach (var p in shape.Ports)
                {
                    Require(p.Cell.X >= 0 && p.Cell.Y >= 0 && p.Cell.X < shape.W && p.Cell.Y < shape.H, $"{kind} の端子 {p.Name} が長方形の外");
                    var next = p.Cell.Step(p.Side);
                    Require(next.X < 0 || next.Y < 0 || next.X >= shape.W || next.Y >= shape.H, $"{kind} の端子 {p.Name} が外周に無い");
                }
                Require(shape.Ports.Select(p => (p.Cell, p.Side)).Distinct().Count() == shape.Ports.Length, kind + " の端子が同じ辺に重なる");
                table.kinds.Add(kind, shape);
            }
            Require(table.kinds.Count == Terminals.Count, "8 種がそろっていない");
            return table;
        }

        // JToken の数値キャストは小数や真偽値も整数に変換するため、先に型を検査する。
        static int Integer(JToken token)
        {
            Require(token?.Type == JTokenType.Integer, "寸法・座標は整数が必要");
            return (int)token;
        }

        static void Require(bool ok, string reason) { if (!ok) throw new FormatException("形の表: " + reason); }
    }
}
