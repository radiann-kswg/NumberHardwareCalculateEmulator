using System;
using System.Collections.Generic;
using System.Linq;

namespace NumberHardware
{
    public enum Reason
    {
        /// <summary>CONST8 の値が −128〜127 の外</summary>
        ValueOutOfRange,
        /// <summary>タイルが盤からはみ出す</summary>
        OffBoard,
        /// <summary>2 枚以上のタイルが同じますを占める</summary>
        Overlap,
        /// <summary>端子が盤の外を向く</summary>
        PortOffBoard,
        /// <summary>端子が空きのますを向く</summary>
        PortToEmpty,
        /// <summary>端子が、相手の端子の無い辺を向く</summary>
        PortToBlank,
        OutputToOutput,
        InputToInput,
        /// <summary>つながりが輪になる</summary>
        Loop,
        /// <summary>表示器が無い。盤全体の誤りで、位置を持たない</summary>
        NoDisplay
    }

    /// <summary>構成の診断。At が無いものは盤全体、Side と Port が無いものはます全体の誤り。</summary>
    public readonly struct Diagnostic
    {
        public readonly Reason Reason;
        public readonly Cell? At;
        public readonly Side? Side;
        public readonly string Port;
        public Diagnostic(Reason reason, Cell? at = null, Side? side = null, string port = null) { Reason = reason; At = at; Side = side; Port = port; }
        public override string ToString() => string.Join(" ", new[] { At?.ToString(), Side?.ToString(), Port, Reason.ToString() }.Where(s => s != null));
    }

    public readonly struct Link
    {
        public readonly Port From, To;
        public Link(Port from, Port to) { From = from; To = to; }
        public override string ToString() => $"{From} -> {To}";
    }

    /// <summary>
    /// 評価の結果。診断があるときは、信号・観測値・つながりは 1 つも入らない。
    /// 信号と観測値のタイルは、左上のます (Tile.At) で指す。
    /// </summary>
    public sealed class Evaluation
    {
        public readonly IReadOnlyList<Diagnostic> Diagnostics;
        public readonly IReadOnlyList<Link> Links;
        public readonly IReadOnlyDictionary<(Cell tile, string port), Signal> Signals;
        public readonly IReadOnlyDictionary<Cell, Observation> Observations;
        public bool IsValid => Diagnostics.Count == 0;

        Evaluation(IReadOnlyList<Diagnostic> diagnostics, IReadOnlyList<Link> links,
            IReadOnlyDictionary<(Cell, string), Signal> signals, IReadOnlyDictionary<Cell, Observation> observations)
        {
            Diagnostics = diagnostics; Links = links; Signals = signals; Observations = observations;
        }

        /// <param name="received">試験用。つながりの受け側 (タイルの位置と端子名) で、受け取る語を差し替える。</param>
        public static Evaluation Of(IReadOnlyList<Tile> tiles, Shapes shapes, IReadOnlyDictionary<(Cell tile, string port), uint> received = null)
        {
            var found = new List<Diagnostic>();
            var prints = tiles.Select(shapes.Place).ToArray();
            var owners = new Dictionary<Cell, int>(); // 重なったますは Contested
            const int Contested = -1;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (tiles[i].Kind == Kind.CONST8 && (tiles[i].Value < Int8.Min || tiles[i].Value > Int8.Max))
                    found.Add(new Diagnostic(Reason.ValueOutOfRange, tiles[i].At));
                if (!prints[i].Cells.All(shapes.Contains)) found.Add(new Diagnostic(Reason.OffBoard, tiles[i].At));
                foreach (var cell in prints[i].Cells)
                    if (!owners.TryAdd(cell, i))
                    {
                        if (owners[cell] != Contested) found.Add(new Diagnostic(Reason.Overlap, cell));
                        owners[cell] = Contested;
                    }
            }
            if (!tiles.Any(t => t.Kind == Kind.DISPLAY16)) found.Add(new Diagnostic(Reason.NoDisplay));

