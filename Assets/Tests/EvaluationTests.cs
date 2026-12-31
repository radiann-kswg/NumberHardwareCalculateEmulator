using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static NumberHardware.Fixture;

namespace NumberHardware
{
    public class EvaluationTests
    {
        [Test]
        public void T1_Arithmetic([Values("add", "mul")] string name)
        {
            uint hash = 0x811c9dc5;
            int overflow = 0, wrong = 0;
            void Mix(uint x) => hash = unchecked((hash ^ x) * 0x01000193);
            for (int a = -128; a < 128; a++) for (int b = -128; b < 128; b++)
            {
                bool add = name == "add";
                var (word, seen) = add ? Int8.Add(Int8.Encode(a), Int8.Encode(b)) : Int8.Mul(Int8.Encode(a), Int8.Encode(b));
                int exact = add ? a + b : a * b, wrapped = (sbyte)exact;
                bool ok = word == (ushort)wrapped && seen.Ov == (wrapped != exact);
                ok &= add ? seen.Flags.Value.C == ((byte)a + (byte)b > 255) && seen.Flags.Value.Z == (wrapped == 0) && seen.Flags.Value.N == wrapped < 0 && seen.Full == null
                    : seen.Full == (ushort)exact && seen.Flags == null;
                if (!ok) wrong++;
                if (seen.Ov) overflow++;
                uint ov = seen.Ov ? 1u : 0;
                Mix(word & 255); Mix(word >> 8);
                if (add) Mix(ov | (seen.Flags.Value.C ? 2u : 0) | (seen.Flags.Value.Z ? 4u : 0) | (seen.Flags.Value.N ? 8u : 0));
                else { Mix(ov); Mix((uint)seen.Full & 255); Mix((uint)seen.Full >> 8); }
            }
            Assert.That(wrong, Is.Zero, "C# の整数演算との不一致");
            Assert.That(overflow, Is.EqualTo(name == "add" ? 16384 : 62463));
            Assert.That(overflow, Is.EqualTo((int)Cases["arithmetic"][name]["ov"]));
            Assert.That(hash, Is.EqualTo((uint)Cases["arithmetic"][name]["hash"]), "正本との不一致");
        }

        // 正本の結果 (タイルごとの出力とつながり) と、全ポートの信号・観測値を比べる
        static void AssertSame(JToken expected, Evaluation result, string name)
        {
            Assert.That(result.Diagnostics.Text(), Is.Empty, name);
            Assert.That(result.Links.Select(l => l.ToString()), Is.EquivalentTo(expected["links"].Select(l => (string)l)), name);
            var signals = (JObject)expected["signals"];
            Signal Of(Cell at) => Word((uint)signals[at.ToString()]["word"], (bool)signals[at.ToString()]["pathOV"]);
            foreach (var link in result.Links)
            {
                Assert.That(result.Signals[(link.From.Cell, link.From.Name)], Is.EqualTo(Of(link.From.Cell)), $"{name} {link}");
                Assert.That(result.Signals[(link.To.Cell, link.To.Name)], Is.EqualTo(Of(link.From.Cell)), $"{name} {link}");
            }
            Assert.That(result.Signals.Count, Is.EqualTo(result.Links.Count * 2), name);
            foreach (var entry in signals)
            {
                bool observed = result.Observations.TryGetValue(At(entry.Key), out var seen);
                Assert.That(observed, Is.EqualTo(entry.Value["ov"] != null), $"{name} {entry.Key}");
                if (!observed) continue;
                Assert.That(seen.Ov, Is.EqualTo((bool)entry.Value["ov"]));
                Assert.That(seen.Full, Is.EqualTo((ushort?)entry.Value["full"]));
                Assert.That(seen.Flags?.C, Is.EqualTo((bool?)entry.Value["c"]));
                Assert.That(seen.Flags?.Z, Is.EqualTo((bool?)entry.Value["z"]));
                Assert.That(seen.Flags?.N, Is.EqualTo((bool?)entry.Value["n"]));
            }
        }

        [Test]
        public void T2_Boards()
        {
            Assert.That(Boards["boards"].Count(), Is.EqualTo(8));
            foreach (var board in Boards["boards"]) AssertSame(board, Evaluation.Of(Tiles(board["tiles"]), X0), (string)board["name"]);
        }

