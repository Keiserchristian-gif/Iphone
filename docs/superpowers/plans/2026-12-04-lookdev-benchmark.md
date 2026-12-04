# Look-Dev- und Benchmark-Szene – Implementierungsplan (Phase 1, Plan 1)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eine im Browser laufende 3D-Szene aus der Versunkenen Grotte mit dem Wächter und Gegnern, die den finalen Look zeigt, Screenshots zum Absegnen liefert und auf dem iPhone 17 Pro Max die 60 fps misst.

**Architecture:** Vite + TypeScript + Three.js (`WebGPURenderer`, WebGL2-Rückfall). Alle 3D-Assets entstehen headless per Blender-Python-Skript (bpy) aus CC0-Bausteinen (Poly Haven, ambientCG) und werden mit gltf-transform komprimiert. Reine Logik (Backend-Wahl, Auflösungsregler, Kamera-Mathe, Statistik) liegt in Three-freien Modulen mit Vitest-Tests; die Szene selbst wird per Playwright-Screenshot und Budget-Assertions geprüft.

**Tech Stack:** three 0.187.0, vite 8.4.1, typescript 7.0.2, vitest 5.1.2, @gltf-transform/cli 4.5.1, Python 3.13 + bpy 5.3 (venv), Playwright (vorinstalliert, Chromium unter `/opt/pw-browsers`).

**Spec:** `docs/superpowers/specs/2026-12-04-echo-der-tiefe-design.md`

**Folgepläne (nach Freigabe des Looks):** 2 Kampf-Simulation & Steuerung · 3 Klassen & Talente · 4 Grotte komplett (Gegner, Bosse, Ereignis) · 5 Beute & Fortschritt · 6 Lager & Figuren · 7 Audio · 8 Speichern, PWA, Abnahme.

## Global Constraints

- Ziel 60 fps fest auf iPhone 17 Pro Max, iOS 27.2, Safari; optionaler Akku-Modus 30 fps.
- ≤ 150 Zeichenaufrufe, ≤ 300 k sichtbare Dreiecke, Geometrie mit Meshopt; Texturspeicher gesamt deutlich unter 300 MB.
- Pixelverhältnis höchstens 2, dynamische Auflösung, wenn ein Bild länger als 16 ms braucht.
- `WebGPURenderer` auf iOS 27.2, automatischer Rückfall auf WebGL2; Three.js-Version exakt gepinnt (`"three": "0.187.0"`, kein `^`).
- Palette: Nachtblau `#0A0F1C`; Grottentürkis `#3FD6C1`, Kristallviolett `#7A4DFF`, Eisblau `#9FD3FF`, Fackelglut `#F0A24A`, Moosgrün `#5E8C3A`.
- Stimmungsvoller, leicht stilisierter Realismus; keine grelle Comic-Optik.
- Licht: in Blender gebackene Lichtkarten + AO; 2–4 Echtzeit-Lichter nahe dem Helden; Nebel; Bloom in halber Auflösung, Vignette, Tonemapping in einem Durchgang; Kontaktschatten unter Figuren, höchstens eine Schattenkarte.
- Figuren komplett selbst in Blender per Skript (kein Mixamo, keine bezahlten KI-Generatoren); Bausteine nur CC0 (Poly Haven, ambientCG, MakeHuman/MPFB-Ausgabe) oder in Blender enthalten (Rigify).
- Jede Fremddatei mit Quelle und Lizenz in `ASSET_CREDITS.md`; Repo ist öffentlich, nur CC0/eigene Dateien einchecken.
- Querformat; Safe Areas (Dynamic Island, Home-Leiste) beachten; kein Zoom, kein Text-Markieren.
- Schriften: Cinzel (Überschriften), Inter (Text).

## Review Focus

