// Records and renders a PR video. Run from a workspace outside the repository:
//   node tools/video.mjs record <storyboard.mjs> [take...]   records takes into clips/<take>[-<theme>]/
//   node tools/video.mjs render <storyboard.mjs>             renders out/<name>[-<theme>].mp4 and a contact sheet
//   node tools/video.mjs gif <file.mp4>                      optional GIF for places without a video player
// The storyboard format is in references/storyboard.md.
import { chromium } from 'playwright';
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL, fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const FFMPEG = process.env.FFMPEG || 'ffmpeg';
const FPS = 30;
const OUT = { width: 1920, height: 1080 };
// Recorded at 1280x720 CSS pixels and shown at 1728x972. Captured at 2x, so zooms stay sharp.
const VIEW = { width: 1280, height: 720 };
const CAPTURE_SCALE = 2;
const STAGE = { left: 96, top: 88, width: 1728, height: 972 };
const ZOOM = 1.3, ZOOM_SECONDS = 0.6, FADE_SECONDS = 0.25;
const TONES = { bad: '#d8343c', good: '#12855a', neutral: '#1151f3' };

const sleep = ms => new Promise(r => setTimeout(r, ms));
const tone = name => TONES[name] ?? fail(`Unknown tone: ${name}`);
function fail(message) { throw new Error(message); }
const ease = t => t < 0.5 ? 4 * t ** 3 : 1 - (-2 * t + 2) ** 3 / 2;

async function overlay() {
  // Drawn in the page: headless browsers show no cursor.
  if (window.top !== window || window.__pr) return;
  window.__pr = true;
  const install = () => {
    if (document.getElementById('pr-cursor')) return;
    const style = document.createElement('style');
    style.textContent = `
      #pr-cursor { position: fixed; left: 0; top: 0; z-index: 2147483647; pointer-events: none; transform: translate(-100px,-100px); filter: drop-shadow(0 2px 3px rgba(0,0,0,.45)) }
      .pr-ripple { position: fixed; z-index: 2147483646; pointer-events: none; width: 34px; height: 34px; margin: -17px 0 0 -17px; border-radius: 50%; border: 3px solid #5d89f7; background: rgba(93,137,247,.3); animation: pr-ripple .6s ease-out forwards }
      @keyframes pr-ripple { from { transform: scale(.3) } to { transform: scale(1.6); opacity: 0 } }
      .pr-ring { position: fixed; z-index: 2147483645; pointer-events: none; border: 3px solid; border-radius: 8px }
      .pr-label { position: fixed; z-index: 2147483645; pointer-events: none; color: #fff; font: 600 15px/1.3 system-ui, sans-serif; padding: 6px 10px; border-radius: 6px; box-shadow: 0 4px 14px rgba(0,0,0,.35); max-width: 380px }`;
    document.documentElement.append(style);
    const c = document.createElement('div');
    c.id = 'pr-cursor';
    c.innerHTML = '<svg width="26" height="26" viewBox="0 0 26 26" style="display:block"><path d="M3 2 L3 21 L8.5 16 L12.5 24.5 L16 23 L12 14.8 L19.5 14.8 Z" fill="#fff" stroke="#1a1a1d" stroke-width="1.6" stroke-linejoin="round"/></svg>';
    document.documentElement.append(c);
  };
  addEventListener('mousemove', e => {
    install();
    document.getElementById('pr-cursor').style.transform = `translate(${e.clientX - 3}px,${e.clientY - 2}px)`;
  }, true);
  addEventListener('mousedown', e => {
    install();
    const r = document.createElement('div');
    r.className = 'pr-ripple';
    r.style.left = e.clientX + 'px'; r.style.top = e.clientY + 'px';
    document.documentElement.append(r);
    setTimeout(() => r.remove(), 700);
  }, true);
  document.readyState === 'loading' ? addEventListener('DOMContentLoaded', install) : install();
}

