using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace NumberHardware
{
    /// <summary>期待値と形の表の読み込み、盤の短い書き方。</summary>
    static class Fixture
    {
        public static readonly JObject Boards = Json("Assets/Resources/boards.json"), Cases = Json("Assets/Tests/cases.json");
        public static readonly Shapes X0 = Load("Assets/Resources/shapes.json"), X1 = Load("Assets/Tests/shapes-x1.json"),
            X2 = Load("Assets/Tests/shapes-x2.json"), X3 = Load("Assets/Tests/shapes-x3.json"), X4 = Load("Assets/Tests/shapes-x4.json");

        // 回答の記録 (docs/QUESTIONS_FIRMWARE.md) の A6
        public static readonly Tile[] WideA6 = Tiles("D1 CONST8 W 5,C1 SPLIT W,A3 CONST8 E 3,B3 SPLIT E,C3 ADD8 E,D3 DISPLAY16 E,B1 MUL8 W,A1 DISPLAY16 W,C2 WIRE S");
        public static readonly Tile[] DeepA6 = Tiles("D2 CONST8 W 5,C2 SPLIT W,A3 CONST8 E 3,B3 SPLIT E,B2 ADD8 W,A2 DISPLAY16 W,C3 MUL8 E,E3 DISPLAY16 E");

        static JObject Json(string path) => JObject.Parse(File.ReadAllText(path));
        static Shapes Load(string path) => Shapes.Parse(File.ReadAllText(path));

        public static Tile[] Board(string name) => Tiles(Boards["boards"].Single(b => (string)b["name"] == name)["tiles"]);
        public static Tile[] Tiles(JToken tiles) => tiles.Select(t => Tile((string)t[0], (string)t[1], (string)t[2], t.Count() > 3 ? (int)t[3] : 0)).ToArray();
        public static Tile[] Tiles(string text) => text.Split(',').Select(t => t.Split(' ')).Select(t => Tile(t[0], t[1], t[2], t.Length > 3 ? int.Parse(t[3]) : 0)).ToArray();

        static Tile Tile(string at, string kind, string side, int value) =>
            new Tile(At(at), (Kind)Enum.Parse(typeof(Kind), kind), (Side)Enum.Parse(typeof(Side), side), value);

        public static Cell At(string text) => Cell.TryParse(text, out var cell) ? cell : throw new FormatException(text);
        public static Signal Word(uint word, bool ov = false) => new Signal(WordType.INT8, word, ov);
        public static Signal Shown(this Evaluation result, string at) => result.Signals[(At(at), "A")];
        public static string[] Text(this IEnumerable<Diagnostic> found) => found.Select(d => d.ToString()).ToArray();
    }
}
