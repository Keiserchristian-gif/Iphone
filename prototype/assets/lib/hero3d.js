/* Held live in 3D (Test, zuerst nur der Krieger).
   Statt fertiger Bilder wird die Figur in jedem Moment neu gerechnet: Rüstungsteile hängen an den Knochen,
   die Waffe sitzt immer in der Hand. Das Ergebnis wird als Bild in die gemalte 2D-Welt gezeichnet,
   genau dort und genau so groß wie vorher die fertigen Bilder (gleiche Kamera: ohne Perspektive, 50 Grad von oben). */
import * as THREE from './three.module.min.js';
import { GLTFLoader } from './GLTFLoader.js';
import { RoomEnvironment } from './RoomEnvironment.js';

const S = { ready: false, err: null, info: '', busy: false };
const loader = new GLTFLoader(), V = () => new THREE.Vector3();
const WIN = { atk: [.5, .96], atk2: [.9, 1.5], slam: [.95, 1.7], spin: [.36, 1.22], cast: [1.2, 2.4], roll: [.3, 1.45], leap: [1.62, 2.66], hit: [.15, .8], s_die: [1.3, 2.6], block: [.3, 1.55] };
/* Farbe je Seltenheit wie bei den gemalten Teilen: [Farbton, Sättigung, Helligkeit] */
/* Körperfarbe je Seltenheit der Brustrüstung wie bei den fertigen Bildern: [Farbton, Sättigung×, Helligkeit×, Stahl r, g, b] */
const BODY = { n: [38, .35, 1.15, .62, .48, .36], 0: [0, .06, .85, .70, .70, .73], 1: [125, .9, .95, 1, 1, 1], 2: [215, .95, 1.05, 1.04, 1.1, 1.22], 3: [275, .9, 1, .8, .72, .98], 4: [42, 1, 1.3, 1.32, 1.04, .52], 5: [0, 1.05, 1.05, .4, .34, .38], 6: [172, 1.0, 1.1, .84, 1.02, 1.05] };
const HSV = 'vec3 r2h(vec3 c){vec4 K=vec4(0.,-1./3.,2./3.,-1.);vec4 p=mix(vec4(c.bg,K.wz),vec4(c.gb,K.xy),step(c.b,c.g));vec4 q=mix(vec4(p.xyw,c.r),vec4(c.r,p.yzx),step(p.x,c.r));float d=q.x-min(q.w,q.y);return vec3(abs(q.z+(q.w-q.y)/(6.*d+1e-10)),d/(q.x+1e-10),q.x);}\nvec3 h2r(vec3 c){vec4 K=vec4(1.,2./3.,1./3.,3.);vec3 p=abs(fract(c.xxx+K.xyz)*6.-K.www);return c.z*mix(K.xxx,clamp(p-K.xxx,0.,1.),c.y);}\n';
const TIER = { 1: [125, .42, 1.0], 2: [212, .48, 1.05], 3: [278, .45, 1.0], 4: [43, .62, 1.18], 5: [356, .62, .52], 6: [172, .62, 1.12] };
const F = 4.0, EL = 50 * Math.PI / 180, TY = .9;   // Bildausschnitt in Metern, Kamerawinkel, Blickhöhe (Hüfte)
let G = null, renderer, scene, cam, K, root, mixer, B = {}, rest = null, clips = {}, specs = null, bodyMeshes = [];
const acts = {}; let cur = null, prev = null, fade = 1;
const PIECES = {};   // 'boot_s' -> { holders, tier }
const WPN = [{ mesh: null, name: '' }, { mesh: null, name: '' }];

const wp = n => B[n].getWorldPosition(V());

