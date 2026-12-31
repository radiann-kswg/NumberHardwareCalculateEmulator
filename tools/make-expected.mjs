// 正本のモデル (canon/) を動かして期待値を作る。使い方: node tools/make-expected.mjs
// --check で正本の参照と生成済みの値を照合する（書き込みなし）。
// 出力はコミットする。アプリの実行と EditMode テストに Node.js は要らない。
import { readFileSync, writeFileSync } from 'node:fs';
import { execFileSync } from 'node:child_process';
import assert from 'node:assert/strict';
import { trace } from '../canon/sim/board.mjs';
import { run } from '../canon/sim/patch.mjs';
import { encode, add8, mul8 } from '../canon/structure/model/gates.mjs';

assert(!process.env.BLUEPRINT_STRUCTURE_DIR, 'BLUEPRINT_STRUCTURE_DIR を外す。固定した版と別のモデルを読んでしまう');
const root = new URL('../', import.meta.url);
const check = process.argv[2] === '--check';
assert(process.argv.length === (check ? 3 : 2), 'usage: node tools/make-expected.mjs [--check]');
const sha = dir => {
  const cwd = new URL(dir, root);
  assert.equal(execFileSync('git', ['status', '--porcelain'], { cwd }).toString(), '', dir + ' に変更がある');
  return execFileSync('git', ['rev-parse', 'HEAD'], { cwd }).toString().trim();
};
const canon = { processor: sha('canon/'), structure: sha('canon/structure/') };
// サブモジュール内が clean でも、親の記録と違うコミットに移っている場合がある。
const pinned = (cwd, ref) => execFileSync('git', ['rev-parse', ref], { cwd, encoding: 'utf8' }).trim();
assert.equal(canon.processor, pinned(root, ':canon'), 'canon の参照がインデックスと違う');
assert.equal(canon.structure, pinned(new URL('canon/', root), 'HEAD:structure'), 'structure の参照が Processor と違う');
const load = name => JSON.parse(readFileSync(new URL('canon/examples/board-' + name + '.json', root))).tiles;
const constants = (tiles, values) => tiles.map(t => t[0] in values ? [t[0], t[1], t[2], values[t[0]]] : t);

// 正本が受け付ける盤は、つながりと、タイルごとの出力 (表示器は受けた値) を返す。拒否は null。
function solve(tiles) {
  try {
    const { rows, links } = trace({ tiles });
    return { links, signals: Object.fromEntries(run(rows)) };
  } catch { return null; }
}
function write(path, head, lists) {
  const file = new URL(path, root);
  const text = '{\n' + [...Object.entries(head).map(([k, v]) => `"${k}": ${JSON.stringify(v)}`),
    ...Object.entries(lists).map(([k, v]) => `"${k}": [\n${v.map(x => JSON.stringify(x)).join(',\n')}\n]`)].join(',\n') + '\n}\n';
  if (check) assert(readFileSync(file, 'utf8') === text, path + ' が正本の計算と違う');
  else writeFileSync(file, text);
}

// 付属の盤 5 枚と、定数だけを替えた 3 枚 (T2)
const boards = [
  ...['add', 'pair', 'left', 'right', 'route'].map(n => ['board-' + n, load(n)]),
  ['pair-overflow', constants(load('pair'), { A2: 100, D1: 50 })],
  ['left-carry', constants(load('left'), { A3: 127, B2: 1, C2: 1 })],
  ['right-carry', constants(load('right'), { A3: 1, B1: 127, C2: 1 })]
].map(([name, tiles]) => {
  const result = solve(tiles);
  assert(result, name);
  return { name, tiles, ...result };
});
write('Assets/Resources/boards.json', { canon }, { boards });

// 演算の全数の指紋。a, b とも -128 から順に、語の下位・上位・フラグの 3 バイトを FNV-1a へ入れる (T1)
function digest(op, flags) {
  let h = 0x811c9dc5, ov = 0;
  for (let a = -128; a < 128; a++) for (let b = -128; b < 128; b++) {
    const r = op(encode(a), encode(b));
    ov += r.ov;
    for (const x of [r.word & 255, r.word >> 8, ...flags(r)]) h = Math.imul(h ^ x, 0x01000193) >>> 0;
  }
  return { hash: h, ov };
}
const arithmetic = {
  add: digest(add8, r => [r.ov | r.c << 1 | r.z << 2 | r.n << 3]),
  mul: digest(mul8, r => [Number(r.ov), r.full & 255, r.full >> 8])
};