        [TestCase("board-add", "C2", 0x0008u, false)]
        [TestCase("board-pair", "A1", 0x0008u, false)]
        [TestCase("board-pair", "D2", 0x000Fu, false)]
        [TestCase("pair-overflow", "A1", 0xFF96u, true)]
        [TestCase("pair-overflow", "D2", 0xFF88u, true)]
        [TestCase("board-left", "D3", 0x007Fu, true)]
        [TestCase("board-right", "C3", 0x007Fu, false)]
        [TestCase("board-route", "D3", 0xFF96u, true)]
        [TestCase("left-carry", "D3", 0xFF81u, true)]
        [TestCase("right-carry", "C3", 0xFF81u, true)]
        public void T2_Displays(string board, string at, uint word, bool ov) =>
            Assert.That(Evaluation.Of(Board(board), X0).Shown(at), Is.EqualTo(Word(word, ov)));

        [Test]
        public void T2_StageOverflowIsSeparate()
        {
            Assert.That(Evaluation.Of(Board("pair-overflow"), X0).Observations[At("C2")].Full, Is.EqualTo(0x1388));
            Assert.That(Evaluation.Of(Board("board-left"), X0).Observations[At("C3")].Ov, Is.True);
            Assert.That(Evaluation.Of(Board("left-carry"), X0).Observations[At("C3")].Ov, Is.False);
            Assert.That(Evaluation.Of(Board("right-carry"), X0).Observations[At("B3")].Ov, Is.False);
        }

        [Test]
        public void T3_T4_SameVerdictAsCanon()
        {
            int accepted = 0;
            foreach (var c in Cases["cases"])
            {
                var result = Evaluation.Of(Tiles(c["tiles"]), X0);
                if (c["rejected"] == null) { AssertSame(c, result, (string)c["name"]); accepted++; continue; }
                Assert.That(result.IsValid, Is.False, (string)c["name"]);
                Assert.That(result.Signals.Count + result.Observations.Count + result.Links.Count, Is.Zero, (string)c["name"]);
            }
            Assert.That(accepted, Is.EqualTo(32));
        }

        [TestCase("B2 CONST8 E 3,D2 DISPLAY16 E", "B2 E Y PortToEmpty|D2 W A PortToEmpty")]
        [TestCase("B2 CONST8 E 3,C2 CONST8 W 5,A1 DISPLAY16 N", "A1 S A PortToEmpty|B2 E Y OutputToOutput|C2 W Y OutputToOutput")]
        [TestCase("B2 DISPLAY16 W,C2 DISPLAY16 E", "B2 E A InputToInput|C2 W A InputToInput")]
        [TestCase("A1 CONST8 N 3", "NoDisplay|A1 N Y PortOffBoard")]
        [TestCase("B2 CONST8 E 1,C2 DISPLAY16 S", "B2 E Y PortToBlank|C2 N A PortToEmpty")]
        [TestCase("E1 CONST8 S 3", "NoDisplay|E1 OffBoard")]
        [TestCase("D1 CONST8 E 3,E1 DISPLAY16 E", "D1 E Y PortOffBoard|E1 OffBoard")]
        [TestCase("B2 CONST8 E 3,B2 CONST8 E 3,C2 DISPLAY16 E", "B2 Overlap")]
        [TestCase("A2 CONST8 E 1,B2 SPLIT E,C2 DISPLAY16 E", "B2 N Y2 PortToEmpty")]
        [TestCase("B2 CONST8 E 128,C2 DISPLAY16 E", "B2 ValueOutOfRange")]
        [TestCase("B2 CONST8 E -129,C2 DISPLAY16 E", "B2 ValueOutOfRange")]
        [TestCase("A1 RIGHT E,B1 RIGHT S,B2 RIGHT W,A2 RIGHT N,C3 CONST8 E 5,D3 DISPLAY16 E", "A1 Loop|B1 Loop|A2 Loop|B2 Loop")]
        public void T4_ReasonsWithPlaces(string board, string expected) =>
            Assert.That(Evaluation.Of(Tiles(board), X0).Diagnostics.Text(), Is.EqualTo(expected.Split('|')));

        [Test]
        public void T5_InvalidWords()
        {
            for (uint word = 0; word < 0x20000; word++)
                Assert.That(Int8.IsValid(word), Is.EqualTo(word < 0x10000 && word >> 8 == ((word & 128) != 0 ? 255u : 0)));
            Assert.That(Int8.IsValid(0x0080) || Int8.IsValid(0xFF00), Is.False);
            for (int v = -128; v < 128; v++) Assert.That(Int8.Decode(Int8.Encode(v)), Is.EqualTo(v));
        }

