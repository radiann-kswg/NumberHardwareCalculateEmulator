# 公開の手順

公開先は <https://radiann-kswg.github.io/NumberHardwareCalculateEmulator/>。GitHub Pages の公開元は `gh-pages` ブランチの直下（`/`）で、`gh-pages` には Web ビルドの出力だけを置く。push と公開は、所有者がその都度指示したときだけ行う。

## この方法にした理由

- 受入試験を通したビルドを、そのまま公開できる。GitHub Actions で作り直すと、試験したものと別のビルドになり、Unity のライセンス情報を GitHub に預ける必要もある。
- ビルドは 1 回で展開後約 47 MB ある。`main` と `develop` の履歴に入れないので、ソースだけを取得する人に影響しない。`gh-pages` は `main`・`develop` と履歴を共有しない。
- `gh-pages` は更新のたびに圧縮後で十数 MB 増える。GitHub の推奨はリポジトリ 1 GB 以下なので、増えてきたら置き方を見直す。

## 配布物に入るもの

| もの | 利用条件 | 表示 |
|---|---|---|
| このアプリ、正本から移植した部分と盤のデータ | MIT | `licenses.txt` |
| Noto Sans JP（サブセット） | SIL OFL 1.1 | `licenses.txt`、画面の「フォント」 |
| Newtonsoft.Json（`com.unity.nuget.newtonsoft-json`） | MIT、Unity Companion License | `licenses.txt` |
| Unity の Web プレイヤー | Unity Editor Software Terms。成果物に組み込んだ形で配布できる | `licenses.txt` から、Unity が版ごとに配る第三者の表記の一覧へ案内する |

`licenses.txt` は `Assets/WebGLTemplates/App/` にあり、ビルドのたびに出力へ入る。パッケージ、フォント、Unity の版を変えたら、この表と `licenses.txt` も直す。

## 更新の手順

1. `develop` で、テストと [受入手順](ACCEPTANCE.md) を済ませる。`bash tools/unity.sh build` の出力をそのまま使い、試験の後に作り直さない。
2. リポジトリの外の新しいフォルダに `gh-pages` だけを取得する。

   ```
   git clone --single-branch --branch gh-pages https://github.com/radiann-kswg/NumberHardwareCalculateEmulator.git pages
   ```

3. `pages` に `Build/NumberHardwareCalculateEmulator/` の中身を上書きする。`.nojekyll` と `.gitattributes` は残す。`Build/` の古いファイルは、1 つ前の版の分だけ残し、それより前の分は消す。`index.html` がキャッシュに残っているブラウザが、前の版のファイルを読めるようにするため。
4. 元にした `develop` の SHA をコミットメッセージに書き、`git push origin gh-pages` で送る。強制 push はしない。数分で反映される。
5. 公開先で、読み込み、`?selftest`、盤の操作、保存と読込、自動保存、前の版を開いていたブラウザでの再読み込みを確かめ、[受入の記録](ACCEPTANCE.md) に書く。

前の版に戻すときは、`gh-pages` で `git revert` して push する。

`.gitattributes` の `* -text` は、改行の変換でビルドのファイルが変わるのを防ぐ。`.nojekyll` は、Pages が Jekyll の処理を通さず、そのまま配信するためのもの。
