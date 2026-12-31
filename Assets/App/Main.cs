using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace NumberHardware
{
    /// <summary>画面。操作を編集へ渡し、変わるたびに盤の全体を評価して描き直す。</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class Main : MonoBehaviour
    {
        static readonly (Kind kind, string note)[] Palette =
        {
            (Kind.CONST8, "定数"), (Kind.ADD8, "加算"), (Kind.MUL8, "乗算"), (Kind.SPLIT, "分配"),
            (Kind.WIRE, "後ろから前へ"), (Kind.LEFT, "左から前へ"), (Kind.RIGHT, "右から前へ"), (Kind.DISPLAY16, "表示")
        };
        static readonly (string name, string label)[] Samples =
        {
            ("board-add", "加算: 3＋5"), ("board-pair", "和と積: 3 と 5"), ("board-left", "桁あふれあり: (127＋1)−1"),
            ("board-right", "桁あふれなし: 127＋(1−1)"), ("board-route", "配線タイル: 100＋50")
        };
        const string SampleTitle = "見本の盤を開く";

        BoardEditor editor;
        BoardView board;
        VisualElement root;
        Label message;
        Cell cursor;
        Kind? armed;
        // U9 の確認用。?wide を付けて開くと、盤だけを 8×7 にして始める。自動保存は使わない
        static bool wide => Application.absoluteURL.EndsWith("?wide");
        readonly Dictionary<Kind, Button> kinds = new Dictionary<Kind, Button>();

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            var table = Resources.Load<TextAsset>("shapes").text;
            if (wide)
            {
                var sheet = JObject.Parse(table);
                sheet["columns"] = 8;
                sheet["rows"] = 7;
                table = sheet.ToString();
            }
            editor = new BoardEditor(Shapes.Parse(table));
            if (wide) root.Q<Label>("name").text += "（試験用の 8×7）";
            message = root.Q<Label>("message");
            board = new BoardView(root.Q("board"));
            root.Q("board").RegisterCallback<GeometryChangedEvent>(_ => Refresh());

            foreach (var (kind, note) in Palette)
            {
                var button = new Button(() => { bool off = armed == kind; Cancel(); armed = off ? (Kind?)null : kind; Refresh(armed.HasValue ? $"{kind} を置くますを選ぶ" : ""); });
                button.AddToClassList("button");
                button.AddToClassList("kind");
                button.Add(new Label($"{kinds.Count + 1}  {kind}") { pickingMode = PickingMode.Ignore });
                var small = new Label((editor.Shapes.IsProvisional(kind) ? "仮・" : "") + note) { pickingMode = PickingMode.Ignore };
                small.AddToClassList("kind__note");
                button.Add(small);
                root.Q("palette").Add(button);
                kinds[kind] = button;
            }

            root.Q<Button>("clear").clicked += () => Replace(() => Open(Array.Empty<Tile>()));
            root.Q<Button>("undo").clicked += () => Step(false);
            root.Q<Button>("redo").clicked += () => Step(true);
            root.Q<Button>("left").clicked += () => Edit(t => editor.Rotate(t, -1));
            root.Q<Button>("right").clicked += () => Edit(t => editor.Rotate(t, 1));
            root.Q<Button>("remove").clicked += () => Edit(editor.Remove);

            var samples = root.Q<DropdownField>("samples");
            samples.choices = Samples.Select(s => s.label).ToList();
            samples.SetValueWithoutNotify(SampleTitle);
            samples.RegisterValueChangedCallback(e =>
            {
                samples.SetValueWithoutNotify(SampleTitle);
                var tiles = Sample(Samples.First(s => s.label == e.newValue).name); // e は使い回されるので、確認を待つ前に読む
                Replace(() => Open(tiles));
            });
            StartInput();
            StartFiles();
        }

        static Tile[] Sample(string name)
        {
            var all = JObject.Parse(Resources.Load<TextAsset>("boards").text)["boards"];
            return BoardFile.ReadTiles((JArray)all.First(b => (string)b["name"] == name)["tiles"]);
        }

        void Open(Tile[] tiles, string version = null)
        {
            editor.Open(tiles);
            warning = version != null && version != editor.Shapes.Version ? "形の表の版が違うため、今の表で再検査" : "";
            cursor = tiles.Length > 0 ? tiles[0].At : default;
            armed = null;
            moving = null;
            typing = null;
            Refresh();
        }

        void Edit(Func<Tile, Refusal> edit)
        {
            Cancel();
            if (editor.At(cursor) is Tile tile) Refresh(Display.Message(edit(tile)));
        }

        void Refresh(string text = "")
        {
            var result = Evaluation.Of(editor.Tiles, editor.Shapes);
            var selected = moving ?? editor.At(cursor);
            board.Draw(editor.Shapes, editor.Tiles, result, selected, cursor);
            foreach (var pair in kinds) pair.Value.EnableInClassList("kind--armed", armed == pair.Key);
            root.Q<Button>("undo").SetEnabled(editor.CanUndo);
            root.Q<Button>("redo").SetEnabled(editor.CanRedo);
            message.text = text == "" ? warning : text;
            SaveChanges();

            var state = root.Q<Label>("state");
            state.text = result.IsValid ? "○ つなぎの誤りなし" : $"× つなぎの誤り {result.Diagnostics.Count} 件（値は出さない）";
            state.EnableInClassList("status__state--ok", result.IsValid);
            state.EnableInClassList("status__state--bad", !result.IsValid);
            var faults = root.Q<ScrollView>("faults");
            Show(root.Q("faultsTitle"), !result.IsValid);
            faults.Clear();
            foreach (var d in result.Diagnostics)
            {
                if (d.Reason == Reason.OffBoard && d.At is Cell at)
                    faults.Add(Styled(new Button(() => { cursor = at; Refresh(); }) { text = Display.Message(d) + "（選ぶ）" }, "detail__fault"));
                else faults.Add(Styled(new Label(Display.Message(d)), "detail__fault"));
            }

            Show(root.Q("valueRow"), selected?.Kind == Kind.CONST8);
            Show(root.Q("actions"), selected.HasValue);
            var ports = root.Q("ports");
            ports.Clear();
            root.Q<Label>("title").text = $"{cursor}  空き";
            if (!(selected is Tile tile)) return;
            root.Q<Label>("title").text = $"{tile.At}  {tile.Kind}  {Display.SideName(tile.Facing)}向き";
            if (typing == null) field.SetValueWithoutNotify(tile.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (var port in editor.Shapes.Place(tile).Ports)
            {
                var shown = Display.Port(result, tile, port.Name);
                Row(ports, $"{port.Name}（{Display.SideName(port.Side)}・{(port.IsOutput ? "出" : "入")}）", shown.Dec, $"{shown.Word}  経路 {shown.MarkText}");
            }
            foreach (var (name, value) in Display.Observed(result, tile)) Row(ports, name, "", value);
        }

        static void Row(VisualElement parent, string label, string dec, string rest)
        {
            var row = Styled(new VisualElement(), "detail__row");
            row.Add(Styled(new Label(label), "detail__label"));
            if (dec != "") row.Add(Styled(new Label(dec), "detail__dec"));
            row.Add(new Label(rest));
            parent.Add(row);
        }

        static T Styled<T>(T element, string style) where T : VisualElement { element.AddToClassList(style); return element; }
        static void Show(VisualElement element, bool visible) => element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