        [Test]
        public void T6_OrderDoesNotMatter()
        {
            var broken = Tiles("B2 CONST8 E 3,B2 CONST8 E 300,C2 DISPLAY16 S,A1 ADD8 N,D3 SPLIT W");
            foreach (var tiles in new[] { Board("board-pair"), Board("board-route"), broken })
            {
                var first = Evaluation.Of(tiles, X0);
                for (int shift = 0; shift < tiles.Length * 2; shift++)
                {
                    var other = tiles.Skip(shift % tiles.Length).Concat(tiles.Take(shift % tiles.Length));
                    var result = Evaluation.Of((shift < tiles.Length ? other : other.Reverse()).ToArray(), X0);
                    Assert.That(result.Diagnostics.Text(), Is.EqualTo(first.Diagnostics.Text()));
                    Assert.That(result.Signals, Is.EquivalentTo(first.Signals));
                    Assert.That(result.Links.Select(l => l.ToString()), Is.EqualTo(first.Links.Select(l => l.ToString())));
                }
            }
        }

        // 期待値は 6.2 節の回転の式から手で求めた。B2 に置いたときの、占めるます | 端子
        static IEnumerable<TestCaseData> Turned()
        {
            const string square = "B2 C2 B3 C3", wide = "B2 C2", deep = "B2 B3";
            yield return new TestCaseData(X1, Kind.ADD8, new[] {
                square + "|C2.N.Y C3.S.A B3.W.B", square + "|C3.E.Y B3.W.A B2.N.B",
                square + "|B3.S.Y B2.N.A C2.E.B", square + "|B2.W.Y C2.E.A C3.S.B" });
            yield return new TestCaseData(X2, Kind.MUL8, new[] {
                wide + "|C2.N.Y C2.S.A B2.W.B", deep + "|B3.E.Y B3.W.A B2.N.B",
                wide + "|B2.S.Y B2.N.A C2.E.B", deep + "|B2.W.Y B2.E.A B3.S.B" });
            yield return new TestCaseData(X3, Kind.MUL8, new[] {
                wide + "|B2.N.Y B2.S.A B2.W.B", deep + "|B2.E.Y B2.W.A B2.N.B",
                wide + "|C2.S.Y C2.N.A C2.E.B", deep + "|B3.W.Y B3.E.A B3.S.B" });
            yield return new TestCaseData(X4, Kind.MUL8, new[] {
                deep + "|B2.N.Y B3.S.A B3.W.B", wide + "|C2.E.Y B2.W.A B2.N.B",
                deep + "|B3.S.Y B2.N.A B2.E.B", wide + "|B2.W.Y C2.E.A C2.S.B" });
        }

        [TestCaseSource(nameof(Turned))]
        public void T10_Rotation(Shapes shapes, Kind kind, string[] expected)
        {
            for (int side = 0; side < 4; side++)
            {
                var print = shapes.Place(kind, At("B2"), (Side)side);
                string text = string.Join(" ", print.Cells) + "|" + string.Join(" ", print.Ports.OrderBy(p => p.Name == "Y" ? 0 : 1).ThenBy(p => p.Name));
                Assert.That(text, Is.EqualTo(expected[side]), ((Side)side).ToString());
            }
        }

        [Test]
        public void T10_Boards()
        {
            var pair = Board("board-pair");
            foreach (var (tiles, shapes, sum, product) in new[] {
                (WideA6, X2, "D3", "A1"), (DeepA6, X4, "A2", "E3"), (pair, X3, "A1", "D2"), (pair, X0, "A1", "D2") })
            {
                var result = Evaluation.Of(tiles, shapes);
                Assert.That(result.Diagnostics.Text(), Is.Empty);
                Assert.That(result.Shown(sum), Is.EqualTo(Word(8)));
                Assert.That(result.Shown(product), Is.EqualTo(Word(15)));
            }
            Reason[] Reasons(Tile[] tiles, Shapes shapes) => Evaluation.Of(tiles, shapes).Diagnostics.Select(d => d.Reason).ToArray();
            Assert.That(Reasons(WideA6, X3), Is.Not.Empty);
            Assert.That(Reasons(WideA6, X0), Is.Not.Empty);
            Assert.That(Evaluation.Of(DeepA6, X2).Diagnostics.Text(), Does.Contain("E3 OffBoard"));
            Assert.That(Reasons(pair, X2).Distinct(), Is.Not.Empty.And.SubsetOf(new[] { Reason.PortToBlank, Reason.PortToEmpty, Reason.PortOffBoard }));
            Assert.That(Evaluation.Of(pair, X4).Diagnostics.Text(), Does.Contain("D2 Overlap"));
            Assert.That(X2.Place(Kind.MUL8, At("C2"), Side.E).Cells, Is.EqualTo(new[] { At("C2"), At("C3") }));
            Assert.That(X4.Place(Kind.MUL8, At("C2"), Side.E).Cells, Is.EqualTo(new[] { At("C2"), At("D2") }));
        }