1. **iPhone im Hochformat geöffnet** → Hinweis „Bitte drehen“ statt verzerrter Szene (Task 1 testet `isPortrait`).
2. **WebGPU nicht verfügbar oder Init schlägt fehl** → Szene läuft mit WebGL2 gleich aus (Task 1 testet `chooseBackend`; Task 7 rendert im Test mit `?webgl=1`).
3. **Gerät wird warm / Bildzeit steigt dauerhaft** → Auflösung sinkt schrittweise, nie unter 0,6, steigt bei Erholung wieder (Task 2 testet `ResolutionScaler`).
4. **Langsames Netz / Asset-Ladefehler** → Ladeanzeige mit Fortschritt; bei Fehler eine lesbare Meldung statt schwarzem Bild (Task 7 testet den Fehlerpfad mit einer fehlenden Datei).
5. **Leistungsanzeige unter Dynamic Island** → Overlay sitzt innerhalb `env(safe-area-inset-*)` (Task 2 prüft das CSS per Playwright-Bounding-Box).

---

### Task 1: Projektgerüst, Renderer-Fabrik, Querformat-Hinweis

**Files:**
- Create: `package.json`, `tsconfig.json`, `vite.config.ts`, `index.html`, `src/main.ts`, `src/styles.css`, `.gitignore`
- Create: `src/render/backend.ts`, `src/render/createRenderer.ts`, `src/ui/orientation.ts`
- Test: `tests/render/backend.test.ts`, `tests/ui/orientation.test.ts`

**Interfaces:**
- Produces: `chooseBackend(o: { hasWebGPU: boolean; forceWebGL: boolean }): 'webgpu' | 'webgl2'`; `clampPixelRatio(dpr: number, max = 2): number`; `createRenderer(canvas: HTMLCanvasElement, opts: { forceWebGL: boolean }): Promise<{ renderer: WebGPURenderer; backend: 'webgpu' | 'webgl2' }>`; `isPortrait(w: number, h: number): boolean`; `readFlags(search: string): { webgl: boolean; shot: number | null; perf: boolean }`.

- [ ] **Step 1:** `npm init`, Abhängigkeiten exakt gepinnt installieren (`three@0.187.0`, `@types/three` passend, `vite@8.4.1`, `typescript@7.0.2`, `vitest@5.1.2`, `@gltf-transform/cli@4.5.1`). Scripts: `dev`, `build`, `test` (`vitest run`), `preview`. `.gitignore`: `node_modules`, `dist`, `assets-src/`, `.venv/`.
- [ ] **Step 2: Failing tests schreiben**

```ts
// tests/render/backend.test.ts
expect(chooseBackend({ hasWebGPU: true, forceWebGL: false })).toBe('webgpu');
expect(chooseBackend({ hasWebGPU: false, forceWebGL: false })).toBe('webgl2');
expect(chooseBackend({ hasWebGPU: true, forceWebGL: true })).toBe('webgl2');
expect(clampPixelRatio(3)).toBe(2);
expect(clampPixelRatio(1.5)).toBe(1.5);
expect(readFlags('?webgl=1&shot=3&perf=1')).toEqual({ webgl: true, shot: 3, perf: true });
expect(readFlags('')).toEqual({ webgl: false, shot: null, perf: false });
// tests/ui/orientation.test.ts
expect(isPortrait(440, 956)).toBe(true);
expect(isPortrait(956, 440)).toBe(false);
```

- [ ] **Step 3:** `npm test` → FAIL (Module fehlen).
- [ ] **Step 4:** Implementieren. `createRenderer` baut `WebGPURenderer({ canvas, antialias: true, forceWebGL })`, ruft `await renderer.init()`; schlägt `init` fehl, einmal mit `forceWebGL: true` neu. `renderer.setPixelRatio(clampPixelRatio(devicePixelRatio))`, `toneMapping = ACESFilmicToneMapping`, Hintergrund `#0A0F1C`. `index.html`: `viewport-fit=cover`, `user-scalable=no`, Canvas vollflächig, Overlay-Element `#rotate` („Bitte drehe dein iPhone ins Querformat“, Cinzel/Inter via Google Fonts). CSS: `touch-action:none; -webkit-user-select:none; -webkit-touch-callout:none`.
- [ ] **Step 5:** `npm test` → PASS; `npm run build` → ohne Fehler.
- [ ] **Step 6:** Commit `feat: project scaffold, renderer factory with WebGL2 fallback`.

### Task 2: Leistungsanzeige und dynamische Auflösung

**Files:**
- Create: `src/perf/frameStats.ts`, `src/perf/resolutionScaler.ts`, `src/perf/perfOverlay.ts`
- Test: `tests/perf/frameStats.test.ts`, `tests/perf/resolutionScaler.test.ts`, `tests/e2e/overlay.spec.ts` (Playwright)

