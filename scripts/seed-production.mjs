#!/usr/bin/env node
// Seeds "Salt and Static", a complete fictional short-film production, through the public API only.
// It exercises every product: Narrative Composer, Screenwriter, Director's Studio, PreCut, Production Planner,
// Budget Manager, Set Operations and Post Studio.
//
// Usage: node scripts/seed-production.mjs [apiBase] [--force]
//   apiBase  default http://localhost:5080
//   --force  create another copy even if a project with this title already exists
//
// All people, companies, places and rates are invented. The screenplay is original (fixtures/fountain/salt-and-static.fountain, CC0).
import { readFile } from "node:fs/promises";

const args = process.argv.slice(2);
const base = args.find((a) => !a.startsWith("--")) ?? "http://localhost:5080";
const force = args.includes("--force");
const TITLE = "Salt and Static";

// ---------- HTTP ----------
let actor = null;
let calls = 0;
async function call(method, path, body, as = actor) {
  const h = {};
  if (as) h["X-FilmOS-User"] = as;
  let payload = body;
  if (body !== undefined && !(body instanceof FormData)) { h["Content-Type"] = "application/json"; payload = JSON.stringify(body); }
  const res = await fetch(base + path, { method, headers: h, body: payload });
  calls++;
  const text = await res.text();
  if (!res.ok) throw new Error(`${method} ${path} → ${res.status} ${text}`);
  return text ? JSON.parse(text) : null;
}
const get = (path, as) => call("GET", path, undefined, as);
const post = (path, body, as) => call("POST", path, body ?? {}, as);
const patch = (path, body, as) => call("PATCH", path, body, as);
const put = (path, body, as) => call("PUT", path, body, as);
const step = (msg) => console.log(`· ${msg}`);