// What a storyboard's run(s) receives.
class Scene {
  constructor(page) { this.page = page; this.x = VIEW.width / 2; this.y = VIEW.height / 2; this.frames = []; this.events = []; this.zoomed = false; }

  async start(dir) {
    this.t0 = performance.now();
    this.cdp = await this.page.context().newCDPSession(this.page);
    let n = 0;
    this.cdp.on('Page.screencastFrame', ({ data, sessionId }) => {
      const file = `${String(n++).padStart(5, '0')}.jpg`;
      this.frames.push({ t: this.now(), file });
      fs.writeFileSync(path.join(dir, file), Buffer.from(data, 'base64'));
      this.cdp.send('Page.screencastFrameAck', { sessionId }).catch(() => {});
    });
    await this.cdp.send('Page.startScreencast', { format: 'jpeg', quality: 92, maxWidth: VIEW.width * CAPTURE_SCALE, maxHeight: VIEW.height * CAPTURE_SCALE });
    await this.nudge();
    await sleep(500);
  }
  now() { return (performance.now() - this.t0) / 1000; }
  // The screencast only sends a frame when something repaints.
  async nudge() { await this.page.mouse.move(this.x + 1, this.y); await this.page.mouse.move(this.x, this.y); }

  locate(target) { return typeof target === 'string' ? this.page.locator(target).first() : target; }
  // Scrolls the target into view and returns its box; fails when it is missing, so a broken step never ships.
  async box(target) {
    const locator = this.locate(target);
    await locator.waitFor({ state: 'visible' });
    await locator.evaluate(e => e.scrollIntoView({ block: 'nearest', inline: 'nearest' }));
    const box = await locator.boundingBox();
    if (!box) throw new Error(`No box: ${target}`);
    return box;
  }

  /** Caption shown under the recording until the next one; holds for at least `seconds`. */
  async step(caption, actions, seconds = 2.2) {
    this.zoomOut();
    const start = this.now();
    this.events.push({ t: start, caption });
    console.log(`  ${start.toFixed(1)}s ${caption}`);
    await actions?.();
    await this.hold(start + seconds - this.now());
  }
  async hold(seconds) { if (seconds > 0) await sleep(seconds * 1000); }

  async moveTo(target, dx = 0, dy = 0) {
    const b = await this.box(target);
    const [fx, fy, tx, ty] = [this.x, this.y, b.x + b.width / 2 + dx, b.y + b.height / 2 + dy];
    const started = performance.now(), ms = Math.min(700, 250 + Math.hypot(tx - fx, ty - fy));
    for (let p = 0; p < 1;) {
      p = Math.min(1, (performance.now() - started) / ms);
      this.x = fx + (tx - fx) * ease(p); this.y = fy + (ty - fy) * ease(p);
      await this.page.mouse.move(this.x, this.y);
      await sleep(12);
    }
  }
  async click(target, { button = 'left', clickCount = 1, after = 500 } = {}) {
    await this.moveTo(target);
    await sleep(180);
    await this.page.mouse.click(this.x, this.y, { button, clickCount });
    await sleep(after);
  }
  async hover(target, after = 600) { await this.moveTo(target); await sleep(after); }
  async type(target, text) { await this.click(target, { after: 200 }); await this.page.keyboard.type(text, { delay: 55 }); await sleep(300); }
  async press(key, after = 500) { await this.page.keyboard.press(key); await sleep(after); }
  async drag(from, to) { await this.moveTo(from); await this.page.mouse.down(); await this.moveTo(to); await this.page.mouse.up(); await sleep(400); }
  async scroll(dy) { for (let i = 0; i < 12; i++) { await this.page.mouse.wheel(0, dy / 12); await sleep(35); } await sleep(300); }

