# Offene Punkte nach Plan 2 (Steuerung und Kampf)

Aus der Abschlussprüfung, bewusst auf später verschoben:

- Erste Krabbengruppe reagiert schon nach ~1,3 m Laufweg (Aggro 9 m) — evtl. 7 m für beach_crabs_1 (Balance, Entscheidung des Spielers).
- Held gleitet beim Schlagen während des Laufens (Oberkörper-Layer fehlt).
- Clips `hit` und `block` des Helden werden nie abgespielt.
- Joystick: getBoundingClientRect bei jedem pointermove (Rect cachen).
- Kleine Allokationen pro Tick/Frame (zuerst prüfen, falls GC-Ruckler auf dem Gerät).
- Safari-Zurück-Wischgeste vom linken Rand im Browser-Modus (erledigt sich mit PWA).
- Banner „gesäubert“ läuft unter dem Knopf-Fächer durch.
- Nahkampf ohne Sichtlinien-Prüfung (2,2 m durch dünne Wände).
- Kamera-Kollision nur gegen das Walls-Mesh.
- Gegner brechen die Verfolgung nie ab (kein Leash).
- three.js ignoriert device-lost mit Grund "destroyed" (nur headless relevant).
- Look-dev-GLB: Spawns 15–17 liegen in Felsen (JSON ist maßgeblich).