// Deterministic pseudo-random numbers so every run produces the same production.
let seed = 20261207;
const rnd = () => { seed |= 0; seed = (seed + 0x6d2b79f5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
const pick = (arr) => arr[Math.floor(rnd() * arr.length)];
const between = (a, b) => Math.round(a + rnd() * (b - a));

// ---------- Team (fictional) ----------
const TEAM = {
  director: ["Priya Raman", "Owner"],
  producer: ["Tom Albrecht", "Editor"],
  lineProducer: ["Hannah Cole", "Editor"],
  firstAd: ["Victor Osei", "Editor"],
  secondAd: ["Lena Fischer", "Editor"],
  scriptSup: ["Yuki Morimoto", "Editor"],
  editor: ["Felix Andrade", "Editor"],
  postSup: ["Noor Haddad", "Editor"],
  composer: ["Clara Wynn", "Viewer"],
};
const users = {};
for (const [key, [name]] of Object.entries(TEAM)) {
  const email = `${name.toLowerCase().replace(/[^a-z]+/g, ".")}@saltandstatic.example.test`;
  users[key] = (await post("/api/dev/users", { displayName: name, email }, null)).id;
}
// The existing demo account is a member too, so the seeded production shows up for it.
const demo = (await post("/api/dev/users", { displayName: "Demo Director", email: "demo.director@example.test" }, null)).id;
actor = users.director;

const existing = (await get("/api/projects")).find((p) => p.title === TITLE);
if (existing && !force) {
  console.log(`"${TITLE}" already exists (${existing.id}). Re-run with --force to create another copy.`);
  process.exit(0);
}

// ---------- Project ----------
const project = await post("/api/projects", {
  title: TITLE, format: "short", timeZone: "America/Los_Angeles", frameRateNumerator: 24, frameRateDenominator: 1,
  logline: "A late-night radio host in a fading harbor town takes a call about the fishing boat that vanished with her brother twenty years ago, and learns he wasn't alone.",
});
const pid = project.id;
const P = `/api/projects/${pid}`;
for (const [key, [, role]] of Object.entries(TEAM)) if (role !== "Owner") await post(`/api/projects/${pid}/members`, { userId: users[key], role });
await post(`/api/projects/${pid}/members`, { userId: demo, role: "Editor" });
step(`project ${pid} with ${Object.keys(TEAM).length + 1} members`);

// ---------- Screenplay: white draft import, then a Blue revision in Screenwriter ----------
const form = new FormData();
form.append("file", new Blob([await readFile(new URL("../fixtures/fountain/salt-and-static.fountain", import.meta.url))]), "salt-and-static.fountain");
const imported = await call("POST", `${P}/screenplay-imports`, form);
const mainVersion = imported.run.narrativeVersionId;
await patch(`${P}/narrative-versions/${mainVersion}`, { label: "Shooting script order", description: "Audience order as written." });
step(`imported ${imported.scenes.length} scenes`);

const draft = await get(`${P}/script-drafts/mine`);
const scenes8 = draft.scenes.map((s) => {
  if (!s.heading.startsWith("INT. HARBORMASTER'S OFFICE")) return s;
  const blocks = [...s.blocks];
  const at = blocks.findIndex((b) => b.text.startsWith("Isaac Brennan."));
  blocks.splice(at + 1, 0, { type: "action", text: "Glenn's eyes go to the VHF radio, as if it might answer for him.", dual: false });
  return { ...s, blocks };
});
const saved = await put(`${P}/script-drafts/${draft.id}`, { scenes: scenes8, expectedVersion: draft.version });
const blue = await post(`${P}/script-drafts/${draft.id}/publish`, { label: "Blue revision", expectedVersion: saved.version });
step(`published ${blue.label}: ${blue.changes.filter((c) => c.change !== "unchanged").length} scene change(s)`);

const sceneList = await get(`${P}/scenes`);
const S = Object.fromEntries(sceneList.filter((s) => s.sceneNumber).map((s) => [Number(s.sceneNumber), s]));
const breakdown0 = await get(`${P}/breakdown`);
const EIGHTHS = Object.fromEntries(breakdown0.map((b) => [b.sceneId, b.pageEighths]));

// Screen time ≈ one minute a page; flashbacks and montage-like scenes run shorter.
for (const s of Object.values(S)) {
  const secs = Math.max(20, Math.round((EIGHTHS[s.id] / 8) * 60));
  const fresh = await get(`${P}/scenes/${s.id}`);
  await patch(`${P}/scenes/${s.id}`, { estimatedDurationSeconds: secs, expectedVersion: fresh.scene.version });
}

// ---------- Characters ----------
const chars = Object.fromEntries((await get(`${P}/characters`)).map((c) => [c.name.toUpperCase(), c]));
const describe = {
  NORA: ["Overnight host at KSLT, 40s. Steady on air, unravelling off it.", "Learn what really happened to Tommy.", "From private guilt to telling the truth in public."],
  DEL: ["KSLT's engineer, 60s. Fixes everything, admits nothing.", "Protect Nora from the past.", "Stops shielding her; helps her listen."],
  LUCY: ["Nora's daughter, 16. Perceptive, impatient with silence.", "Know the uncle she only has a photo of.", "Pulls her mother out of isolation."],
  GLENN: ["Harbormaster, 70s. Keeper of the books and of the town's secrets.", "Keep the 1999 cover-up buried.", "Exposed; forced to own his choice."],
  ANA: ["County sheriff, 40s. Nora's classmate.", "Do right by the record without reopening every wound.", "Puts Tommy's name in the record correctly."],
  ISAAC: ["Boatbuilder's son, late 30s. The survivor nobody named.", "Finally tell Nora the truth.", "From hiding to belonging."],
  CALLER: ["Isaac Brennan's voice on the KSLT call-in line.", "Lead Nora to the truth without being seen.", null],
  TOMMY: ["Nora's brother, 19 in 1999. Loud, generous, reckless.", "Bring his friend home.", null],
  "YOUNG NORA": ["Nora at 17, 1999.", "Keep her brother safe.", null],
};
for (const [name, [description, motivation, arc]] of Object.entries(describe)) {
  const c = chars[name];
  if (c) await patch(`${P}/characters/${c.id}`, { description, motivation, arc, expectedVersion: c.version });
}
const youngIsaac = await post(`${P}/characters`, { name: "Young Isaac", description: "Isaac at 19, 1999. Cannot swim." });
await post(`${P}/relations`, { type: "FEATURES", sourceId: S[22].id, targetId: youngIsaac.id });
await post(`${P}/relations`, { type: "FEATURES", sourceId: S[6].id, targetId: youngIsaac.id, note: "Hidden in the wheelhouse; not seen clearly." });
const allChars = Object.fromEntries((await get(`${P}/characters`)).map((c) => [c.name.toUpperCase(), c]));
step(`characters: ${Object.keys(allChars).join(", ")}`);

// ---------- Story chronology (independent of audience order) ----------
const ev = async (title, earliestLabel, after, description, certainty) => (await post(`${P}/events`, { title, earliestLabel, afterEventId: after ?? null, description, certainty })).id;
const E = {};
E.permit = await ev("Tommy and Isaac sign the harbor permit", "Sept 1999", null, "Isaac listed as crew on the carbon copy.");
E.depart = await ev("The Marguerite leaves in the storm", "Sept 9, 1999, night", E.permit);
E.suit = await ev("Tommy gives Isaac the only survival suit", "Sept 9–10, 1999", E.depart);
E.rescue = await ev("Coast guard rescues Isaac; Glenn cuts the log page", "Sept 10, 1999", E.suit);
E.hide = await ev("Isaac hides the permit in Nora's yearbook", "Winter 1999", E.rescue, null, "Approximate");
E.father = await ev("Isaac's father dies", "August 2019", E.hide);
E.call1 = await ev("First call to KSLT", "Present, night 1", E.father);
E.permitFound = await ev("Nora finds the permit", "Present, day 1", E.call1);
E.call2 = await ev("Second call; the foghorn clue", "Present, night 2", E.permitFound);
E.confront = await ev("Nora confronts Isaac at the boatyard", "Present, night 2", E.call2);
E.glenn = await ev("Ana confronts Glenn with the duplicate log", "Present, day 3", E.confront);
E.dawn = await ev("Flowers at Point Ardell lighthouse", "Present, Thursday dawn", E.glenn);
E.onAir = await ev("Nora tells the true story on air", "Present, a week later", E.dawn);
const order = Object.values(E);
for (let i = 1; i < order.length; i++) await post(`${P}/relations`, { type: "PRECEDES", sourceId: order[i - 1], targetId: order[i] });
for (const [a, b] of [[E.depart, E.suit], [E.suit, E.rescue], [E.rescue, E.hide], [E.father, E.call1], [E.call2, E.confront], [E.confront, E.glenn]])
  await post(`${P}/relations`, { type: "CAUSES", sourceId: a, targetId: b });
for (const [n, e] of [[6, E.depart], [22, E.suit], [1, E.call1], [4, E.permitFound], [10, E.call2], [11, E.call2], [15, E.confront], [16, E.confront], [16, E.rescue], [17, E.glenn], [19, E.dawn], [20, E.onAir]])
  await post(`${P}/relations`, { type: "DEPICTS", sourceId: S[n].id, targetId: e });
step(`${order.length} story events in chronology`);

// ---------- Alternative audience order: festival cut opens on the storm ----------
const festival = await post(`${P}/narrative-versions/${mainVersion}/branch`, { label: "Festival cut: cold open on the storm", description: "Opens on scene 22 as a teaser; ends on the kitchen." });
const fv = await get(`${P}/narrative-versions/${festival.id}`);
const item22 = fv.items.find((i) => i.sceneId === S[22].id);
await post(`${P}/actions/reorder-narrative`, { versionId: festival.id, itemId: item22.id, afterItemId: null });
await patch(`${P}/narrative-versions/${festival.id}/items/${item22.id}`, { label: "cold open", estimatedDurationSeconds: 25 });
step("narrative versions: shooting order + festival cut");

// ---------- Ideas board ----------
for (const [title, kindSuggestion, extra] of [
  ["Foghorn pattern as a motif: two long, one short", "motif", {}],
  ["Del secretly kept all of Nora's old 1999 broadcasts", "character", {}],
  ["Open the film on the radio dial sweeping through static", "image", {}],
  ["Does Lucy ever call the show herself?", "question", { certainty: "Unknown" }],
  ["The nameboard ends up behind the mic: the boat 'comes home'", "image", {}],
  ["Glenn's VHF radio left on in every scene he's in", "detail", {}],
  ["Temp score: solo piano + tape hiss", "sound", {}],
  ["Cut the diner scene? Pace drags in act two.", "note", { visibility: "Private" }],
]) await post(`${P}/ideas`, { title, kindSuggestion, ...extra });

// ---------- Director's Studio: shot lists and storyboards ----------
// size|angle|movement|lens|description|purpose|setup minutes|screen seconds
const SHOTS = {
  1: ["EWS|High|Crane|18mm|Station exterior in rain, window glowing|Establish isolation|60|6", "MS|Eye level|Static|40mm|Nora at the mic, ON AIR sign behind|Her world|45|30", "ECU|Eye level|Static|100mm|Hand freezes over the fader|The name lands|20|4", "MCU|Eye level|Push in|65mm|Nora listening to the caller|Shock, held|25|20", "OTS|Eye level|Static|50mm|Del through the glass, over Nora|Witness|30|10"],
  2: ["MS|Eye level|Steadicam|32mm|Walk-and-talk down the hallway past DJ photos|Argument in motion|60|35", "CU|Eye level|Static|65mm|Del stops: 'Tommy went out alone'|The official story|20|6", "2-shot|Eye level|Static|40mm|Nora takes the mug, doesn't drink|Stalemate|20|12"],
  3: ["WS|Eye level|Static|25mm|Kitchen at dawn, Lucy eating standing up|Home|40|15", "CU|Eye level|Static|85mm|Photo of Tommy on the Marguerite|The absent brother|15|5", "MS|Eye level|Handheld|40mm|Lucy kisses Nora's cheek and leaves|Tenderness, distance|25|20", "Insert|High|Static|100mm|Back of photo: 'T. + I. — Sept '99'|First clue|15|4"],
  4: ["MWS|High|Static|32mm|Shoeboxes across the table|Searching the past|35|12", "Insert|Overhead|Static|100mm|Harbor permit: 'Crew: I. BRENNAN'|The second name|20|5", "MCU|Eye level|Static|65mm|Nora on the phone to Glenn|Decision|20|10"],
  5: ["EWS|High|Drone|24mm|Working harbor, gulls, trawlers|Town and trade|45|8", "MS|Eye level|Track|40mm|Fishermen stop talking as Nora passes|She's an outsider here now|40|12", "CU|Low|Static|85mm|Frayed rope on the rusted cleat at Slip 14|Twenty summers|20|6"],
  6: ["WS|Eye level|Static|24mm|Night dock in rain, Marguerite's running lights|1999|60|10", "MS|Eye level|Handheld|40mm|Tommy unties the bow line, laughing|Who he was|30|10", "CU|Eye level|Static|85mm|Young Nora with the thermos|Last look|20|6", "MS|Low|Static|50mm|Shape ducks out of sight in the wheelhouse|He wasn't alone|30|4", "WS|Eye level|Static|35mm|Stern light shrinks into the rain|Gone|25|8"],
  7: ["MS|Low|Static|40mm|Glenn's shadow falls over Nora|Authority arrives|25|8", "2-shot|Eye level|Static|50mm|Glenn and Nora at the slip|Old tension|25|15"],
  8: ["WS|Eye level|Static|28mm|Cluttered harbormaster office, VHF murmuring|Glenn's kingdom|40|10", "Insert|Overhead|Static|100mm|Ledger: cut page between the 9th and 10th|Evidence|20|5", "MCU|Eye level|Static|65mm|Glenn: 'Leave it, Nora'|Warning|20|15", "MCU|Eye level|Static|65mm|Nora: 'Paid to who?'|She won't|15|5"],
  9: ["WS|Eye level|Static|28mm|Diner booth by the window, harbor beyond|Neutral ground|35|10", "OTS|Eye level|Static|50mm|Over Nora on Ana reading the permit|Ana changes|20|20", "OTS|Eye level|Static|50mm|Over Ana on Nora|Determination|15|20"],
  10: ["MS|Eye level|Static|40mm|Nora and Del side by side, RECORDING LED|Ready this time|30|20", "ECU|Eye level|Static|100mm|Red LED blinking|We'll catch him|15|3", "MCU|Eye level|Slow push|65mm|Nora hears 'You found the permit'|He's watching|20|25", "CU|Eye level|Static|85mm|Del: 'Got him'|Small victory|15|4"],
  11: ["MS|Eye level|Static|35mm|Engineering closet, waveform on screen|Craft|35|15", "Insert|Eye level|Static|100mm|Waveform loop around the foghorn|The clue|20|6", "2-shot|Eye level|Static|40mm|Del confesses about the logger|Care|25|20"],
  12: ["EWS|Low|Static|18mm|Transmitter tower blinking red against cloud|Height, solitude|60|8", "2-shot|Eye level|Static|35mm|Nora and Lucy on the concrete footing|Finally talking|40|60", "CU|Eye level|Static|85mm|Nora: 'He said he wasn't alone'|The confession|20|15", "Insert|Eye level|Static|65mm|Lucy takes her hand|Forgiveness|15|4"],
  13: ["EWS|High|Drone|24mm|Headlights on the cliff road in rain|Risk|60|8", "WS|Low|Static|35mm|Wagon takes the curve too fast|Recklessness|45|5"],
  14: ["MCU|Eye level|Static|32mm|Nora driving, wipers, dashboard glow (process)|Alone with the voice|60|30", "Insert|Eye level|Static|65mm|Phone: calling ANA RUIZ|Reaching out|15|4", "CU|Eye level|Static|50mm|Nora hears the foghorn|Close now|15|6"],
  15: ["WS|Eye level|Static|24mm|Hulls on blocks, lit workshop beyond|Graveyard of boats|60|10", "MS|Eye level|Steadicam|32mm|Nora walks between the hulls with her phone light|Approach|45|15", "CU|Low|Static|85mm|MARGUERITE nameboard above the door|The boat is here|25|5"],
  16: ["WS|Eye level|Static|28mm|Workshop interior, Isaac sanding oak|His refuge|50|15", "MCU|Eye level|Static|50mm|Isaac turns: 'You look like him'|Recognition|25|10", "MCU|Eye level|Static|50mm|Nora, listening|Taking it in|20|40", "CU|Eye level|Slow push|85mm|Isaac tells the story of the storm|The truth|30|60", "Insert|Eye level|Static|100mm|Radio on the bench tuned to KSLT|He always listened|15|5"],
  17: ["WS|Eye level|Static|28mm|Sheriff's office, Glenn across from Ana|Reckoning|40|10", "Insert|Overhead|Static|100mm|Duplicate log: 'Crew: two'|Proof|15|4", "MCU|Eye level|Static|65mm|Glenn: 'Your mother asked me...'|Complicity widens|20|20", "CU|Eye level|Static|85mm|Nora: 'It changes what's true'|Thesis|15|5"],
  18: ["WS|Eye level|Static|35mm|Golden hour at Slip 14, Isaac arrives with the blanket|Gift|40|10", "2-shot|Eye level|Static|50mm|The nameboard changes hands|Grace|25|15", "MS|Eye level|Static|85mm|Old fisherman takes off his cap|The town acknowledges|20|5"],
  19: ["EWS|Low|Static|18mm|Lighthouse on black rock, sky turning pink|Dawn|45|8", "WS|Eye level|Static|32mm|Four figures at the railing|Family|35|20", "CU|High|Static|85mm|Carnations hit the surf|Letting go|20|6"],
  20: ["MS|Eye level|Static|40mm|Nora on air, nameboard behind her|Full circle|35|45", "Insert|Eye level|Static|100mm|Every line blinking on the console|Community|15|4", "MCU|Eye level|Slow push|65mm|'If you're awake, you're family'|The last line|20|10"],
  21: ["MS|Eye level|Static|40mm|Lucy pins the clipping beside the photo|Record corrected|30|12", "Insert|Eye level|Static|85mm|Headline: MARGUERITE CARRIED TWO|Truth in print|15|4"],
  22: ["WS|Eye level|Handheld|24mm|Marguerite's deck pitching in black water (tank + VFX)|The storm|120|8", "MS|Eye level|Handheld|32mm|Tommy at the wheel, singing off-key|Joy against fear|60|10", "CU|Eye level|Handheld|50mm|Young Isaac in the survival suit, laughing|The gift|45|5", "CU|Eye level|Static|85mm|Hold on Tommy's grin, cut to black|Last image|30|4"],
};
const BOARDED = new Set([1, 6, 10, 15, 16, 19, 22]);
const shotsByScene = {};
for (const [n, rows] of Object.entries(SHOTS)) {
  shotsByScene[n] = [];
  for (const row of rows) {
    const [size, angle, movement, lens, description, purpose, setup, secs] = row.split("|");
    const frames = BOARDED.has(Number(n)) ? [{ id: crypto.randomUUID(), caption: description, durationSeconds: Number(secs) }] : [];
    const shot = await post(`${P}/shots`, {
      sceneId: S[n].id, description, size, angle, movement, lens, purpose, estimatedSetupMinutes: Number(setup), estimatedDurationSeconds: Number(secs),
      status: "Approved", frames, subjects: [],
    });
    shotsByScene[n].push(shot);
  }
}
step(`${Object.values(shotsByScene).flat().length} shots, storyboards for scenes ${[...BOARDED].join(", ")}`);

// ---------- Resources ----------
const R = {};
const res = async (key, body) => (R[key] = await post(`${P}/resources`, { status: "Confirmed", currency: "USD", ...body }));
// Cast
await res("nora", { category: "Cast", name: "Renata Halloway", characterId: allChars.NORA.id, role: "Nora Vance", contact: "c/o Brightwater Talent (fictional)", rate: 450, unit: "day" });
await res("del", { category: "Cast", name: "Marcus Bell", characterId: allChars.DEL.id, role: "Del Okafor", rate: 400, unit: "day" });
await res("lucy", { category: "Cast", name: "June Okonkwo-Reyes", characterId: allChars.LUCY.id, role: "Lucy Vance (minor: studio teacher required)", rate: 400, unit: "day" });
await res("glenn", { category: "Cast", name: "Walter Brisk", characterId: allChars.GLENN.id, role: "Glenn Pike", rate: 400, unit: "day" });
await res("ana", { category: "Cast", name: "Sofia Marín", characterId: allChars.ANA.id, role: "Sheriff Ana Ruiz", rate: 400, unit: "day" });
await res("isaac", { category: "Cast", name: "Daniel Ferro", characterId: allChars.ISAAC.id, role: "Isaac Brennan", rate: 450, unit: "day" });
await res("caller", { category: "Cast", name: "Daniel Ferro (voice)", characterId: allChars.CALLER.id, role: "Caller (V.O.), pre-recorded for playback", rate: 400, unit: "day", notes: "Same performer as Isaac. Lines recorded in prep and played into the booth on set." });
await res("tommy", { category: "Cast", name: "Eli Strand", characterId: allChars.TOMMY.id, role: "Tommy Vance", rate: 400, unit: "day" });
await res("youngNora", { category: "Cast", name: "Maisie Tran", characterId: allChars["YOUNG NORA"].id, role: "Young Nora (minor)", rate: 400, unit: "day" });
await res("youngIsaac", { category: "Cast", name: "Kofi Mensah", characterId: youngIsaac.id, role: "Young Isaac", rate: 400, unit: "day" });
await res("fishermen", { category: "Extra", name: "Fishermen (background ×6)", role: "Harbor workers", rate: 200, unit: "person-day" });
await res("waitress", { category: "Extra", name: "Waitress (featured background)", rate: 200, unit: "day" });
// Crew
const CREW = [
  ["director", "Priya Raman", "Direction", "Director"], ["producer", "Tom Albrecht", "Production", "Producer"], ["lp", "Hannah Cole", "Production", "Line producer"],
  ["coord", "Jordan Ames", "Production", "Production coordinator"], ["ad1", "Victor Osei", "Production", "1st assistant director"], ["ad2", "Lena Fischer", "Production", "2nd assistant director"],
  ["scripty", "Yuki Morimoto", "Production", "Script supervisor"], ["dp", "Joaquín Ibarra", "Camera", "Director of photography"], ["ac1", "Sam Whitlock", "Camera", "1st AC"],
  ["dit", "Rafi Haddad", "Camera", "DIT"], ["gaffer", "Rosa Delgado", "Electric", "Gaffer"], ["bbe", "Marco Lenz", "Electric", "Best boy electric"],
  ["keygrip", "Ben Takahashi", "Grip", "Key grip"], ["pd", "Ines Novak", "Art", "Production designer"], ["props", "Carl Voss", "Art", "Props master"],
  ["costume", "Amara Fields", "Wardrobe", "Costume designer"], ["mua", "Nadia Petrov", "Hair & makeup", "Key hair & makeup"], ["mixer", "Owen Gallagher", "Sound", "Production sound mixer"],
  ["boom", "Tess Moran", "Sound", "Boom operator"], ["locmgr", "Grace Liu", "Locations", "Location manager"], ["marine", "Hank Sorensen", "Marine", "Marine coordinator"],
  ["stunts", "Mira Kowalski", "Stunts", "Stunt coordinator"], ["teacher", "Doris Lam", "Production", "Studio teacher"], ["editor", "Felix Andrade", "Post", "Editor"],
  ["vfx", "Dev Malhotra", "Post", "VFX supervisor"], ["composer", "Clara Wynn", "Post", "Composer"],
];
for (const [key, name, department, role] of CREW) await res(key, { category: "Crew", name, department, role, unit: "day" });
// Locations (fictional town of Port Ardell)
const LOC = [
  ["stage", "Harbor Light Studios, Stage B (KSLT set)", "410 Industrial Way, Port Ardell"], ["house", "Vance house (practical)", "22 Gull Lane, Port Ardell"],
  ["diner", "Sunrise Diner", "1180 Coast Highway, Port Ardell"], ["marina", "Port Ardell Marina", "Dock Road, Slip 14"], ["hmoffice", "Marina admin building (harbormaster's office)", "Dock Road, Port Ardell"],
  ["hill", "Kessler Hill transmitter site", "Kessler Hill Road (gate code via location manager)"], ["road", "Coast Route 1, mile 18 pull-out", "Coast Route 1, mile marker 18"],
  ["yard", "Cutter Road Boatyard", "77 Cutter Road, Port Ardell"], ["sheriff", "County sheriff substation (practical)", "5 Harbor Street, Port Ardell"],
  ["lighthouse", "Point Ardell Lighthouse", "Point Ardell State Park"], ["tank", "Bayside Marine Stage (wave tank)", "900 Bayside Ave, Larch Bay"],
];
for (const [key, name, address] of LOC) await res(key, { category: "Location", name, address, unit: "day" });
// Equipment, vehicles, props, wardrobe, VFX, stunts
const MISC = [
  ["acam", "Equipment", "A camera package (Alexa Mini LF + Signature Primes)", 1100], ["bcam", "Equipment", "B camera package", 700], ["lights", "Equipment", "Lighting package (5-ton)", 1250],
  ["grip", "Equipment", "Grip package", 600], ["rain", "Equipment", "Rain towers ×2 + water truck", 1800], ["process", "Equipment", "Process trailer + insert car", 3200],
  ["soundkit", "Equipment", "Sound package", 200], ["genny", "Equipment", "Tow plant generator", 650],
  ["boat", "Vehicle", "Marguerite (picture boat, 32' trawler, with captain)", 4500], ["volvo", "Vehicle", "Nora's 1994 Volvo 940 wagon (picture car)", 350],
  ["cruiser", "Vehicle", "Sheriff's cruiser (picture car)", 400], ["safetyboat", "Vehicle", "Marine safety boat + crew", 1200],
];
for (const [key, category, name, rate] of MISC) await res(key, { category, name, rate, unit: "day" });
step(`${Object.keys(R).length} resources`);

// Availability: one prior booking hold (warning), and holds that the schedule was built around.
await post(`${P}/availability`, { resourceId: R.ana.id, startDate: "2026-12-14", endDate: "2026-12-14", status: "Tentative", reason: "Hold for a commercial callback" });
await post(`${P}/availability`, { resourceId: R.glenn.id, startDate: "2026-12-15", endDate: "2026-12-20", status: "Unavailable", reason: "Theatre run" });
await post(`${P}/availability`, { resourceId: R.lighthouse.id, startDate: "2026-12-12", endDate: "2026-12-13", status: "Unavailable", reason: "Weekend public hours" });
await post(`${P}/availability`, { resourceId: R.boat.id, startDate: "2026-12-15", endDate: "2027-01-10", status: "Unavailable", reason: "Winter haul-out" });
await post(`${P}/availability`, { resourceId: R.tank.id, startDate: "2026-12-21", endDate: "2026-12-21", status: "Tentative", reason: "Deposit pending" });

// ---------- Breakdown: confirm system suggestions, then add department requirements ----------
const suggested = await post(`${P}/requirements/suggest`);
const castByChar = Object.fromEntries(Object.values(R).filter((r) => r.category === "Cast" && r.characterId).map((r) => [r.characterName?.toUpperCase(), r]));
const SCENE_LOC = { 1: "stage", 2: "stage", 10: "stage", 11: "stage", 20: "stage", 3: "house", 4: "house", 21: "house", 9: "diner", 5: "marina", 6: "marina", 7: "marina", 18: "marina", 8: "hmoffice", 12: "hill", 13: "road", 14: "process", 15: "yard", 16: "yard", 17: "sheriff", 19: "lighthouse", 22: "tank" };
for (const r of suggested.requirements) {
  await patch(`${P}/requirements/${r.id}`, { reviewState: "Confirmed", expectedVersion: r.version });
  const n = Number(Object.entries(S).find(([, s]) => s.id === r.sceneId)?.[0]);
  const target = r.category === "Cast" ? castByChar[r.name.toUpperCase()] : R[SCENE_LOC[n]];
  if (target && (r.category !== "Location" || target.category === "Location")) await post(`${P}/requirements/${r.id}/allocations`, { resourceId: target.id });
}
const NEEDS = {
  1: [["Prop", "Vintage mixing console + gooseneck lamp"], ["Prop", "ON AIR sign (practical, red)"], ["Prop", "1990s caller-ID box"], ["Prop", "Mug of tea"], ["Vfx", "Window rain comp"], ["Equipment", "Rain towers ×2 + water truck", "rain"]],
  2: [["Prop", "Framed DJ photos ×12"], ["Prop", "Two fresh mugs"]],
  3: [["Prop", "Corkboard with tide tables + photo of Tommy on the Marguerite"], ["Prop", "Backpack, cereal bowl"]],
  4: [["Prop", "Shoeboxes of 1990s papers, VHS, yearbook"], ["Prop", "Harbor permit, carbon copy (aged, hero + 2 spares)"], ["Prop", "Folder labelled TOMMY"]],
  5: [["Extra", "Fishermen mending nets", 6, "fishermen"], ["Prop", "Crab pots, nets"], ["Prop", "Frayed rope on rusted cleat"]],
  6: [["Vehicle", "Marguerite (picture boat)", 1, "boat"], ["Wardrobe", "Young Nora oversized raincoat"], ["Wardrobe", "Tommy foul-weather gear (×3 rain doubles)"], ["Prop", "Thermos"], ["Equipment", "Rain towers ×2 + water truck", 1, "rain"], ["Equipment", "Tow plant generator", 1, "genny"], ["Vehicle", "Marine safety boat + crew", 1, "safetyboat"]],
  7: [["Wardrobe", "Glenn wool cap + peacoat"]],
  8: [["Prop", "1999 harbor ledger with cut page"], ["Prop", "VHF radio (practical, murmuring)"], ["Prop", "Nautical charts, space heater"]],
  9: [["Extra", "Waitress", 1, "waitress"], ["Prop", "Pie case dressing"], ["Wardrobe", "Sheriff uniform jacket over hoodie"]],
  10: [["Prop", "Laptop wired to logger, RECORDING LED"]],
  11: [["Prop", "Rack gear, patch bays, DO NOT TOUCH sign"]],
  12: [["Equipment", "Tow plant generator", 1, "genny"], ["Prop", "Flashlight (Lucy)"]],
  13: [["Vehicle", "Nora's 1994 Volvo 940 wagon", 1, "volvo"], ["Equipment", "Rain towers ×2 + water truck", 1, "rain"], ["Vfx", "Rain enhancement + cliff road cleanup"]],
  14: [["Vehicle", "Nora's 1994 Volvo 940 wagon", 1, "volvo"], ["Equipment", "Process trailer + insert car", 1, "process"], ["Prop", "Phone with cassette adapter"]],
  15: [["Prop", "MARGUERITE nameboard (hero, weathered)"], ["Prop", "Boats on blocks (yard dressing)"], ["Equipment", "Tow plant generator", 1, "genny"]],
  16: [["Prop", "Outboard motor on stand, oak plank, sandpaper"], ["Prop", "Workbench radio tuned to KSLT"]],
  17: [["Prop", "Photocopy of duplicate log: 'Crew: two'"], ["Vehicle", "Sheriff's cruiser (exterior dressing)", 1, "cruiser"], ["Wardrobe", "Sheriff uniform (full)"]],
  18: [["Prop", "MARGUERITE nameboard in moving blanket"], ["Extra", "Fishermen at the next slip", 3, "fishermen"]],
  19: [["Prop", "Supermarket carnations ×4 bunches"]],
  20: [["Prop", "MARGUERITE nameboard mounted behind mic"], ["Prop", "Console with all lines blinking (practical)"]],
  21: [["Prop", "Newspaper clipping: COAST GUARD AMENDS 1999 RECORD"]],
  22: [["Stunt", "Water work: performers on a pitching deck buck in the tank"], ["Vfx", "Storm sky replacement + ocean extension"], ["Wardrobe", "Orange 1990s survival suit (×2)"], ["Wardrobe", "Tommy foul-weather gear (×3 rain doubles)"], ["Equipment", "Rain towers ×2 + water truck", 1, "rain"]],
};
for (const [n, list] of Object.entries(NEEDS)) {
  for (const [category, name, quantity = 1, resKey] of list.map((x) => (typeof x[2] === "string" ? [x[0], x[1], 1, x[2]] : x))) {
    const r = await post(`${P}/requirements`, { sceneId: S[n].id, category, name, quantity, reviewState: "Confirmed" });
    if (resKey && R[resKey]) await post(`${P}/requirements/${r.id}/allocations`, { resourceId: R[resKey].id, quantity });
  }
}
const breakdown = await get(`${P}/breakdown`);
step(`breakdown: ${breakdown.reduce((a, b) => a + b.requirements.length, 0)} requirements`);

// ---------- Schedule ----------
const DAYS = [
  { date: "2026-12-07", call: "10:00:00", wrap: "22:00:00", sunrise: "07:21", sunset: "16:51", weather: "Rain, 9°C", scenes: [1, 2, 10, 11, 20], notes: "Stage day. Caller playback through the booth monitors." },
  { date: "2026-12-08", call: "07:00:00", wrap: "19:00:00", sunrise: "07:22", sunset: "16:51", weather: "Overcast, 10°C", scenes: [3, 4, 21, 9], notes: "Company move to Sunrise Diner after lunch. Studio teacher on set (Lucy)." },
  { date: "2026-12-09", call: "07:00:00", wrap: "19:00:00", sunrise: "07:23", sunset: "16:51", weather: "Partly cloudy, 11°C, wind 15 kt", scenes: [5, 7, 8, 18], notes: "Scene 18 is magic hour: rehearse at 15:30, roll by 16:15." },
  { date: "2026-12-10", call: "15:00:00", wrap: "03:00:00", sunrise: "07:24", sunset: "16:51", weather: "Showers, 8°C", scenes: [6, 12, 13, 14], notes: "Night exteriors. Rain towers scenes 6 and 13. Marine safety boat on standby at the dock." },
  { date: "2026-12-11", call: "15:00:00", wrap: "03:00:00", sunrise: "07:25", sunset: "16:51", weather: "Clear, 6°C", scenes: [15, 16], notes: "Boatyard nights. Foghorn playback cue for scene 15." },
  { date: "2026-12-14", call: "05:00:00", wrap: "17:00:00", sunrise: "07:27", sunset: "16:52", weather: "Fog clearing, 7°C", scenes: [19, 17], notes: "Dawn at the lighthouse: crew call 05:00, shoot from 06:50. Then sheriff substation." },
  { date: "2026-12-21", call: "08:00:00", wrap: "20:00:00", sunrise: "07:31", sunset: "16:55", weather: "Indoor tank", scenes: [22, 13], notes: "Marine stage. Safety divers and stunt coordinator required. Pickup: remaining scene 13 driving shots." },
];
const board0 = await post(`${P}/schedules`, { label: "Shooting schedule (locked)", notes: "Seven days including the tank pickup.", workdayMinutes: 720 });
const sid = board0.schedule.id;
const minutesFor = (sceneId) => 30 + Math.round((EIGHTHS[sceneId] / 8) * 70);
const work = {}; // `${day}-${scene}` -> workId
let board;
for (const [i, d] of DAYS.entries()) {
  board = await post(`${P}/schedules/${sid}/days`, { date: d.date, callTime: d.call, wrapTime: d.wrap, sunrise: d.sunrise, sunset: d.sunset, weatherForecast: d.weather, notes: d.notes });
  const day = board.days.find((x) => x.date === d.date);
  let after = null;
  for (const n of d.scenes) {
    board = await post(`${P}/schedules/${sid}/works`, { sceneId: S[n].id, shootingDayId: day.id, afterWorkId: after, estimatedMinutes: n === 13 && i === 6 ? 90 : minutesFor(S[n].id), locationResourceId: R[SCENE_LOC[n]]?.category === "Location" ? R[SCENE_LOC[n]].id : R.road.id, note: n === 13 && i === 6 ? "Pickup: drone + wide driving shots lost on day 4" : undefined });
    const w = board.days.find((x) => x.id === day.id).strips.find((s) => s.sceneId === S[n].id);
    work[`${i}-${n}`] = w.workId;
    after = w.workId;
  }
  DAYS[i].id = day.id;
}
await patch(`${P}/schedules/${sid}`, { state: "Locked" });
// An alternative for discussion: what if the tank falls through and scene 22 moves to open water?
const alt = await post(`${P}/schedules/${sid}/branch`, { label: "Alt: open-water day instead of tank" });
const altDay7 = alt.days.at(-1);
await patch(`${P}/schedules/${alt.schedule.id}/days/${altDay7.id}`, { date: "2027-01-12", callTime: "06:00:00", wrapTime: "18:00:00", notes: "Open water off Point Ardell, weather permitting. Needs the Marguerite back from haul-out." });
step(`schedule: ${DAYS.length} days, locked; alternative branched`);

// Call sheets: every day issued; day 3 reissued after the call moved.
for (const [i, d] of DAYS.entries()) {
  await post(`${P}/shooting-days/${d.id}/call-sheets`, { notes: "Issued by 2nd AD" }, users.secondAd);
  if (i === 2) await post(`${P}/shooting-days/${d.id}/call-sheets`, { notes: "Rev 2: scene 18 moved to end of day for magic hour" }, users.secondAd);
}

// ---------- Set operations: takes, strip status, continuity, daily reports (days 1–6) ----------
const NG = ["Boom in shot", "Focus buzz on the push", "Line flub", "Plane overhead", "Camera bump on the dolly", "Rain timing off", "Actor looked into lens", "Background crossed too early", "Lost the light", "Hair in frame", "Foghorn cue late"];
const GOOD = ["Nice", "Good for performance", "Safety", "Good, slight focus soft at end", "Alt line reading", "Good, a bit fast"];
const takeIds = []; // { take, day, shot }
const pad = (n, w = 2) => String(n).padStart(w, "0");
for (const [i, d] of DAYS.slice(0, 6).entries()) {
  const dayNo = i + 1;
  const [ch, cm] = d.call.split(":").map(Number);
  let minute = ch * 60 + cm + 75; // first shot ~75 min after call
  for (const n of d.scenes) {
    const partial = n === 13; // rain tower pump failed: only one of two shots made it
    const shots = shotsByScene[n].slice(0, partial ? 1 : undefined);
    for (const shot of shots) {
      const takes = between(2, 6);
      const twoCam = shot.size === "OTS" || shot.size === "2-shot" || (shot.size === "MCU" && rnd() < 0.4);
      for (let t = 1; t <= takes; t++) {
        const last = t === takes;
        const status = last ? "Circled" : t === takes - 1 && rnd() < 0.5 ? "Good" : rnd() < 0.7 ? "NoGood" : "Incomplete";
        const notes = status === "Circled" ? pick(["Print", "Director's pick", "Best performance", "Print, use the end"]) : status === "Good" ? pick(GOOD) : pick(NG);
        const recordedAt = `${pad(Math.floor((minute / 60) % 24))}:${pad(minute % 60)}:00`;
        const duration = Math.max(8, Math.round(shot.estimatedDurationSeconds * (1.2 + rnd())) + between(5, 25));
        for (const camera of twoCam ? ["A", "B"] : ["A"]) {
          const take = await post(`${P}/takes`, {
            shotId: shot.id, shootingDayId: d.id, camera, takeNumber: t, status: camera === "B" && status === "Circled" ? "Good" : status, notes,
            durationSeconds: duration, recordedAt, cameraRoll: `${camera}${pad(dayNo, 3)}`, soundRoll: `S${pad(dayNo, 3)}`,
          }, users.scriptSup);
          takeIds.push({ take, dayNo, shot, scene: n });
        }
        minute += between(3, 7);
      }
      minute += Math.round(shot.estimatedSetupMinutes * 0.6);
    }
    await patch(`${P}/schedules/${sid}/works/${work[`${i}-${n}`]}`, { status: partial ? "Partial" : "Completed", note: partial ? "Rain tower pump failed at 23:40; wide and drone shots moved to the tank pickup day" : undefined }, users.secondAd);
  }
}
step(`${takeIds.length} takes logged across days 1–6`);

const CONTINUITY = [
  [1, "Props", "Tea mug: half full at the top of the call; Nora never drinks from it."],
  [1, "Wardrobe", "Nora: grey cardigan, sleeves pushed up; headphones around her neck, not on."],
  [2, "Props", "Del carries two mugs: blue for Nora, white for himself."],
  [3, "Set", "Photo of Tommy pinned top-left on the corkboard, slightly crooked."],
  [3, "HairMakeup", "Nora: no makeup, hair down, tired. Same look continues into scene 4."],
  [4, "Props", "Permit slides out of the TOMMY folder face-up, carbon side visible."],
  [6, "Wardrobe", "Young Nora's raincoat sleeves rolled twice; thermos in her left hand."],
  [6, "Lighting", "Lightning flashes every 40–60s; match in reverse coverage."],
  [8, "Props", "Ledger open to September 1999, ribbon on the left page."],
  [9, "Wardrobe", "Ana: uniform jacket unzipped over a grey hoodie, hood down."],
  [12, "Blocking", "Lucy sits to Nora's right; flashlight left on, pointed at the ground."],
  [13, "Set", "Wipers on high for every rain take; headlights on low beam."],
  [15, "Props", "Nameboard hangs slightly tilted, left side lower."],
  [16, "HairMakeup", "Isaac: sawdust in beard on the right side; eyes red-rimmed from the first shot."],
  [16, "Dialogue", "Isaac says 'fourteen hours', not 'fifteen': script supervisor flagged take 3."],
  [17, "Props", "Photocopy goes face-down after Ana slides it across."],
  [19, "Props", "Lucy hands out carnations left to right: Del, Isaac, Nora, then keeps one."],
];
for (const [n, category, text] of CONTINUITY) await post(`${P}/continuity`, { sceneId: S[n].id, category, text }, users.scriptSup);

const REPORTS = [
  { call: "10:05", first: "11:32", lunch: "16:00", wrap: "22:20", notes: "Strong first day. Caller playback worked well for Renata's eyelines.", incidents: "Wrap 20 min over: ON AIR sign practical failed, replaced from props stock." },
  { call: "07:00", first: "08:10", lunch: "12:30", wrap: "19:05", notes: "Company move to the diner completed in 55 min.", incidents: "Studio teacher logged 4h school time for June O-R." },
  { call: "07:00", first: "08:25", lunch: "12:45", wrap: "18:40", notes: "Magic hour for scene 18 landed at 16:22. Two takes only, both usable.", incidents: "Wind gusts to 25 kt delayed the drone shot 30 min." },
  { call: "15:10", first: "17:05", lunch: "21:00", wrap: "03:25", notes: "Scenes 6, 12, 14 complete. Scene 13 partial.", incidents: "Rain tower pump failure at 23:40. Wide and drone shots for scene 13 moved to the day 7 pickup. 25 min overtime." },
  { call: "15:00", first: "16:45", lunch: "21:15", wrap: "02:40", notes: "Daniel Ferro's scene 16 monologue in 4 takes. Crew applauded.", incidents: "None." },
  { call: "05:00", first: "06:52", lunch: "12:00", wrap: "16:30", notes: "Sunrise at the lighthouse on schedule. Sheriff substation finished early.", incidents: "Sofia Marín's commercial hold released the night before; no impact." },
];
for (const [i, r] of REPORTS.entries()) {
  const t = (s) => `${s}:00`;
  await put(`${P}/shooting-days/${DAYS[i].id}/daily-report`, { actualCall: t(r.call), firstShot: t(r.first), lunchStart: t(r.lunch), wrap: t(r.wrap), weather: DAYS[i].weather, notes: r.notes, incidents: r.incidents, submit: i < 5 }, users.secondAd);
}
step(`continuity notes and daily reports (days 1–5 submitted, day 6 in draft)`);

// ---------- Budget ----------
const budget0 = await post(`${P}/budgets`, {
  name: "Production budget", currency: "USD", contingencyPercent: 10, scheduleVersionId: sid,
  assumptions: ["SAG-AFTRA short-project style day rates, 21% fringe on cast", "Crew on a flat day rate, 22% payroll fringe", "Six shooting days plus a tank pickup day", "Radio station built on stage; all other locations practical", "Festival delivery only (no theatrical)"],
  notes: "Fictional numbers for demonstration.",
}, users.lineProducer);
const bid = budget0.budget.id;
// [acct, dept, description, qty, unit, rate, fringe, resourceKey, aboveTheLine, source]
const castDays = (key) => DAYS.slice(0, 6).filter((d) => d.scenes.some((n) => (n === 22 ? [] : breakdown.find((b) => b.sceneId === S[n].id).characters).some((c) => c.toUpperCase() === R[key].characterName?.toUpperCase()))).length || 1;
const LINES = [
  ["1100", "Story & rights", "Screenplay purchase (original, short-form agreement)", 1, "flat", 7500, 0, null, true, "Writer agreement"],
  ["1200", "Producers", "Producer fee", 1, "flat", 6000, 0, "producer", true],
  ["1200", "Producers", "Line producer", 5, "week", 1800, 22, "lp", true],
  ["1300", "Director", "Director fee", 1, "flat", 8000, 0, "director", true],
  ["1400", "Cast", "Nora: Renata Halloway", castDays("nora"), "day", 450, 21, "nora", true, "Deal memo"],
  ["1400", "Cast", "Del: Marcus Bell", castDays("del"), "day", 400, 21, "del", true],
  ["1400", "Cast", "Lucy: June Okonkwo-Reyes", castDays("lucy"), "day", 400, 21, "lucy", true],
  ["1400", "Cast", "Glenn: Walter Brisk", castDays("glenn"), "day", 400, 21, "glenn", true],
  ["1400", "Cast", "Ana: Sofia Marín", castDays("ana"), "day", 400, 21, "ana", true],
  ["1400", "Cast", "Isaac: Daniel Ferro", castDays("isaac"), "day", 450, 21, "isaac", true],
  ["1400", "Cast", "Caller V.O. record session: Daniel Ferro", 1, "session", 400, 21, null, true],
  ["1400", "Cast", "Tommy: Eli Strand", 1, "day", 400, 21, "tommy", true],
  ["1400", "Cast", "Young Nora: Maisie Tran", 1, "day", 400, 21, "youngNora", true],
  ["1400", "Cast", "Young Isaac: Kofi Mensah", 1, "day", 400, 21, "youngIsaac", true],
  ["1500", "Cast", "Casting director", 1, "flat", 2500, 0, null, true],
  ["2000", "Production staff", "1st assistant director", 7, "day", 650, 22, "ad1", false],
  ["2000", "Production staff", "2nd assistant director", 7, "day", 450, 22, "ad2", false],
  ["2000", "Production staff", "Production coordinator", 4, "week", 1200, 22, "coord", false],
  ["2000", "Production staff", "Script supervisor", 7, "day", 500, 22, "scripty", false],
  ["2000", "Production staff", "Production assistants (×3)", 21, "person-day", 200, 22, null, false],
  ["2000", "Production staff", "Studio teacher (minors)", 3, "day", 350, 22, "teacher", false],
  ["2100", "Extras", "Background: fishermen", 9, "person-day", 200, 0, null, false],
  ["2100", "Extras", "Featured background: waitress", 1, "day", 200, 0, null, false],
  ["2200", "Art", "Production designer", 3, "week", 2200, 22, "pd", false],
  ["2300", "Art", "KSLT set build: booth, hallway, engineering (Stage B)", 1, "flat", 14500, 0, null, false, "Construction bid"],
  ["2300", "Art", "Stage B rental (prep, shoot, strike)", 3, "day", 1800, 0, null, false],
  ["2500", "Art", "Set dressing purchases and rentals", 1, "allow", 4200, 0, null, false],
  ["2600", "Props", "Props master", 3, "week", 1600, 22, "props", false],
  ["2600", "Props", "Hero props: nameboard, ledger, permit, console", 1, "allow", 3200, 0, null, false],
  ["2700", "Wardrobe", "Costume designer", 3, "week", 1500, 22, "costume", false],
  ["2700", "Wardrobe", "Wardrobe purchases and rentals", 1, "allow", 2800, 0, null, false],
  ["2700", "Wardrobe", "Survival suits (×2) and rain doubles", 1, "allow", 1600, 0, null, false],
  ["2800", "Hair & makeup", "Key hair & makeup", 7, "day", 450, 22, "mua", false],
  ["2800", "Hair & makeup", "Kit and supplies", 1, "allow", 600, 0, null, false],
  ["2900", "Electric", "Gaffer", 7, "day", 600, 22, "gaffer", false],
  ["2900", "Electric", "Best boy electric", 7, "day", 500, 22, "bbe", false],
  ["2900", "Electric", "Lighting package (5-ton)", 7, "day", 1250, 0, null, false, "Rental quote"],
  ["2900", "Electric", "Tow plant generator", 3, "day", 650, 0, null, false],
  ["2900", "Electric", "Rain towers ×2 + water truck", 3, "day", 1800, 0, null, false],
  ["3000", "Camera", "Director of photography", 7, "day", 950, 22, "dp", false],
  ["3000", "Camera", "1st AC", 7, "day", 550, 22, "ac1", false],
  ["3000", "Camera", "DIT", 7, "day", 500, 22, "dit", false],
  ["3000", "Camera", "A camera package (Alexa Mini LF + Signature Primes)", 7, "day", 1100, 0, null, false, "Rental quote"],
  ["3000", "Camera", "B camera package", 4, "day", 700, 0, null, false],
  ["3100", "Grip", "Key grip", 7, "day", 550, 22, "keygrip", false],
  ["3100", "Grip", "Grip package", 7, "day", 600, 0, null, false],
  ["3100", "Grip", "Process trailer + insert car", 1, "day", 3200, 0, null, false],
  ["3300", "Sound", "Production sound mixer (incl. kit)", 7, "day", 850, 22, "mixer", false],
  ["3300", "Sound", "Boom operator", 7, "day", 450, 22, "boom", false],
  ["3400", "Transportation", "Cube truck and cargo vans", 7, "day", 420, 0, null, false],
  ["3400", "Transportation", "Fuel and parking", 1, "allow", 1500, 0, null, false],
  ["3500", "Locations", "Location manager", 3, "week", 1400, 22, "locmgr", false],
  ["3500", "Locations", "Vance house (practical) fee", 1, "day", 1500, 0, "house", false],
  ["3500", "Locations", "Sunrise Diner fee", 1, "day", 1200, 0, "diner", false],
  ["3500", "Locations", "Port Ardell Marina fee", 2, "day", 1800, 0, "marina", false],
  ["3500", "Locations", "Marina admin building fee", 1, "day", 500, 0, "hmoffice", false],
  ["3500", "Locations", "Kessler Hill transmitter site", 1, "day", 600, 0, "hill", false],
  ["3500", "Locations", "Cutter Road Boatyard fee", 1, "day", 2000, 0, "yard", false],
  ["3500", "Locations", "Sheriff substation fee", 1, "day", 800, 0, "sheriff", false],
  ["3500", "Locations", "Point Ardell Lighthouse (state park permit)", 1, "day", 2500, 0, "lighthouse", false],
  ["3500", "Locations", "Bayside Marine Stage (wave tank)", 1, "day", 9500, 0, "tank", false, "Stage quote"],
  ["3500", "Locations", "Permits, police and fire safety", 1, "allow", 2400, 0, null, false],
  ["3600", "Marine & vehicles", "Marguerite picture boat with captain", 1, "day", 4500, 0, null, false],
  ["3600", "Marine & vehicles", "Marine coordinator", 2, "day", 900, 22, "marine", false],
  ["3600", "Marine & vehicles", "Marine safety boat + crew", 2, "day", 1200, 0, null, false],
  ["3600", "Marine & vehicles", "Picture cars (Volvo wagon, sheriff's cruiser)", 3, "day", 375, 0, null, false],
  ["3700", "Stunts", "Stunt coordinator", 1, "day", 1200, 22, "stunts", false],
  ["3700", "Stunts", "Safety divers (×2)", 2, "person-day", 650, 0, null, false],
  ["3800", "Media", "Camera media, shuttle drives and LTO backup", 1, "allow", 3800, 0, null, false],
  ["3900", "Catering", "Catering (~45 people)", 7, "day", 1100, 0, null, false],
  ["3900", "Catering", "Craft service", 7, "day", 250, 0, null, false],
  ["4000", "Editing", "Editor", 8, "week", 2000, 22, "editor", false],
  ["4000", "Editing", "Edit suite and storage", 8, "week", 400, 0, null, false],
  ["4100", "Music", "Composer package (score)", 1, "flat", 6000, 0, "composer", false],
  ["4100", "Music", "Song licence: radio playout track", 1, "flat", 1500, 0, null, false],
  ["4200", "Post sound", "Sound design and dialogue edit", 1, "flat", 7500, 0, null, false],
  ["4200", "Post sound", "ADR and Foley", 2, "day", 1200, 0, null, false],
  ["4200", "Post sound", "Final mix (5.1 and stereo)", 3, "day", 1500, 0, null, false],
  ["4300", "VFX", "VFX package: storm comp (sc 22), rain (sc 13), window comps", 1, "flat", 12000, 0, "vfx", false, "Vendor bid"],
  ["4400", "Titles", "Main and end titles", 1, "flat", 1500, 0, null, false],
  ["4500", "Color & finishing", "Colorist", 3, "day", 1400, 0, null, false],
  ["4500", "Color & finishing", "Online and conform", 2, "day", 900, 0, null, false],
  ["4500", "Color & finishing", "DCP creation and QC", 1, "flat", 1200, 0, null, false],
  ["6500", "Festivals & marketing", "Festival submission fees", 1, "allow", 1800, 0, null, false],
  ["6500", "Festivals & marketing", "Key art and stills", 1, "flat", 1200, 0, null, false],
  ["6800", "Insurance", "Production package", 1, "flat", 4200, 0, null, false],
  ["6800", "Insurance", "Errors and omissions", 1, "flat", 3500, 0, null, false],
  ["7000", "General & admin", "Legal", 1, "allow", 3500, 0, null, false],
  ["7000", "General & admin", "Payroll service and accounting", 1, "allow", 2400, 0, null, false],
  ["7000", "General & admin", "Office, phones, insurance certificates", 1, "allow", 900, 0, null, false],
];
let report;
for (const [accountCode, department, description, quantity, unit, unitRate, fringePercent, resKey, aboveTheLine, source] of LINES)
  report = await post(`${P}/budgets/${bid}/lines`, { accountCode, department, description, quantity, unit, unitRate, fringePercent, resourceId: resKey ? R[resKey].id : undefined, aboveTheLine, source }, users.lineProducer);
report = await patch(`${P}/budgets/${bid}`, { status: "Approved", expectedVersion: report.budget.version }, users.producer);
step(`budget: ${report.lines.length} lines, approved at ${report.budget.totals.total.toFixed(2)} ${report.budget.currency}`);

// Commitments for everything contracted; actuals for prep and the six shooting days; post mostly committed.
const VENDOR = { Camera: "Lightbox Camera Rentals", Electric: "Coastline Grip & Electric", Grip: "Coastline Grip & Electric", Art: "Northlight Scenic", Props: "Prop House West", Wardrobe: "Seam & Thread Costumes", Locations: "Location owner", Catering: "Galley Kitchen Catering", Transportation: "Harbor Truck Rental", "Marine & vehicles": "Ardell Marine Services", Media: "Datavault Supply", Insurance: "Meridian Production Insurance", "Post sound": "Low Tide Audio", VFX: "Saltwater VFX", "Color & finishing": "Grain & Light Finishing", Music: "Clara Wynn Music", Editing: "Cutroom Rentals", Titles: "Fontworks Studio", "General & admin": "Wells & Ortega LLP", Stunts: "Deep End Stunts", "Festivals & marketing": "Various" };
let po = 1001;
for (const l of report.lines) {
  const est = l.estimate ?? 0;
  if (est <= 0) continue;
  const isPost = Number(l.accountCode) >= 4000 && Number(l.accountCode) < 6500;
  const payroll = l.fringePercent > 0 || ["1100", "1200", "1300", "1400", "1500"].includes(l.accountCode);
  const vendor = payroll ? (l.resourceName ?? "Payroll") : VENDOR[l.department] ?? "Various";
  const kindOfDoc = payroll ? "Deal memo" : "Purchase order";
  // Deals close at the budgeted figure, except a few known overruns and savings.
  const OVER = { "Rain towers": 1800, "KSLT set build": 1350, "VFX package": 1500, "Catering": 420, "Lighting package": -600, "Casting director": -500 };
  const delta = Object.entries(OVER).find(([k]) => l.description.includes(k))?.[1] ?? 0;
  const commit = est + delta;
  await post(`${P}/budgets/${bid}/costs`, { budgetLineId: l.id, kind: "Commitment", vendor, description: kindOfDoc, amount: commit, date: "2026-11-24", status: "Approved", reference: `${payroll ? "DM" : "PO"}-${po++}` }, users.lineProducer);
  if (l.description.includes("wave tank") || l.description.includes("Marine safety") || l.accountCode === "6500") continue;
  let share = isPost ? (l.accountCode === "4000" ? 0.25 : l.accountCode === "4300" ? 0.33 : 0) : 6 / 7;
  if (["1100", "1300", "2300", "6800", "1500", "2500"].includes(l.accountCode)) share = 1;
  if (l.description.includes("Rain towers")) share = 1.33; // pump failure: re-rental and an extra night
  if (share === 0) continue;
  const actual = Math.min(Math.round(commit * share * (0.97 + rnd() * 0.03)), Math.round(commit * Math.max(share, 1)));
  await post(`${P}/budgets/${bid}/costs`, { budgetLineId: l.id, kind: "Actual", vendor, description: payroll ? "Payroll weeks 1–2" : "Invoice", amount: actual, date: isPost ? "2026-12-17" : "2026-12-15", status: rnd() < 0.8 ? "Paid" : "Pending", reference: `INV-${between(20000, 29999)}` }, users.lineProducer);
}
const latest = await get(`${P}/budgets/${bid}`);
const line = (frag) => latest.lines.find((l) => l.description.includes(frag));
const scenarioA = await post(`${P}/budgets/${bid}/scenarios`, {
  name: "Open water instead of tank", notes: "If the tank deposit falls through: shoot scene 22 off Point Ardell in January.",
  scheduleVersionId: alt.schedule.id,
  overrides: [{ lineId: line("wave tank").id, remove: true }, { lineId: line("Marguerite picture boat").id, quantity: 2 }, { lineId: line("Marine safety boat").id, quantity: 3 }, { lineId: line("Marine coordinator").id, quantity: 3 }, { lineId: line("VFX package").id, unitRate: 8500 }],
  assumptions: ["Weather window in mid-January", "Less ocean extension needed; sky replacement still required"],
}, users.lineProducer);
await post(`${P}/budgets/${bid}/scenarios`, { name: "Contingency at 7%", contingencyPercent: 7, notes: "Producer's ask: what if we release 3% of contingency into post?" }, users.producer);
step(`costs recorded; scenarios: "${scenarioA.budget.name}", "Contingency at 7%"`);

// ---------- PreCut ----------
const assembly = await post(`${P}/editorial-sequences`, { name: "Assembly v1", description: "Scene-by-scene assembly from the shooting script order, storyboard frames as placeholders.", narrativeVersionId: mainVersion, defaultSceneSeconds: 60 }, users.editor);
const aid = assembly.sequence.id;
const clipFor = (seq, n) => seq.clips.find((c) => c.trackId === "V1" && c.sourceObjectId === S[n].id);
let seqDetail = assembly;
const startOf = (n) => clipFor(seqDetail, n).startFrame;
const endOf = (n) => { const c = clipFor(seqDetail, n); return c.startFrame + c.durationFrames; };
const fps = 24;
for (const [n, label] of [[9, "ACT TWO"], [17, "ACT THREE"]]) seqDetail = await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "M1", startFrame: startOf(n), durationFrames: fps * 2, label, text: label }, users.editor);
seqDetail = await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "A1", startFrame: startOf(1) + fps * 20, durationFrames: fps * 24, label: "Caller V.O. (playback recording)", text: "Play something for the Marguerite.", placeholder: true }, users.editor);
seqDetail = await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "A1", startFrame: startOf(10) + fps * 15, durationFrames: fps * 30, label: "Caller V.O. second call", text: "You found the permit.", placeholder: true }, users.editor);
for (const [from, to, label] of [[1, 2, "Temp: solo piano + tape hiss"], [12, 12, "Temp: 'Transmitter' cue (strings)"], [16, 16, "Temp: low drone under Isaac's story"], [19, 20, "Temp: theme, full"], [22, 22, "Temp: storm swell"]])
  seqDetail = await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "A2", startFrame: startOf(from), durationFrames: endOf(to) - startOf(from), label, placeholder: true }, users.editor);
