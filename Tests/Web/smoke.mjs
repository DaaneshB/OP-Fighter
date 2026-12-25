// Browser smoke test for the WebGL build: the game loads, the core runs, and P1 can walk in and land a hit.
// Usage: node Tests/Web/smoke.mjs <path to WebGL build folder>   (needs the playwright package)
// Drives the game through DebugBridge (window.unityInstance.SendMessage) and reads window.opfState.
import { createServer } from "node:http";
import { readFile, stat } from "node:fs/promises";
import { extname, join, resolve, normalize } from "node:path";
import { chromium } from "playwright";

const root = resolve(process.argv[2] || "build/WebGL/OPFighter");
const types = { ".html": "text/html", ".js": "application/javascript", ".wasm": "application/wasm",
                ".data": "application/octet-stream", ".json": "application/json", ".png": "image/png", ".css": "text/css" };

const server = createServer(async (req, res) => {
  try {
    let path = normalize(decodeURIComponent(new URL(req.url, "http://x").pathname)).replace(/^([/\\])+/, "");
    let file = join(root, path || "index.html");
    if (!file.startsWith(root)) { res.writeHead(403); return res.end(); }
    if ((await stat(file)).isDirectory()) file = join(file, "index.html");
    res.writeHead(200, { "Content-Type": types[extname(file)] || "application/octet-stream" });
    res.end(await readFile(file));
  } catch { res.writeHead(404); res.end(); }
});
await new Promise(r => server.listen(0, "127.0.0.1", r));
const url = `http://127.0.0.1:${server.address().port}/`;

const browser = await chromium.launch({ args: ["--use-gl=swiftshader", "--enable-unsafe-swiftshader"] });
const page = await browser.newPage({ viewport: { width: 768, height: 432 } });
// A fake standard-layout controller for the P2 check. window.fakePad.axes / .buttons drive it.
await page.addInitScript(() => {
  const pad = { id: "Fake controller (STANDARD GAMEPAD)", index: 0, connected: true, mapping: "standard", timestamp: 0,
                axes: [0, 0, 0, 0], buttons: Array.from({ length: 17 }, () => ({ pressed: false, touched: false, value: 0 })) };
  window.fakePad = pad;
  navigator.getGamepads = () => { pad.timestamp = performance.now(); return [pad, null, null, null]; };
  window.connectFakePad = () => { const e = new Event("gamepadconnected"); e.gamepad = pad; window.dispatchEvent(e); };
});
const errors = [];
page.on("pageerror", e => errors.push(String(e)));
let failed = false;
const check = (ok, msg) => { console.log(`${ok ? "ok  " : "FAIL"} ${msg}`); if (!ok) failed = true; };

try {
  await page.goto(url);
  await page.waitForFunction(() => window.unityInstance, null, { timeout: 120_000 });
  await page.screenshot({ path: "title.png" });
  check(true, "game loaded (title screen screenshot saved)");

  const state = () => page.evaluate(() => window.opfState);
  const send = (method, arg) => page.evaluate(([m, a]) => window.unityInstance.SendMessage("MatchRunner", m, a), [method, arg]);
  const waitFrames = async n => { const f = (await state()).frame; await page.waitForFunction(t => window.opfState.frame >= t, f + n, { timeout: 30_000 }); };
  // Rounds open with a 90-frame "Round 1 / Fight!" intro in which nobody can act.
  // A new match restarts the frame count, so clear the old state and wait for the new match to publish.
  const restart = async (method, arg) => {
    await page.evaluate(() => { window.opfState = null; });
    await send(method, arg);
    await page.waitForFunction(() => window.opfState, null, { timeout: 30_000 });
  };
  const waitFight = () => page.waitForFunction(() => window.opfState && window.opfState.phase === "Fight", null, { timeout: 30_000 });

  await restart("DebugStartMatch", "versus");
  check(true, "match starts and publishes state");
  await waitFight();
  const s0 = await state();
  check(s0.phase === "Fight", `round is running (phase ${s0.phase})`);
  await waitFrames(30);
  check((await state()).timer < s0.timer, "timer counts down");

  // Walk P1 forward until the fighters are about 50 px apart, then press light.
  await send("DebugInput", "1 6");
  await page.waitForFunction(() => Math.abs(window.opfState.p2.x - window.opfState.p1.x) <= 5000, null, { timeout: 30_000 });
  await send("DebugInput", "1 5");
  await waitFrames(2);
  const before = (await state()).p2.health;
  await send("DebugInput", "1 5L");
  await waitFrames(2);
  await send("DebugInput", "1 5");
  await waitFrames(30);
  const after = await state();
  check(after.p2.health < before, `P1's light hits P2 (health ${before} -> ${after.p2.health})`);
  await send("DebugInput", "1 off");

  // Phase 5: a scripted parry. Both scripts start on the same frame: P1 presses light at close range,
  // P2 taps forward 2 frames later, inside the 10-frame parry window.
  await restart("DebugReset", "");
  await waitFight();
  await page.evaluate(() => {
    const u = window.unityInstance;
    u.SendMessage("MatchRunner", "DebugInput", "1 6*35,5*2,5L,5");
    u.SendMessage("MatchRunner", "DebugInput", "2 5*38,6,5");
  });
  await waitFrames(60);
  const parried = await state();
  check(parried.p2.parries === 1 && parried.p2.health === 1000,
        `P2 parries P1's light (parries ${parried.p2.parries}, health ${parried.p2.health})`);
  await send("DebugInput", "1 off");
  await send("DebugInput", "2 off");

  await page.screenshot({ path: "smoke.png" });

  // Phase 6: keyboard P1 / controller P2. A faked controller should be seated as P2 and move them.
  // Browser controller emulation is fragile, so this check only warns.
  await page.evaluate(() => window.connectFakePad());
  await restart("DebugStartMatch", "versus");
  await waitFight();
  const x0 = (await state()).p2.x;
  await page.evaluate(() => { window.fakePad.axes[0] = 1; });   // stick right: P2 (facing left) walks back
  await waitFrames(20);
  await page.evaluate(() => { window.fakePad.axes[0] = 0; });
  const x1 = (await state()).p2.x;
  console.log(`${x1 > x0 ? "ok  " : "WARN"} fake controller moves P2 (x ${x0} -> ${x1})`);

  // Training mode starts with no round intro and the timer stopped.
  await restart("DebugStartMatch", "training");
  await waitFrames(30);
  const t = await state();
  await waitFrames(30);
  check(t.phase === "Fight" && (await state()).timer === t.timer, "training starts at once and its timer is stopped");
  check(errors.length === 0, `no page errors${errors.length ? ": " + errors.join("; ") : ""}`);
} catch (e) {
  check(false, String(e));
  await page.screenshot({ path: "smoke.png" }).catch(() => {});
} finally {
  await browser.close();
  server.close();
}
process.exit(failed ? 1 : 0);