**Interfaces:**
- Consumes: `readFlags` (Task 1).
- Produces: `class FrameStats { push(ms: number): void; get avgMs(): number; get fps(): number; get worstMs(): number }` (Fenster 120 Bilder); `class ResolutionScaler { constructor(o?: { min?: number; max?: number; budgetMs?: number }); update(frameMs: number): number /* scale */; get scale(): number }`; `mountPerfOverlay(root: HTMLElement): { update(s: { fps: number; ms: number; drawCalls: number; triangles: number; backend: string; scale: number }): void }`.

- [ ] **Step 1: Failing tests**

```ts
// frameStats
const s = new FrameStats(); for (let i = 0; i < 120; i++) s.push(16); 
expect(s.avgMs).toBeCloseTo(16); expect(s.fps).toBeCloseTo(62.5, 0);
s.push(40); expect(s.worstMs).toBe(40);
// resolutionScaler: defaults min 0.6, max 1, budgetMs 16
const r = new ResolutionScaler();
for (let i = 0; i < 60; i++) r.update(22);        // 1 s zu langsam
expect(r.scale).toBeLessThan(1);
for (let i = 0; i < 2000; i++) r.update(30);
expect(r.scale).toBe(0.6);                          // nie unter min
for (let i = 0; i < 2000; i++) r.update(10);
expect(r.scale).toBe(1);                            // erholt sich bis max
const q = new ResolutionScaler(); for (let i = 0; i < 30; i++) q.update(20);
expect(q.scale).toBe(1);                            // einzelne Spitzen < 60 Bilder ändern nichts
```

- [ ] **Step 2:** `npm test` → FAIL.
- [ ] **Step 3:** Implementieren. Scaler: gleitender Mittelwert über 60 Bilder; > `budgetMs + 0.7` → Schritt −0,05; < `budgetMs − 2` über 120 Bilder → +0,05; Klemmung [min, max]; nach jedem Schritt Zähler zurücksetzen. Overlay: kleines halbtransparentes Feld oben links mit `top: calc(env(safe-area-inset-top) + 8px); left: calc(env(safe-area-inset-left) + 8px)`, nur sichtbar bei `?perf=1`, Text-Update höchstens 4× pro Sekunde.
- [ ] **Step 4:** `npm test` → PASS.
- [ ] **Step 5:** Playwright-Test `overlay.spec.ts`: Seite mit `?perf=1&webgl=1` im Viewport 956×440, Overlay-Box `x ≥ 0, y ≥ 0`, Text enthält `fps`. Run `npx playwright test tests/e2e/overlay.spec.ts --trace off` → PASS.
- [ ] **Step 6:** Commit `feat: perf overlay and dynamic resolution scaler`.

### Task 3: Blender-Werkzeugkette und CC0-Bausteine

**Files:**
- Create: `tools/setup_blender.sh`, `tools/fetch_cc0.py`, `tools/cc0_manifest.json`, `tools/blender/common.py`, `tools/check_budget.mjs`, `ASSET_CREDITS.md`
- Test: `tools/tests/test_fetch_cc0.py`

**Interfaces:**
- Produces: `.venv/bin/python` mit `bpy==5.3.0`; `assets-src/<quelle>/<id>/…` (nicht eingecheckt); `common.py`: `reset_scene()`, `load_polyhaven_model(id: str) -> bpy.types.Object`, `make_pbr_material(name: str, ambientcg_id: str, tint: tuple|None=None) -> bpy.types.Material`, `export_glb(path: str, objects: list|None=None) -> None`, `bake_lightmap(objs: list, size: int, samples: int) -> bpy.types.Image`; `node tools/check_budget.mjs <glb> --max-tris N --max-prims N [--anims a,b,c]` → Exit 0/1 mit Zusammenfassung.

