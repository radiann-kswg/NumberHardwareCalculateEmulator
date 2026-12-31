using System.Collections.Generic;
using System.Globalization;

namespace NumberHardware
{
    public enum Mark { None, Ok, Overflow, Error }

    /// <summary>1 つの信号を画面に出す文字と印。値が無いことと 0 を見分けられるようにする。</summary>
    public readonly struct Shown
    {
        const string Nothing = "—";
        public readonly Mark Mark;
        /// <summary>Dec は十進、Hex は表示器の 2 桁、Word はポート全体の 4 桁。</summary>
        public readonly string Dec, Hex, Word;

        Shown(Mark mark, string dec, string hex, string word) { Mark = mark; Dec = dec; Hex = hex; Word = word; }

        public static Shown Of(Signal? signal)
        {
            if (!(signal is Signal s)) return new Shown(Mark.None, Nothing, Nothing, Nothing);
            if (s.IsError) return new Shown(Mark.Error, "ERR", "", "");
            return new Shown(s.PathOv ? Mark.Overflow : Mark.Ok, Int8.Decode(s.Word).ToString(CultureInfo.InvariantCulture),
                "0x" + (s.Word & 255).ToString("X2"), "0x" + s.Word.ToString("X4"));
        }

        public string MarkText => Mark switch { Mark.Ok => "OK", Mark.Overflow => "OV", Mark.Error => "ERR", _ => Nothing };
        public override string ToString() => $"{MarkText} {Dec} {Hex} {Word}";
    }

    /// <summary>評価の結果を画面の文字にする。計算はしない。</summary>
    public static class Display
    {
        public static Shown Port(Evaluation result, Tile tile, string port) =>
            Shown.Of(result.Signals.TryGetValue((tile.At, port), out var signal) ? signal : (Signal?)null);

        /// <summary>演算のタイルの観測値を (名前, 文字) で返す。演算でないタイルは空。値が無いときは「—」。</summary>
        public static IReadOnlyList<(string name, string text)> Observed(Evaluation result, Tile tile)
        {
            var rows = new List<(string, string)>();
            if (tile.Kind != Kind.ADD8 && tile.Kind != Kind.MUL8) return rows;
            bool any = result.Observations.TryGetValue(tile.At, out var seen);
            string Bit(bool? bit) => bit.HasValue ? bit.Value ? "1" : "0" : "—";
            rows.Add(("段の OV", Bit(any ? seen.Ov : (bool?)null)));
            if (tile.Kind == Kind.ADD8)
            {
                rows.Add(("C", Bit(seen.Flags?.C)));
                rows.Add(("Z", Bit(seen.Flags?.Z)));
                rows.Add(("N", Bit(seen.Flags?.N)));
            }
            else rows.Add(("全積", seen.Full is ushort full ? $"{((short)full).ToString(CultureInfo.InvariantCulture)}（0x{full:X4}）" : "—"));
            return rows;
        }

        public static string SideName(Side side) => side switch { Side.N => "上", Side.E => "右", Side.S => "下", _ => "左" };

        public static string Message(Diagnostic d)
        {
            string where = d.At is Cell at ? at + (d.Side is Side side ? $" の{SideName(side)}の端子 {d.Port}" : "") + ": " : "盤全体: ";
            return where + d.Reason switch
            {
                Reason.ValueOutOfRange => "値が −128〜127 の範囲の外",
                Reason.OffBoard => "タイルが盤からはみ出している",
                Reason.Overlap => "タイルが重なっている",
                Reason.PortOffBoard => "盤の外を向いている",
                Reason.PortToEmpty => "隣が空いている",
                Reason.PortToBlank => "隣のタイルのこちら側に端子が無い",
                Reason.OutputToOutput => "出力どうしが向かい合っている",
                Reason.InputToInput => "入力どうしが向かい合っている",
                Reason.Loop => "つながりが輪になっている",
                _ => "表示器（DISPLAY16）が無い"
            };
        }

        public static string Message(Refusal refusal) => refusal switch
        {
            Refusal.OffBoard => "盤からはみ出すので、置けない",
            Refusal.Overlap => "ほかのタイルと重なるので、置けない",
            Refusal.ValueOutOfRange => "値は −128〜127 の整数で入れる",
            Refusal.NoTile => "タイルが無い",
            _ => ""
        };
    }
}
