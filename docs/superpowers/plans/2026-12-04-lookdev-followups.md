# Look-dev benchmark – rulings and follow-ups

Recorded at the end of plan 1 (look-dev benchmark). Input for the next plans.

## Rulings

- Ruling: Task 3 installs @gltf-transform/core, @gltf-transform/extensions, meshoptimizer pinned — check_budget needs them — cheap if wrong.
- Ruling: Task 7 extends readFlags with `asset: string|null` and updates Task 1 test — needed for error-path test — trivial.
- Ruling: Task 2 adds playwright.config.ts (webServer: vite build+preview port 4173) and @playwright/test pinned to the preinstalled playwright version; launch Chromium via executablePath /opt/pw-browsers/chromium if versions differ — required to run e2e — low cost.
- Ruling: Task 3 setup_blender.sh also installs pytest into .venv — test runner needed — trivial.
- Ruling: Task 5 puts the human-body builder in tools/blender/human_base.py (function build_human_base(variant)) so Task 6 can reuse it — avoids duplication — low.
- Ruling: Task 2 also wires the overlay into src/main.ts (mount when readFlags().perf, feed from a rAF loop using FrameStats + renderer.info.render.calls/triangles + ResolutionScaler) — the e2e test needs it visible on the real page — cost if wrong: Task 7 moves the wiring into lookdev.ts.
- Ruling: Task 6 first lifts mesh helpers (ring, loft, ellipsoid, box, orient, box_uv) + Animator from build_guardian.py into tools/blender/mesh_kit.py and imports them in both scripts; also darkens SteelDark tint and rebuilds hero_guardian.glb — avoids importing from a hero script and fixes the light-grey steel the user would see — cost if wrong: one extra hero rebuild.
- Ruling: shot motifs win over CameraShot node names — shot 3 staged via cameraPose on staged hero, shot 4 uses CameraShot_3 (smuggler camp) — Task 8 motifs are what the owner approves — cost if wrong: one-line SHOTS table change.
- Ruling: accept 3 torch lights + fireball = 4 real-time lights, runtime soft knee on lightmap, code overrides of asset values (crab glow 1.6, SkyGlow 2.2, WetRock roughness 0.68) — within spec budget — Task 4 rebake with lower shaft power deferred.
- Ruling: fix round 1 also takes two cheap user-facing items from the deferred list — pause rendering while portrait overlay shows, and a generic German error message for non-asset init failures — and the Task 8 step-2 look check now: shot 1 sand under the shaft near-white, pools flat/opaque — both visible in the approval screenshots — cost if wrong: small extra diff in round 1.
- Ruling: Task 8 deployment done by controller via Vercel MCP gitSource (project echo-der-tiefe, already created, production alias echo-der-tiefe.vercel.app) — the implementer has no Vercel access — cost if wrong: none.
- Ruling: one fix wave covers I1, I2, I4, I5, I6, plus overlay worst-frame/render-size + ?scale=1 (M1) and screenshots backend assertion (I3 part); I7 becomes first task of gameplay plan; M2–M7 stay deferred — they affect the owner's iPhone test this plan exists for — cost if wrong: one larger fix diff.
- Ruling: residual 30 Hz latch is load-bearing (owner's iPhone perf test) — smallest change: refresh interval comes only from the pre-scene RefreshEstimator (no runtime relock in judge()), plus early-return in start() when stopped; benign popErrorScope warning stays visible in ?perf=1 overlay (owner told to ignore) — cost if wrong: a real 30 Hz Low Power Mode case detected only at load.

## Deferred minors

- Task 2: minor (deferred): main.ts feeds unclamped frame deltas (backgrounded tab → one huge frame → spurious −0.05 step); first delta seeded from performance.now()
- Task 2: minor (deferred): perf loop never renders so calls/triangles read 0 until Task 7 (expected)
- Task 2: minor (deferred): FrameStats re-sums 120 samples per getter call; overlay throttle first update from single frame
- Task 3: minor (deferred): fetch_cc0 re-run after interruption keeps partial dirs/files; no ambientCG checksum
- Task 3: minor (deferred): check_budget --max-* NaN silently passes; mesh instancing undercounted; no meshopt test case
- Task 3: minor (deferred): common.load_polyhaven_model returns roots[0]; dead .blend branch; bake_lightmap None slot; setup_blender.sh python3.13 check / redundant pytest install
- Task 3: minor (deferred): source_licenses static in manifest; fetch_mpfb drops output row if index lacks license key; main() wiring untested
- Task 4: minor (deferred): build_grotto_lookdev.py ~1160 lines single file / long main(); compress() hard-coded {Wood036,Rust009} glob silently no-ops if names change; unwrap_lightmap bpy.ops state untested; common.py docstring "Cycles does not denoise bakes" version-specific
- Task 5: minor (deferred): steel_material cache keyed only on PNG existence (stale on param change); import inside _load_mpfb; --preview scaffolding
- Task 6: minor (deferred): build_enemies imports Parts/skin/export helpers from build_guardian (character script used as library → future char_kit); FINGER_SIGN module-level mutable; Animator base=None + report() in "no-change" refactor commit; thug blank face/flat skin (polish)
- Task 7: minor (deferred): scene renders full cost behind portrait #rotate overlay; per-frame allocations (cameraPose objects, overlay.update object); only AssetLoadError surfaces — renderer/scene init failures hang loading bar; bakedMaterial overrides internal setupLightMap (pin to three 0.187); worldPositions loop duplicated; SphereGeometry/PostFx never disposed; createRenderer.test console.warn spy not restored, forced-WebGL no-retry path untested; trailer names Fable 5.2 (left, truthful)
- Task 7: minor (deferred): scaler lastStepWasUp sticky → calmNeeded only grows; slow threshold 16.7 vs 16.667 frame → single hitch steps down; animation time jumps after resume/portrait (now − startedAt); metal envMap intensity 1.0; shot 3 pool still saturated
- Task 8: minor (deferred): GLBs unhashed but cached immutable 1 year → owner's iPhone keeps stale models after re-export (fix before next asset iteration); redundant *.glb header rule; screenshots.mjs pathname/space handling, no backend assertion, browser not closed on throw; shot 3 foreground rock covers hero legs; shot 2 fireball at sword tip rather than between enemies (staging)

## Carry into the gameplay plan

- I7 (final review): scene lifecycle — one-time asset preparation, a Scene interface with update(dt)/dispose(), a game clock owned by main; torches chosen per frame; LightProbe sampling not per-frame capable.
- WebGPU path never rendered in CI — compare default URL with ?webgl=1 on the iPhone.
- Scaler case B: a pre-scene refresh estimate of 33 ms on a 60 Hz display keeps 30 fps; Low Power Mode with a warm cache pins x0.60.
- Benign WebGPU warning 'Instance dropped in popErrorScope' shows in the ?perf=1 overlay.
- Before the next asset build: pin MPFB/ambientCG by hash, remove the steel PNG cache, write the build order into README.
