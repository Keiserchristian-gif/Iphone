/* Verteilt die 38 Dungeons auf die vier neuen Welten: neue Namen, Gegner, Zwischengegner und Bosse.
   Stufe, Raumzahl, Schatzkammern, Bossstärke und Besonderheit bleiben je Platz gleich, damit Spielstände gültig bleiben.
   Aufruf: node levels.js <spieltest.html> */
const fs = require('fs'), F = process.argv[2];
let src = fs.readFileSync(F, 'utf8');
const a = src.indexOf('const LEVELS = ['), b = src.indexOf('\n];', a) + 3;
const OLD = eval(src.slice(a + 15, b - 1));

/* Welt: b = Thema, z = Akt, el = Element der Bosse */
const W = { K: { b: 9, z: 0, el: 'fire' }, G: { b: 10, z: 1, el: 'poison' }, H: { b: 11, z: 2, el: 'frost' }, S: { b: 12, z: 3, el: 'fire' } };
/* [Welt, Name, Gegner, Zwischengegner, Art, Boss, Figur, Diener] */
const T = [
  ['K', 'Vorhof der Asche', ['runner', 'runner', 'skel', 'ghoul'], null, null, 'Kerkervogt Brann', 'skel', 'runner'],
  ['K', 'Eingestürzte Sakristei', ['skel', 'runner', 'archer', 'skel'], 'Glöckner Aldo', 'archer', 'Wächter der Pforte', 'dknight', 'skel'],
  ['K', 'Knochenkapelle', ['skel', 'ghoul', 'runner', 'archer', 'ghoul'], 'Rudelführer Krax', 'ghoul', 'Der Beinhausschlächter', 'ogre', 'ghoul'],
  ['K', 'Kreuzgang der Stille', ['skel', 'necro', 'dknight', 'runner', 'archer'], 'Kerkermeister Dolch', 'dknight', 'Bruder Vhalen', 'necro', 'skel'],
  ['K', 'Halle der Büßer', ['skel', 'necro', 'guard', 'archer', 'runner', 'ghoul'], 'Geißler Ruun', 'guard', 'Inquisitor Moragh', 'necro2', 'skel'],
  ['K', 'Glockenturm', ['archer', 'sniper', 'guard', 'skel', 'bomber'], 'Turmwache Hrom', 'sniper', 'Der Glöckner', 'dknight', 'archer'],
  ['K', 'Chor der Toten', ['shade', 'necro', 'guard', 'runner', 'bloodmage'], 'Vorsänger Ebbe', 'necro', 'Kantor Seraphus', 'necro', 'shade'],
  ['K', 'Reliquienkammer', ['guard', 'dknight', 'bloodmage', 'shade', 'archer'], 'Schreinwächter Ost', 'dknight', 'Reliquienhüter Adal', 'dknight3', 'guard'],
  ['K', 'Krypta unter dem Altar', ['skel', 'guard', 'necro', 'shade', 'bomber', 'sniper'], 'Totengräber Pell', 'guard', 'Die Bleiche Äbtissin', 'necro2', 'skel'],
  ['K', 'Herz der Kathedrale', ['guard', 'dknight', 'bloodmage', 'shade', 'necro', 'sniper'], 'Prior Vasch', 'bloodmage', 'Der Aschenprior', 'necro2', 'guard'],
  ['G', 'Flutpforte', ['ghoul', 'slime', 'skel', 'slime', 'archer'], 'Schleusenwärter Grell', 'ogre', 'Der Ertränker', 'ogre', 'slime'],
  ['G', 'Wurzelgänge', ['ghoul', 'ghoul', 'slime', 'shaman', 'runner'], 'Wurzelwächter Thorn', 'ghoul', 'Der Wurzelfresser', 'ghoul', 'ghoul'],
  ['G', 'Versunkene Grabkammern', ['skel', 'dknight', 'shaman', 'guard', 'archer'], 'Glöckner Harm', 'dknight', 'Gruftritter Hadrek', 'dknight', 'skel'],
  ['G', 'Sporenhalle', ['slime', 'ghoul', 'shaman', 'bomber', 'slime'], 'Sporenhüter Mykel', 'shaman', 'Der Sporenkönig', 'slime', 'slime'],
  ['G', 'Gebeinsee', ['archer', 'sniper', 'ghoul', 'shaman', 'skel'], 'Zöllner Rikk', 'sniper', 'Fährmann Styr', 'archer2', 'runner'],
  ['G', 'Kammer der Ertrunkenen', ['ghoul', 'shaman', 'slime', 'necro', 'dknight'], 'Kesselmeisterin Brunna', 'shaman', 'Wasserhexe Ysolde', 'necro4', 'ghoul'],
  ['G', 'Schlammtiefen', ['slime', 'ogre', 'ghoul', 'bomber', 'shaman'], 'Der Schlinger', 'ogre', 'Sumpfkoloss Brakk', 'ogre', 'slime'],
  ['G', 'Moderkapelle', ['dknight', 'guard', 'shaman', 'sniper', 'necro'], 'Küster Wenzel', 'guard', 'Abt Morten', 'dknight', 'skel'],
  ['G', 'Gruft der Fürsten', ['guard', 'necro', 'ghoul', 'sniper', 'ogre', 'shaman'], 'Balsamierer Zet', 'necro', 'Grabfürst Kemosir', 'necro2', 'guard'],
  ['G', 'Thron der Äbtissin', ['dknight', 'shaman', 'ogre', 'ghoul', 'sniper', 'slime'], 'Schwester Morwen', 'shaman', 'Die Ertrunkene Äbtissin', 'necro4', 'ghoul'],
  ['H', 'Friedhofstor', ['skel', 'runner', 'frostghoul', 'archer', 'runner'], 'Totengräber Wulf', 'skel', 'Torhüter Galm', 'dknight', 'runner'],
  ['H', 'Galgenhügel', ['skel', 'archer', 'sniper', 'frostghoul', 'bomber'], 'Strickdreher Jost', 'sniper', 'Henker Orlok', 'skel', 'runner'],
  ['H', 'Nebelpfad', ['frostmage', 'frostskull', 'frostghoul', 'iceslime', 'shade'], 'Weberin Ylsa', 'frostmage', 'Nebelweberin Ilva', 'necro3', 'frostskull'],
  ['H', 'Rabenwald', ['frostghoul', 'frostghoul', 'archer', 'shade', 'frostskull'], 'Leitbestie Varg', 'frostghoul', 'Reißer Fenn', 'ghoul2', 'frostghoul'],
  ['H', 'Gräberfeld', ['golem', 'skel', 'iceslime', 'bomber', 'frostghoul'], 'Aufseher Grimbart', 'golem', 'Der Gräberkoloss', 'ogre2', 'skel'],
  ['H', 'Mausoleum der Vergessenen', ['necro', 'frostmage', 'shade', 'guard', 'sniper'], 'Bibliothekar Quill', 'necro', 'Archivar Noctis', 'necro3', 'shade'],
  ['H', 'Irrlichtmoor', ['frostskull', 'iceslime', 'frostghoul', 'shade', 'frostmage'], 'Lichtfänger Krys', 'frostmage', 'Die Irrlichtmutter', 'necro3', 'frostskull'],
  ['H', 'Kapelle im Hain', ['sniper', 'archer', 'dknight', 'frostmage', 'frostskull'], 'Glockenwächter Ragn', 'sniper', 'Sturmrufer Hald', 'archer2', 'sniper'],
  ['H', 'Dornenkreis', ['shade', 'frostmage', 'golem', 'frostghoul', 'sniper', 'frostskull'], 'Dornenhüterin Nesa', 'frostmage', 'Lysara, Herrin der Dornen', 'necro4', 'shade'],
  ['S', 'Alte Schmiede', ['skull', 'fireslime', 'bomber', 'skel', 'magma'], 'Schürer Kol', 'magma', 'Schmiedemeister Volkar', 'ogre3', 'fireslime'],
  ['S', 'Schlackenstollen', ['golem', 'bomber', 'fireslime', 'skel', 'skull'], 'Stollenwart Brask', 'golem', 'Der Stollenkoloss', 'ogre2', 'bomber'],
  ['S', 'Glutrinne', ['magma', 'fireslime', 'bloodmage', 'skull', 'bomber', 'sniper'], 'Aschenläufer Cinn', 'magma', 'Glutpriester Azhur', 'necro2', 'skull'],
  ['S', 'Kettenhalle', ['sknight', 'bomber', 'skull', 'bloodmage', 'sknight'], 'Kettenmeister Dorn', 'sknight', 'Kerkerherr Vesper', 'dknight2', 'sknight'],
  ['S', 'Aschefelder', ['magma', 'fireslime', 'bloodmage', 'skull', 'bomber', 'sniper'], 'Funkenläufer Ash', 'magma', 'Aschenfürst Karzul', 'ogre3', 'skull'],
  ['S', 'Feuerbrücken', ['shade', 'sknight', 'sniper', 'skull', 'bloodmage'], 'Brückenwart Ivo', 'sknight', 'Der Brückenhüter', 'dknight2', 'shade'],
  ['S', 'Amboss der Seelen', ['sknight', 'magma', 'bloodmage', 'bomber', 'golem'], 'Hammerknecht Rurik', 'sknight', 'Seelenschmied Vorn', 'dknight2', 'sknight'],
  ['S', 'Brennende Tiefe', ['shade', 'sknight', 'magma', 'bloodmage', 'golem', 'bomber'], 'Funkenwandler Ix', 'shade', 'Verschlinger Ghor', 'ogre2', 'shade'],
  ['S', 'Thron aus Schlacke', ['sknight', 'shade', 'bloodmage', 'magma', 'sniper', 'golem', 'bomber'], 'Herold der Glut', 'sknight', 'Schlackenfürst Morgrath', 'ogre3', 'sknight']
];
if (T.length !== OLD.length) throw new Error('Anzahl passt nicht: ' + T.length + ' statt ' + OLD.length);

