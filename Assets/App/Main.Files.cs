using System;
using System.Collections.Generic;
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
            root.Q<Button>("save").clicked += () => Download("board.json", BoardFile.Save(editor.Tiles, editor.Shapes.Version));
            root.Q<Button>("export").clicked += () => Download("tiles.json", BoardFile.Export(editor.Tiles));
            root.Q<Button>("open").clicked += () => BoardChoose(gameObject.name);
            root.Q<Button>("discard").clicked += Resume;
            root.Q<Button>("recover").clicked += () => { if (Download("recovery.json", null)) Resume(); };
            root.Q<Button>("license").clicked += () => Show(root.Q("licensePanel"), true);
            root.Q<Button>("closeLicense").clicked += () => Show(root.Q("licensePanel"), false);
            root.Q<Label>("licenseText").text = Resources.Load<TextAsset>("NotoSansJP-OFL").text;
            var raw = BoardRead();
            storageAvailable = raw != null;
            bool first = raw == null || raw == "-";
            autosave = new Autosave(() => first ? null : raw.Substring(1), text => storageAvailable = BoardWrite(text) != 0);
            var opened = autosave.Start();
            Show(root.Q("recovery"), opened.Error != null);
            if (opened.Error != null) root.Q<Label>("reason").text = "自動保存を停止中。読めない理由　" + opened.Error;
            Open(first ? Sample("board-pair") : opened.Tiles, opened.Shapes);
        }

        void Resume()
        {
            autosave.Release();
            Show(root.Q("recovery"), false);
            saved = null;
            Refresh();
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
            Open(file.Tiles, file.Shapes);
        }

        [UnityEngine.Scripting.Preserve]
        public void FileError() => message.text = "ファイルの容量と文字形式（UTF-8）を確認";

        void SaveChanges()
        {
            if (saved != editor.Tiles && storageAvailable)
                autosave.Store(editor.Tiles, editor.Shapes.Version);
            saved = editor.Tiles;
            root.Q<Label>("storage").text = !storageAvailable ? "自動保存が使えない。ファイルに保存する" :
                autosave.Unreadable != null ? "自動保存を停止中" : "残したい盤はファイルに保存";
        }
    }
}
