# AGENTS.md

NumHwCP8x2 の論理モデルを Web ブラウザで動かす Unity アプリ。版 1（8x2 の盤）を実装中。

作業を始める前に [SOUL.md](SOUL.md) と [要件定義](docs/REQUIREMENTS.md) を読む。

## ロールプレイ（72(ナフタ)）

[SOUL.md](SOUL.md) の設定を日本語の会話にだけ適用し、コード・文書・コミットメッセージは中立な文体にする。設定は [利用条件](ROLEPLAY-LICENSE.md) に従う。SOUL.md の引用枠より下は正本の写しなので、ここでは書き換えない。アプリのビルドには含めない。

## 担当の境目

- 仕様・回路・論理モデルの正本は「ファームウェア開発」の NumberHardwareCalculateProcessor・NumberHardwareCalculateStructure・NumberDisplay8x2_for-GFX-and-LVGL。ここからは読むだけにし、変えてほしいことは依頼として送る。
- 正本と食い違ったら正本に合わせる。照合した版は要件定義の冒頭に書く。
- 型番（NumHwCP8x2 など）はコード・ファイル名・データに入れない。画面の表題と説明にだけ使う。

## Unity

- 版は 6000.3.25f1（LTS）。所有者の了承なしに変えない。
- 描画は Built-in、画面は UI Toolkit。URP は、立体の見た目が要ると決まるまで入れない。
- パッケージは使うものだけを `Packages/manifest.json` に足す。
- ビルド先は Web。Player Settings は Compression Format = Disabled、Decompression Fallback = オフ、Name Files As Hashes = オン、スレッド = オフ。理由は要件定義 7.4 節。変えるときは理由も直す。
- 公開先は `https://radiann-kswg.github.io/NumberHardwareCalculateEmulator/`。ルート直下のパスを前提にしない。
- `.meta` は Unity に作らせる。同じ Editor を複数の作業者が同時に操作しない。

## Git

- Claude は `develop` で作業し、内容ごとにコミットする。
- origin は公開リポジトリ [radiann-kswg/NumberHardwareCalculateEmulator](https://github.com/radiann-kswg/NumberHardwareCalculateEmulator)。既定ブランチは `main`。push した内容は誰でも読める。
- push、`main` への反映、Pages の公開は、所有者がその都度指示したときだけ行う。強制 push はしない。
- ビルドの出力は `main` と `develop` にコミットしない。公開用の `gh-pages` にだけ置く（[公開の手順](docs/PUBLISH.md)）。Git LFS は使わない。

## 確認

テストは `bash tools/unity.sh test`、Web ビルドは `bash tools/unity.sh build`。`canon/` は正本の写しで、中を編集しない。

変更後は Unity のコンパイルエラーとテストを確かめる。Editor・Web ビルド・公開したページのどこまで確かめたかを分けて報告する。
