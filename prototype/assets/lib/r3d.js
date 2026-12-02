/* Echtzeit-3D-Darstellung für Runenmark (Test im ersten Dungeon).
   Zeichnet Boden, Mauern, Requisiten und Figuren mit echtem Licht und Schatten auf eine eigene Fläche unter dem 2D-Bild.
   Das Spiel selbst (Bewegung, Kampf, Anzeige) bleibt unverändert und liefert nur noch die Positionen.
   Kamera: ohne Perspektive, 50 Grad von oben. Ein Punkt am Boden landet deshalb genau dort, wo ihn das 2D-Bild erwartet,
   wenn dieses seine senkrechte Achse um K = sin(50 Grad) staucht.
   Geschwindigkeit: die 3D-Fläche hat eine eigene, gedeckelte Auflösung, die sich der Bildrate anpasst; gezeichnet und
   bewegt wird nur, was im Bild ist; drei Feuer plus Heldenlicht leuchten gleichzeitig. */
import * as THREE from './three.module.min.js';
import { GLTFLoader } from './GLTFLoader.js';
import { clone as cloneSkinned } from './SkeletonUtils.js';

const U = 1 / 48, EL = 50 * Math.PI / 180, K = Math.sin(EL);
const R = { ready: false, on: false, K, lv: null, err: null, info: '', dyn: 1 };
let cv = null, renderer = null, scene = null, camera = null, moon = null, heroLight = null, hemi = null;
let G = null, statics = null, world = null, fires = [], lightPool = [], propMesh = new Map(), ents = new Map(), texCache = {}, models = {}, clipsBase = null, T0 = performance.now();
let lastT = 0, ema = 16.7, slow = 0, fast = 0, shHalf = 0, pool = {};
const loader = new GLTFLoader(), texLoader = new THREE.TextureLoader(), WHITE = new THREE.Color(0xffffff);

/* Zeitfenster (Sekunden) der Bewegungen: dieselben Ausschnitte, aus denen auch die bisherigen Bilder stammen */
const WIN = { atk: [.5, .96], atk2: [.9, 1.5], slam: [.95, 1.7], spin: [.36, 1.22], cast: [1.2, 2.4], bow: [0, 1.1], roll: [.3, 1.45], leap: [1.62, 2.66], hit: [.15, .8], s_die: [1.3, 2.6], block: [.3, 1.55], roar: [1.0, 3.7], s_atk: [.5, .96], stance: [0, 1.6] };
const HEIGHT = { knight: 2.2, skel: 2.1, ghoul: 1.9, mage: 2.2, rogue: 2.12, archer: 2.16 };   // etwas überlebensgroß, damit die Figuren auf dem Telefon gut zu erkennen sind
const HERO = { ritter: ['knight', {}], jaeger: ['archer', { atk: 'bow', atk2: 'bow' }], magier: ['mage', { atk: 'cast', atk2: 'cast' }], schurke: ['rogue', {}], daemon: ['dh', {}] };
const FOE = { skel: ['skel', { atk: 's_atk', idle: 's_idle', run: 's_run' }], ghoul: ['ghoul', { idle: 's_idle' }] };
const MAXLONG = [900, 1000, 1300, 1700];   // längste Bildkante der 3D-Fläche je Grafikstufe