const INTENSITY = { 1: 4, 2: 3, 3: 2, 4: 4, 5: 3, 6: 6, 7: 4, 8: 5, 9: 3, 10: 6, 11: 5, 12: 5, 13: 6, 14: 7, 15: 8, 16: 9, 17: 7, 18: 4, 19: 5, 20: 6, 21: 2, 22: 8 };
for (const [n, intensity] of Object.entries(INTENSITY)) seqDetail = await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "E1", startFrame: startOf(n), durationFrames: endOf(n) - startOf(n), label: `Sc ${n}`, intensity }, users.editor);
await post(`${P}/editorial-sequences/${aid}/clips`, { trackId: "A4", startFrame: 0, durationFrames: endOf(2), label: "Rain on glass, room tone", placeholder: true }, users.editor);
await patch(`${P}/editorial-sequences/${aid}`, { state: "Locked" }, users.editor);
const dc = await post(`${P}/editorial-sequences/${aid}/duplicate`, { name: "Director's cut v2", description: "Notes from the assembly screening: diner trimmed, act two tightened." }, users.editor);
const dcid = dc.sequence.id;
for (const [n, secs] of [[9, 35], [2, 30], [11, 25]]) {
  const cur = await get(`${P}/editorial-sequences/${dcid}`, users.editor);
  const c = cur.clips.find((x) => x.trackId === "V1" && x.sourceObjectId === S[n].id);
  await patch(`${P}/editorial-sequences/${dcid}/clips/${c.id}`, { durationFrames: secs * fps, ripple: true, expectedVersion: c.version }, users.editor);
}
await post(`${P}/editorial-sequences`, { name: "Festival cut (cold open)", description: "Built from the festival narrative version.", narrativeVersionId: festival.id, defaultSceneSeconds: 60 }, users.editor);
step("PreCut: Assembly v1 (locked), Director's cut v2, Festival cut");