S.init = async function (opts) {
  if (renderer || S.err || S.busy) return; S.busy = true; G = opts;
  try {
    const cv = document.createElement('canvas'); cv.width = cv.height = 64; S.cv = cv;
    renderer = new THREE.WebGLRenderer({ canvas: cv, antialias: true, alpha: true, preserveDrawingBuffer: true, powerPreference: 'high-performance' });
    renderer.setClearColor(0, 0); renderer.outputColorSpace = THREE.SRGBColorSpace; renderer.toneMapping = THREE.ACESFilmicToneMapping; renderer.toneMappingExposure = .95;
    scene = new THREE.Scene();
    scene.environment = new THREE.PMREMGenerator(renderer).fromScene(new RoomEnvironment(), .04).texture; scene.environmentIntensity = .28;
    const sun = new THREE.DirectionalLight(0xffdcaa, 3.0); sun.position.set(-3, 4.2, 2.2); scene.add(sun);
    const rim = new THREE.DirectionalLight(0xffb87a, 1.4); rim.position.set(3, 2, -3); scene.add(rim);
    scene.add(new THREE.HemisphereLight(0x9eb8ff, 0x4d3d29, .55));
    cam = new THREE.OrthographicCamera(-F / 2, F / 2, F / 2, -F / 2, .1, 60);
    cam.position.set(0, TY + Math.sin(EL) * 10, Math.cos(EL) * 10); cam.lookAt(0, TY, 0); cam.updateProjectionMatrix();
    const [g, a, sp] = await Promise.all([loader.loadAsync(G.ver('assets/m3d/knight_hd.glb')), loader.loadAsync(G.ver('assets/m3d/anims.glb')), fetch(G.ver('assets/m3d/h3d_ritter.json')).then(r => r.json())]);
    specs = sp; K = g.scene; root = new THREE.Group(); root.add(K); scene.add(root);
    K.traverse(o => { if (o.isBone) B[o.name] = o; if (o.isMesh) { o.frustumCulled = false; if (o.isSkinnedMesh) { bodyMeshes.push(o); o.material = bodyMat(o.material); } else o.visible = false; } });
    K.updateMatrixWorld(true); rest = {}; K.traverse(o => { if (o.isBone) rest[o.name] = [o.position.clone(), o.quaternion.clone(), o.scale.clone()]; });
    let hipsA = null; a.scene.traverse(o => { if (o.isBone && o.name === 'Hips') hipsA = o.position.length(); });
    const k = B.Hips.position.length() / Math.max(1e-6, hipsA || 1);
    for (const c of a.animations) { const cl = c.clone(); for (const tr of cl.tracks) if (/Hips\.position$/.test(tr.name)) for (let i = 0; i < tr.values.length; i++) tr.values[i] *= k; clips[c.name] = cl; }
    mixer = new THREE.AnimationMixer(K);
    { const q = B.Spine02.getWorldQuaternion(new THREE.Quaternion()).invert(), fw = wp('LeftToeBase').sub(wp('LeftFoot')); fw.y = 0; fw.normalize();
      backL = { up: new THREE.Vector3(0, 1, 0).applyQuaternion(q), fw: fw.applyQuaternion(q) }; }
    S.ready = true;
  } catch (e) { S.err = e; console.warn('Held in 3D:', e); }
  S.busy = false;
};

function toRest() { for (const n in rest) { const b = B[n]; if (!b) continue; b.position.copy(rest[n][0]); b.quaternion.copy(rest[n][1]); b.scale.copy(rest[n][2]); } root.rotation.set(0, 0, 0); root.position.set(0, 0, 0); K.updateMatrixWorld(true); }

/* Färbt Stahl in der Farbe der Seltenheit, Gold bleibt (Mythisch: glühendes Rot), Leder bekommt einen Hauch Farbe.
   Gleiche Regeln wie bei den gemalten Teilen, nur direkt beim Zeichnen. */
