// Maskottchen "kugel": kleine leuchtende Kugel mit Auge (Beispiel fuer ein ausgetauschtes Maskottchen; gleiche Schnittstelle wie drohne.js).
const droneG = G(illu, {id: 'drone'});
const dsh = ell(droneG, 4, 26, 16, 5, 'ln', {}); dsh.style.fill = 'rgba(0,0,0,.35)'; dsh.style.stroke = 'none';
const dBody = G(droneG, {class: 'glowa'});
const rotors = [];
circ(dBody, 0, 0, 17, 'ln', {}).setAttribute('style', 'fill:#ff6a2b;stroke:#ffc2a3;stroke-width:1.6;');
circ(dBody, 0, 0, 11, 'ln', {}).setAttribute('style', 'fill:#14100e;stroke:#fff;stroke-width:1.4;');
const pup = circ(dBody, 0, 0, 4.5, 'ln', {}); pup.setAttribute('style', 'fill:#fff;stroke:none;');
line(dBody, 0, -17, 0, -26, 'ln', {}).setAttribute('style', 'stroke:#ffc2a3;stroke-width:2;');
circ(dBody, 0, -28, 3, 'ln', {}).setAttribute('style', 'fill:#ff3b3b;stroke:none;');
rotors.push({bl: G(dBody), d: 1, k: 0});
const trail = []; for (let i = 0; i < 14; i++) trail.push(el('line', {stroke: '#ff6a2b', 'stroke-width': 3, 'stroke-linecap': 'round', opacity: 0}, illu));