// ---------- Post Studio ----------
const manifest = [];
let clipNo = {};
for (const { take, dayNo, shot } of takeIds) {
  if (take.status !== "Circled" && take.status !== "Good") continue;
  const roll = take.cameraRoll;
  clipNo[roll] = (clipNo[roll] ?? 0) + 1;
  const date = DAYS[dayNo - 1].date.replaceAll("-", "").slice(2);
  const name = `${roll}C${pad(clipNo[roll], 3)}_${date}_R${pad(dayNo, 2)}.mxf`;
  manifest.push({
    name, uri: `s3://salt-and-static-originals/day${pad(dayNo)}/${roll}/${name}`, kind: "CameraOriginal", codec: take.camera === "A" ? "ARRIRAW" : "ProRes 4444 XQ",
    resolution: take.camera === "A" ? "4448x3096" : "3840x2160", frameRate: "24", durationFrames: (take.durationSeconds ?? 30) * 24,
    sizeBytes: (take.durationSeconds ?? 30) * (take.camera === "A" ? 290e6 : 160e6), checksum: `xxh64:${Math.floor(rnd() * 2 ** 52).toString(16).padStart(13, "0")}`,
    slate: take.slate, take: take.takeNumber, camera: take.camera,
  });
}
// Two clips the DIT offloaded that no take matches yet (a wild sound-only roll and a mislabelled slate).
manifest.push({ name: "A004C099_261210_R04.mxf", uri: "s3://salt-and-static-originals/day04/A004/A004C099_261210_R04.mxf", kind: "CameraOriginal", codec: "ARRIRAW", slate: "13X", take: 1, camera: "A", sizeBytes: 4.1e9 });
const ingest = await post(`${P}/media-assets/manifest`, { entries: manifest }, users.postSup);
const media = await get(`${P}/media-assets?kind=CameraOriginal`);
let proxies = 0;
for (const m of media.filter((x) => x.takeId)) {
  const t = takeIds.find((x) => x.take.id === m.takeId);
  if (t?.take.status !== "Circled") continue;
  await post(`${P}/media-assets`, { kind: "Proxy", name: m.name.replace(".mxf", "_proxy.mov"), uri: m.uri.replace("originals", "proxies").replace(".mxf", "_proxy.mov"), codec: "DNxHD 115", resolution: "1920x1080", frameRate: "24", durationFrames: m.durationFrames, sizeBytes: Math.round((m.durationFrames / 24) * 15e6), proxyOfId: m.id, takeId: m.takeId, status: "Verified" }, users.postSup);
  proxies++;
}
for (let d = 1; d <= 6; d++) await post(`${P}/media-assets`, { kind: "Audio", name: `S${pad(d, 3)}_poly.wav`, uri: `s3://salt-and-static-originals/day${pad(d)}/sound/S${pad(d, 3)}.zip`, codec: "BWF 24-bit 48 kHz poly", sizeBytes: between(6, 14) * 1e9, status: "Verified" }, users.postSup);
await post(`${P}/media-assets`, { kind: "Music", name: "TEMP_piano_tapehiss_v2.wav", uri: "s3://salt-and-static-post/music/temp/TEMP_piano_tapehiss_v2.wav", codec: "WAV 24/48" }, users.editor);
await post(`${P}/media-assets`, { kind: "Music", name: "Wynn_SaltStatic_Theme_sketch_v1.wav", uri: "s3://salt-and-static-post/music/score/Wynn_SaltStatic_Theme_sketch_v1.wav", codec: "WAV 24/48" }, users.editor);
await post(`${P}/media-assets`, { kind: "Vfx", name: "SS_022_010_plate_v001.exr", uri: "s3://salt-and-static-post/vfx/plates/SS_022_010/", codec: "OpenEXR 16-bit", resolution: "4448x3096", status: "Registered" }, users.postSup);
await post(`${P}/media-assets`, { kind: "Vfx", name: "SS_013_010_rain_v003.exr", uri: "s3://salt-and-static-post/vfx/comps/SS_013_010/v003/", codec: "OpenEXR 16-bit", resolution: "4448x3096", assetVersion: 3 }, users.postSup);
const assemblyExport = await post(`${P}/media-assets`, { kind: "EditExport", name: "SALT_ASSEMBLY_v1_2026-12-17.mov", uri: "s3://salt-and-static-post/exports/SALT_ASSEMBLY_v1_2026-12-17.mov", codec: "ProRes 422 LT", resolution: "1920x1080", frameRate: "24", status: "Verified" }, users.editor);
step(`media: ${ingest.created} camera originals (${ingest.linkedToTakes} linked, ${ingest.unmatched.length} unmatched), ${proxies} proxies, audio, music, VFX, export`);