  /** Fails the recording unless the element shows the text (or value), so a video can't claim what didn't happen. */
  async expect(target, text, { exact = false } = {}) {
    if (!text && !exact) fail('expect: an empty text matches everything, use { exact: true }');
    const locator = this.locate(target), until = performance.now() + 5000;
    let actual;
    do {
      actual = await locator.evaluate(e => ('value' in e && e.matches('input,textarea,select') ? e.value : e.innerText).trim(), undefined, { timeout: Math.max(1, until - performance.now()) });
      if (exact ? actual === text : actual.includes(text)) return;
      await sleep(100);
    } while (performance.now() < until);
    fail(`Expected ${exact ? 'exactly ' : ''}"${text}", found "${actual}"`);
  }

  /** Rings an element, with an optional label, and zooms in on it. tone: bad | good | neutral. */
  async highlight(target, label, { tone: name = 'neutral', zoom = ZOOM, pad = 5 } = {}) {
    const color = tone(name);
    const b = await this.box(target);
    const shown = await this.page.evaluate(({ b, label, pad, color }) => {
      const box = { x: b.x - pad, y: b.y - pad, width: b.width + 2 * pad, height: b.height + 2 * pad };
      const ring = document.createElement('div');
      ring.className = 'pr-ring';
      Object.assign(ring.style, { left: box.x + 'px', top: box.y + 'px', width: box.width + 'px', height: box.height + 'px', boxSizing: 'border-box', borderColor: color, boxShadow: `0 0 0 4px ${color}44, 0 0 20px ${color}88` });
      document.documentElement.append(ring);
      if (!label) return box;
      const l = document.createElement('div');
      l.className = 'pr-label'; l.textContent = label; l.style.background = color;
      document.documentElement.append(l);
      const r = l.getBoundingClientRect();
      const left = Math.max(8, Math.min(box.x, innerWidth - r.width - 8));
      // Below the box, else above it, and always above the video's caption bar.
      const floor = innerHeight - 90 - r.height, below = box.y + box.height + 10;
      const top = Math.max(8, Math.min(floor, below <= floor ? below : box.y - r.height - 10));
      l.style.left = left + 'px'; l.style.top = top + 'px';
      const x = Math.min(box.x, left), y = Math.min(box.y, top);
      return { x, y, width: Math.max(box.x + box.width, left + r.width) - x, height: Math.max(box.y + box.height, top + r.height) - y };
    }, { b, label, pad, color });
    if (zoom > 1) this.zoomBox(shown, zoom);
  }
  async clear() { await this.page.evaluate(() => document.querySelectorAll('.pr-ring,.pr-label').forEach(e => e.remove())); this.zoomOut(); }
  async zoom(target, scale = ZOOM) { this.zoomBox(await this.box(target), scale); }
  zoomBox(b, scale) {
    // Never crops the target: a large one gets a smaller zoom, or none.
    scale = Math.max(1, Math.min(scale, 0.9 * VIEW.width / b.width, 0.9 * VIEW.height / b.height));
    this.events.push({ t: this.now(), zoom: { x: b.x + b.width / 2, y: b.y + b.height / 2, s: scale } });
    this.zoomed = true;
  }
  zoomOut() { if (this.zoomed) this.events.push({ t: this.now(), zoom: null }); this.zoomed = false; }

  async stop() {
    this.zoomOut();
    await sleep(700);
    const end = this.now();
    await this.cdp.send('Page.stopScreencast');
    return { end, frames: this.frames, events: this.events };
  }
}

const themesOf = story => story.themes?.length ? story.themes : [''];
const clipName = (take, theme) => theme ? `${take.id}-${theme}` : take.id;