const cases = [];
const add = (name, tiles) => cases.push({ name, tiles, ...(solve(tiles) ?? { rejected: true }) });

// 中央 B2 に 8 種を 1 枚置き、まわりを向き f に合わせて固定し、中央だけを 4 方向に回す (T3)
const N = 'NESW', around = ['B1', 'C2', 'B3', 'A2'];
const ports = { CONST8: 'Y---', ADD8: 'Y-AA', MUL8: 'Y-AA', SPLIT: 'Y-AY', WIRE: 'Y-A-', LEFT: 'Y--A', RIGHT: 'YA--', DISPLAY16: '--A-' };
for (const [kind, edges] of Object.entries(ports)) for (let f = 0; f < 4; f++) for (let d = 0; d < 4; d++) {
  const tiles = [kind === 'CONST8' ? ['B2', kind, N[d], 7] : ['B2', kind, N[d]]];
  [...edges].forEach((edge, i) => {
    const side = (f + i) % 4;
    if (edge === 'Y') tiles.push([around[side], 'DISPLAY16', N[side]]);
    if (edge === 'A') tiles.push([around[side], 'CONST8', N[(side + 2) % 4], 3 + i]);
  });
  add(`${kind} ${N[f]} ${N[d]}`, tiles);
  assert.equal(!cases.at(-1).rejected, f === d, cases.at(-1).name);
}
// 付属の盤の 1 枚を抜く・回す
for (const { name, tiles } of boards.slice(0, 5)) tiles.forEach((t, i) => {
  add(`${name} -${t[0]}`, tiles.filter((_, j) => j !== i));
  for (const d of N) if (d !== t[2]) add(`${name} ${t[0]}${d}`, tiles.with(i, t.with(2, d)));
});
// 構成エラーの種類ごと (T4)
const loop = [['A1', 'RIGHT', 'E'], ['B1', 'RIGHT', 'S'], ['B2', 'RIGHT', 'W'], ['A2', 'RIGHT', 'N']];
for (const [name, tiles] of Object.entries({
  empty: [],
  open: [['B2', 'CONST8', 'E', 3], ['D2', 'DISPLAY16', 'E']],
  'out-out': [['B2', 'CONST8', 'E', 3], ['C2', 'CONST8', 'W', 5]],
  'in-in': [['B2', 'DISPLAY16', 'W'], ['C2', 'DISPLAY16', 'E']],
  occupied: [...load('left'), load('left')[0]],
  'off-board-position': [['E1', 'CONST8', 'S', 3]],
  'off-board-port': [['A1', 'CONST8', 'N', 3]],
  loop: [...loop, ['C3', 'CONST8', 'E', 5], ['D3', 'DISPLAY16', 'E']],
  'no-display': loop,
  'split-one-side': [['A2', 'CONST8', 'E', 1], ['B2', 'SPLIT', 'E'], ['C2', 'DISPLAY16', 'E']],
  'const-low': constants(load('add'), { A2: -129 }),
  'const-high': constants(load('add'), { A2: 128 })
})) {
  add(name, tiles);
  assert(cases.at(-1).rejected, name);
}
// 受け取る語を壊したときに信号エラーになるタイル (T14)
const faults = [];
for (const name of ['board-pair', 'board-route']) {
  const { tiles } = boards.find(b => b.name === name), { rows } = trace({ tiles });
  for (const [kind, id, , b] of rows) for (const port of kind === 'CONST8' ? [] : b ? ['A', 'B'] : ['A']) {
    const signals = [...run(rows, { at: id + '.' + port, line: 'OK' })];
    faults.push({ board: name, at: id, port, err: signals.filter(([, s]) => s.err).map(([p]) => p) });
  }
}
write('Assets/Tests/cases.json', { canon, arithmetic }, { cases, faults });
console.log(boards.length, 'boards', cases.length, 'cases', cases.filter(c => !c.rejected).length, 'accepted', faults.length, 'faults', arithmetic);
