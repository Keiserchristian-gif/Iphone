# Iphone
Iphone

## Spielen

**Echo der Tiefe** läuft im Browser (iPhone Safari im Querformat, auch am Desktop): <https://echo-der-tiefe.vercel.app>

Du bist die Dämonenjägerin mit zwei neongrünen Gleven und stellst dich am Grottenzugang zwei Krabbengruppen und einer Schlägerbande. Ist der letzte Gegner gefallen, erscheint „Der Strand ist gesäubert“. Stirbst du, stehst du nach 3 Sekunden am Startpunkt wieder auf und die Gegner sind zurückgesetzt.

### Steuerung

Action-Kampf wie in Runenmark: feste Kamera schräg von oben, kein Zielen per Antippen – Angriffe richten sich automatisch auf den nächsten Gegner vor dir.

| | Touch (iPhone) | Tastatur |
|---|---|---|
| Laufen | linke Bildschirmhälfte: Daumen setzen und ziehen (schwebender Joystick) | `W` `A` `S` `D` / Pfeiltasten |
| Glevenhieb (Grundangriff, gedrückt halten) | großer Knopf rechts unten oder irgendwo in die freie rechte Hälfte halten | Leertaste oder `J` halten |
| Schattensprung (Ausweichen) | Knopf rechts unten | `Shift` oder `K` |
| Klingenwirbel | Knopf rechts unten | `1` |
| Gleve werfen | Knopf rechts unten | `2` |
| Dämonengestalt | Knopf rechts unten | `3` |
| Heiltrank | Knopf rechts unten (Zahl = Tränke übrig) | `Q` |

Gegner holen vor jedem Schlag 0,66 s aus; ein roter Kegel am Boden zeigt, wohin – raus aus dem Kegel oder mit dem Schattensprung hindurch (währenddessen unverwundbar). Es gibt keine Ressource: nur Abklingzeiten. Drei Heiltränke pro Durchgang; außerhalb des Kampfes heilst du langsam.

### URL-Parameter

| Parameter | Wirkung |
|---|---|
| `?perf=1` | Leistungs-Overlay (FPS, Draw-Calls, Dreiecke, Backend, Auflösung) |
| `?webgl=1` | erzwingt WebGL 2 statt WebGPU |
| `?scale=1` | schaltet die dynamische Auflösung aus (Renderskalierung bleibt 1) |
| `?bench=1` | Look-Dev-Benchmark-Szene statt des Spiels |
| `?shot=N` | eingefrorene Look-Dev-Aufnahme N (1–4) |
| `?debug=1` | Test-Hooks `window.__gameDebug` (Befehle, Bot, Zeitlupe, Teleport); Voraussetzung für `?simspeed` |
| `?gamecam=overview` | feste Übersichtskamera über allen Gegnern (Budget-Test), ohne HUD |
| `?simspeed=N` | nur mit `?debug=1`: N-fache Simulationsgeschwindigkeit (Durchspiel-Test) |
| `?seed=N` | Zufallssaat der Simulation |
| `?map=grotto` | spielt die alte Grotte statt Karte 1 „Echo-Grotte“ (Standard) |

### Tests und Aufnahmen

```
npm test                              # Unit-Tests (Vitest)
npx playwright test tests/e2e         # Browser-Tests inkl. automatischem Durchspielen
npm run build && npm run screenshots  # docs/lookdev/*.png und docs/gameplay/fight_1..4.png
```