            // つなぎ。重なったますは誤りとして数えたので、そこにある端子と、そこを向く端子は調べない。
            var links = new List<Link>();
            var sources = new Dictionary<(int tile, string port), (int tile, string port)>();
            for (int i = 0; i < tiles.Count; i++) foreach (var port in prints[i].Ports)
            {
                if (owners[port.Cell] == Contested || !shapes.Contains(port.Cell)) continue;
                var next = port.Cell.Step(port.Side);
                // 表を小さくする前の盤には、現在の盤の外にもタイルが残りうる。
                if (!shapes.Contains(next) || !owners.TryGetValue(next, out int other))
                {
                    found.Add(new Diagnostic(shapes.Contains(next) ? Reason.PortToEmpty : Reason.PortOffBoard, port.Cell, port.Side, port.Name));
                    continue;
                }
                if (other == Contested) continue;
                var facing = (Side)(((int)port.Side + 2) % 4);
                var peer = prints[other].Ports.FirstOrDefault(p => p.Cell == next && p.Side == facing);
                if (peer.Name == null) found.Add(new Diagnostic(Reason.PortToBlank, port.Cell, port.Side, port.Name));
                else if (peer.IsOutput == port.IsOutput)
                    found.Add(new Diagnostic(port.IsOutput ? Reason.OutputToOutput : Reason.InputToInput, port.Cell, port.Side, port.Name));
                else if (port.IsOutput)
                {
                    links.Add(new Link(port, peer));
                    sources[(other, peer.Name)] = (i, port.Name);
                }
            }

            // 輪。上流をたどって自分へ戻るタイルが輪の上にある。
            var upstream = sources.ToLookup(s => s.Key.tile, s => s.Value.tile);
            for (int i = 0; i < tiles.Count; i++)
            {
                var seen = new HashSet<int>();
                var queue = new Stack<int>(upstream[i]);
                while (queue.Count > 0)
                {
                    int t = queue.Pop();
                    if (seen.Add(t)) foreach (int u in upstream[t]) queue.Push(u);
                }
                if (seen.Contains(i)) found.Add(new Diagnostic(Reason.Loop, tiles[i].At));
            }

            var signals = new Dictionary<(Cell, string), Signal>();
            var observations = new Dictionary<Cell, Observation>();
            if (found.Count > 0)
            {
                // タイルの並び順によらない順にそろえる
                var sorted = found.OrderBy(d => d.At.HasValue).ThenBy(d => d.At ?? default).ThenBy(d => d.Reason)
                    .ThenBy(d => d.Side).ThenBy(d => d.Port, StringComparer.Ordinal).ToArray();
                return new Evaluation(sorted, Array.Empty<Link>(), signals, observations);
            }

            var done = new bool[tiles.Count];
            for (int i = 0; i < tiles.Count; i++) Run(i);
            return new Evaluation(Array.Empty<Diagnostic>(),
                links.OrderBy(l => l.From.Cell).ThenBy(l => l.From.Side).ToArray(), signals, observations);

            // 演算は受け取った信号だけを見る。上流のタイルは直接見ない。
            Signal Receive(int tile, string port)
            {
                var from = sources[(tile, port)];
                Run(from.tile);
                var signal = signals[(tiles[from.tile].At, from.port)];
                if (!signal.IsError && received != null && received.TryGetValue((tiles[tile].At, port), out uint word))
                    signal = new Signal(signal.Type, word, signal.PathOv);
                if (!signal.IsError && !Int8.IsValid(signal.Word)) signal = Signal.Error;
                signals[(tiles[tile].At, port)] = signal;
                return signal;
            }

            void Run(int i)
            {
                if (done[i]) return;
                done[i] = true;
                var at = tiles[i].At;
                switch (tiles[i].Kind)
                {
                    case Kind.CONST8:
                        signals[(at, "Y")] = new Signal(WordType.INT8, Int8.Encode(tiles[i].Value), false);
                        break;
                    case Kind.ADD8:
                    case Kind.MUL8:
                        Signal a = Receive(i, "A"), b = Receive(i, "B");
                        if (a.IsError || b.IsError) { signals[(at, "Y")] = Signal.Error; break; }
                        var (word, seen) = tiles[i].Kind == Kind.ADD8 ? Int8.Add(a.Word, b.Word) : Int8.Mul(a.Word, b.Word);
                        signals[(at, "Y")] = new Signal(WordType.INT8, word, a.PathOv || b.PathOv || seen.Ov);
                        observations[at] = seen;
                        break;
                    default:
                        var input = Receive(i, "A");
                        foreach (var port in prints[i].Ports) if (port.IsOutput) signals[(at, port.Name)] = input;
                        break;
                }
            }
        }
    }
}
