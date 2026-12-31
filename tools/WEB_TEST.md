# Web ビルドの起動確認

Unity 6000.3.25f1 で `tools/unity.sh build`（Git Bash）またはメニューの「Tools → Web ビルド」を実行する。生成先は `Build/NumberHardwareCalculateEmulator/`。このフォルダはコミットしない。

## ローカルの画面検査

初回の試作で、進捗が 100 % になりコンソールエラーが無くても、背景だけが描かれる例があった。
`smoke-web.cjs` はループバック HTTP のリポジトリ名の下で起動し、1280×720・1920×1080 のスクリーンショットを `Logs/` に保存する。
初期画面が単色のまま、読み込みの時間切れ、コンソールエラー、HTTP エラーで失敗する。
画面の明暗の分布を使う簡易検査で、文字の欠けや盤の正しさは画像と操作で別途確認する。

この検査のみ Node.js と Playwright を使う。PowerShell でリポジトリのルートから実行する。
Chrome と Edge は端末に導入済みのもの、Firefox は Playwright 対応版を使う。検査するブラウザだけを引数に指定できる。

```powershell
npm.cmd install --prefix Library/WebCheck --no-audit --no-fund --ignore-scripts playwright
$env:NODE_PATH = (Resolve-Path Library/WebCheck/node_modules).Path
& Library/WebCheck/node_modules/.bin/playwright.cmd install firefox
node tools/smoke-web.cjs chrome msedge firefox
```

ブラウザの通常のプロファイルや保存済みの盤は使わない。
公開先のキャッシュ、転送圧縮、実際の応答ヘッダーはローカル検査の対象外。
手動試験・演算の照合・公開後の検査は [要件定義の8章](../docs/REQUIREMENTS.md) を参照。

## 正本の照合

`git submodule update --init -- canon` と `git -C canon submodule update --init -- structure` を実行し、環境変数 `BLUEPRINT_STRUCTURE_DIR` は設定しない。
Node.js 24 で `node tools/make-expected.mjs --check` を実行すると、正本2件の参照、演算、盤、異常時の期待値をファイルを書き換えず照合できる。
意図して正本を更新するときだけ、参照をインデックスに記録した後、`--check` を外して再生成し、差分を確認する。