async function record(story, root, only) {
  const unknown = only.filter(id => !story.takes.some(t => t.id === id));
  if (unknown.length) throw new Error(`Unknown take: ${unknown.join(', ')}`);
  // The screencast ignores the context's deviceScaleFactor: only this flag, in the full Chromium, captures at 2x.
  const browser = await chromium.launch({ channel: 'chromium', args: [`--force-device-scale-factor=${CAPTURE_SCALE}`] });
  try {
    for (const theme of themesOf(story)) for (const take of story.takes) {
      if (only.length && !only.includes(take.id)) continue;
      const name = clipName(take, theme), dir = path.join(root, 'clips', name);
      console.log(name);
      fs.rmSync(dir, { recursive: true, force: true });
      fs.mkdirSync(dir, { recursive: true });
      const context = await browser.newContext({ viewport: VIEW, deviceScaleFactor: CAPTURE_SCALE, locale: story.locale ?? 'en-US', timezoneId: 'UTC', colorScheme: /dark/.test(theme) ? 'dark' : 'light', ignoreHTTPSErrors: true });
      await context.addInitScript(overlay);
      const page = await context.newPage();
      page.setDefaultTimeout(15000);
      const errors = [];
      page.on('pageerror', e => errors.push(e.message));
      // Server exceptions of a Blazor circuit only reach the console.
      page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
      const url = new URL(take.url);
      if (theme) url.searchParams.set('theme', theme);
      const s = new Scene(page);
      try {
        await page.goto(url.href, { waitUntil: 'networkidle' });
        // The page is prerendered and doesn't respond until the circuit has connected.
        if (story.ready !== null) await page.locator(story.ready ?? '[data-interactive]').waitFor({ state: 'attached' });
        await page.evaluate(() => document.fonts.ready);
        await page.mouse.move(s.x, s.y);
        await sleep(400);
        await s.start(dir);
        await (take.run ?? story.run)(s, { take, theme });
      } catch (e) {
        await page.screenshot({ path: path.join(dir, 'failed.png') }).catch(() => {});
        throw new Error(`${name} failed (see ${path.join(dir, 'failed.png')}): ${e.message}${errors.length ? `\nPage errors:\n  ${errors.join('\n  ')}` : ''}`, { cause: e });
      }
      const timeline = await s.stop();
      if (!timeline.frames.length) throw new Error(`${name}: no frames captured`);
      fs.writeFileSync(path.join(dir, 'timeline.json'), JSON.stringify(timeline));
      console.log(`  ${timeline.frames.length} frames, ${timeline.end.toFixed(1)}s`);
      if (errors.length) console.warn(`  page errors:\n    ${errors.join('\n    ')}`);
      await context.close();
    }
  } finally { await browser.close(); }
}

function zoomAt(events, t) {
  // Eases from wherever the camera was when each zoom started.
  let from = { x: VIEW.width / 2, y: VIEW.height / 2, s: 1 }, to = from, at = -10;
  const value = time => {
    const p = ease(Math.min(1, Math.max(0, (time - at) / ZOOM_SECONDS)));
    return { x: from.x + (to.x - from.x) * p, y: from.y + (to.y - from.y) * p, s: from.s + (to.s - from.s) * p };
  };
  for (const e of events) {
    if (!('zoom' in e) || e.t > t) continue;
    const current = value(e.t);
    from = current; to = clamp(e.zoom ?? { x: VIEW.width / 2, y: VIEW.height / 2, s: 1 }); at = e.t;
  }
  return clamp(value(t));
}

// Keeps the camera inside the page.
function clamp(z) {
  const half = { w: VIEW.width / 2 / z.s, h: VIEW.height / 2 / z.s };
  return { s: z.s, x: Math.min(VIEW.width - half.w, Math.max(half.w, z.x)), y: Math.min(VIEW.height - half.h, Math.max(half.h, z.y)) };
}

