# NumberHardwareCalculateEmulator

タイルの並べ方と向きがそのまま計算式になるハードウェア計算機 NumHwCP8x2 を、Web ブラウザの画面上で組んで動かすための Unity アプリです。GitHub Pages での動作を想定しています。

**現在の状態: 版 1 を実装中です。** 盤の計算、保存形式、編集、マウスで操作する最小の画面まで動きます。Web ではファイルの保存と読込、自動保存が使えます。

- [要件定義](docs/REQUIREMENTS.md)
- [ファームウェア開発への確認項目](docs/QUESTIONS_FIRMWARE.md)
- 仕様・回路・論理モデルの正本: [NumberHardwareCalculateProcessor](https://github.com/radiann-kswg/NumberHardwareCalculateProcessor)、[NumberHardwareCalculateStructure](https://github.com/radiann-kswg/NumberHardwareCalculateStructure)

扱うのは論理モデルだけで、電圧・遅延・接点は再現しません。

## 開き方

Unity 6000.3.25f1（Web Build Support つき）で、このフォルダを開きます。シーンは `Assets/Scenes/Main.unity` です。

## 開発

- 取り込み: `git submodule update --init canon` の後、`git -C canon submodule update --init structure`。
- テスト: `bash tools/unity.sh test`（EditMode）。Web ビルド: `bash tools/unity.sh build`（出力は `Build/NumberHardwareCalculateEmulator/`）。どちらも、このプロジェクトを Unity で開いていないときに動かす。
- ビルドの確認: `Build/` を HTTP サーバーで配り、`/NumberHardwareCalculateEmulator/` を開く。
- 期待値の作り直し: `node tools/make-expected.mjs`。

## ライセンス

[MIT License](LICENSE)。ただし `SOUL.md` は対象外で、CC BY-NC 4.0 で提供します（[利用条件](ROLEPLAY-LICENSE.md)）。

画面のフォントは Noto Sans JP を絞り込んだもので、SIL Open Font License 1.1 です（[表示](Assets/Resources/NotoSansJP-OFL.txt)）。
