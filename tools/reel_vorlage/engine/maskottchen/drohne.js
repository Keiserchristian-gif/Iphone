// Maskottchen "drohne": kleine orange FPV-Drohne (eigenes Maskottchen, Quad von oben mit vier drehenden Rotoren).
// Schnittstelle (fuer jedes Maskottchen): setzt die Globals droneG (Gruppe, wird bewegt), dBody (Koerper, fuer die
// Markierungs-Pruefung per getBoundingClientRect), rotors [{bl, d, k}] (drehende Teile, darf leer sein), trail [] (Spurlinien, darf leer sein).
const droneG = G(illu, {id: 'drone'});
const dsh = ell(droneG, 6, 30, 22, 7, 'ln', {}); dsh.style.fill = 'rgba(0,0,0,.35)'; dsh.style.stroke = 'none';
const dBody = G(droneG, {class: 'glowa'});
const rotors = [];
[[-20, -16, 1], [20, -16, -1], [-20, 16, -1], [20, 16, 1]].forEach(([x, y, d], i) => {
  line(dBody, 0, 0, x * 0.9, y * 0.9, 'ln', {}).setAttribute('style', 'stroke:#a8431a;stroke-width:3;');
  const rg = G(dBody); rg.setAttribute('transform', `translate(${x} ${y})`);
  const disc = circ(rg, 0, 0, 11.5, 'ln', {}); disc.setAttribute('style', 'fill:rgba(255,120,60,.16);stroke:rgba(255,150,100,.55);stroke-width:1.1;');
  const bl = G(rg); line(bl, -11, 0, 11, 0, 'ln', {}).setAttribute('style', 'stroke:#fff;stroke-width:1.8;opacity:.92;'); line(bl, 0, -11, 0, 11, 'ln', {}).setAttribute('style', 'stroke:#fff;stroke-width:1.2;opacity:.25;');
  circ(rg, 0, 0, 2.2, 'ln', {}).setAttribute('style', 'fill:#2a1a14;stroke:none;');
  rotors.push({bl, d, k: 880 + i * 57});
});
const bodyR = rect(dBody, -8.5, -13, 17, 27, 6, 'ln', {}); bodyR.setAttribute('style', 'fill:#ff6a2b;stroke:#ffc2a3;stroke-width:1.6;');
rect(dBody, -5.5, -3, 11, 11, 3, 'ln', {}).setAttribute('style', 'fill:#c8481a;stroke:none;');
const cam = circ(dBody, 0, -11, 4.2, 'ln', {}); cam.setAttribute('style', 'fill:#14100e;stroke:#fff;stroke-width:1.4;');
circ(dBody, -1.3, -12.3, 1.1, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;');
circ(dBody, -4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#fff;stroke:none;'); circ(dBody, 4, 11.5, 1.5, 'ln', {}).setAttribute('style', 'fill:#ff3b3b;stroke:none;');
const trail = []; for (let i = 0; i < 14; i++) trail.push(el('line', {stroke: '#ff6a2b', 'stroke-width': 3, 'stroke-linecap': 'round', opacity: 0}, illu));
