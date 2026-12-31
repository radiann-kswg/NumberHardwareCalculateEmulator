using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace NumberHardware
{
    public sealed partial class Main
    {
        Autosave autosave;
        IReadOnlyList<Tile> saved;
        string warning;
        bool storageAvailable = true;
        IReadOnlyList<Tile> kept = Array.Empty<Tile>(); // ファイルにある盤
        Action pending;
        bool started;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string BoardRead();
        [DllImport("__Internal")] static extern int BoardWrite(string text);
        [DllImport("__Internal")] static extern int BoardDownload(string name, string content);
        [DllImport("__Internal")] static extern void BoardChoose(string target);
#else
        // Editor では開発中のプレイをまたいで盤を残さない。
        static string BoardRead() => "-";
        static int BoardWrite(string text) => 1;
        static int BoardDownload(string name, string content)
        {
#if UNITY_EDITOR
            var file = UnityEditor.EditorUtility.SaveFilePanel("盤を保存", "", name, "json");
            if (file != "") System.IO.File.WriteAllText(file, content);
#endif
            return 1;
        }
        void BoardChoose(string target)
        {
#if UNITY_EDITOR
            var file = UnityEditor.EditorUtility.OpenFilePanel("盤を開く", "", "json");
            if (file == "") return;
            try { FileOpened(System.IO.File.ReadAllText(file, new System.Text.UTF8Encoding(false, true))); }
            catch (Exception) { FileError(); }
#endif
        }
#endif

        void StartFiles()
        {
            root.Q<Button>("save").clicked += () => { if (Download("board.json", BoardFile.Save(editor.Tiles, editor.Shapes.Version))) kept = editor.Tiles; };
            root.Q<Button>("export").clicked += () => { if (Download("tiles.json", BoardFile.Export(editor.Tiles))) kept = editor.Tiles; };
            root.Q<Button>("open").clicked += () => BoardChoose(gameObject.name);
            root.Q<Button>("discard").clicked += Resume;
            // 保存先の選択を取り消されても分からないので、書き出しただけでは元の内容を手放さない
            root.Q<Button>("recover").clicked += () => { if (Download("recovery.json", null)) root.Q<Label>("reason").text = "自動保存を停止中。書き出したファイルを確かめてから「捨てる」を選ぶ"; };
            root.Q<Button>("license").clicked += () => Show(root.Q("licensePanel"), true);
            root.Q<Button>("closeLicense").clicked += () => Show(root.Q("licensePanel"), false);
            root.Q<Label>("licenseText").text = Resources.Load<TextAsset>("NotoSansJP-OFL").text;
            root.Q<Button>("replace").clicked += () => { var open = pending; pending = null; Show(root.Q("confirm"), false); open?.Invoke(); area.Focus(); };
            root.Q<Button>("keep").clicked += () => { pending = null; Show(root.Q("confirm"), false); area.Focus(); };
            var raw = wide ? "-" : BoardRead();
            storageAvailable = raw != null && !wide;
            bool first = raw == null || raw == "-";
            autosave = new Autosave(() => first ? null : raw.Substring(1), text => storageAvailable = BoardWrite(text) != 0);
            var opened = autosave.Start();
            Show(root.Q("recovery"), opened.Error != null);
            if (opened.Error != null) root.Q<Label>("reason").text = "自動保存を停止中。読めない理由　" + opened.Error;
            Open(first ? Sample("board-pair") : opened.Tiles, opened.Shapes);
            started = true;
        }

        void Resume()
        {
            autosave.Release();
            Show(root.Q("recovery"), false);
            saved = null;
            Refresh();
        }

        // 開くと履歴も消えるので、ファイルにも見本にも無い盤は、捨てる前に尋ねる
        void Replace(Action open)
        {
            if (editor.Tiles.Count == 0 || editor.Tiles.SequenceEqual(kept) || Samples.Any(s => Sample(s.name).SequenceEqual(editor.Tiles))) { open(); return; }
            pending = open;
            Show(root.Q("confirm"), true);
            root.Q<Button>("keep").Focus();
        }

        bool Download(string name, string text)
        {
            if (BoardDownload(name, text) != 0) return true;
            message.text = "書き出せない。ブラウザの設定を確認";
            return false;
        }

        // ファイル選択の完了は WebGL から非同期で通知される。
        [UnityEngine.Scripting.Preserve]
        public void FileOpened(string text)
        {
            var file = BoardFile.Open(text);
            if (file.Error != null) { message.text = "開けない　" + file.Error; return; }
            Replace(() => { Open(file.Tiles, file.Shapes); kept = editor.Tiles; });
        }

        [UnityEngine.Scripting.Preserve]
        public void FileError() => message.text = "ファイルの容量と文字形式（UTF-8）を確認";

        void SaveChanges()
        {
            // 開いただけでは書き戻さない。形の表の版が違うという警告を、編集するまで残すため
            if (started && saved != editor.Tiles && storageAvailable)
                autosave.Store(editor.Tiles, editor.Shapes.Version);
            saved = editor.Tiles;
            root.Q<Label>("storage").text = !storageAvailable ? "自動保存が使えない。ファイルに保存する" :
                autosave.Unreadable != null ? "自動保存を停止中" : "自動保存は、ブラウザの都合で消えることがある。残したい盤はファイルに保存する。";
        }
    }
}
