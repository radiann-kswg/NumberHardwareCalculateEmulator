// EditMode の IndependentBoardTests が正本形式で書いた盤を、そのまま正本で評価する。
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { trace } from '../canon/sim/board.mjs';
import { run } from '../canon/sim/patch.mjs';

assert(!process.env.BLUEPRINT_STRUCTURE_DIR, '固定の canon/structure を使うため BLUEPRINT_STRUCTURE_DIR を外す');
const lines = readFileSync(new URL('../Logs/independent.jsonl', import.meta.url), 'utf8').trim().split(/\r?\n/);
assert.equal(lines.length, 1000, '先に EditMode テストを最後まで実行する');
let accepted = 0;
for (const [index, line] of lines.entries()) {
  const [board, actual] = JSON.parse(line);
  let expected;
  try {
    const signals = run(trace(board).rows);
    expected = Object.fromEntries(Array.from(signals, ([at, s]) =>
      [at, [s.word, s.pathOV, s.ov ?? null, s.c ?? null, s.z ?? null, s.n ?? null, s.full ?? null]]));
    accepted++;
  } catch (error) {
    // 盤の診断だけを不成立として扱い、正本の実行環境や未知の例外で誤って合格させない。
    if (!/^(occupied: |[A-D][1-3] [NESW] [ABY]\d?-|cycle at )/.test(error.message)) throw error;
    expected = {};
  }
  assert.deepEqual(actual, expected, '盤 ' + (index + 1) + ' ' + JSON.stringify(board));
}
assert(accepted >= 500 && accepted < lines.length);
console.log(lines.length, 'boards,', accepted, 'accepted,', lines.length - accepted, 'rejected, 0 mismatches');