function tex(url, repeat) {
  if (texCache[url]) return texCache[url];
  const t = texLoader.load(G.ver(url)); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 2;
  if (repeat) { t.wrapS = t.wrapT = THREE.RepeatWrapping; }
  return texCache[url] = t;
}
function loadModel(name) {
  if (models[name]) return models[name].p;
  const m = models[name] = { ok: false, scene: null, p: null };
  m.p = new Promise(res => loader.load(G.ver('assets/m3d/' + name + '.glb'), g => {
    const s = g.scene; s.updateMatrixWorld(true); const box = new THREE.Box3().setFromObject(s);
    m.h = box.max.y - box.min.y; m.minY = box.min.y; m.scene = s; m.hips = null;
    /* einfaches, günstiges Material: die Stimmung kommt vom Licht, nicht von Glanzeffekten auf den Figuren */
    s.traverse(o => { if (o.isBone && /^hips$/i.test(o.name)) m.hips = o.position.clone(); if (o.isMesh) { o.castShadow = true; o.receiveShadow = false; o.frustumCulled = false; const old = o.material; o.material = new THREE.MeshLambertMaterial({ map: old.map || null, color: old.map ? 0xffffff : old.color }); if (old.dispose) old.dispose(); } });
    m.ok = true; res(m);
  }, undefined, e => { m.err = e; res(m); }));
  return m.p;
}
/* Bewegungen stammen vom Ritter. Für andere Figuren: nur Drehungen übernehmen, die Hüfthöhe an die Körpergröße anpassen
   und seitliches Wandern entfernen – die Fortbewegung bestimmt das Spiel. */
function clipFor(model, name) {
  const m = models[model]; m.clips = m.clips || {}; if (m.clips[name]) return m.clips[name];
  const src = clipsBase[name]; if (!src) return null;
  const k = m.hips && clipsBase.__hips ? m.hips.y / clipsBase.__hips.y : 1, tracks = [];
  for (const t of src.tracks) {
    if (t.name.endsWith('.quaternion')) tracks.push(t);
    else if (/^hips\.position$/i.test(t.name)) { const v = t.values.slice(), x0 = v[0], z0 = v[2]; for (let i = 0; i < v.length; i += 3) { v[i] = x0 * k; v[i + 1] *= k; v[i + 2] = z0 * k; } tracks.push(new THREE.VectorKeyframeTrack(t.name, t.times, v)); }
  }
  return m.clips[name] = new THREE.AnimationClip(name, src.duration, tracks);
}
function floorMat() {
  const n = tex('assets/df7n.jpg', 1); n.colorSpace = THREE.NoColorSpace;
  /* nasser Stein: wenig Rauheit, damit Feuer und Mond Glanzlichter auf die Platten werfen */
  return new THREE.MeshStandardMaterial({ map: tex('assets/df7.jpg', 1), normalMap: n, normalScale: new THREE.Vector2(.9, .9), color: 0xa2a6b8, roughness: .4, metalness: .08 });
}
function box(pos, nor, uv, idx, x0, x1, y0, y1, z0, z1, ts) {
  /* Quader mit Welt-Koordinaten als Texturlage: die Steinreihen laufen über alle Mauern nahtlos weiter */
  const q = (a, b, c, d, n, fu, fv) => { const i = pos.length / 3; for (const p of [a, b, c, d]) { pos.push(p[0], p[1], p[2]); nor.push(n[0], n[1], n[2]); uv.push(fu(p) / ts, fv(p) / ts); } idx.push(i, i + 1, i + 2, i, i + 2, i + 3); };
  q([x0, y1, z1], [x1, y1, z1], [x1, y1, z0], [x0, y1, z0], [0, 1, 0], p => p[0], p => -p[2]);
  q([x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1], [0, 0, 1], p => p[0], p => p[1]);
  q([x1, y0, z0], [x0, y0, z0], [x0, y1, z0], [x1, y1, z0], [0, 0, -1], p => -p[0], p => p[1]);
  q([x1, y0, z1], [x1, y0, z0], [x1, y1, z0], [x1, y1, z1], [1, 0, 0], p => -p[2], p => p[1]);
  q([x0, y0, z0], [x0, y0, z1], [x0, y1, z1], [x0, y1, z0], [-1, 0, 0], p => p[2], p => p[1]);
}
function geo(pos, nor, uv, idx) { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(nor, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); return g; }