- [ ] **Step 1:** `setup_blender.sh`: `python3 -m venv .venv && .venv/bin/pip install bpy==5.3.0`; prüft, dass `addons_core/rigify` existiert.
- [ ] **Step 2: Failing test** `test_fetch_cc0.py`: `credits_markdown(entries)` erzeugt pro Eintrag eine Zeile `| <name> | <quelle> | <url> | CC0 |`; ein Eintrag mit `license != "CC0"` → `ValueError`.
- [ ] **Step 3:** Run `.venv/bin/python -m pytest tools/tests -q` → FAIL.
- [ ] **Step 4:** `fetch_cc0.py` implementieren: liest `cc0_manifest.json` (Poly Haven: 6 Felsmodelle aus Kategorie `rocks` in 1k, z. B. `boulder_01`, `coast_rocks_01`, `coast_rocks_02`, `coast_land_rocks_03`, + 2 weitere passende; 1 HDRI für Umgebungslicht dunkel; ambientCG: Fels nass, Sand, Holz alt, Metall rostig, Leder, Stoff grob – je 1K-JPG), lädt per API nach `assets-src/`, schreibt `ASSET_CREDITS.md`. MakeHuman/MPFB-Basis hier ebenfalls laden (MPFB-Erweiterung + System-Assets, CC0-Ausgabe); scheitert der Download, Eintrag `mpfb: unavailable` ins Log, kein Abbruch.
- [ ] **Step 5:** `pytest` → PASS; `.venv/bin/python tools/fetch_cc0.py` lädt alles; `ls assets-src` zeigt die Ordner.
- [ ] **Step 6:** `check_budget.mjs` mit `@gltf-transform/core` (Dreiecke summieren, Primitive zählen, Animationsnamen prüfen); Test: ein Würfel-GLB aus `common.export_glb` → `--max-tris 12 --max-prims 1` Exit 0, `--max-tris 11` Exit 1.
- [ ] **Step 7:** Commit `feat: blender toolchain, CC0 fetcher, budget checker` (ohne `assets-src/`).

### Task 4: Grotten-Abschnitt in Blender (Umgebung)

**Files:**
- Create: `tools/blender/build_grotto_lookdev.py`
- Output: `public/assets/grotto_lookdev.glb`

**Interfaces:**
- Consumes: `common.py` (Task 3), `assets-src/`.
- Produces: GLB mit Knoten-Namen, die Task 7 nutzt: `Floor`, `Walls`, `Ceiling`, `Pool_*` (Wasserflächen, eigenes Material `Water`), `Torch_*` (Empty mit Position der Flamme), `LightShaft` (Empty oben, Richtung nach unten), `HeroSpawn`, `EnemySpawn_*` (≥ 15 Empties), `CameraShot_1..4` (Kamera-Empties für Screenshots).

- [ ] **Step 1:** Skript baut einen ca. 40 × 25 m Höhlenabschnitt nach Design 6.5 Punkt 1+4: Strand-Eingang mit Lichtschacht von oben, zwei bis drei türkise Becken, dunkler nasser Fels (Poly-Haven-Felsen instanziert + verformte Wände per Displace mit ambientCG-Fels), Stalaktiten, Schmuggler-Reste (Kisten, Boot, Fässer aus einfachen Formen mit Holz-/Metall-Material), 4 Fackeln.
- [ ] **Step 2:** Lichtkarten-Bake (Cycles CPU, 64 Samples, Denoise, 2048² Atlas für statische Geometrie, zweite UV) mit warmem Fackellicht `#F0A24A`, kühlem Schachtlicht und türkisem Becken-Glühen `#3FD6C1`; statische Meshes nach Material zusammenführen (Ziel ≤ 60 Primitive).
- [ ] **Step 3:** Export, dann `npx gltf-transform meshopt` + `npx gltf-transform webp --quality 85` (KTX2 erst, wenn der Texturspeicher es verlangt).
- [ ] **Step 4:** `node tools/check_budget.mjs public/assets/grotto_lookdev.glb --max-tris 180000 --max-prims 60` → Exit 0.
- [ ] **Step 5:** Kontroll-Render in Blender (Cycles, 960×440, aus `CameraShot_1`) nach `docs/lookdev/blender_grotto.png`; ansehen: dunkel, Akzente leuchten, kein flaches Grau. Sonst Licht/Material nachjustieren.
- [ ] **Step 6:** Commit `feat: grotto look-dev environment`.

### Task 5: Held „Wächter“ in Blender

**Files:**
- Create: `tools/blender/build_guardian.py`
- Output: `public/assets/hero_guardian.glb`