function tintMat(m, r) {
  m.envMapIntensity = .28; if (!TIER[r]) return m; const t = TIER[r]; m = m.clone();
  m.onBeforeCompile = sh => {
    sh.uniforms.uT = { value: new THREE.Vector4(t[0] / 360, t[1], t[2], r) };
    sh.fragmentShader = 'uniform vec4 uT;\n' + HSV + sh.fragmentShader.replace('#include <map_fragment>', `#include <map_fragment>
      { vec3 sc = pow(max(diffuseColor.rgb, 0.), vec3(1. / 2.2)); vec3 h = r2h(sc); float hd = h.x * 360.; vec3 o = sc;
        bool gold = hd >= 28. && hd <= 62. && h.y > .35 && h.z > .42, leather = hd >= 5. && hd <= 45. && h.y > .3 && h.z <= .42;
        if (gold) { if (uT.w > 4.5) o = h2r(vec3(8. / 360., .9, clamp(h.z * 1.15 + .1, 0., 1.))); }
        else if (leather) { if (uT.w > 4.5) o = h2r(vec3(350. / 360., .5, h.z * .7)); else if (uT.w < 3.5) o = mix(sc, h2r(vec3(uT.x, .35, h.z)), .4); }
        else o = h2r(vec3(uT.x, clamp(uT.y * (.55 + .6 * (1. - h.y)), 0., 1.), clamp(h.z * uT.z, 0., 1.)));
        diffuseColor.rgb = pow(o, vec3(2.2)); }`);
  };
  m.customProgramCacheKey = () => 'tint' + r; return m;
}

/* Körper: Stahl bekommt den Stahlton der Stufe, roter Stoff die Stufenfarbe (wie build5.py recolor). Werte werden pro Bild gesetzt. */
const uBody = { a: { value: new THREE.Vector3() }, b: { value: new THREE.Vector3(1, 1, 1) } };
function bodyMat(m) {
  m = m.clone(); m.envMapIntensity = .28;
  m.onBeforeCompile = sh => {
    sh.uniforms.uBa = uBody.a; sh.uniforms.uBb = uBody.b;
    sh.fragmentShader = 'uniform vec3 uBa, uBb;\n' + HSV + sh.fragmentShader.replace('#include <map_fragment>', `#include <map_fragment>
      { vec3 sc = pow(max(diffuseColor.rgb, 0.), vec3(1. / 2.2)); vec3 h = r2h(sc); float hd = h.x * 360.; vec3 o = sc;
        if (h.y < .34) o = clamp(sc * uBb, 0., 1.);
        else if ((hd >= 338. || hd <= 18.) && h.y > .42 && h.z > .06) o = h2r(vec3(uBa.x, clamp(h.y * uBa.y, 0., 1.), clamp(h.z * uBa.z, 0., 1.)));
        diffuseColor.rgb = pow(o, vec3(2.2)); }`);
  };
  m.customProgramCacheKey = () => 'body'; return m;
}

/* Stiefel biegen sich mit: Schaft folgt dem Schienbein, Fuß dem Fuß, Spitze den Zehen (weiche Übergänge).
   Das Teil steht dabei in Ruhelage; daraus wird ein mit dem Skelett verbundenes Netz. */