const WMAT = {};
function weapon(type) {
  if (!WMAT.steel) { WMAT.steel = new THREE.MeshPhongMaterial({ color: 0xc9ced8, specular: 0xffffff, shininess: 70 }); WMAT.wood = new THREE.MeshLambertMaterial({ color: 0x5a3c22 }); WMAT.gold = new THREE.MeshPhongMaterial({ color: 0xd9a441, specular: 0xfff0c0, shininess: 40 }); WMAT.orb = new THREE.MeshBasicMaterial({ color: 0x8fd0ff }); }
  const g = new THREE.Group(), { steel, wood, gold, orb } = WMAT;
  const add = (geo, mat, x, y, z) => { const m = new THREE.Mesh(geo, mat); m.position.set(x || 0, y || 0, z || 0); m.castShadow = mat !== orb; g.add(m); return m; };
  if (type === 'axe') { add(new THREE.CylinderGeometry(.022, .026, 1.0, 6), wood, 0, .38); add(new THREE.BoxGeometry(.24, .22, .02), steel, .12, .76); }
  else if (type === 'staff') { add(new THREE.CylinderGeometry(.022, .028, 1.7, 6), wood, 0, .5); add(new THREE.SphereGeometry(.09, 10, 8), orb, 0, 1.4); }
  else if (type === 'bow') { const t = add(new THREE.TorusGeometry(.5, .02, 5, 14, Math.PI), wood, 0, .1); t.rotation.z = -Math.PI / 2; }
  else if (type === 'lbow' || type === 'rbow') { const r = type === 'lbow' ? .66 : .4, t = add(new THREE.TorusGeometry(r, .02, 5, 14, Math.PI), wood, 0, .1); t.rotation.z = -Math.PI / 2; }
  else if (type === 'xbow' || type === 'hxbow') { const k = type === 'hxbow' ? 1.25 : 1; add(new THREE.BoxGeometry(.05 * k, .1 * k, .62 * k), wood, 0, .02, .12 * k); const t = add(new THREE.TorusGeometry(.3 * k, .022 * k, 5, 12, Math.PI * .8), type === 'hxbow' ? steel : wood, 0, .04, .38 * k); t.rotation.x = Math.PI / 2; t.rotation.z = Math.PI * .1; }
  else if (type === 'glaive') { add(new THREE.CylinderGeometry(.02, .02, .34, 6), wood, 0, 0); for (const s of [1, -1]) { const b = add(new THREE.TorusGeometry(.2, .026, 4, 12, Math.PI * .7), steel, .1 * s, .16 * s); b.rotation.z = s > 0 ? 0 : Math.PI; } }
  else if (type === 'dagger') { add(new THREE.BoxGeometry(.045, .38, .012), steel, 0, .26); add(new THREE.BoxGeometry(.14, .03, .03), gold, 0, .06); }
  else { add(new THREE.BoxGeometry(.07, 1.0, .016), steel, 0, .6); add(new THREE.BoxGeometry(.3, .045, .045), gold, 0, .09); add(new THREE.CylinderGeometry(.022, .022, .22, 6), wood, 0, -.03); }
  return g;
}
function makeEnt(modelName, hTarget, wtype, tint) {
  const m = models[modelName]; if (!m || !m.ok) return null;
  const root = new THREE.Group(), inst = cloneSkinned(m.scene), k = hTarget / m.h; inst.scale.setScalar(k); inst.position.y = -m.minY * k; root.add(inst);
  if (tint) inst.traverse(o => { if (o.isMesh) { o.material = o.material.clone(); o.material.color.multiply(new THREE.Color(tint)); } });
  let hand = null; inst.traverse(o => { if (o.isBone && /right_?hand$/i.test(o.name)) hand = o; });
  if (hand && wtype) { root.updateMatrixWorld(true); const ws = hand.getWorldScale(new THREE.Vector3()), w = weapon(wtype); w.scale.setScalar(1 / ws.x); hand.add(w); }
  /* Doppelgleven: auch in der linken Hand eine */
  if (wtype === 'glaive') { let lh = null; inst.traverse(o => { if (o.isBone && /left_?hand$/i.test(o.name)) lh = o; }); if (lh) { const ws = lh.getWorldScale(new THREE.Vector3()), w = weapon(wtype); w.scale.setScalar(1 / ws.x); lh.add(w); } }
  const e = { root, inst, model: modelName, mixer: new THREE.AnimationMixer(inst), acts: {}, cur: null, prev: null, fade: 1, k };
  world.add(root); return e;
}
/* Bewegung einstellen. Beim Wechsel wird 0,12 Sekunden weich übergeblendet statt hart umgeschaltet. */
function pose(e, an, u, loop, map, t, dt) {
  let name = (map && map[an]) || an; if (name === 'die') name = 's_die';
  if (!clipsBase[name]) name = an === 'run' ? 'run' : loop ? 'idle' : 'atk';
  let a = e.acts[name]; if (!a) { const c = clipFor(e.model, name); if (!c) return; a = e.acts[name] = e.mixer.clipAction(c); a.setLoop(THREE.LoopRepeat); }
  if (e.cur !== a) {
    if (e.prev && e.prev !== a) e.prev.stop();
    if (e.prev === a) { e.prev = e.cur; e.fade = 1 - e.fade; } else { e.prev = e.cur; e.fade = e.prev ? 0 : 1; a.reset().play(); }
    e.cur = a;
  }
  if (e.fade < 1) { e.fade = Math.min(1, e.fade + dt / .12); if (e.fade >= 1 && e.prev) { e.prev.stop(); e.prev = null; } }
  a.setEffectiveWeight(e.prev ? e.fade : 1); if (e.prev) e.prev.setEffectiveWeight(1 - e.fade);
  const d = a.getClip().duration, w = WIN[name];
  let time;
  if (w) time = w[0] + Math.max(0, Math.min(.999, loop ? u % 1 : u)) * (Math.min(w[1], d) - w[0]);
  else if (u < 0) time = t % d;
  else time = ((u % 1) + 1) % 1 * d;
  a.time = Math.min(d - 1e-3, time); e.mixer.update(0);
}