function stageHtml() {
  const icon = fs.readFileSync(path.join(HERE, 'radzen-icon.png')).toString('base64');
  return `<!doctype html><meta charset="utf-8"><style>
    * { box-sizing: border-box; margin: 0 }
    body { width: 1920px; height: 1080px; overflow: hidden; color: #fff; font-family: "Segoe UI", system-ui, sans-serif;
      background: radial-gradient(900px 620px at 88% 4%, #1f4fc455, transparent 70%), radial-gradient(800px 600px at 4% 96%, #d8343c44, transparent 70%), #10162b }
    header { position: absolute; left: 96px; right: 96px; top: 0; height: 88px; display: flex; align-items: center; gap: 18px }
    header img { width: 40px; height: 40px } header b { font-size: 32px; font-weight: 600 }
    header i { width: 1px; height: 36px; background: #ffffff55 } #title { font-size: 29px; flex: 1; white-space: nowrap; overflow: hidden; text-overflow: ellipsis }
    #pill { padding: 8px 20px; border-radius: 22px; font-size: 22px; font-weight: 600; white-space: nowrap }
    #frame { position: absolute; left: ${STAGE.left}px; top: ${STAGE.top}px; width: ${STAGE.width}px; height: ${STAGE.height}px; overflow: hidden; border-radius: 10px; background: #10162b; box-shadow: 0 0 0 3px #5d89f7, 0 18px 50px #0008 }
    #shot { position: absolute; left: 0; top: 0; transform-origin: 0 0; width: 100%; height: 100%; display: block }
    #caption { position: absolute; left: 50%; bottom: 44px; transform: translateX(-50%); max-width: 1500px; padding: 10px 26px; border-radius: 12px; background: #0b1020e6; font-size: 30px; font-weight: 500; text-align: center }
    #caption:empty { display: none }
  </style><header><img src="data:image/png;base64,${icon}"><b>Radzen</b><i></i><span id="title"></span><span id="pill"></span></header>
  <div id="frame"><img id="shot"></div><div id="caption"></div>`;
}

async function render(story, root) {
  const load = (take, theme) => {
    const dir = path.join(root, 'clips', clipName(take, theme)), file = path.join(dir, 'timeline.json');
    if (!fs.existsSync(file)) fail(`${clipName(take, theme)} isn't recorded`);
    return { dir, ...JSON.parse(fs.readFileSync(file, 'utf8')) };
  };
  for (const theme of themesOf(story)) for (const take of story.takes) { load(take, theme); tone(take.tone ?? 'neutral'); }
  const browser = await chromium.launch();
  fs.mkdirSync(path.join(root, 'out'), { recursive: true });
  try {
    for (const theme of themesOf(story)) {
      const base = path.join(root, 'out', theme ? `${story.name}-${theme}` : story.name);
      const page = await browser.newPage({ viewport: OUT });
      await page.setContent(stageHtml());
      const ff = spawn(FFMPEG, ['-v', 'error', '-y', '-f', 'image2pipe', '-framerate', String(FPS), '-c:v', 'mjpeg', '-i', '-',
        // JPEG is full-range BT.601, video players expect limited-range BT.709.
        '-vf', 'format=gbrp,scale=out_color_matrix=bt709:out_range=tv:flags=bicubic+accurate_rnd+full_chroma_int+full_chroma_inp,format=yuv420p', '-colorspace', 'bt709', '-color_trc', 'bt709', '-color_primaries', 'bt709', '-color_range', 'tv',
        '-c:v', 'libx264', '-preset', 'slow', '-tune', 'animation', '-crf', '21', '-movflags', '+faststart', `${base}.mp4`], { stdio: ['pipe', 'inherit', 'inherit'] });
      const done = new Promise((ok, no) => { ff.on('error', no); ff.on('close', (code, signal) => code === 0 ? ok() : no(new Error(`ffmpeg exited with ${code ?? signal}`))); });
      done.catch(() => {}); ff.stdin.on('error', () => {});
      let seconds = 0;
      try {
        for (const [index, take] of story.takes.entries()) {
          const { dir, end, frames, events } = load(take, theme);
          seconds += end - frames[0].t;
          const from = frames[0].t;
          await page.evaluate(({ title, label, color }) => {
            document.getElementById('title').textContent = title;
            const pill = document.getElementById('pill');
            pill.textContent = label ?? ''; pill.style.background = color; pill.style.display = label ? '' : 'none';
          }, { title: story.title, label: take.label, color: tone(take.tone ?? 'neutral') });
          let last, key, image;
          for (let i = 0, f = 0; i < Math.round((end - from) * FPS); i++) {
            const t = from + i / FPS;
            while (f + 1 < frames.length && frames[f + 1].t <= t) f++;
            const z = zoomAt(events, t);
            const caption = events.findLast(e => e.caption !== undefined && e.t <= t)?.caption ?? '';
            // A short fade marks the cut between takes.
            const fadeIn = index > 0 ? (t - from) / FADE_SECONDS : 1, fadeOut = index < story.takes.length - 1 ? (end - t) / FADE_SECONDS : 1;
            const opacity = Math.max(0, Math.min(1, fadeIn, fadeOut));
            const k = JSON.stringify([f, z, caption, opacity]);
            if (k !== key) {
              const src = last === f ? null : 'data:image/jpeg;base64,' + fs.readFileSync(path.join(dir, frames[f].file)).toString('base64');
              await page.evaluate(async ({ src, z, caption, opacity, stage, view }) => {
                const shot = document.getElementById('shot');
                if (src) { shot.src = src; await shot.decode(); }
                const k = stage.width / view.width * z.s;
                shot.style.transform = `translate(${stage.width / 2 - z.x * k}px,${stage.height / 2 - z.y * k}px) scale(${z.s})`;
                shot.style.opacity = opacity;
                document.getElementById('caption').style.opacity = opacity;
                document.getElementById('caption').textContent = caption;
              }, { src, z, caption, opacity, stage: STAGE, view: VIEW });
              image = await page.screenshot({ type: 'jpeg', quality: 95 });
              last = f; key = k;
            }
            if (!ff.stdin.write(image)) await Promise.race([new Promise(r => ff.stdin.once('drain', r)), done]);
          }
        }
        ff.stdin.end();
        await done;
      } catch (e) {
        ff.kill();
        await done.catch(() => {});
        fs.rmSync(`${base}.mp4`, { force: true });
        throw e;
      }
      await page.close();
      report(`${base}.mp4`, base, seconds);
    }
  } finally { await browser.close(); }
}

