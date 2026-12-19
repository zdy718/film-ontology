#!/usr/bin/env node
// Seeds the spec §32 worked example "The Last Frame" through the public API (no DB access).
// Usage: node scripts/seed-demo.mjs [apiBase]   (default http://localhost:5080)
import { readFile } from "node:fs/promises";

const base = process.argv[2] ?? "http://localhost:5080";
let user = null;

async function call(method, path, body, headers = {}) {
  const h = { ...headers };
  if (user) h["X-FilmOS-User"] = user;
  let payload = body;
  if (body && !(body instanceof FormData)) { h["Content-Type"] = "application/json"; payload = JSON.stringify(body); }
  const res = await fetch(base + path, { method, headers: h, body: payload });
  const text = await res.text();
  if (!res.ok) throw new Error(`${method} ${path} → ${res.status} ${text}`);
  return text ? JSON.parse(text) : null;
}

const me = await call("POST", "/api/dev/users", { displayName: "Demo Director", email: "demo.director@example.test" });
user = me.id;
const project = await call("POST", "/api/projects", { title: "The Last Frame", format: "short", logline: "A son searches an abandoned factory for his vanished father." });
const p = `/api/projects/${project.id}`;

// Import the synthetic external screenplay (INT-02).
const form = new FormData();
form.append("file", new Blob([await readFile(new URL("../fixtures/fountain/the-last-frame.fountain", import.meta.url))]), "the-last-frame.fountain");
const imported = await call("POST", `${p}/screenplay-imports`, form);
const [s1, s2, s3] = imported.scenes.map((s) => s.sceneId);
const vA = imported.run.narrativeVersionId;
await call("PATCH", `${p}/narrative-versions/${vA}`, { label: "V-A · chronological reveal" });

// Story chronology E0–E3 (spec §6 example), independent of audience order.
const ev = async (title, earliestLabel, afterEventId) => (await call("POST", `${p}/events`, { title, earliestLabel, afterEventId })).id;
const e0 = await ev("Past betrayal", "20 years earlier");
const e1 = await ev("Father disappears", "3 weeks earlier", e0);
const e2 = await ev("Elias investigates", "Present day", e1);
const e3 = await ev("Marta reveals the letter", "Present day, night", e2);
for (const [a, b] of [[e0, e1], [e1, e2], [e2, e3]]) await call("POST", `${p}/relations`, { type: "PRECEDES", sourceId: a, targetId: b });
for (const [scene, event] of [[s1, e2], [s2, e0], [s2, e1], [s3, e3]]) await call("POST", `${p}/relations`, { type: "DEPICTS", sourceId: scene, targetId: event });
await call("POST", `${p}/relations`, { type: "CAUSES", sourceId: e0, targetId: e1 });

// Durations (PreCut A: 90s + 45s + 120s).
for (const [id, secs] of [[s1, 90], [s2, 45], [s3, 120]]) {
  const s = await call("GET", `${p}/scenes/${id}`);
  await call("PATCH", `${p}/scenes/${id}`, { estimatedDurationSeconds: secs, expectedVersion: s.scene.version });
}

// V-B: S3 teaser → S1 → S2 → S3 resolution.
const vB = await call("POST", `${p}/narrative-versions/${vA}/branch`, { label: "V-B · open on the confrontation" });
const teaser = await call("POST", `${p}/narrative-versions/${vB.id}/items`, { sceneId: s3, atStart: true, label: "teaser", estimatedDurationSeconds: 20 });
const detail = await call("GET", `${p}/narrative-versions/${vB.id}`);
const last = detail.items.at(-1);
await call("PATCH", `${p}/narrative-versions/${vB.id}/items/${last.id}`, { label: "resolution" });
void teaser;

// A few unplaced ideas, including a private one.
await call("POST", `${p}/ideas`, { title: "The chalk mark repeats on the letter's seal", kindSuggestion: "image" });
await call("POST", `${p}/ideas`, { title: "What if Marta is the father's sister?", kindSuggestion: "question", certainty: "Unknown" });
await call("POST", `${p}/ideas`, { title: "Ending feels too neat. Revisit.", visibility: "Private" });

console.log(`Seeded "${project.title}" (${project.id}) for user ${me.displayName} (${me.id}).`);
console.log(`Narrative Composer: http://localhost:3000/?project=${project.id}`);
console.log(`Ontology Studio:    http://localhost:3001/?project=${project.id}`);
console.log(`Sign in as "Demo Director" in either app.`);