const NOTES = [
  [1, 3, "Hold on Nora's hand a beat longer before the cut to the MCU.", "Picture", "director"],
  [1, 40, "Caller V.O. needs a narrower phone EQ. Too clean right now.", "Sound", "director"],
  [2, 10, "Walk-and-talk drags. Try dropping the second DJ photo pause.", "Picture", "producer"],
  [4, 2, "Insert of the permit is soft. Check take 3 from day 2.", "Picture", "editor"],
  [6, 5, "Lightning flash timing doesn't match between wide and close.", "VFX", "director"],
  [6, 25, "Temp music comes in too early; let the engine start carry it.", "Music", "director"],
  [9, 0, "Diner scene: consider losing the waitress beat entirely.", "Story", "producer"],
  [12, 30, "Lovely. Don't touch it.", "Picture", "director"],
  [13, 0, "Placeholder until the pickup day: drone shot missing.", "Picture", "editor"],
  [16, 50, "Room tone dips under Isaac's monologue. Fill with workshop ambience.", "Sound", "editor"],
  [16, 100, "Try the alt take for 'You look like him'. Less pause.", "Picture", "director"],
  [20, 20, "Title card font is temp. Replace with final titles package.", "Picture", "postSup"],
  [22, 0, "Storm sky: reference frames attached in VFX ticket SS_022_010.", "VFX", "postSup"],
];
const reviewIds = [];
for (const [n, sec, text, category, who] of NOTES) {
  const c = clipFor(assembly, n);
  const r = await post(`${P}/review-notes`, { sequenceId: aid, inFrame: c.startFrame + sec * fps, outFrame: c.startFrame + (sec + 4) * fps, text, category }, users[who]);
  reviewIds.push(r);
}
for (const r of reviewIds.slice(0, 4)) await patch(`${P}/review-notes/${r.id}`, { status: "Addressed", expectedVersion: r.version }, users.editor);
await post(`${P}/review-notes`, { assetId: assemblyExport.id, inFrame: 0, outFrame: 240, text: "Export has a 2-frame flash at the head. Re-export before sending to the composer.", category: "QC" }, users.postSup);

