using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace NumberHardware
{
    // マウスとキーの操作。盤の変更は BoardEditor だけが行う。
    public sealed partial class Main
    {
        VisualElement area;
        TextField field;
        Cell? drag;       // 押したままのます
        Tile? moving;     // 動かす先を選んでいるタイル
        Cell grab;        // そのタイルをつかんだます
        Cell? typing;     // 値の入力が確定していない CONST8

        void StartInput()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false; // F5 などをブラウザに残す
#endif
            area = root.Q("board");
            area.focusable = true;
            field = root.Q<TextField>("value");
            field.RegisterValueChangedCallback(_ => typing ??= cursor);
            field.RegisterCallback<FocusOutEvent>(_ => Commit());

            root.RegisterCallback<PointerDownEvent>(e => { drag = null; if (!Commit()) e.StopImmediatePropagation(); }, TrickleDown.TrickleDown);
            area.RegisterCallback<PointerDownEvent>(e =>
            {
                var cell = board.CellAt(area.WorldToLocal(e.position));
                if (e.button == 0 && editor.Shapes.Contains(cell)) Press(cell);
            });
            root.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!(drag is Cell from)) return;
                drag = null;
                var to = board.CellAt(area.WorldToLocal(e.position));
                if (to == from || !Lift(from)) return;
                Drop(to);
                Cancel();
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(Key, TrickleDown.TrickleDown);
            // 盤の上の矢印は、ボタンへの移動ではなく、ますの移動に使う
            area.RegisterCallback<NavigationMoveEvent>(e =>
            {
                if (e.direction == NavigationMoveEvent.Direction.Next || e.direction == NavigationMoveEvent.Direction.Previous) return;
                e.StopPropagation();
                area.focusController.IgnoreEvent(e);
            });
            root.Q<Button>("move").clicked += StartMove;
            area.Focus();
        }

        void Press(Cell cell)
        {
            area.Focus();
            if (moving.HasValue) { Drop(cell); return; }
            cursor = cell;
            if (armed is Kind kind) { Place(kind); return; }
            if (editor.At(cell).HasValue) drag = cell;
            Refresh();
        }

        void Place(Kind kind)
        {
            var refusal = editor.Place(new Tile(cursor, kind, Side.E));
            if (refusal == Refusal.None) armed = null;
            Refresh(Display.Message(refusal));
        }

        bool Lift(Cell from)
        {
            grab = from;
            moving = editor.At(from);
            return moving.HasValue;
        }

        void StartMove()
        {
            Cancel();
            if (!Lift(cursor)) return;
            area.Focus();
            Refresh("動かす先のますを選ぶ（Esc でやめる）");
        }

        void Drop(Cell to)
        {
            if (!(moving is Tile tile)) return;
            var refusal = editor.Move(tile, new Cell(tile.At.X + to.X - grab.X, tile.At.Y + to.Y - grab.Y));
            if (refusal == Refusal.None) { cursor = to; moving = null; }
            Refresh(Display.Message(refusal));
        }

        // 途中の操作をやめる。動かしていたときは、選択を元のタイルに戻す
        void Cancel()
        {
            armed = null;
            if (moving.HasValue) cursor = grab;
            moving = null;
        }

        /// <summary>入力中の値を確定する。断ったときは元の値に戻して false。</summary>
        bool Commit()
        {
            if (!(typing is Cell cell)) return true;
            typing = null;
            if (!(editor.At(cell) is Tile tile)) return true;
            var refusal = int.TryParse(field.value, out int value) ? editor.SetValue(tile, value) : Refusal.ValueOutOfRange;
            Refresh(Display.Message(refusal));
            return refusal == Refusal.None;
        }

        void Key(KeyDownEvent e)
        {
            bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter, escape = e.keyCode == KeyCode.Escape;
            if (root.Q("licensePanel").resolvedStyle.display == DisplayStyle.Flex)
            {
                if (escape) Show(root.Q("licensePanel"), false);
                return;
            }
            if (e.target is VisualElement at && field.Contains(at))
            {
                if (!enter && !escape) return;
                if (escape) { typing = null; Refresh(); }
                if (Commit()) area.Focus();
                e.StopPropagation();
                return;
            }
            if (e.ctrlKey || e.commandKey)
            {
                if (e.keyCode == KeyCode.Z) Step(e.shiftKey);
                else if (e.keyCode == KeyCode.Y) Step(true);
                else return;
            }
            else if (e.altKey) return;
            else if (e.target == area && Arrow(e.keyCode) is Cell way) Walk(way);
            else if (e.target == area && enter)
            {
                if (moving.HasValue) Drop(cursor);
                else if (editor.At(cursor)?.Kind == Kind.CONST8) field.Focus();
            }
            else if (escape) { Cancel(); pending = null; Show(root.Q("confirm"), false); Refresh(); }
            else if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha8) PlaceKey(e.keyCode - KeyCode.Alpha1);
            else if (e.keyCode >= KeyCode.Keypad1 && e.keyCode <= KeyCode.Keypad8) PlaceKey(e.keyCode - KeyCode.Keypad1);
            else if (e.keyCode == KeyCode.R) Edit(t => editor.Rotate(t, e.shiftKey ? -1 : 1));
            else if (e.keyCode == KeyCode.M) StartMove();
            else if (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) Edit(editor.Remove);
            else return;
            e.StopPropagation();
        }

        void PlaceKey(int index)
        {
            Cancel();
            Place(Palette[index].kind);
        }

        void Step(bool redo)
        {
            Cancel();
            if (redo) editor.Redo(); else editor.Undo();
            Refresh();
        }

        static Cell? Arrow(KeyCode key) => key switch
        {
            KeyCode.LeftArrow => new Cell(-1, 0), KeyCode.RightArrow => new Cell(1, 0),
            KeyCode.UpArrow => new Cell(0, -1), KeyCode.DownArrow => new Cell(0, 1), _ => (Cell?)null
        };

        void Walk(Cell way)
        {
            // 盤の外に残ったタイルを選んでいるときは、盤の中へ戻す
            var to = new Cell(Mathf.Clamp(cursor.X + way.X, 0, editor.Shapes.Columns - 1), Mathf.Clamp(cursor.Y + way.Y, 0, editor.Shapes.Rows - 1));
            bool stopped = to == cursor;
            cursor = to;
            Refresh(stopped ? "盤の端" : moving.HasValue ? "Enter で置く（Esc でやめる）" : armed is Kind kind ? $"{kind} を置くますを選ぶ" : "");
        }
    }
}
