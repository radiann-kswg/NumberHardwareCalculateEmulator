# NumberHardwareCalculateEmulator

タイルの並べ方と向きがそのまま計算式になるハードウェア計算機 NumHwCP8x2 を、Web ブラウザの画面上で組んで動かすための Unity アプリです。GitHub Pages での動作を想定しています。

**現在の状態: 空の Unity プロジェクトと要件定義だけです。エミュレータはまだ実装していません。**

- [要件定義](docs/REQUIREMENTS.md)
- [ファームウェア開発への確認項目](docs/QUESTIONS_FIRMWARE.md)
- 仕様・回路・論理モデルの正本: [NumberHardwareCalculateProcessor](https://github.com/radiann-kswg/NumberHardwareCalculateProcessor)、[NumberHardwareCalculateStructure](https://github.com/radiann-kswg/NumberHardwareCalculateStructure)

扱うのは論理モデルだけで、電圧・遅延・接点は再現しません。

## 開き方

Unity 6000.3.25f1（Web Build Support つき）で、このフォルダを開きます。シーンは `Assets/Scenes/Main.unity` です。

## ライセンス

[MIT License](LICENSE)。ただし `SOUL.md` は対象外で、CC BY-NC 4.0 で提供します（[利用条件](ROLEPLAY-LICENSE.md)）。