        [Test]
        public void T10_OverlapOffBoardAndShiftedPort()
        {
            Assert.That(Evaluation.Of(Tiles("B2 ADD8 N,C3 DISPLAY16 N"), X1).Diagnostics.Text(), Does.Contain("C3 Overlap"));
            Assert.That(Evaluation.Of(Tiles("D3 ADD8 N"), X1).Diagnostics.Text(), Does.Contain("D3 OffBoard"));
            // Y は C2 の北。C1 の表示器にはつながり、1 ますずれた B1 にはつながらない
            Assert.That(Evaluation.Of(Tiles("B2 ADD8 N,C1 DISPLAY16 N"), X1).Diagnostics.Text(), Has.None.Contains("C2 N").And.None.Contains("C1"));
            Assert.That(Evaluation.Of(Tiles("B2 ADD8 N,B1 DISPLAY16 N"), X1).Diagnostics.Text(),
                Does.Contain("C2 N Y PortToEmpty").And.Contain("B1 S A PortToBlank"));
        }

        [Test]
        public void T14_SignalErrorsSpreadLikeCanon()
        {
            Assert.That(Cases["faults"].Count(), Is.EqualTo(15));
            foreach (var fault in Cases["faults"])
            {
                var tiles = Board((string)fault["board"]);
                var normal = Evaluation.Of(tiles, X0);
                var at = At((string)fault["at"]);
                var result = Evaluation.Of(tiles, X0, new Dictionary<(Cell, string), uint> { [(at, (string)fault["port"])] = 0x0080 });
                Assert.That(result.IsValid, Is.True);
                var err = fault["err"].Select(e => At((string)e)).ToHashSet();
                foreach (var tile in tiles)
                {
                    // 正本はタイルの出力 (表示器は受けた値) で数える
                    foreach (var port in X0.Place(tile).Ports.Where(p => p.IsOutput || tile.Kind == Kind.DISPLAY16))
                        Assert.That(result.Signals[(tile.At, port.Name)], Is.EqualTo(err.Contains(tile.At) ? Signal.Error : normal.Signals[(tile.At, port.Name)]), $"{fault} {tile}");
                    Assert.That(result.Observations.ContainsKey(tile.At), Is.EqualTo(normal.Observations.ContainsKey(tile.At) && !err.Contains(tile.At)), $"{fault} {tile}");
                }
            }
            var sum = Evaluation.Of(Board("board-pair"), X0, new Dictionary<(Cell, string), uint> { [(At("B1"), "B")] = 0x0080 });
            Assert.That(sum.Shown("A1").IsError, Is.True);
            Assert.That(sum.Shown("D2"), Is.EqualTo(Word(15)));
            Assert.Throws<InvalidOperationException>(() => _ = sum.Shown("A1").Word);
        }

        [TestCase("\"version\": \"1\"", "\"version\": \"\"")]
        [TestCase("\"columns\": 4", "\"columns\": 0")]
        [TestCase("\"columns\": 4", "\"columns\": 3.5")]
        [TestCase("\"version\": \"1\"", "\"version\": 1")]
        [TestCase("\"h\": 1", "\"h\": true")]
        [TestCase("\"provisional\": true", "\"provisional\": 1")]
        [TestCase("\"out\", 0, 0", "\"out\", 0.1, 0")]
        [TestCase("\"out\", 0, 0, \"N\"", "\"out\", 0, 0, \"N\", 1")]
        [TestCase("\"rows\": 3,", "")]
        [TestCase("\"RIGHT\":", "\"LEFT\":")]
        [TestCase("\"WIRE\":", "\"FADD\":")]
        [TestCase("\"WIRE\":", "\"4\":")]
        [TestCase("[\"Y1\", \"out\", 0, 0, \"N\"]", "[\"Y1\", \"out\", 0, 1, \"N\"]")]
        [TestCase("[\"Y1\", \"out\", 0, 0, \"N\"]", "[\"Y1\", \"in\", 0, 0, \"N\"]")]
        [TestCase("[\"Y1\", \"out\", 0, 0, \"N\"]", "[\"Y1\", \"out\", 0, 0, \"S\"]")]
        [TestCase("[\"Y1\", \"out\", 0, 0, \"N\"]", "[\"Y3\", \"out\", 0, 0, \"N\"]")]
        [TestCase("\"CONST8\": {\"w\": 1", "\"CONST8\": {\"w\": 0")]
        public void ShapesRejectBadTables(string from, string to)
        {
            string text = File.ReadAllText("Assets/Resources/shapes.json");
            Assert.That(text, Does.Contain(from));
            Assert.Throws<FormatException>(() => Shapes.Parse(text.Replace(from, to)));
        }
    }
}
