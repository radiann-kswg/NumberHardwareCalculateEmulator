using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static NumberHardware.Fixture;

namespace NumberHardware
{
    public class AppTests
    {
        static BoardEditor Editing(Shapes shapes, IEnumerable<Tile> tiles)
        {
            var editor = new BoardEditor(shapes);
            editor.Open(tiles);
            return editor;
        }

        [Test]
        public void T5_EditorRefusesValues()
        {
            var editor = Editing(X0, Board("board-add"));
            Assert.That(editor.SetValue(editor.Tiles[0], 128), Is.EqualTo(Refusal.ValueOutOfRange));
            Assert.That(editor.SetValue(editor.Tiles[0], -129), Is.EqualTo(Refusal.ValueOutOfRange));
            Assert.That(editor.Place(new Tile(At("D3"), Kind.CONST8, Side.E, 200)), Is.EqualTo(Refusal.ValueOutOfRange));
            Assert.That(editor.Tiles, Is.EqualTo(Board("board-add")));
            Assert.That(editor.CanUndo, Is.False);
            Assert.That(editor.SetValue(editor.Tiles[0], -128), Is.EqualTo(Refusal.None));
        }

        [Test]
        public void T7_SavedShapeVersionIsText()
        {
            const string oldVersion = "2026-12-31T00:00:00";
            var tiles = Board("board-pair");
            var json = System.IO.File.ReadAllText("Assets/Resources/shapes.json").Replace("\"1\"", "\"" + oldVersion + "\"");
            var opened = BoardFile.Open(BoardFile.Save(tiles, Shapes.Parse(json).Version));
            Assert.That(opened.Shapes, Is.EqualTo(oldVersion));
            Assert.That(opened.Tiles, Is.EqualTo(tiles));
            Assert.That(Evaluation.Of(opened.Tiles, X4).Diagnostics.Text(), Does.Contain("D2 Overlap"));
        }

        [Test]
        public void T7_LargeImportedBoardCanBeSavedAgain()
        {
            // 同じますに重なるタイルも、構成エラーのまま保存できる。
            var rows = Enumerable.Repeat("[\"A1\",\"WIRE\",\"N\"]", 5400);
            var opened = BoardFile.Open("{\"tiles\":[" + string.Join(",", rows) + "]}");
            Assert.That(opened.Error, Is.Null);
            var restored = BoardFile.Open(BoardFile.Save(opened.Tiles, "1"));
            Assert.That(restored.Tiles, Is.EqualTo(opened.Tiles));
        }

        [Test]
        public void T7_StandardJsonEscapesAndNegativeZero()
        {
            var opened = BoardFile.Open("{\"tiles\":[[\"\\u00411\",\"CONST8\",\"E\",-0]]}");
            Assert.That(opened.Error, Is.Null);
            Assert.That(opened.Tiles, Is.EqualTo(Tiles("A1 CONST8 E 0")));
        }

        [Test]
        public void T7_RoundTrip()
        {
            Assert.That((string)Boards["canon"]["processor"], Does.StartWith(BoardFile.Source));
            foreach (var name in Boards["boards"].Select(b => (string)b["name"]))
            {
                var tiles = Board(name);
                foreach (var (text, shapes) in new[] { (BoardFile.Save(tiles, X0.Version), "1"), (BoardFile.Export(tiles), null) })
                {
                    var opened = BoardFile.Open(text);
                    Assert.That(opened.Error, Is.Null);
                    Assert.That(opened.Shapes, Is.EqualTo(shapes));
                    Assert.That(opened.Tiles, Is.EqualTo(tiles));
                    Assert.That(Evaluation.Of(opened.Tiles, X0).Signals, Is.EquivalentTo(Evaluation.Of(tiles, X0).Signals));
                }
            }
            var half = Tiles("B2 ADD8 E,E9 CONST8 N -5,B2 WIRE N");
            Assert.That(BoardFile.Open(BoardFile.Save(half, "1")).Tiles, Is.EqualTo(half));
            Assert.That(Evaluation.Of(half, X0).Signals, Is.Empty);
            Assert.That(BoardFile.Open(BoardFile.Save(new Tile[0], "1")).Tiles, Is.Empty);
        }