R.init = function (opts) {
  if (renderer || R.err) return; G = opts;
  try {
    cv = document.getElementById('game3d'); renderer = new THREE.WebGLRenderer({ canvas: cv, antialias: true, powerPreference: 'high-performance' });
    renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFShadowMap; renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.2; renderer.outputColorSpace = THREE.SRGBColorSpace;
    scene = new THREE.Scene(); scene.background = new THREE.Color(0x020306);
    camera = new THREE.OrthographicCamera(-5, 5, 3, -3, .1, 200);
    hemi = new THREE.HemisphereLight(0x6480cc, 0x16161f, 1.15); scene.add(hemi);
    moon = new THREE.DirectionalLight(0xa8c2ff, 1.5); moon.castShadow = true; moon.shadow.mapSize.set(1024, 1024); moon.shadow.bias = -.0005; moon.shadow.normalBias = .05;
    moon.shadow.camera.near = 1; moon.shadow.camera.far = 60; scene.add(moon); scene.add(moon.target);
    heroLight = new THREE.PointLight(0xfff0dc, 7, 6, 1.5); scene.add(heroLight);
    for (let i = 0; i < 3; i++) { const l = new THREE.PointLight(0xff8a2c, 0, 8.5, 1.7); scene.add(l); lightPool.push(l); }
    loader.load(G.ver('assets/m3d/anims.glb'), g => { clipsBase = {}; for (const c of g.animations) clipsBase[c.name] = c; g.scene.traverse(o => { if (o.isBone && /^hips$/i.test(o.name)) clipsBase.__hips = o.position.clone(); }); check(); }, undefined, e => { R.err = e; });
  } catch (e) { R.err = e; renderer = null; }
};
function check() { R.ready = !!(clipsBase && R.lv && R.need && R.need.every(n => models[n] && models[n].ok)); }
/* schon auf der Weltkarte laden, was der 3D-Dungeon braucht: dann startet er ohne Wartezeit */
R.warm = function (opts) {
  R.init(opts); if (R.err || !renderer) return; G = Object.assign({}, G, opts);
  for (const n of ['skel', 'ghoul', HERO[opts.cls] ? HERO[opts.cls][0] : 'knight', 'p_crate', 'p_statue', 'p_chest']) loadModel(n);
  tex('assets/df7.jpg', 1); tex('assets/df7n.jpg', 1); tex('assets/dw7.jpg', 1);
};

