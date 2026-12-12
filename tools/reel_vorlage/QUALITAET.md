# Qualitätsprüfung (Pflicht vor jeder Abgabe)

1. Probelauf `quick`: Kontaktblatt ansehen (Titel lesbar, nichts abgeschnitten, Untertitel in der Zone, Maskottchen am Ziel).
2. Aussprache: `python3 engine/py/aussprache_pruefen.py <Ordner>`; Fachwörter mit Umschrift versehen. Die Erkennung ist unscharf und ersetzt das Anhören nicht.
3. Maskottchen: `node engine/drone_check.js --build <Ordner>/build` muss 0 Verstöße melden.
4. Endlauf `full`, mindestens 5 Einzelbilder in voller Größe ansehen (Anfang, Titelwechsel, Szenenmitte, Schluss).
5. Ton messen: Lautheit etwa -14 LUFS (ebur128 im Build-Log), True Peak unter -1 dBTP, keine Stille über 0,3 s an Nahtstellen.
6. Untertitel-Beginn gleich Sprachbeginn (Wortzeiten aus faster-whisper, Rückfall Silbenheuristik).
7. Ehrlich berichten: was nur gemessen, was gesehen, was nicht gehört wurde.
Zahlen und Fakten im Text nur, wenn sie belegt sind.
