# 閲覧用の図

画面と盤の扱いを人が読み取るための図。Claude Design のキャンバス「[NumberHardwareCalculateEmulator 設計図](https://claude.ai/artifact/WdQMwN8Vsngj5VK8Y82jkU)」（所有者の非公開キャンバス）が編集元で、ここの PNG はその内容を書き出したもの。

- 正本ではない。内容の正本は表の「対応する要件」。食い違ったら要件を正とし、図を直す。
- 直すときは、先にキャンバスのアートボードを直し、PNG を書き出し直して、下の表と書き出し日を合わせる。PNG を画像編集で直さない。
- 計算機そのものの図（ポート、ユニット、盤の並べ方、表示器の画面）はここに置かず、ファームウェア開発の 3 つのリポジトリの `docs/design/images/` を指す。

| ファイル | アートボード | 内容 | 対応する要件 |
|---|---|---|---|
| [screen-layout.png](screen-layout.png) | `Main` | 版 1 の画面の構成（案）。種別、盤、選んだタイルの値、状態の欄。表示器の 4 つの状態の見分け方 | [REQUIREMENTS.md](../../REQUIREMENTS.md) 6.3 節 |
| [unit-footprints.png](unit-footprints.png) | `Footprints` | 2 ます以上のユニットの回転、重なりとはみ出し、MUL8 の長い辺の向きによる盤の大きさの違い（案・審査前） | [REQUIREMENTS.md](../../REQUIREMENTS.md) 6.2 節、[QUESTIONS_FIRMWARE.md](../../QUESTIONS_FIRMWARE.md) A6・A7 |

書き出し: 2026-12-31（配線タイル 3 種に「仮」の印を付け、screen-layout を更新）。

## 図の約束

体裁・色・線・書体・表示器の画面の描き方は、[Processor の「図の約束」](https://github.com/radiann-kswg/NumberHardwareCalculateProcessor/blob/main/docs/design/images/README.md)に従う。ここには複製しない。図のための書体ファイルもリポジトリに置かない。