function skinWeights(p, K, A, T, fw) {
  const d = A.clone().sub(K).normalize(), f = T.clone().sub(A).normalize(), ss = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
  const s = p.clone().sub(A).dot(d), q = p.clone().sub(A).dot(fw);
  const wf = Math.max(ss(-.06, .015, s), ss(.03, .085, q) * ss(-.12, -.04, s)), wt = ss(-.015, .04, p.clone().sub(T).dot(f)) * wf;
  return [1 - wf, wf - wt, wt];
}
function skinPiece(outer, sw) {
  const bones = [B[sw('LeftLeg')], B[sw('LeftFoot')], B[sw('LeftToeBase')]], K = wp(sw('LeftLeg')), A = wp(sw('LeftFoot')), T = wp(sw('LeftToeBase'));
  const fw = T.clone().sub(A); fw.y = 0; fw.normalize();
  const skel = new THREE.Skeleton(bones), hold = new THREE.Group(); outer.updateMatrixWorld(true); const meshes = []; outer.traverse(o => { if (o.isMesh) meshes.push(o); });
  for (const o of meshes) {
    const g = o.geometry.clone(); g.applyMatrix4(o.matrixWorld);
    if (o.matrixWorld.determinant() < 0) { if (g.index) { const ix = g.index.array; for (let i = 0; i < ix.length; i += 3) { const t = ix[i + 1]; ix[i + 1] = ix[i + 2]; ix[i + 2] = t; } } else { for (const n in g.attributes) { const at = g.attributes[n], is = at.itemSize, a = at.array; for (let i = 0; i < at.count; i += 3) for (let k = 0; k < is; k++) { const t = a[(i + 1) * is + k]; a[(i + 1) * is + k] = a[(i + 2) * is + k]; a[(i + 2) * is + k] = t; } } } }
    const pos = g.attributes.position, n = pos.count, si = new Uint16Array(n * 4), sw4 = new Float32Array(n * 4), v = V();
    for (let i = 0; i < n; i++) { v.fromBufferAttribute(pos, i); const w = skinWeights(v, K, A, T, fw); si.set([0, 1, 2, 0], i * 4); sw4.set([w[0], w[1], w[2], 0], i * 4); }
    g.setAttribute('skinIndex', new THREE.Uint16BufferAttribute(si, 4)); g.setAttribute('skinWeight', new THREE.Float32BufferAttribute(sw4, 4));
    const sm = new THREE.SkinnedMesh(g, o.material); sm.frustumCulled = false; sm.renderOrder = o.renderOrder; sm.bind(skel, new THREE.Matrix4()); hold.add(sm);
  }
  outer.parent && outer.parent.remove(outer); root.add(hold); return hold;
}
/* Fuß der Figur in Ruhelage vermessen (Ecken in Figur-Achsen rechts/oben/vorn, Meter): nur Punkte, die vor allem am Fuß/den Zehen hängen */
function footBox(side, right, upW, fwd) {
  const want = new Set([side === 'R' ? 'RightFoot' : 'LeftFoot', side === 'R' ? 'RightToeBase' : 'LeftToeBase']), lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9], v = V();
  for (const m of bodyMeshes) { const g = m.geometry, si = g.attributes.skinIndex, sw = g.attributes.skinWeight, bn = m.skeleton.bones; m.updateMatrixWorld(true); m.skeleton.update();
    for (let i = 0; i < g.attributes.position.count; i++) { let w = 0; for (let k = 0; k < 4; k++) if (want.has(bn[si.getComponent(i, k)].name)) w += sw.getComponent(i, k); if (w < .5) continue;
      m.getVertexPosition(i, v); v.applyMatrix4(m.matrixWorld); const c = [v.dot(right), v.dot(upW), v.dot(fwd)]; for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], c[k]); hi[k] = Math.max(hi[k], c[k]); } } }
  return { lo, hi };
}
/* Spitzenrichtung eines Stiefelmodells: von der Schaftmitte (oben) zur Mitte der Sohle (unten), waagerecht. Gibt den Winkel um y zurück, der die Spitze nach +z dreht. */
function toeYaw(M) {
  const M0 = M.clone(); M0.position.set(0, 0, 0); M0.updateMatrixWorld(true); const pts = [], v = V();
  M0.traverse(o => { if (o.isMesh) { const a = o.geometry.attributes.position; for (let i = 0; i < a.count; i += 3) pts.push(v.fromBufferAttribute(a, i).applyMatrix4(o.matrixWorld).clone()); } });
  let y0 = 1e9, y1 = -1e9; for (const p of pts) { y0 = Math.min(y0, p.y); y1 = Math.max(y1, p.y); } const H = y1 - y0;
  const cen = f => { const c = V(); let n = 0; for (const p of pts) if (f(p.y)) { c.add(p); n++; } return c.multiplyScalar(1 / Math.max(1, n)); };
  const lo = cen(y => y < y0 + .12 * H), hi = cen(y => y > y1 - .3 * H), d = lo.sub(hi);
  return -Math.atan2(d.x, d.z);
}
/* Teil in Ruhelage an den Knochen hängen: gleiche Regeln wie beim Rendern der Teile (tools/ruestung/lay.html) */
const depthMat = new THREE.MeshBasicMaterial({ colorWrite: false });
async function placePiece(key, spec, r) {
  const g = await loader.loadAsync(G.ver('assets/m3d/' + spec.glb)); const M = g.scene; toRest();
  M.traverse(o => { if (o.isMesh) { o.frustumCulled = false; o.material = [].concat(o.material).map(m => { m.side = THREE.FrontSide; return tintMat(m, r); }); if (o.material.length === 1) o.material = o.material[0]; } });
  const box = new THREE.Box3().setFromObject(M), size = box.getSize(V()), ctr = box.getCenter(V());
  const toe = wp('LeftToeBase'), foot = wp('LeftFoot'); const fwd = toe.clone().sub(foot); fwd.y = 0; fwd.normalize();
  const upW = new THREE.Vector3(0, 1, 0), right = new THREE.Vector3().crossVectors(fwd, upW).normalize(); const holders = [];
  for (const side of spec.side === 'C' ? ['C'] : ['L', 'R']) {
    const sw = n => side === 'R' ? n.replace(/^Left/, 'Right') : n;
    const A = wp(sw(spec.a)), Bp = wp(sw(spec.b)), L = A.distanceTo(Bp);
    const inner = new THREE.Group(); const Mc = side === 'R' ? M.clone(true) : M; Mc.position.copy(ctr).multiplyScalar(-1); inner.add(Mc);
    inner.rotation.set(spec.rx || 0, spec.fit ? toeYaw(M) : spec.ry || 0, spec.rz || 0);
    const dim = spec.dim === 'x' ? size.x : spec.dim === 'z' ? size.z : size.y; inner.scale.setScalar(spec.k * L / dim);
    let fitC = null;
    if (spec.fit) {   // Stiefel an den Fuß anpassen: Sohle auf Sohle, Spitze über die Zehen, etwas größer als der Fuß
      const fb = footBox(side, right, upW, fwd); inner.scale.setScalar(1); inner.updateMatrix();
      const bb = new THREE.Box3().setFromObject(Mc.clone()).applyMatrix4(inner.matrix);   // Modellachsen nach Drehung: x = Figur links, y = oben, z = vorn
      const len = fb.hi[2] - fb.lo[2], wid = fb.hi[0] - fb.lo[0], kk = Math.max(len * spec.fit[0] / (bb.max.z - bb.min.z), Math.min(len * spec.fit[0] * 1.15 / (bb.max.z - bb.min.z), wid * spec.fit[1] / (bb.max.x - bb.min.x)));
      inner.scale.setScalar(kk);
      const bc = bb.getCenter(V()).multiplyScalar(kk), sole = fb.lo[1] - (spec.fit[2] || .004), toe = fb.hi[2] + len * (spec.fit[3] || .04);
      // Mitte des Stiefels in Figur-Achsen: seitlich Fußmitte, unten an der Sohle, vorn an der Spitze
      fitC = right.clone().multiplyScalar((fb.lo[0] + fb.hi[0]) / 2).addScaledVector(upW, sole - bb.min.y * kk + 0 * bc.y).addScaledVector(fwd, toe - bb.max.z * kk);
    }
    const outer = new THREE.Group(); outer.add(inner);
    const basis = new THREE.Matrix4().makeBasis(right.clone().multiplyScalar(-1), upW, fwd);
    const c = fitC || A.clone().lerp(Bp, spec.at ?? .5).addScaledVector(fwd, (spec.fwd || 0) * L).addScaledVector(upW, (spec.up || 0) * L);
    if (!fitC) c.addScaledVector(right.clone().multiplyScalar(side === 'R' ? 1 : side === 'L' ? -1 : 0), (spec.out || 0) * L);
    if (side === 'R') basis.multiply(new THREE.Matrix4().makeScale(-1, 1, 1));
    outer.matrix.copy(new THREE.Matrix4().setPosition(c).multiply(basis)); outer.matrix.decompose(outer.position, outer.quaternion, outer.scale);
    scene.add(outer); outer.updateMatrixWorld(true);
    if (spec.plug) { const P0 = wp(sw(spec.a)).lerp(wp(sw(spec.b)), spec.plug[1] ?? .15), P1 = wp(sw(spec.b)), len = P0.distanceTo(P1);
      const cy = new THREE.Mesh(new THREE.CylinderGeometry(spec.plug[0] * L, spec.plug[0] * L, len, 16), depthMat); cy.renderOrder = -1; cy.frustumCulled = false;
      cy.position.copy(P0).lerp(P1, .5); cy.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), P1.clone().sub(P0).normalize()); scene.add(cy); cy.updateMatrixWorld(true); outer.attach(cy); }
    if (spec.skin) { holders.push(skinPiece(outer, sw)); continue; }
    B[sw(spec.bone)].attach(outer); holders.push(outer);
  }
  return holders;
}