const TASKS = [
  ["Edit", "Assembly v1", "Approved", "Felix Andrade", "2026-12-17", null],
  ["Edit", "Director's cut v2", "InProgress", "Felix Andrade", "2027-01-08", null],
  ["Edit", "Picture lock", "NotStarted", "Felix Andrade", "2027-01-22", null],
  ["Vfx", "SS_022: storm sky replacement and ocean extension", "InProgress", "Saltwater VFX", "2027-01-29", 22],
  ["Vfx", "SS_013: rain enhancement and cliff road cleanup", "InReview", "Saltwater VFX", "2027-01-15", 13],
  ["Vfx", "SS_001: window rain comps (×3)", "NotStarted", "Saltwater VFX", "2027-01-20", 1],
  ["Sound", "Caller V.O.: phone-line treatment", "InProgress", "Low Tide Audio", "2027-01-12", 1],
  ["Sound", "Dialogue edit", "NotStarted", "Low Tide Audio", "2027-01-29", null],
  ["Sound", "ADR: Isaac (sc 16, two lines), Tommy (sc 22 wild lines)", "NotStarted", "Low Tide Audio", "2027-01-26", 16],
  ["Sound", "Foley: boatyard, workshop, docks", "NotStarted", "Low Tide Audio", "2027-02-02", 15],
  ["Sound", "Final mix 5.1 + stereo", "NotStarted", "Low Tide Audio", "2027-02-12", null],
  ["Music", "Theme sketch review with director", "InReview", "Clara Wynn", "2026-12-18", null],
  ["Music", "Full score", "NotStarted", "Clara Wynn", "2027-02-05", null],
  ["Music", "Licence radio playout track", "Blocked", "Tom Albrecht", "2026-12-16", 20],
  ["Color", "Look development (two hero looks: present, 1999)", "InProgress", "Grain & Light Finishing", "2027-01-15", null],
  ["Color", "Final grade", "NotStarted", "Grain & Light Finishing", "2027-02-10", null],
  ["Titles", "Main and end titles", "NotStarted", "Fontworks Studio", "2027-02-05", null],
  ["Delivery", "Online conform from EDL/OTIO", "NotStarted", "Grain & Light Finishing", "2027-02-08", null],
  ["Delivery", "DCP and QC", "NotStarted", "Grain & Light Finishing", "2027-02-18", null],
  ["Delivery", "Captions (English SDH) and Spanish subtitles", "NotStarted", "Noor Haddad", "2027-02-16", null],
  ["Other", "Pickup day: scene 13 drone and wide shots", "NotStarted", "Victor Osei", "2026-12-21", 13],
];
for (const [kind, title, status, assignee, dueDate, n] of TASKS) await post(`${P}/post-tasks`, { kind, title, status, assignee, dueDate, sceneId: n ? S[n].id : undefined }, users.postSup);