const base = s => s.replace(/\d+$/, '');
const WAFFE = { skel: ['w_axe3', 'axe', 1.15], dknight: ['w_sword3', 'sword', 1.15], necro: ['w_nstaff', 'staff', 1.1], ogre: ['w_club', 'axe', 1.6], archer: ['w_bow', 'bow', 1.25], ghoul: null, slime: null };
const GROESSE = { skel: 1.9, dknight: 1.8, necro: 1.75, ogre: 1.5, archer: 1.85, ghoul: 2.3, slime: 3 };
/* Fähigkeiten je Bossfigur, in der Reihenfolge, in der sie mit steigender Stufe dazukommen; E = Element der Welt */
const KIT = { skel: ['cleave', 'slam', 'charge', 'E', 'blink', 'summon', 'meteor'], dknight: ['cleave', 'charge', 'slam', 'E', 'nova', 'summon', 'volley'],
  necro: ['nova', 'summon', 'E', 'meteor', 'blink', 'volley', 'fire'], ogre: ['slam', 'charge', 'E', 'meteor', 'bombs', 'summon', 'nova'],
  archer: ['volley', 'blink', 'bombs', 'E', 'summon', 'nova'], ghoul: ['charge', 'cleave', 'blink', 'E', 'summon'], slime: ['slam', 'E', 'charge', 'summon'] };