/* Ausrüstung abgleichen: eq = { helm: [form, stufe] | null, sh, leg, boot } */
let eqSig = '', eqBusy = false;
async function syncEq(eq) {
  const sig = JSON.stringify(eq); if (sig === eqSig || eqBusy) return; eqBusy = true; eqSig = sig;
  try {
    for (const slot of ['helm', 'sh', 'leg', 'boot']) {
      const w = eq[slot], key = w ? slot + '_' + w[0] + w[1] : '';
      const old = PIECES[slot]; if (old && old.key === key) continue;
      if (old) { for (const h of old.holders) h.parent && h.parent.remove(h); delete PIECES[slot]; }
      if (!w) continue; const spec = specs[w[0]] && specs[w[0]][slot]; if (!spec) continue;
      const holders = await placePiece(key, spec, w[1]); PIECES[slot] = { key, holders };
    }
  } catch (e) { console.warn('Held in 3D, Rüstung:', e); }
  eqBusy = false; cur = prev = null;   // Bewegung neu ansetzen (Knochen standen kurz in Ruhelage)
}

/* Waffe: das gemalte Waffenbild auf einer Fläche, die genau entlang der Hand-Achse liegt und sich um diese Achse zur Kamera dreht. */
const texCache = {};
function wtex(name) { if (!texCache[name]) { const t = new THREE.TextureLoader().load(G.ver('assets/' + name + '.webp')); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; texCache[name] = t; } return texCache[name]; }
function weaponMesh(slot, w) {
  const s = WPN[slot]; if (!w) { if (s.mesh) s.mesh.visible = false; return null; }
  if (!s.mesh) { s.mesh = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), new THREE.MeshBasicMaterial({ transparent: true, alphaTest: .35, side: THREE.DoubleSide, depthWrite: true })); s.mesh.matrixAutoUpdate = false; s.mesh.frustumCulled = false; scene.add(s.mesh); }
  if (s.name !== w.name) { s.mesh.material.map = wtex(w.name); s.mesh.material.needsUpdate = true; s.name = w.name; }
  s.mesh.visible = true; return s.mesh;
}
const _m = new THREE.Matrix4(), _q = new THREE.Quaternion(), _p = V(), _s = V(), _ax = V(), _sd = V(), _n = V(), _y = V(), _c = V();
function placeWeapon(mesh, P, ax, sd, w, nrm) {
  _ax.copy(ax).normalize();
  if (nrm) _n.copy(nrm); else cam.getWorldDirection(_n).multiplyScalar(-1);
  _n.addScaledVector(_ax, -_n.dot(_ax)); if (_n.lengthSq() < 1e-6) _n.copy(sd).cross(_ax); _n.normalize();
  _y.crossVectors(_n, _ax).normalize(); if (_y.dot(sd) > 0) _y.multiplyScalar(-1);   // Bild-oben zeigt von der Schneide weg
  const L = w.len, h = L * w.dims[1] / w.dims[0] * 1.2;
  _c.copy(P).addScaledVector(_ax, L * (.5 - w.grip)).addScaledVector(_y, -h * (.5 - w.dims[2]));
  _m.makeBasis(_ax.clone().multiplyScalar(L), _y.clone().multiplyScalar(h), _n); _m.setPosition(_c); mesh.matrix.copy(_m); mesh.matrixWorld.copy(_m);
}
function inHand(mesh, hand, w) {   // Waffenachse: Hand-z, Schneide: Hand-x (wie beim Rendern der Spuren)
  hand.matrixWorld.decompose(_p, _q, _s);
  placeWeapon(mesh, _p, V().set(0, 0, 1).applyQuaternion(_q), V().set(1, 0, 0).applyQuaternion(_q), w);
}
/* Weggesteckt: schräg auf dem Rücken, folgt dem Oberkörper. Äxte/Hämmer mit dem Kopf nach oben, Klingen mit dem Griff über der Schulter. */
let backL = null;
function onBack(mesh, w, i) {
  const sp = B.Spine02; sp.matrixWorld.decompose(_p, _q, _s);
  const up = backL.up.clone().applyQuaternion(_q), fw = backL.fw.clone().applyQuaternion(_q), rt = V().crossVectors(fw, up).normalize();
  const sgn = i ? -1 : 1, heavy = /axe|mace|hammer/.test(w.type || '');
  const ax = up.clone().multiplyScalar(heavy ? .88 : -.88).addScaledVector(rt, (heavy ? -.47 : .47) * sgn);
  const P = _p.clone().addScaledVector(fw, -.2).addScaledVector(up, heavy ? -.28 : .3).addScaledVector(rt, .1 * sgn);
  placeWeapon(mesh, P, ax, rt.clone().multiplyScalar(sgn), w, fw.clone().multiplyScalar(-1));
}

