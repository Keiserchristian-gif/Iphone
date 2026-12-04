# Iphone
Iphone

## Spielen

**Echo der Tiefe** läuft im Browser (iPhone Safari im Querformat, auch am Desktop): <https://echo-der-tiefe.vercel.app>

Du bist der Wächter und stellst dich am Grottenzugang zwei Krabbengruppen und einer Schlägerbande. Ist der letzte Gegner gefallen, erscheint „Der Strand ist gesäubert“. Stirbst du, stehst du nach 3 Sekunden am Startpunkt wieder auf und die Gegner sind zurückgesetzt.

### Steuerung

| | Touch (iPhone) | Tastatur / Maus |
|---|---|---|
| Laufen | linke Bildschirmhälfte: Daumen setzen und ziehen (schwebender Joystick) | `W` `A` `S` `D` |
| Kamera drehen | in der rechten Hälfte wischen | `Q` / `E` oder rechte Maustaste ziehen |
| Ziel wählen | Gegner antippen (Tippen ins Leere hebt das Ziel auf) | Linksklick |
| Schildschlag | Knopf rechts unten | `1` |
| Donnerhieb | Knopf rechts unten | `2` |
| Schildwurf | Knopf rechts unten | `3` |
| Schildwall | Knopf rechts unten | `4` |
| Ausweichrolle | Knopf rechts unten | Leertaste |
| Heiltrank | Knopf rechts unten | `R` |

Der Wächter greift automatisch an, sobald ein Ziel in Reichweite ist. Wut entsteht durch Treffer und erlittenen Schaden und zerfällt außerhalb des Kampfes; die Fähigkeiten kosten Wut (Schildwall, Rolle und Trank nicht). Es gibt drei Heiltränke pro Durchgang.

### URL-Parameter

| Parameter | Wirkung |
|---|---|
| `?perf=1` | Leistungs-Overlay (FPS, Draw-Calls, Dreiecke, Backend, Auflösung) |
| `?webgl=1` | erzwingt WebGL 2 statt WebGPU |
| `?scale=1` | schaltet die dynamische Auflösung aus (Renderskalierung bleibt 1) |
| `?bench=1` | Look-Dev-Benchmark-Szene statt des Spiels |
| `?shot=N` | eingefrorene Look-Dev-Aufnahme N (1–4) |
| `?debug=1` | Test-Hooks `window.__gameDebug` (Befehle, Zeitlupe, Teleport, Wut); Voraussetzung für `?simspeed` |
| `?gamecam=overview` | feste Übersichtskamera über allen Gegnern (Budget-Test), ohne HUD |
| `?simspeed=N` | nur mit `?debug=1`: N-fache Simulationsgeschwindigkeit (Durchspiel-Test) |
| `?seed=N` | Zufallssaat der Simulation |

### Tests und Aufnahmen

```
npm test                              # Unit-Tests (Vitest)
npx playwright test tests/e2e         # Browser-Tests inkl. automatischem Durchspielen
npm run build && npm run screenshots  # docs/lookdev/*.png und docs/gameplay/fight_1..4.png
```
