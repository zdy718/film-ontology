#!/usr/bin/env node
// Starts the whole local stack in one terminal: PostgreSQL (Docker), the API and every app's Vite dev server.
// Output is prefixed per process; Ctrl+C stops everything this script started.
//
//   npm run dev                      everything
//   npm run dev -- planner budget    only these apps (plus database and API)
//   npm run dev -- --no-api          apps only (use when the API runs elsewhere)
//
// Anything already listening on its port (an API you started yourself, say) is left alone and not started twice.
import { spawn, spawnSync } from "node:child_process";
import net from "node:net";
import { fileURLToPath } from "node:url";
import path from "node:path";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const APPS = [
  { key: "composer", dir: "narrative-composer", name: "Narrative Composer", port: 3000 },
  { key: "studio", dir: "ontology-studio", name: "Ontology Studio", port: 3001 },
  { key: "writer", dir: "screenwriter", name: "Screenwriter", port: 3002 },
  { key: "precut", dir: "precut", name: "PreCut", port: 3003 },
  { key: "director", dir: "directors-studio", name: "Director's Studio", port: 3004 },
  { key: "planner", dir: "production-planner", name: "Production Planner", port: 3005 },
  { key: "budget", dir: "budget-manager", name: "Budget Manager", port: 3006 },
  { key: "set", dir: "set-operations", name: "Set Operations", port: 3007 },
  { key: "post", dir: "post-studio", name: "Post Studio", port: 3008 },
];
const API_PORT = 5080;

const args = process.argv.slice(2);
const noApi = args.includes("--no-api");
const wanted = args.filter((a) => !a.startsWith("--"));
const unknown = wanted.filter((w) => !APPS.some((a) => a.key === w));
if (unknown.length) {
  console.error(`Unknown app(s): ${unknown.join(", ")}. Choose from: ${APPS.map((a) => a.key).join(", ")}`);
  process.exit(1);
}
const apps = wanted.length ? APPS.filter((a) => wanted.includes(a.key)) : APPS;

const COLORS = [36, 35, 33, 32, 34, 91, 92, 93, 94, 95, 96];
const tty = process.stdout.isTTY;
const width = Math.max(3, ...apps.map((a) => a.key.length));
const label = (key, i) => {
  const tag = key.padEnd(width);
  return tty ? `\x1b[${COLORS[i % COLORS.length]}m${tag}\x1b[0m │ ` : `${tag} │ `;
};

// Vite binds "localhost", which may be IPv6-only (::1); the API binds IPv4. Check both.
const listening = (port, host) => new Promise((resolve) => {
  const s = net.connect({ port, host });
  s.setTimeout(500, () => { s.destroy(); resolve(false); });
  s.once("connect", () => { s.destroy(); resolve(true); });
  s.once("error", () => resolve(false));
});
const inUse = async (port) => (await Promise.all([listening(port, "127.0.0.1"), listening(port, "::1")])).some(Boolean);

const children = [];
function run(key, i, cmd, cmdArgs, cwd) {
  // detached: each child leads its own process group, so stopping it also stops what it spawned (dotnet run → FilmOS.Api).
  const child = spawn(cmd, cmdArgs, { cwd, detached: true, stdio: ["ignore", "pipe", "pipe"], env: { ...process.env, FORCE_COLOR: "1" } });
  const prefix = label(key, i);
  for (const stream of [child.stdout, child.stderr]) {
    let buf = "";
    stream.on("data", (d) => {
      buf += d;
      const lines = buf.split("\n");
      buf = lines.pop();
      for (const line of lines) process.stdout.write(prefix + line + "\n");
    });
  }
  child.on("exit", (code, signal) => {
    if (stopping) return;
    process.stdout.write(`${prefix}exited (${signal ?? code})\n`);
    if (children.every((c) => c.exitCode !== null || c.signalCode !== null)) {
      process.stdout.write("Every process has exited.\n");
      process.exit(1);
    }
  });
  children.push(child);
  return child;
}

let stopping = false;
function stopAll() {
  if (stopping) return;
  stopping = true;
  process.stdout.write("\nStopping…\n");
  for (const c of children) {
    if (c.exitCode === null) try { process.kill(-c.pid, "SIGTERM"); } catch { /* already gone */ }
  }
  setTimeout(() => {
    for (const c of children) if (c.exitCode === null) try { process.kill(-c.pid, "SIGKILL"); } catch { /* already gone */ }
    process.exit(0);
  }, 4000).unref();
}
process.on("SIGINT", stopAll);
process.on("SIGTERM", stopAll);

// 1. Database
if (!noApi) {
  const up = spawnSync("docker", ["compose", "-f", "infra/docker-compose.yml", "up", "-d", "postgres"], { cwd: root, stdio: "inherit" });
  if (up.status !== 0) {
    console.error("Could not start PostgreSQL with Docker. Is Docker running? (Use --no-api to start only the apps.)");
    process.exit(1);
  }
}

// 2. API
const skipped = [];
if (!noApi) {
  if (await inUse(API_PORT)) skipped.push(`api (port ${API_PORT} already in use)`);
  else run("api", 0, "dotnet", ["run", "--project", "backend/src/FilmOS.Api", "--launch-profile", "http"], root);
}

// 3. Apps
const vite = path.join(root, "node_modules", ".bin", "vite");
for (const [i, a] of apps.entries()) {
  if (await inUse(a.port)) { skipped.push(`${a.key} (port ${a.port} already in use)`); continue; }
  run(a.key, i + 1, vite, ["--port", String(a.port), "--strictPort"], path.join(root, "apps", a.dir));
}

console.log("\nFilm OS dev stack: Ctrl+C stops everything started here.");
if (!noApi) console.log(`  ${"API".padEnd(20)} http://localhost:${API_PORT}`);
for (const a of apps) console.log(`  ${a.name.padEnd(20)} http://localhost:${a.port}`);
if (skipped.length) console.log(`Already running, not started again: ${skipped.join(", ")}`);
console.log("");
if (children.length === 0) process.exit(0);