/* Bewegung setzen, mit kurzer Überblendung (0,12 s) beim Wechsel */
function pose(an, u, loop, dt) {
  let name = an === 'die' ? 's_die' : an; if (!clips[name]) name = an === 'run' ? 'run' : loop ? 'idle' : 'atk';
  let a = acts[name]; if (!a) { a = acts[name] = mixer.clipAction(clips[name]); a.setLoop(THREE.LoopRepeat); }
  if (cur !== a) { if (prev && prev !== a) prev.stop(); if (prev === a) { prev = cur; fade = 1 - fade; } else { prev = cur; fade = prev ? 0 : 1; a.reset().play(); } cur = a; }
  if (fade < 1) { fade = Math.min(1, fade + dt / .12); if (fade >= 1 && prev) { prev.stop(); prev = null; } }
  a.setEffectiveWeight(prev ? fade : 1); if (prev) prev.setEffectiveWeight(1 - fade);
  const d = a.getClip().duration, w = WIN[name]; let t;
  if (w) t = w[0] + Math.max(0, Math.min(.999, loop ? u % 1 : u)) * (Math.min(w[1], d) - w[0]);
  else if (u < 0 && name === 'idle') { const ph = (performance.now() / 2400) % 1; t = .6 * (1 - Math.abs(2 * ph - 1)); }   // wie die fertigen Bilder: nur der ruhige Anfang, vor und zurück (die Aufnahme dreht sich später weg)
  else if (u < 0) t = (performance.now() / 1000) % d;
  else t = ((u % 1) + 1) % 1 * d;
  a.time = Math.min(d - 1e-3, t); mixer.update(0);
}