/* Dungeon aufbauen: Boden, Mauern, Requisiten, Lichtquellen */
R.enter = function (LV, opts) {
  R.init(opts); if (R.err || !renderer) return; G = opts; R.lv = LV; R.ready = false;
  if (world) { scene.remove(world); world.traverse(o => { if (o.geometry && !o.isSkinnedMesh) o.geometry.dispose(); }); }
  ents.clear(); propMesh.clear(); fires = []; pool = {}; R.compiled = false;
  world = new THREE.Group(); statics = new THREE.Group(); world.add(statics); scene.add(world);
  // Boden
  { const pos = [], nor = [], uv = [], idx = []; for (const q of LV.rects) { const i = pos.length / 3, x0 = q.x * U, x1 = (q.x + q.w) * U, z0 = q.y * U, z1 = (q.y + q.h) * U; pos.push(x0, 0, z1, x1, 0, z1, x1, 0, z0, x0, 0, z0); for (let k = 0; k < 4; k++) nor.push(0, 1, 0); for (const p of [[x0, z1], [x1, z1], [x1, z0], [x0, z0]]) uv.push(p[0] / (320 * U), -p[1] / (320 * U)); idx.push(i, i + 1, i + 2, i, i + 2, i + 3); }
    const m = new THREE.Mesh(geo(pos, nor, uv, idx), floorMat()); m.receiveShadow = true; statics.add(m); }
  // Mauern: Nord- und Seitenwände hoch, die Südwand niedrig, damit sie den Raum nicht verdeckt
  { const pos = [], nor = [], uv = [], idx = [], ts = 192 * U, Tk = G.CAP * U, HI = 2.1, LO = .45, cap = [[], [], [], []];
    // Mauerkronen dunkel abgesetzt: von schräg oben ist so klar zu sehen, wo Mauer aufhört und Boden anfängt
    const crown = (x0, x1, y, z0, z1) => box(cap[0], cap[1], cap[2], cap[3], x0 - .04, x1 + .04, y, y + .08, z0 - .04, z1 + .04, ts);
    for (const q of LV.walls.top) { box(pos, nor, uv, idx, (q[0] - (q[3] ? G.CAP : 0)) * U, (q[1] + (q[4] ? G.CAP : 0)) * U, 0, HI, q[2] * U - Tk, q[2] * U, ts); crown((q[0] - (q[3] ? G.CAP : 0)) * U, (q[1] + (q[4] ? G.CAP : 0)) * U, HI, q[2] * U - Tk, q[2] * U); }
    for (const q of LV.walls.bot) box(pos, nor, uv, idx, (q[0] - (q[3] ? G.CAP : 0)) * U, (q[1] + (q[4] ? G.CAP : 0)) * U, 0, LO, q[2] * U, q[2] * U + Tk, ts);
    for (const q of LV.walls.left) { box(pos, nor, uv, idx, q[2] * U - Tk, q[2] * U, 0, HI, q[0] * U, q[1] * U, ts); crown(q[2] * U - Tk, q[2] * U, HI, q[0] * U, q[1] * U); }
    for (const q of LV.walls.right) { box(pos, nor, uv, idx, q[2] * U, q[2] * U + Tk, 0, HI, q[0] * U, q[1] * U, ts); crown(q[2] * U, q[2] * U + Tk, HI, q[0] * U, q[1] * U); }
    // Pfeiler und Stümpfe als echte Körper
    for (const o of LV.props) { const k = (o.k || 1) * 1.25, x = o.x * U, z = o.y * U;
      if (o.n === 'n_pillar') { box(pos, nor, uv, idx, x - .65 * k, x + .65 * k, 0, .4 * k, z - .65 * k, z + .65 * k, ts); box(pos, nor, uv, idx, x - .47 * k, x + .47 * k, .4 * k, 2.9 * k, z - .47 * k, z + .47 * k, ts); box(pos, nor, uv, idx, x - .62 * k, x + .62 * k, 2.9 * k, 3.22 * k, z - .62 * k, z + .62 * k, ts); }
      if (o.n === 'n_stump') { box(pos, nor, uv, idx, x - .65 * k, x + .65 * k, 0, .4 * k, z - .65 * k, z + .65 * k, ts); box(pos, nor, uv, idx, x - .47 * k, x + .47 * k, .4 * k, 1.25 * k, z - .47 * k, z + .47 * k, ts); box(pos, nor, uv, idx, x + .8 * k, x + 1.3 * k, 0, .38 * k, z + .2 * k, z + .62 * k, ts); box(pos, nor, uv, idx, x - 1.2 * k, x - .85 * k, 0, .28 * k, z + .5 * k, z + .82 * k, ts); } }
    const m = new THREE.Mesh(geo(pos, nor, uv, idx), new THREE.MeshLambertMaterial({ map: tex('assets/dw7.jpg', 1), color: 0x8a8ea2 })); m.castShadow = true; m.receiveShadow = true; statics.add(m);
    const mc = new THREE.Mesh(geo(cap[0], cap[1], cap[2], cap[3]), new THREE.MeshLambertMaterial({ map: tex('assets/dw7.jpg', 1), color: 0x34343f })); statics.add(mc); }
  // Fackeln an der Nordwand
  for (const t of LV.torches) { const n = t.n || G.torch, d = G.TORCH[n]; if (!d) continue; const img = G.SPR[n]; if (!img) continue; const w = d[0] * U * 1.5, h = w * img.h / img.w;
    const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ map: tex('assets/' + n + '.webp'), transparent: true, alphaTest: .3 })); m.position.set(t.x * U, 1.05 + h / 2, t.y * U + .03); statics.add(m);
    if (!t.n) fires.push({ x: t.x * U, y: 1.9, z: t.y * U + .45, col: G.lc, pow: 24, seed: t.x }); }
  R.need = ['skel', HERO[G.cls] ? HERO[G.cls][0] : 'knight'];
  for (const n of G.foes) { const f = FOE[n]; if (f && !R.need.includes(f[0])) R.need.push(f[0]); }
  for (const n of R.need) loadModel(n).then(check);
  for (const n of ['p_crate', 'p_statue', 'p_chest']) loadModel(n);
  check();
};
function buildProp(o) {
  const d = G.PDEF[o.n]; if (!d || o.n === 'n_pillar' || o.n === 'n_stump') return null; const k = o.k || 1, x = o.x * U, z = o.y * U; let m = null;
  const model = { n_crate: ['p_crate', .95], n_statue: ['p_statue', 2.7], d_chest: ['p_chest', .8] }[o.n];
  if (model && models[model[0]] && models[model[0]].ok) { const M = models[model[0]]; m = M.scene.clone(true); const s = model[1] * k / M.h; m.scale.setScalar(s); m.position.set(x, -M.minY * s, z); m.rotation.y = o.n === 'd_chest' ? Math.PI : (o.x * 7 % 6); m.traverse(c => { if (c.isMesh) { c.castShadow = true; c.receiveShadow = true; c.frustumCulled = true; } }); }
  else { const img = G.SPR[o.n]; if (!img) return null; const w = d.w * k * U, h = w * img.h / img.w, t = tex('assets/' + o.n + '.webp');
    if (d.flat) { m = new THREE.Mesh(new THREE.PlaneGeometry(w, h / K), new THREE.MeshLambertMaterial({ map: t, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2 })); m.rotation.x = -Math.PI / 2; m.position.set(x, .012, z); m.receiveShadow = true; }
    else { const py = d.py === undefined ? .9 : d.py, mat = d.light ? new THREE.MeshBasicMaterial({ map: t, transparent: true, alphaTest: .35 }) : new THREE.MeshLambertMaterial({ map: t, transparent: true, alphaTest: .35 });
      /* gemalte Requisite: steht als Tafel zur Kamera gedreht, ihr Fußpunkt genau auf dem Boden */
      const g = new THREE.PlaneGeometry(w, h); g.translate(0, h * (py - .5), 0); m = new THREE.Mesh(g, mat); m.rotation.x = -(Math.PI / 2 - EL); m.position.set(x, 0, z); } }
  if (d.light) fires.push({ x, y: 1.0, z, col: d.lc || '#ff9a3c', pow: 24, seed: o.x, prop: o });
  m.userData.n = o.n; statics.add(m); return m;
}