const NEU = T.map(([w, n, pool, mn, mk, bn, spr, sum], i) => {
  const o = OLD[i], Wd = W[w], bb = base(spr), k = Math.min(KIT[bb].length, 2 + Math.floor(i / 7));
  const kit = [...new Set(KIT[bb].slice(0, k).map(x => x === 'E' ? Wd.el : x))];
  const d = { n, b: Wd.b, z: Wd.z, lv: o.lv, rooms: o.rooms, side: o.side, bs: o.bs, pool };
  if (mn) d.mini = { n: mn, kind: mk };
  d.boss = { n: bn, spr, vs: o.boss.spr === spr ? o.boss.vs : GROESSE[bb], kit, sum, w: WAFFE[bb] };
  if (o.mod) d.mod = o.mod;
  if (o.lay) d.lay = o.lay;
  return d;
});
const lit = v => v === null ? 'null' : Array.isArray(v) ? '[' + v.map(lit).join(', ') + ']' : typeof v === 'object' ? '{ ' + Object.entries(v).map(([k, x]) => k + ': ' + lit(x)).join(', ') + ' }' : typeof v === 'string' ? "'" + v + "'" : String(v);
const out = 'const LEVELS = [\n' + NEU.map(lit).map(s => '  ' + s).join(',\n') + '\n];';
src = src.slice(0, a) + out + src.slice(b);
fs.writeFileSync(F, src);
console.log('Dungeons neu verteilt:', NEU.length);