const DELIVERABLES = [
  ["DCP (festival)", "SMPTE DCP, 2K Flat", "1998x1080", "5.1", "English", "v1.0", "Festival portal", "Planned", "2027-02-20"],
  ["ProRes master", "ProRes 4444 XQ", "4096x2160", "5.1 + stereo", "English", "v1.0", "Producer archive", "Planned", "2027-02-18"],
  ["Festival screener", "H.264 MP4, watermarked", "1920x1080", "Stereo", "English", "v0.9", "Northshore Film Festival (fictional)", "InProgress", "2027-01-10"],
  ["Stereo mix", "WAV 24/48", null, "Stereo", "English", "v1.0", "Producer archive", "Planned", "2027-02-14"],
  ["M&E stems", "WAV 24/48, 5.1 stems", null, "5.1", null, "v1.0", "Producer archive", "Planned", "2027-02-14"],
  ["Captions: English SDH", "SRT + SCC", null, null, "English", "v1.0", "Festival portal", "Planned", "2027-02-16"],
  ["Subtitles: Spanish", "SRT", null, null, "Spanish", "v1.0", "Festival portal", "Planned", "2027-02-16"],
  ["Assembly screener (internal)", "H.264 MP4", "1920x1080", "Stereo", "English", "assembly", "Private review link", "Accepted", "2026-12-17"],
];
for (const [name, format, resolution, audioConfig, language, versionLabel, destination, status, dueDate] of DELIVERABLES)
  await post(`${P}/deliverables`, { name, format, resolution, audioConfig, language, versionLabel, destination, status, dueDate, approvedBy: status === "Accepted" ? "Priya Raman" : undefined }, users.postSup);

