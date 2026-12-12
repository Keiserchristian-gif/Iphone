#!/usr/bin/env python3
"""
docs/spielplaetze/LISTE.md from data/citydata/playgrounds.json (playgrounds.py): one row per playground with its equipment
by kind and where each fact comes from.

  playgrounds_list.py <citydata dir> <out.md>
"""
import json, sys
from collections import Counter, OrderedDict

NAMES = {
    'slide': 'Rutsche', 'swing': 'Schaukel', 'springy': 'Federwippe', 'sandpit': 'Sandkasten', 'seesaw': 'Wippe',
    'balance': 'Balancierbalken', 'roundabout': 'Karussell', 'tower': 'Spielturm', 'basin': 'Becken', 'mound': 'Sandbeet',
    'ringseat': 'Ringsitz', 'log': 'Holzstamm', 'stump': 'Stumpf', 'post': 'Pfosten', 'combo': 'Spielkombination',
    'nestswing': 'Nestschaukel', 'climbframe': 'Klettergerüst', 'netpyramid': 'Kletternetz', 'climbdome': 'Kletterkuppel',
    'springboard': 'Federbrett', 'playhouse': 'Spielhaus', 'tabletennis': 'Tischtennis', 'hoop': 'Basketballkorb', 'goal': 'Tor',
    'cableway': 'Seilbahn', 'bars': 'Reck', 'calisthenics': 'Calisthenics', 'speakingtube': 'Sprechrohr', 'musical': 'Klangspiel',
    'hill': 'Spielhügel', 'quarterpipe': 'Quarterpipe', 'funbox': 'Funbox', 'grindrail': 'Rail', 'bench': 'Bank', 'bin': 'Mülleimer',
    'picnic': 'Picknicktisch', 'gate': 'Tor im Zaun', 'sail': 'Sonnensegel', 'trampoline': 'Bodentrampolin',
}
FLOORS = {'pflaster': 'Pflaster', 'sand': 'Sand', 'erde': 'Erde', 'epdm': 'EPDM', 'gummi': 'Gummi rot', 'kies': 'Kies', 'rasen': 'Rasen',
          'asphalt': 'Asphalt', 'beton': 'Beton', 'kunstrasen': 'Kunstrasen', 'tartan': 'Tartan', 'fallschutz': 'Fallschutz dunkel', 'mulch': 'Mulch'}
SRC = OrderedDict([('osm', 'o'), ('luftbild', 'l'), ('foto', 'f'), ('geschaetzt', 'g')])


def main(cd, out):
    d = json.load(open(cd + '/playgrounds.json', encoding='utf-8'))
    pgs = sorted(d['playgrounds'], key=lambda g: int(g['id'][1:]))
    L = ['# Spielplätze im Spiel', '',
         'Erzeugt von `tools/citypipeline/playgrounds_list.py` aus `data/citydata/playgrounds.json` (Pipeline `playgrounds.py`,',
         'Angaben je Platz in `playgrounds_spec.json`). Karte: `karte.png`. Kartendaten © OpenStreetMap-Mitwirkende (ODbL),',
         'Luftbild LVermGeo RLP (DOP 20 cm, 2025, und `ortho.jpg`).', '',
         'Quellen je Gerät: **o** = OpenStreetMap (Lage und Art), **l** = Luftbild (Lage, Form; die Art ist eine Deutung),',
         '**f** = freies Foto, **g** = geschätzt. Die Zahl hinter dem Kürzel ist die Anzahl. Die Form jedes Geräts ist unser',
         'Modell (`Runtime/Game/PlaygroundGeo.cs`, `PlaygroundGeoKit.cs`), Maße nach üblichen Geräten.', '',
         '| Nr | Name | OSM | Fläche m² | Geräte (Quelle) | Untergrund | Startpunkt (x, z, Blick) | geschätzt / Hinweis |',
         '|---|---|---|---|---|---|---|---|']
    total = Counter(); srcs = Counter()
    for g in pgs:
        by = OrderedDict()
        for it in g['items']:
            by.setdefault(it['type'], Counter())[it['source']] += 1
            total[it['type']] += 1; srcs[it['source']] += 1
        parts = []
        for t, c in by.items():
            s = ' '.join('%s%d' % (SRC[k], c[k]) for k in SRC if c[k])
            parts.append('%d %s (%s)' % (sum(c.values()), NAMES.get(t, t), s))
        fl = Counter()
        for f in g['floors']:
            fl[f['kind']] += f['area']
        floors = ', '.join('%s %d' % (FLOORS.get(k, k), round(a)) for k, a in fl.most_common())
        est = sorted({NAMES.get(i['type'], i['type']) for i in g['items'] if i['source'] == 'geschaetzt'})
        estf = sorted({FLOORS.get(f['kind'], f['kind']) for f in g['floors'] if f['source'] == 'geschaetzt'})
        hint = []
        if est: hint.append('Geräte geschätzt: ' + ', '.join(est))
        if estf: hint.append('Boden geschätzt: ' + ', '.join(estf))
        if g.get('note'): hint.append(g['note'])
        yaw_est = sum(1 for i in g['items'] if i['yaw_source'] == 'geschaetzt')
        if yaw_est: hint.append('Richtung geschätzt bei %d' % yaw_est)
        if g['fences']: hint.append('Zaun %d Stück (%s)' % (len(g['fences']), g['fences'][0]['kind']))
        st = g['start']
        L.append('| %s | %s | %s | %d | %s | %s | %.1f, %.1f, %d° | %s |' % (
            g['id'], g['name'], g['osm'] or '–', g['area'], '; '.join(parts) or '–', floors, st[0], st[1], round(st[2]),
            '; '.join(hint) or '–'))
    L += ['', '**Summe:** %d Plätze, %d Geräte: %s.' % (len(pgs), sum(total.values()),
                                                       ', '.join('%d %s' % (n, NAMES.get(t, t)) for t, n in total.most_common())),
          'Quellen der Geräte: ' + ', '.join('%s %d' % (k, srcs[k]) for k in SRC) + '.', '',
          'Nicht gebaut: P4 Forum Mittelrhein (Spielecke im Untergeschoss des Einkaufszentrums, `level=-1`, innen);',
          'die Trittpfosten an der Löhrstraße (zwei OSM-Punkte, zu klein), der Fitnessparcours am Kartenrand (nichts zu sehen),',
          'Vereinssportplätze, Bouleplätze, Schulhöfe ohne Spielgeräte und die vielen verkehrsberuhigten Straßen (`living_street`).', '',
          'Startpunkte: Name wie in der Spalte Name (Plätze, die kein Spielplatz sind, behalten ihren Namen); 0,3 m über dem Boden,',
          'Blick auf die Mitte der Geräte. P1 behält seinen bisherigen Startpunkt „Spielplatz Wasserspielplatz“.',
          'Fotoansichten `sp_<Nr>_whoop` (0,8 m) und `sp_<Nr>_hoch` (schräg von oben) in `PhotoTour.cs`;',
          'Hindernisdateien `tools/film/whoop_line/out/hindernisse_<Nr>.json`.', '']
    open(out, 'w', encoding='utf-8').write('\n'.join(L))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
