using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NumberHardware
{
    /// <summary>開いた結果。Error があれば Tiles は無い。Shapes は保存したときの形の表の版で、正本形式だけのファイルには無い。</summary>
    public readonly struct Opened
    {
        public readonly Tile[] Tiles;
        public readonly string Shapes, Error;
        public Opened(Tile[] tiles, string shapes, string error) { Tiles = tiles; Shapes = shapes; Error = error; }
    }

    public static class BoardFile
    {
        const int Format = 1, MaxLength = 100_000;
        /// <summary>照合した正本 (canon/) の版。</summary>
        public const string Source = "5fe3ba3";

        public static string Save(IEnumerable<Tile> tiles, string shapes) =>
            $"{{\"format\":{Format},\"source\":\"{Source}\",\"shapes\":{JsonConvert.ToString(shapes)},\"board\":{Export(tiles)}}}\n";

        /// <summary>正本形式だけの書き出し。</summary>
        public static string Export(IEnumerable<Tile> tiles) => "{\"tiles\":[" + string.Join(",", tiles.Select(t =>
            $"[\"{t.At}\",\"{t.Kind}\",\"{t.Facing}\"{(t.Kind == Kind.CONST8 ? "," + t.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "")}]")) + "]}";

        public static Opened Open(string text)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(text)) throw new FormatException("ファイルが空");
                if (text.Length > MaxLength) throw new FormatException("ファイルが大きすぎる");
                var root = Parse(text);
                string shapes = null;
                if (root is JObject outer && outer["tiles"] == null)
                {
                    Fields(outer, "保存ファイル", "format", "source", "shapes", "board");
                    if (outer["format"].Type != JTokenType.Integer || !JToken.DeepEquals(outer["format"], new JValue(Format)))
                        throw new FormatException("知らない format: " + outer["format"].ToString(Formatting.None));
                    Text(outer["source"], "source");
                    shapes = Text(outer["shapes"], "shapes");
                    root = outer["board"];
                }
                if (!(root is JObject board)) throw new FormatException("盤が無い");
                Fields(board, "盤", "tiles");
                if (!(board["tiles"] is JArray tiles)) throw new FormatException("tiles が配列でない");
                var items = ReadTiles(tiles);
                // 上限付近の正本形式でも、保存用の外枠を付けた後に再読込できること。
                if (text.Length > MaxLength - 256 && Save(items, shapes ?? "1").Length > MaxLength)
                    throw new FormatException("保存形式にするとファイルが大きすぎる");
                return new Opened(items, shapes, null);
            }
            catch (FormatException e) { return new Opened(null, null, e.Message); }
        }

        public static Tile[] ReadTiles(JArray tiles) => tiles.Select(ReadTile).ToArray();

        // 保存形式に現れるのは JSON の構造記号・文字列・整数だけ。
        // Json.NET の拡張構文を除き、正規のエスケープや -0 はそのまま読ませる。
        static readonly Regex Token = new Regex(
            @"\G(?:[ \t\r\n]+|[{}\[\]:]|,(?![ \t\r\n]*[}\]])|-?(?:0|[1-9][0-9]*)(?![0-9])|""(?>[^""\\\x00-\x1f]+|\\(?:[""\\/bfnrt]|u[0-9A-Fa-f]{4}))*"")");

        static JToken Parse(string text)
        {
            for (int i = 0; i < text.Length;)
            {
                var token = Token.Match(text, i);
                if (!token.Success) throw new FormatException("JSON の書き方が決まりに合わない");
                i += token.Length;
            }
            try
            {
                // ISO 日時と同じ綴りの版も、文字列として照合する。
                using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
                var root = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                if (reader.Read()) throw new FormatException("JSON の後に余分な内容がある");
                return root;
            }
            catch (JsonException) { throw new FormatException("JSON として読めない"); }
        }

        static void Fields(JObject item, string what, params string[] names)
        {
            foreach (var p in item.Properties()) if (!names.Contains(p.Name)) throw new FormatException($"{what}に知らない項目がある: {p.Name}");
            foreach (var name in names) if (item[name] == null) throw new FormatException($"{what}に {name} が無い");
        }

        static string Text(JToken token, string what) =>
            token.Type == JTokenType.String ? (string)token : throw new FormatException(what + " が文字列でない");

        static Tile ReadTile(JToken token, int index)
        {
            string where = $"{index + 1} 枚目のタイル: ";
            if (!(token is JArray t) || t.Count < 3) throw new FormatException(where + "要素の数が違う");
            string at = Text(t[0], where + "位置"), name = Text(t[1], where + "種別"), side = Text(t[2], where + "向き");
            if (!Cell.TryParse(at, out var cell)) throw new FormatException(where + "位置の書き方が違う: " + at);
            if (!Named(name, out Kind kind)) throw new FormatException(where + "知らない種別: " + name);
            if (!Named(side, out Side facing)) throw new FormatException(where + "知らない向き: " + side);
            if (t.Count != (kind == Kind.CONST8 ? 4 : 3)) throw new FormatException(where + "要素の数が違う");
            if (kind != Kind.CONST8) return new Tile(cell, kind, facing);
            if (t[3].Type != JTokenType.Integer) throw new FormatException(where + "値が整数でない");
            // long に収まらない整数は BigInteger になる
            if (!(((JValue)t[3]).Value is long value) || value < Int8.Min || value > Int8.Max) throw new FormatException(where + "値が −128〜127 の範囲の外");
            return new Tile(cell, kind, facing, (int)value);
        }

        // Enum.TryParse は数字も通すので、名前と比べる
        static bool Named<T>(string text, out T value) where T : struct =>
            Enum.TryParse(text, out value) && value.ToString() == text;
    }

    /// <summary>作業中の盤の自動保存。読めない内容が残っている間は上書きしない。</summary>
    public sealed class Autosave
    {
        readonly Func<string> load;
        readonly Action<string> store;
        /// <summary>読めなかった内容。利用者が捨てるか書き出すまで残す。</summary>
        public string Unreadable { get; private set; }

        public Autosave(Func<string> load, Action<string> store) { this.load = load; this.store = store; }

        public Opened Start()
        {
            string text = load();
            if (text == null) return new Opened(Array.Empty<Tile>(), null, null);
            var opened = BoardFile.Open(text);
            if (opened.Error == null) return opened;
            Unreadable = text;
            return new Opened(Array.Empty<Tile>(), null, opened.Error);
        }

        public void Store(IEnumerable<Tile> tiles, string shapes) { if (Unreadable == null) store(BoardFile.Save(tiles, shapes)); }

        /// <summary>利用者が「捨てる」か「そのまま書き出す」を選んだ後に呼ぶ。</summary>
        public void Release() => Unreadable = null;
    }
}