function ffmpeg(...args) {
  const r = spawnSync(FFMPEG, ['-v', 'error', '-y', ...args], { stdio: 'inherit' });
  if (r.error || r.status !== 0) throw r.error ?? new Error(`ffmpeg exited with ${r.status ?? r.signal}`);
}

function report(file, base, seconds) {
  ffmpeg('-i', file, '-vf', `fps=1,scale=960:-2,tile=3x${Math.max(1, Math.ceil(seconds / 3))}`, '-frames:v', '1', '-update', '1', `${base}-sheet.jpg`);
  const mb = fs.statSync(file).size / 1e6;
  console.log(`${file}  ${mb.toFixed(2)} MB\n${base}-sheet.jpg`);
  if (mb > 10) console.warn('  Over 10 MB, the attachment limit of free GitHub plans: shorten it.');
}

const [command, file, ...rest] = process.argv.slice(2);
if (!command || !file) { console.error('Usage: video.mjs record|render <storyboard.mjs> | gif <file.mp4>'); process.exit(1); }
if (command === 'gif') {
  const out = path.format({ ...path.parse(file), base: undefined, ext: '.gif' });
  if (out === file) fail('gif: the input is a GIF already');
  ffmpeg('-i', file, '-vf', 'fps=10,scale=1280:-2:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none:diff_mode=rectangle', out);
  console.log(out);
} else {
  const full = path.resolve(file);
  const story = (await import(pathToFileURL(full))).default;
  if (command === 'record') await record(story, path.dirname(full), rest);
  else if (command === 'render') await render(story, path.dirname(full));
  else throw new Error(`Unknown command ${command}`);
}