**Interfaces:**
- Consumes: `common.py`, MPFB-Basis (falls vorhanden).
- Produces: GLB mit einem Skinned Mesh, Animationen exakt `idle`, `walk`, `attack`, `block`; Knochen `hand.R` (Schwert) und `hand.L` (Schild) vorhanden.

- [ ] **Step 1:** Körper: MPFB-Menschenbasis (männlich, kräftig) headless erzeugen; falls MPFB nicht läuft, Basis-Körper per Skript aus verbundenen, glatt geteilten Grundformen. Ergebnis im Log festhalten.
- [ ] **Step 2:** Rüstung per Skript: Plattenpanzer (Brust, Schulterplatten, Armschienen, Beinschienen), dunkler Wappenrock mit Fackelglut-Saum, Helm mit Sehschlitz, Schwert, Rundschild mit Metallrand; Materialien ambientCG Metall rostig/Leder/Stoff, dunkel getönt.
- [ ] **Step 3:** Skelett mit Rigify-Metarig erzeugen und generieren, Automatische Gewichte; Animationen als Keyframes per Skript (Idle-Atmen 2 s Loop, Gehen 1 s Loop, Schwerthieb 0,8 s, Schild-Block 0,6 s).
- [ ] **Step 4:** Export (nur Deform-Knochen), Meshopt, WebP. `node tools/check_budget.mjs public/assets/hero_guardian.glb --max-tris 25000 --max-prims 6 --anims idle,walk,attack,block` → Exit 0.
- [ ] **Step 5:** Kontroll-Render von hinten/schräg nach `docs/lookdev/blender_guardian.png`; Silhouette muss als gepanzerter Ritter lesbar sein.
- [ ] **Step 6:** Commit `feat: guardian hero model with rig and animations`.

### Task 6: Gegner – Krabbenwesen und Schmuggler-Schläger

**Files:**
- Create: `tools/blender/build_enemies_lookdev.py`
- Output: `public/assets/enemy_crab.glb`, `public/assets/enemy_thug.glb`

**Interfaces:**
- Produces: je ein Skinned Mesh mit Animationen `idle`, `attack`; Krabbe zusätzlich `walk`.

- [ ] **Step 1:** Krabbenwesen (~1 m hoch, Panzer mit nassem Glanz und türkisen Leuchtflecken, Scheren) – Rig per Skript mit einfachen Knochenketten.
- [ ] **Step 2:** Schläger: Menschenbasis aus Task 5 wiederverwenden, zerrissene Kleidung, Knüppel, Kopftuch.
- [ ] **Step 3:** Export + Kompression. `check_budget` Krabbe `--max-tris 8000 --max-prims 3 --anims idle,walk,attack`, Schläger `--max-tris 12000 --max-prims 4 --anims idle,attack` → Exit 0.
- [ ] **Step 4:** Commit `feat: look-dev enemies`.

### Task 7: Benchmark-Szene in Three.js

**Files:**
- Create: `src/scenes/lookdev.ts`, `src/render/postfx.ts`, `src/render/water.ts`, `src/render/lightShaft.ts`, `src/render/vfx.ts`, `src/render/thirdPersonCamera.ts`, `src/assets/load.ts`, `src/ui/loading.ts`
- Modify: `src/main.ts`
- Test: `tests/render/thirdPersonCamera.test.ts`, `tests/e2e/lookdev.spec.ts`

**Interfaces:**
- Consumes: Tasks 1–2 (Renderer, Flags, Overlay, Scaler), GLBs aus Tasks 4–6.
- Produces: `cameraPose(target: Vec3, yaw: number, o?: { distance?: number; height?: number; pitch?: number }): { position: Vec3; lookAt: Vec3 }` (Default distance 6, height 2.6, pitch −0.28 rad); `loadAssets(urls: string[], onProgress: (p: number) => void): Promise<Map<string, GLTF>>` (wirft `AssetLoadError` mit URL); `window.__bench = { drawCalls, triangles, backend, ready }` für Tests.

- [ ] **Step 1: Failing tests**

