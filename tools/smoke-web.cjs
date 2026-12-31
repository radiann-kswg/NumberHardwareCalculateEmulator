// Web の実ビルドをサブパスから起動。ブラウザと Playwright は検査時だけ必要。
// node tools/smoke-web.cjs chrome [msedge firefox]
const { chromium, firefox } = require('playwright');
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const assert = require('node:assert/strict');
const { once } = require('node:events');

const app = 'NumberHardwareCalculateEmulator';
const root = path.join(__dirname, '..', 'Build', app);
const reports = path.join(__dirname, '..', 'Logs');
const mime = { '.js': 'application/javascript', '.wasm': 'application/wasm',
  '.html': 'text/html; charset=utf-8', '.data': 'application/octet-stream' };

// 配信対象は index.html とそのビルドのファイルに限る。別の場所を参照すると 404 になる。
function serve() {
  const prefix = '/' + app + '/';
  const files = new Map([[prefix, path.join(root, 'index.html')]]);
  for (const name of fs.readdirSync(path.join(root, 'Build')))
    files.set(prefix + 'Build/' + name, path.join(root, 'Build', name));
  return http.createServer((req, res) => {
    const route = new URL(req.url, 'http://localhost').pathname;
    if (route === '/favicon.ico') return res.writeHead(204).end();
    const file = files.get(route);
    if (!file || req.method !== 'GET') return res.writeHead(404).end();
    res.writeHead(200, { 'Content-Type': mime[path.extname(file)] || 'application/octet-stream' });
    fs.createReadStream(file).on('error', () => res.destroy()).pipe(res);
  });
}

// 進捗 100% でも背景しか描かれなかったことがある。DOM ではなく描画後の画像を調べる。
async function hasContent(page, png) {
  return page.evaluate(async encoded => {
    const image = new Image();
    image.src = 'data:image/png;base64,' + encoded;
    await image.decode();
    const ctx = document.createElement('canvas').getContext('2d');
    ctx.drawImage(image, 0, 0, 240, 135);
    const pixels = ctx.getImageData(0, 0, 240, 135).data;
    let dark = 0, light = 0;
    for (let i = 0; i < pixels.length; i += 4) {
      const sum = pixels[i] + pixels[i + 1] + pixels[i + 2];
      if (sum < 360) dark++;
      if (sum > 630) light++;
    }
    return dark > 60 && light > 60;
  }, png.toString('base64'));
}

async function check(channel, url) {
  const browser = channel === 'firefox' ? await firefox.launch() :
    await chromium.launch({ channel, args: ['--enable-unsafe-swiftshader'] });
  try {
    const page = await browser.newPage();
    const errors = [], results = [];
    page.on('pageerror', e => errors.push(e.message));
    page.on('console', m => {
      if (m.type() === 'error') errors.push(m.text());
      if (m.text().includes('SELFTEST  ')) results.push(m.text().trim());
    });
    page.on('response', r => { if (r.status() >= 400) errors.push(r.status() + ' ' + r.url()); });
    await page.goto(url + '?selftest');
    await page.locator('#loading').waitFor({ state: 'hidden', timeout: 90000 });
    for (const [width, height] of [[1280, 720], [1920, 1080]]) {
      await page.setViewportSize({ width, height });
      const file = path.join(reports, channel + '-' + width + '.png');
      const deadline = Date.now() + 15000;
      let visible = false;
      do {
        await page.waitForTimeout(500);
        visible = await hasContent(page, await page.screenshot({ path: file }));
      } while (!visible && Date.now() < deadline);
      assert(visible, '画面が単色のまま。' + file);
      console.log(channel, browser.version(), file);
    }
    assert.equal(results.length, 1, '自己診断が1回だけ実行されること');
    assert.match(results[0], /SELFTEST  ADD8 65536 \(OV 16384\)  MUL8 65536 \(OV 62463\)  盤 8  不一致 0(?:\s|$)/);
    console.log(channel, results[0]);
    assert.deepEqual(errors, []);
  } finally {
    await browser.close();
  }
}

async function main() {
  const channels = process.argv.slice(2);
  assert(channels.length && channels.every(c => ['chrome', 'msedge', 'firefox'].includes(c)),
    'node tools/smoke-web.cjs chrome [msedge firefox]');
  fs.mkdirSync(reports, { recursive: true });
  const server = serve().listen(0, '127.0.0.1');
  await once(server, 'listening');
  try {
    const url = 'http://127.0.0.1:' + server.address().port + '/' + app + '/';
    for (const channel of channels) await check(channel, url);
  } finally {
    server.close();
  }
}
main().catch(e => { console.error(e); process.exitCode = 1; });
