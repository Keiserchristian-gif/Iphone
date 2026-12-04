# Raid complex "Echo der Tiefe": design

The owner's wish (2026-12-04): "Ich möchte große verschachtelte komplexe Maps. Orientiere dich an den Raids aus WoW."

They want the *structure* of an MMO raid: a big dungeon in several wings, packs of enemies between boss rooms, gates that open after a boss, loops and shortcuts, and descending levels. Everything else is ours. No layout, name, boss or art is taken from an existing game.

Concept art (Higgsfield) is in `docs/lookdev/hf_raid_*.jpg`:

- `overview`: the whole complex.
- `rotunda`: the hub.
- `cloister`: wing 2.
- `sanctum`: wing 3.
- `throne`: the final arena.

## Structure

The complex lies beneath the smugglers' sea grotto. It is entered through map1, the entrance wing (built by the map agent; it ends at a sealed gate named `WingExit_*`). Every later wing is reached from the hub.

| Wing | Place | Character | Boss |
|------|-------|-----------|------|
| 1 Eingang | Schmugglergrotte (map1) | cave, docks, smugglers' camp | Abgrundkrabbe |
| Hub | Versunkene Rotunde | round hall, ring of dark water, broken sea-goddess statue, 5 arched gates (rune seals) | none |
| 2 | Gefluteter Kreuzgang | half-submerged arcades, broken stone bridges between platforms, chains, cyan braziers | boss 2 (to be designed) |
| 3 | Korallensanktum | terraced rings descending around a glowing pool, coral spires, crystal clusters, narrow winding paths | boss 3 (to be designed) |
| Final | Thron der Tiefe | round platform over a bottomless chasm, waterfalls into the void, throne of coral and bone | final boss; opens only once wings 2 and 3 are cleared |

## Rules for a wing

- **Size:** every wing has 3–5 distinct areas connected by corridors, bridges or stairs. Paths branch, at least one side path loops back to the main path, and at least one shortcut opens after the wing boss.
- **Enemies:** packs of 3–8 mobs placed between areas (big packs suit the fast, AoE-heavy demon-hunter combat), plus a few lone elites. Optional side areas hold extra packs.
- **Boss:** each wing ends in a large circular boss arena. Beating the boss opens that wing's gate back to the hub, or towards the final boss.
- **Height:** each wing goes down a level or two (stairs, ramps). The final arena is the deepest point.
- **Phone readability:** the top-down camera shows about 13 m across, so corridors are at least 3 m wide and arenas at least 18 m across. Strong landmarks: light colour differs per wing (cloister cyan, sanctum violet/teal, throne red/green).
- **Performance:** the target is iPhone 17 Pro Max.
  - Load wings as separate files where possible, or cull by area.
  - Keep draw calls low with instancing for repeated props.
  - Use baked or cheap lighting.

## Order of work

1. map1, the entrance wing: in progress (map agent).
2. Hub and wing 2, then wing 3, then the final arena; one wing per step, each playable and committed before the next.
3. New enemy types per wing come from Higgsfield (concept, image-to-3D, Meshy rig and clips through `tools/hf/`), the way the hero and the thug were made.
