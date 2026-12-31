using System;

namespace NumberHardware
{
    public enum Kind { CONST8, ADD8, MUL8, SPLIT, WIRE, LEFT, RIGHT, DISPLAY16 }

    /// <summary>辺と向き。右回り。</summary>
    public enum Side { N, E, S, W }

    /// <summary>語の型。版 1 は INT8 だけ。</summary>
    public enum WordType { INT8 }

    /// <summary>ます。X は東へ、Y は南へ 0 から増える。表記は列の英字と 1 からの行 (A1)。</summary>
    public readonly struct Cell : IEquatable<Cell>, IComparable<Cell>
    {
        public readonly int X, Y;
        public Cell(int x, int y) { X = x; Y = y; }

        public Cell Step(Side side) => side switch
        {
            Side.N => new Cell(X, Y - 1),
            Side.E => new Cell(X + 1, Y),
            Side.S => new Cell(X, Y + 1),
            _ => new Cell(X - 1, Y)
        };

        /// <summary>書き方だけを調べる。盤の中にあるかは評価が調べる。</summary>
        public static bool TryParse(string text, out Cell cell)
        {
            cell = default;
            if (text == null || text.Length < 2 || text.Length > 3 || text[0] < 'A' || text[0] > 'Z' || text[1] == '0') return false;
            int row = 0;
            for (int i = 1; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9') return false;
                row = row * 10 + text[i] - '0';
            }
            cell = new Cell(text[0] - 'A', row - 1);
            return true;
        }

        public override string ToString() => (char)('A' + X) + (Y + 1).ToString();
        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => X * 397 ^ Y;
        public int CompareTo(Cell other) => Y != other.Y ? Y.CompareTo(other.Y) : X.CompareTo(other.X);
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
    }

    /// <summary>盤に置いた 1 枚。At は回した後に占める長方形の左上のます。Value は CONST8 だけが使う。</summary>
    public readonly struct Tile : IEquatable<Tile>
    {
        public readonly Cell At;
        public readonly Kind Kind;
        public readonly Side Facing;
        public readonly int Value;

        public Tile(Cell at, Kind kind, Side facing, int value = 0)
        {
            At = at; Kind = kind; Facing = facing; Value = kind == Kind.CONST8 ? value : 0;
        }

        public bool Equals(Tile other) => At == other.At && Kind == other.Kind && Facing == other.Facing && Value == other.Value;
        public override bool Equals(object obj) => obj is Tile other && Equals(other);
        public override int GetHashCode() => (At, Kind, Facing, Value).GetHashCode();
        public override string ToString() => $"{At} {Kind} {Facing}{(Kind == Kind.CONST8 ? " " + Value : "")}";
    }

    /// <summary>ポートの信号。型・語・経路 OV の組、または信号エラー。信号エラーのとき語は読めない。</summary>
    public readonly struct Signal : IEquatable<Signal>
    {
        readonly uint word;
        readonly bool pathOv;
        public readonly WordType Type;
        public readonly bool IsError;

        public Signal(WordType type, uint word, bool pathOv) { Type = type; this.word = word; this.pathOv = pathOv; IsError = false; }
        Signal(bool error) { Type = default; word = 0; pathOv = false; IsError = error; }

        public static readonly Signal Error = new Signal(true);
        public uint Word => IsError ? throw new InvalidOperationException("信号エラー") : word;
        public bool PathOv => IsError ? throw new InvalidOperationException("信号エラー") : pathOv;

        public bool Equals(Signal other) => Type == other.Type && word == other.word && pathOv == other.pathOv && IsError == other.IsError;
        public override bool Equals(object obj) => obj is Signal other && Equals(other);
        public override int GetHashCode() => (Type, word, pathOv, IsError).GetHashCode();
        public override string ToString() => IsError ? "ERR" : $"0x{word:X4}{(pathOv ? " OV" : "")}";
    }

    public readonly struct Flags
    {
        public readonly bool C, Z, N;
        public Flags(bool c, bool z, bool n) { C = c; Z = z; N = n; }
    }

    /// <summary>演算のタイルで見える値。次のタイルへは渡らない。Flags は ADD8、Full は MUL8 だけ。</summary>
    public readonly struct Observation
    {
        public readonly bool Ov;
        public readonly Flags? Flags;
        public readonly ushort? Full;
        public Observation(bool ov, Flags? flags, ushort? full) { Ov = ov; Flags = flags; Full = full; }
    }
}