/* Figur zurücklegen: fällt ein Gegner, übernimmt sein Körper am Boden eine schon vorhandene Figur – kein Neuanlegen mitten im Kampf */
function release(e) { e.root.visible = false; e.mixer.stopAllAction(); e.cur = e.prev = null; e.fade = 1; (pool[e.sig] = pool[e.sig] || []).push(e); }
R.off = function () { if (R.on && cv) { cv.style.display = 'none'; R.on = false; } };
/* ein Bild zeichnen. st: Kamera, Maßstab, Held, Gegner, Gefallene */
R.frame = function (st) {
  if (!R.ready) return false;
  if (!R.on) { cv.style.display = 'block'; R.on = true; lastT = 0; }
  const LV = R.lv, now = performance.now(), t = (now - T0) / 1000, dt = st.dt === undefined ? .016 : st.dt;
  /* Auflösung: gedeckelt je Grafikstufe; fällt die Bildrate, wird die 3D-Fläche schrittweise kleiner gerechnet (und wieder größer, wenn Luft ist) */
  if (lastT && !st.paused) { const ms = Math.min(100, now - lastT); ema += (ms - ema) * .08;
    if (ema > 19.5) { fast = 0; if (++slow > 40 && R.dyn > .5) { R.dyn = Math.max(.5, R.dyn - .1); slow = 0; } } else if (ema < 17.4) { slow = 0; if (++fast > 240 && R.dyn < 1) { R.dyn = Math.min(1, R.dyn + .05); fast = 0; } } else { slow = Math.max(0, slow - 1); fast = 0; } }
  lastT = now;
  const cap = MAXLONG[st.gfx] || 1300, q = Math.min(1, cap / Math.max(st.W, st.H)) * R.dyn, W = Math.max(64, Math.round(st.W * q)), H = Math.max(64, Math.round(st.H * q));
  if (cv.width !== W || cv.height !== H) renderer.setSize(W, H, false);
  // Kamera: Bildmitte = Kamerapunkt des Spiels (samt Erschütterung)
  const hwm = st.W / 2 / st.S * U, hhm = st.H / 2 / st.S * U, tx = (st.cx - st.sx / st.S) * U, tz = (st.cy - st.sy / st.S / K) * U;
  camera.left = -hwm; camera.right = hwm; camera.top = hhm; camera.bottom = -hhm; camera.updateProjectionMatrix();
  camera.position.set(tx, Math.sin(EL) * 60, tz + Math.cos(EL) * 60); camera.lookAt(tx, 0, tz);
  // Schatten nur für den sichtbaren Ausschnitt rechnen
  const half = Math.ceil(Math.max(hwm, hhm / K) + 3.5); if (half !== shHalf) { shHalf = half; const sc = moon.shadow.camera; sc.left = -half; sc.right = half; sc.top = half; sc.bottom = -half; sc.updateProjectionMatrix(); }
  moon.position.set(tx - 9, 16, tz + 7); moon.target.position.set(tx, 0, tz); moon.target.updateMatrixWorld();
  // Requisiten nachführen (zerschlagene Kisten verschwinden, geöffnete Truhen wechseln ihr Bild)
  if (R.propN !== LV.props.length || R.propLv !== LV) { const live = new Set(LV.props); for (const [o, m] of propMesh) if (!live.has(o)) { if (m) statics.remove(m); propMesh.delete(o); fires = fires.filter(f => f.prop !== o); } R.propN = LV.props.length; R.propLv = LV;
    for (const o of LV.props) { const m = propMesh.get(o); if (m === undefined) propMesh.set(o, buildProp(o)); } }
  if ((R.tick = (R.tick || 0) + 1) % 20 === 0) for (const [o, m] of propMesh) if (m && m.userData.n !== o.n) { statics.remove(m); fires = fires.filter(f => f.prop !== o); propMesh.set(o, buildProp(o)); }
  // Figuren: nur was im Bild (plus Rand) steht, wird angelegt, bewegt und gezeichnet
  const seen = new Set(), vx = (hwm + 2.5) / U, vy = (hhm / K + 3.5) / U; let figs = 0;
  const put = (key, s, isHero) => {
    let e = ents.get(key);
    if (!isHero && (Math.abs(s.x - st.cx) > vx || Math.abs(s.y - st.cy) > vy)) { if (e) { e.root.visible = false; seen.add(key); } return; }
    const def = isHero ? HERO[s.cls] || HERO.ritter : FOE[s.spr] || FOE.skel;
    if (!models[def[0]]) loadModel(def[0]);
    const mdl = models[def[0]].ok ? def[0] : 'skel', want = mdl + '|' + (s.wtype || '') + '|' + (s.tint || '');
    if (e && e.sig !== want) { release(e); ents.delete(key); e = null; }
    if (!e) { const free = pool[want]; e = free && free.length ? free.pop() : makeEnt(mdl, HEIGHT[def[0]] || 1.8, s.wtype, s.tint); if (!e) return; e.sig = want; ents.set(key, e); }
    seen.add(key); figs++; e.root.visible = s.alpha !== 0; e.root.position.set(s.x * U, (s.hov || 0) * U, s.y * U); e.root.rotation.y = Math.PI / 2 - s.face; e.root.scale.setScalar(s.sc || 1);
    pose(e, s.an, s.u, s.loop, def[1], t + (s.x % 7), dt);
  };
  if (st.hero) put('hero', st.hero, true);
  for (const f of st.foes) put(f.key, f, false);
  for (const [key, e] of ents) if (!seen.has(key)) { release(e); ents.delete(key); }
  // Licht: die nächsten Feuer leuchten wirklich, mit Flackern
  const hx = st.hero ? st.hero.x * U : tx, hz = st.hero ? st.hero.y * U : tz; heroLight.position.set(hx, 2.2, hz + .6);
  if (R.tick % 10 === 1) fires.sort((a, b) => (a.x - hx) ** 2 + (a.z - hz) ** 2 - (b.x - hx) ** 2 - (b.z - hz) ** 2);
  for (let i = 0; i < lightPool.length; i++) { const l = lightPool[i], f = fires[i]; if (!f || (f.x - hx) ** 2 + (f.z - hz) ** 2 > 330) { l.intensity = 0; continue; } l.position.set(f.x, f.y, f.z); l.color.set(f.col).lerp(WHITE, .3); l.intensity = f.pow * (1 + .16 * Math.sin(t * 9 + f.seed) + .08 * Math.sin(t * 23 + f.seed * 1.7)); }
  if (!R.compiled) { R.compiled = true; try { renderer.compile(scene, camera); } catch (x) {} }   // Programme für die Grafikkarte einmal vorab übersetzen: kein Stocken beim ersten Auftauchen
  renderer.render(scene, camera);
  if (R.tick % 30 === 0) R.info = W + '×' + H + ' · ' + figs + ' Figuren · ' + ema.toFixed(1) + ' ms' + (R.dyn < 1 ? ' · Auflösung ' + Math.round(R.dyn * 100) + ' %' : '');
  return true;
};
R.stats = () => renderer ? { breite: cv.width, hoehe: cv.height, aufrufe: renderer.info.render.calls, dreiecke: renderer.info.render.triangles, figuren: [...ents.values()].filter(e => e.root.visible).length, angelegt: ents.size } : null;
window.R3D = R;