        [TestCase("")]
        [TestCase("{\"tiles\":[")]
        [TestCase("{\"tiles\":[]} x")]
        [TestCase("{tiles:[]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",01]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",0x7f]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",1, ]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"WIRE\",\"E\"],\n]}")]
        [TestCase("{\"tiles\":[],}")]
        [TestCase("{\"tiles\":[/* */]}")]
        [TestCase("[]")]
        [TestCase("{}")]
        [TestCase("{\"tiles\":[],\"tiles\":[]}")]
        [TestCase("{\"tiles\":{}}")]
        [TestCase("{\"tiles\":[],\"name\":\"x\"}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"WIRE\",\"E\",1]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"WIRE\"]]}")]
        [TestCase("{\"tiles\":[\"A1\"]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"FADD\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"4\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"wire\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"WIRE\",\"NE\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"WIRE\",\"0\"]]}")]
        [TestCase("{\"tiles\":[[\"a1\",\"WIRE\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A0\",\"WIRE\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A01\",\"WIRE\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[1,\"WIRE\",\"E\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",128]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",-129]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",1.5]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",\"1\"]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",null]]}")]
        [TestCase("{\"tiles\":[[\"A1\",\"CONST8\",\"E\",99999999999999999999999]]}")]
        [TestCase("{\"format\":2,\"source\":\"5fe3ba3\",\"shapes\":\"1\",\"board\":{\"tiles\":[]}}")]
        [TestCase("{\"format\":99999999999999999999999,\"source\":\"5fe3ba3\",\"shapes\":\"1\",\"board\":{\"tiles\":[]}}")]
        [TestCase("{\"format\":1,\"source\":\"5fe3ba3\",\"board\":{\"tiles\":[]}}")]
        [TestCase("{\"format\":1,\"source\":\"5fe3ba3\",\"shapes\":\"1\",\"board\":{\"tiles\":[]},\"x\":1}")]
        [TestCase("{\"format\":1,\"source\":\"5fe3ba3\",\"shapes\":1,\"board\":{\"tiles\":[]}}")]
        [TestCase("{\"format\":1,\"source\":\"5fe3ba3\",\"shapes\":\"1\",\"board\":[]}")]
        public void T7_BrokenFiles(string text)
        {
            var opened = BoardFile.Open(text);
            Assert.That(opened.Error, Is.Not.Empty.And.Not.Null);
            Assert.That(opened.Tiles, Is.Null);
        }

        [TestCase("{broken")]
        [TestCase("")]
        public void T7_AutosaveKeepsUnreadable(string original)
        {
            string kept = original;
            var auto = new Autosave(() => kept, text => kept = text);
            var opened = auto.Start();
            Assert.That(opened.Error, Is.Not.Null);
            Assert.That(opened.Tiles, Is.Empty);
            auto.Store(Board("board-add"), "1");
            Assert.That(kept, Is.EqualTo(original));
            Assert.That(auto.Unreadable, Is.EqualTo(original));
            auto.Release();
            auto.Store(Board("board-add"), "old");
            var again = new Autosave(() => kept, text => kept = text).Start();
            Assert.That(again.Tiles, Is.EqualTo(Board("board-add")));
            Assert.That(again.Shapes, Is.EqualTo("old"));
            Assert.That(new Autosave(() => null, _ => { }).Start().Tiles, Is.Empty);
        }

        [Test]
        public void T12_RefusedEditsChangeNothing()
        {
            foreach (var (shapes, tiles, refused) in new (Shapes, Tile[], (Func<BoardEditor, Refusal>, Refusal)[])[]
            {
                (X0, Board("board-add"), new (Func<BoardEditor, Refusal>, Refusal)[] {
                    (e => e.Place(new Tile(At("B2"), Kind.WIRE, Side.N)), Refusal.Overlap),
                    (e => e.Place(new Tile(At("E1"), Kind.WIRE, Side.N)), Refusal.OffBoard),
                    (e => e.Move(e.Tiles[0], At("B1")), Refusal.Overlap),
                    (e => e.Move(e.Tiles[0], At("A4")), Refusal.OffBoard),
                    (e => e.Move(new Tile(At("D3"), Kind.WIRE, Side.N), At("D1")), Refusal.NoTile) }),
                (X2, Tiles("D1 MUL8 E,A1 MUL8 N,B2 WIRE N"), new (Func<BoardEditor, Refusal>, Refusal)[] {
                    (e => e.Rotate(e.Tiles[0], 1), Refusal.OffBoard),
                    (e => e.Move(e.Tiles[0], At("D3")), Refusal.OffBoard),
                    (e => e.Move(e.Tiles[1], At("A2")), Refusal.Overlap),
                    (e => e.Place(new Tile(At("B1"), Kind.WIRE, Side.N)), Refusal.Overlap) })
            })
            {
                var editor = Editing(shapes, tiles);
                Assert.That(editor.SetValue(new Tile(At("D3"), Kind.CONST8, Side.N), 1), Is.EqualTo(Refusal.NoTile));
                foreach (var (edit, refusal) in refused)
                {
                    Assert.That(edit(editor), Is.EqualTo(refusal));
                    Assert.That(editor.Tiles, Is.EqualTo(tiles));
                    Assert.That(editor.CanUndo || editor.CanRedo, Is.False);
                }
            }
        }

        [Test]
        public void T12_UndoAndRedo()
        {
            var editor = Editing(X0, Board("board-add"));
            var states = new List<Tile[]> { editor.Tiles.ToArray() };
            foreach (Func<Refusal> edit in new Func<Refusal>[] {
                () => editor.Place(new Tile(At("D3"), Kind.CONST8, Side.W, 9)),
                () => editor.Move(editor.At(At("D3")).Value, At("A1")),
                () => editor.Rotate(editor.At(At("A1")).Value, -1),
                () => editor.SetValue(editor.At(At("A1")).Value, -7),
                () => editor.Remove(editor.At(At("B2")).Value) })
            {
                Assert.That(edit(), Is.EqualTo(Refusal.None));
                Assert.That(editor.Tiles, Is.Not.EqualTo(states.Last()));
                states.Add(editor.Tiles.ToArray());
            }
            Assert.That(states[4], Does.Contain(new Tile(At("A1"), Kind.CONST8, Side.S, -7)));
            editor.Move(editor.At(At("A1")).Value, At("A2")); // 断られた操作は履歴に入らない
            editor.Rotate(editor.At(At("A1")).Value, 4); // 変わらない操作も入らない
            for (int i = states.Count - 2; i >= 0; i--) { editor.Undo(); Assert.That(editor.Tiles, Is.EqualTo(states[i])); }
            Assert.That(editor.CanUndo, Is.False);
            for (int i = 1; i < states.Count; i++) { editor.Redo(); Assert.That(editor.Tiles, Is.EqualTo(states[i])); }
            Assert.That(editor.CanRedo, Is.False);
            editor.Undo();
            editor.Remove(editor.Tiles[0]);
            Assert.That(editor.CanRedo, Is.False);
            editor.Open(Board("board-pair"));
            Assert.That(editor.CanUndo, Is.False);
        }

        [Test]
        public void ValueCanChangeOnLoadedOverlap()
        {
            var editor = Editing(X0, Tiles("B2 CONST8 E 1,B2 WIRE N"));
            Assert.That(editor.SetValue(editor.Tiles[0], 2), Is.EqualTo(Refusal.None));
            Assert.That(editor.Move(editor.Tiles[0], At("B1")), Is.EqualTo(Refusal.None));
        }

        [Test]
        public void T13_ZeroErrorAndNothingDiffer()
        {
            Assert.That(Shown.Of(Word(0)).ToString(), Is.EqualTo("OK 0 0x00 0x0000"));
            Assert.That(Shown.Of(Word(0xFF96, true)).ToString(), Is.EqualTo("OV -106 0x96 0xFF96"));
            Assert.That(Shown.Of(Signal.Error).ToString(), Is.EqualTo("ERR ERR  "));
            Assert.That(Shown.Of(null).ToString(), Is.EqualTo("— — — —"));

            var editor = Editing(X0, Board("board-add"));
            var good = Evaluation.Of(editor.Tiles, X0);
            Assert.That(Display.Observed(good, editor.At(At("B2")).Value), Is.EqualTo(new[] { ("段の OV", "0"), ("C", "0"), ("Z", "0"), ("N", "0") }));
            editor.Rotate(editor.At(At("B2")).Value, 1);
            var bad = Evaluation.Of(editor.Tiles, X0);
            Assert.That(bad.Diagnostics.Select(Display.Message), Is.Not.Empty.And.All.Not.Empty);
            foreach (var tile in editor.Tiles)
            {
                foreach (var port in X0.Place(tile).Ports) Assert.That(Display.Port(bad, tile, port.Name).Mark, Is.EqualTo(Mark.None));
                Assert.That(Display.Observed(bad, tile).Select(r => r.text), Is.All.EqualTo("—"));
            }
        }

        [Test]
        public void T13_SignalErrorHidesObservations()
        {
            var tiles = Board("board-pair");
            var result = Evaluation.Of(tiles, X0, new Dictionary<(Cell, string), uint> { [(At("B1"), "A")] = 0x0080 });
            var editor = Editing(X0, tiles);
            Assert.That(Display.Port(result, editor.At(At("A1")).Value, "A").Dec, Is.EqualTo("ERR"));
            Assert.That(Display.Observed(result, editor.At(At("B1")).Value).Select(r => r.text), Is.All.EqualTo("—"));
            Assert.That(Display.Port(result, editor.At(At("D2")).Value, "A").Dec, Is.EqualTo("15"));
            Assert.That(Display.Observed(result, editor.At(At("C2")).Value)[1].text, Is.EqualTo("15（0x000F）"));
        }

        [Test]
        public void T11_SameCodeShowsOtherShapes()
        {
            foreach (var (tiles, shapes, sum, product) in new[] { (WideA6, X2, "D3", "A1"), (DeepA6, X4, "A2", "E3") })
            {
                var editor = Editing(shapes, tiles);
                var result = Evaluation.Of(editor.Tiles, shapes);
                Assert.That(Display.Port(result, editor.At(At(sum)).Value, "A").ToString(), Is.EqualTo("OK 8 0x08 0x0008"));
                Assert.That(Display.Port(result, editor.At(At(product)).Value, "A").ToString(), Is.EqualTo("OK 15 0x0F 0x000F"));
            }
        }
    }
}