/* Ein Bild: o = { an, u, loop, face, eq, wpn: [rechts, links], sheath, ppm, ay, dt }; zeichnet auf c mit Fuß bei (x, y) und Maßstab k */
let lastT = 0;
S.draw = function (c, o, x, y, k) {
  if (!S.ready) return false;
  syncEq(o.eq); if (eqBusy) return false;
  const now = performance.now(), dt = Math.min(.1, lastT ? (now - lastT) / 1000 : 0); lastT = now;
  pose(o.an, o.u, o.loop, dt);
  const bt = BODY[o.body] || BODY.n; uBody.a.value.set(bt[0] / 360, bt[1], bt[2]); uBody.b.value.set(bt[3], bt[4], bt[5]);
  root.position.set(0, 0, 0); root.rotation.set(0, Math.PI / 2 - o.face, 0); root.updateMatrixWorld(true);
  const h = wp('Hips'); root.position.x = -h.x; root.position.z = -h.z; root.updateMatrixWorld(true);
  const hands = [B.RightHand, B.LeftHand];
  for (let i = 0; i < 2; i++) { const w = o.wpn[i], m = weaponMesh(i, w); if (m) { if (o.sheath) onBack(m, w, i); else inHand(m, hands[i], w); } }
  const px = Math.max(64, Math.min(o.max || 720, Math.round(F * o.ppm * k)));
  if (S.cv.width !== px) { renderer.setSize(px, px, false); }
  renderer.render(scene, cam);
  const sz = F * o.ppm * k, cx = x, cy = y - o.ay * k;
  c.drawImage(S.cv, cx - sz / 2, cy - sz / 2, sz, sz);
  S.info = px + 'px'; return true;
};
window.H3D = S;
export default S;