```ts
const p = cameraPose({ x: 0, y: 0, z: 0 }, 0);
expect(p.position.z).toBeCloseTo(6 * Math.cos(-0.28), 1);   // hinter dem Helden (+z)
expect(p.position.y).toBeGreaterThan(2);
expect(p.lookAt.y).toBeCloseTo(1.6, 1);                       // Blick auf Schulterhöhe
const q = cameraPose({ x: 0, y: 0, z: 0 }, Math.PI / 2);
expect(q.position.x).toBeCloseTo(6 * Math.cos(-0.28), 1);
```

- [ ] **Step 2:** `npm test` → FAIL; implementieren; PASS.
- [ ] **Step 3:** Szene: Grotte laden (Lichtkarten aus dem GLB als `lightMap`), Fackeln = `PointLight` (max. 4 aktiv, die nächsten zum Helden) mit Flacker-Rauschen + Flammen-Sprites; `FogExp2` `#0A0F1C`; Wasser-Shader (TSL) für `Pool_*`: türkis, langsam welliger Glanz, Kantenleuchten; Lichtschacht als additiver Kegel + Staubpartikel; 15 Gegner an `EnemySpawn_*` (Schläger und Krabben gemischt, Animationen `idle`); Held an `HeroSpawn` mit `idle`; Feuerkugel-Effekt (Partikel + Licht) fliegt im Loop über die Szene; Post: Bloom (halbe Auflösung, Schwelle so, dass nur Fackeln/Becken/Zauber leuchten), Vignette, ACES – ein `PostProcessing`-Durchgang. Kontaktschatten = Blob-Decal unter Figuren.
- [ ] **Step 4:** Kamera: Normalbetrieb = Third-Person hinter dem Helden, langsame Kamerafahrt; `?shot=N` setzt die Kamera auf `CameraShot_N` und friert die Zeit nach 2 s ein (für reproduzierbare Screenshots). Ladeanzeige mit Fortschritt; `AssetLoadError` → Meldung „Grafik konnte nicht geladen werden: <Datei>“.
- [ ] **Step 5:** Dynamische Auflösung (Task 2) an `renderer.setPixelRatio(base * scale)` anschließen; Overlay mit `renderer.info.render.drawCalls`/`triangles`.
- [ ] **Step 6:** Playwright `lookdev.spec.ts` (Viewport 956×440, `?webgl=1&shot=1`): wartet auf `__bench.ready`; `drawCalls ≤ 150`; `triangles ≤ 300000`; mittlere Bildhelligkeit des Screenshots zwischen 0,04 und 0,45 (nicht schwarz, nicht ausgewaschen). Zweiter Test: Seite mit `?asset=missing` (lädt absichtlich `missing.glb`) zeigt Fehlertext. Run `npx playwright test tests/e2e --trace off` → PASS.
- [ ] **Step 7:** Commit `feat: look-dev benchmark scene`.

### Task 8: Screenshots, Veröffentlichung, Freigabe

**Files:**
- Create: `tools/screenshots.mjs`, `docs/lookdev/shot_1.png … shot_4.png`, `vercel.json`

- [ ] **Step 1:** `screenshots.mjs`: `vite preview` starten, Chromium (Viewport 956×440, `deviceScaleFactor: 2`), für `shot=1..4` je ein PNG nach `docs/lookdev/`. Motive: 1 Eingang mit Lichtschacht und Held von hinten, 2 Kampfszene mit Feuerkugel zwischen Gegnern, 3 Wächter nah vor einem leuchtenden Becken, 4 Übersicht über die Schmuggler-Ecke mit Fackeln.
- [ ] **Step 2:** Screenshots ansehen und gegen die Vorlagen prüfen (dunkel, Türkis/Fackelglut leuchten, Held lesbar, keine Artefakte). Bei Mängeln zurück zu Task 4–7.
- [ ] **Step 3:** `npm run build`; `dist/` über das Vercel-Konto des Besitzers veröffentlichen (Projekt `echo-der-tiefe`, Hobby-Plan); Link mit `?perf=1` testen.
- [ ] **Step 4:** Commit `chore: look-dev screenshots and deployment config`; Push auf `claude/iphone-mmorpg-dungeon-3vtw22`.
- [ ] **Step 5:** Dem Besitzer Screenshots + Link schicken; um Freigabe des Looks und einen Screenshot der Leistungsanzeige vom iPhone bitten.
