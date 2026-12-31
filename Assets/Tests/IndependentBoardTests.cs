using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace NumberHardware
{
    public class IndependentBoardTests
    {
        // Node.js との照合は別工程。Editor だけでも保存前後の一致と B6 を調べる。
        [Test]
        public void T4_T6_T7_ExportSeededBoards()
        {
            var random = new Random(731);
            var samples = new[] { "board-add", "board-pair", "board-route", "board-left", "board-right" };
            Directory.CreateDirectory("Logs");
            using var output = new StreamWriter("Logs/independent.jsonl", false, new UTF8Encoding(false));
            for (int i = 0; i < 1000; i++)
            {
                // 最初の半分は正しい配置で定数と順序だけ変更。残りは回転・欠落・重複・移動も試す。
                var tiles = Fixture.Board(samples[i % samples.Length])
                    .Select(t => t.Kind == Kind.CONST8 ? new Tile(t.At, t.Kind, t.Facing, random.Next(-128, 128)) : t)
                    .OrderBy(_ => random.Next()).ToList();
                int j = random.Next(tiles.Count);
                var t = tiles[j];
                if (i >= 500) switch (i % 4)
                {
                    case 0: tiles[j] = new Tile(t.At, t.Kind, (Side)(((int)t.Facing + 1) % 4), t.Value); break;
                    case 1: tiles.RemoveAt(j); break;
                    case 2: tiles.Add(t); break;
                    case 3: tiles[j] = new Tile(new Cell(random.Next(4), random.Next(3)), t.Kind, t.Facing, t.Value); break;
                }

                string board = BoardFile.Export(tiles);
                var opened = BoardFile.Open(board);
                Assert.IsNull(opened.Error, board);
                CollectionAssert.AreEqual(tiles, opened.Tiles);
                var result = Evaluation.Of(opened.Tiles, Fixture.X0);
                if (i < 500) Assert.IsTrue(result.IsValid, board);
                var values = new JObject();
                if (!result.IsValid)
                {
                    Assert.IsEmpty(result.Signals);
                    Assert.IsEmpty(result.Observations);
                }
                else foreach (var tile in tiles)
                {
                    var port = tile.Kind == Kind.DISPLAY16 ? "A" : tile.Kind == Kind.SPLIT ? "Y1" : "Y";
                    var signal = result.Signals[(tile.At, port)];
                    if (tile.Kind == Kind.SPLIT) Assert.AreEqual(signal, result.Signals[(tile.At, "Y2")]);
                    bool observed = result.Observations.TryGetValue(tile.At, out var seen);
                    values[tile.At.ToString()] = new JArray(signal.Word, signal.PathOv, observed ? (bool?)seen.Ov : null,
                        seen.Flags?.C, seen.Flags?.Z, seen.Flags?.N, seen.Full);
                }
                output.WriteLine($"[{board},{values.ToString(Formatting.None)}]");
            }
        }
    }
}
