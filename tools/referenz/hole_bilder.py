"""Lädt die Referenzfotos aus bilder.json von Wikimedia Commons (1280 px breit).

Aufruf:  python3 tools/referenz/hole_bilder.py <zielordner>
Die Fotos sind NUR Vorlage zum Ansehen. Sie stehen unter CC BY / CC BY-SA (siehe bilder.json) und
kommen weder ins Repo noch als Textur ins Spiel.
"""
import json, os, sys, time, urllib.parse, urllib.request

UA = {'User-Agent': 'fpv-sim-reference/1.0 (reference photo lookup)'}
API = 'https://commons.wikimedia.org/w/api.php?'


def get(url):
    err = None
    for i in range(5):
        try:
            return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=40).read()
        except Exception as e:  # 429 kommt vor: warten und noch einmal
            err = e
            time.sleep(6 + 6 * i)
    raise err


def main(out):
    here = os.path.dirname(os.path.abspath(__file__))
    bilder = json.load(open(os.path.join(here, 'bilder.json'), encoding='utf-8'))
    for b in bilder:
        ziel = os.path.join(out, b['ort'], b['datei'])
        if os.path.exists(ziel):
            continue
        os.makedirs(os.path.dirname(ziel), exist_ok=True)
        q = API + urllib.parse.urlencode({'action': 'query', 'titles': b['titel'], 'prop': 'imageinfo',
                                          'iiprop': 'url', 'iiurlwidth': 1280, 'format': 'json'})
        try:
            seiten = json.loads(get(q))['query']['pages']
            url = next(iter(seiten.values()))['imageinfo'][0]['thumburl']
            open(ziel, 'wb').write(get(url))
            print('ok  ', b['datei'])
        except Exception as e:
            print('FEHLT', b['datei'], e)
        time.sleep(1.5)


if __name__ == '__main__':
    main(sys.argv[1])
