using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace NumberHardware
{
    /// <summary>Web プレイヤーでも T1 と T2 を照合する。画面で編集中の盤は使わない。</summary>
    public static class SelfTest
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void OnLoad()
        {
            if (!Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var url) ||
                !url.Query.TrimStart('?').Split('&').Any(p => p == "selftest" || p.StartsWith("selftest=", StringComparison.Ordinal))) return;
            string text;
            try
            {
                var shapes = Shapes.Parse(Resources.Load<TextAsset>("shapes").text);
                var boards = (JArray)JObject.Parse(Resources.Load<TextAsset>("boards").text)["boards"];
                text = Run(shapes, boards);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                text = "SELFTEST  照合に失敗";
            }
            Debug.Log(text);
            var screen = UnityEngine.Object.FindFirstObjectByType<UIDocument>().rootVisualElement.Q("screen");
            screen.Insert(0, new Label(text) { style = { unityTextAlign = TextAnchor.MiddleCenter, flexShrink = 0 } });
        }

        public static string Run(Shapes shapes, JArray boards)
        {
            int pairs = 0, addOv = 0, mulOv = 0, wrong = 0;
            for (int a = -128; a <= 127; a++) for (int b = -128; b <= 127; b++)
            {
                pairs++;
                uint x = Int8.Encode(a), y = Int8.Encode(b);
                var (sum, add) = Int8.Add(x, y);
                var (product, mul) = Int8.Mul(x, y);
                int s = a + b, p = a * b;
                if (add.Ov) addOv++;
                if (mul.Ov) mulOv++;
                if (sum != unchecked((ushort)(sbyte)s) || add.Ov != (s < -128 || s > 127) ||
                    add.Flags?.C != ((a & 255) + (b & 255) > 255) || add.Flags?.Z != ((s & 255) == 0) ||
                    add.Flags?.N != ((s & 128) != 0) || add.Full != null) wrong++;
                if (product != unchecked((ushort)(sbyte)p) || mul.Ov != (p < -128 || p > 127) ||
                    mul.Full != unchecked((ushort)p) || mul.Flags != null) wrong++;
            }
            if (pairs != 65536 || addOv != 16384 || mulOv != 62463) wrong++;
            if (boards.Count != 8 || boards.Select(b => (string)b["name"]).Distinct().Count() != 8) wrong++;
            foreach (var board in boards) if (!Matches(shapes, board)) wrong++;
            return $"SELFTEST  ADD8 {pairs} (OV {addOv})  MUL8 {pairs} (OV {mulOv})  盤 {boards.Count}  不一致 {wrong}";
        }

        // 正本の 1×1 の盤。各つながりの送信端・受信端と、表示器を含む全タイルの観測値を照合。
        static bool Matches(Shapes shapes, JToken board)
        {
            var tiles = BoardFile.ReadTiles((JArray)board["tiles"]);
            var result = Evaluation.Of(tiles, shapes);
            var signals = (JObject)board["signals"];
            if (!result.IsValid || result.Signals.Count != result.Links.Count * 2 || tiles.Length != signals.Count ||
                !result.Links.Select(l => l.ToString()).OrderBy(s => s, StringComparer.Ordinal)
                    .SequenceEqual(board["links"].Values<string>().OrderBy(s => s, StringComparer.Ordinal))) return false;
            Signal Expected(Cell cell)
            {
                var data = signals[cell.ToString()];
                return new Signal(WordType.INT8, (uint)data["word"], (bool)data["pathOV"]);
            }
            foreach (var link in result.Links)
            {
                var signal = Expected(link.From.Cell);
                if (!signal.Equals(result.Signals[(link.From.Cell, link.From.Name)]) ||
                    !signal.Equals(result.Signals[(link.To.Cell, link.To.Name)])) return false;
            }
            foreach (var tile in tiles)
            {
                if (tile.Kind == Kind.DISPLAY16 && !Expected(tile.At).Equals(result.Signals[(tile.At, "A")])) return false;
                var data = signals[tile.At.ToString()];
                bool seen = result.Observations.TryGetValue(tile.At, out var obs);
                if (seen != (data["ov"] != null)) return false;
                if (seen && (obs.Ov != (bool)data["ov"] || obs.Full != (ushort?)data["full"] ||
                    obs.Flags?.C != (bool?)data["c"] || obs.Flags?.Z != (bool?)data["z"] || obs.Flags?.N != (bool?)data["n"])) return false;
            }
            return true;
        }
    }
}