const RIGHTS = [
  ["Screenplay: Salt and Static", "Literary", "Demo Writers' Room (fictional)", "Worldwide", "All media", "2026-11-01", null, "Cleared", 7500, "Original screenplay, writer agreement on file"],
  ["Location release: Vance house", "Location", "Property owner (fictional)", "Worldwide", "All media", "2026-12-08", null, "Cleared", 1500, null],
  ["Location release: Port Ardell Marina", "Location", "Port Ardell Harbor District (fictional)", "Worldwide", "All media", "2026-12-09", "2027-02-28", "Cleared", 3600, "Release limited to festival exhibition until a broadcast deal is signed"],
  ["Location release: Point Ardell Lighthouse", "Location", "State parks (fictional)", "Worldwide", "Festival", "2026-12-14", null, "Cleared", 2500, null],
  ["Song: radio playout track (scene 20)", "Music: sync + master", "Brightline Records (fictional)", "Worldwide", "Festival", null, null, "Negotiating", 1500, "Quote received; awaiting master-side approval"],
  ["Score: Clara Wynn", "Music: commissioned", "Clara Wynn Music (fictional)", "Worldwide", "All media", "2026-12-01", null, "Cleared", 6000, "Composer agreement, work for hire"],
  ["Archival storm footage (backup for sc 22)", "Footage", "Stock library (fictional)", "Worldwide", "All media", null, null, "Requested", null, "Only needed if the VFX storm comp is cut"],
  ["Newspaper clipping prop (sc 21)", "Artwork", "Production art department", "Worldwide", "All media", "2026-12-01", null, "Cleared", 0, "Original design, fictional newspaper masthead"],
  ["KSLT call letters", "Trademark check", "Production legal", "United States", "All media", "2026-11-20", null, "Cleared", null, "Fictional station; search found no conflicting active registration"],
  ["Framed DJ photos (set dressing)", "Artwork", "Stock photo library (fictional)", "Worldwide", "All media", null, null, "Denied", null, "Two photos refused: replace with crew portraits"],
];
for (const [item, kind, licensor, territory, mediaRights, termStart, termEnd, status, fee, notes] of RIGHTS)
  await post(`${P}/rights`, { item, kind, licensor, territory, media: mediaRights, termStart, termEnd, status, fee, notes }, users.producer);
step("post: review notes, 21 tasks, 8 deliverables, 10 rights records");

console.log(`\nDone in ${calls} API calls.`);
console.log(`Project: ${TITLE} (${pid})`);
console.log(`Open any app, sign in as "Priya Raman" (owner) or "Demo Director" (editor), and choose "${TITLE}".`);
