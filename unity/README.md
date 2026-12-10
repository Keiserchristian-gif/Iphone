# FPV Sim – Unity-Projekt

- `FPVSim/` – Unity-6-Projekt (URP). Eigener Code liegt unter `Assets/FPVSim/`.
  - `Runtime/Core/` – Flugphysik und Betaflight-Flugregler, reines C# ohne Unity (testbar mit .NET).
  - `Runtime/Game/` – Unity-Teil: Funke (USB-Joystick) mit Kalibrier-Assistent, Drohne, Kamera, OSD, Menü.
  - `Editor/` – baut die Testwiese per Menü *FPV Sim → Testwiese bauen*.
  - `Tests/EditMode/` – Unity-Tests für den Kern.
- `CoreBench/` – Prüfstand: `dotnet run -c Release` gibt Schub/Gewicht, Schwebegas, Flugzeit,
  Höchstgeschwindigkeit und Sprungantworten für jede Drohne aus.
- `CoreTests/` – dieselben Kern-Tests unter .NET: `dotnet test`.

Steuerung ohne Funke: W/S Gas, A/D Yaw, Pfeile Roll/Pitch, Leertaste scharf, M Angle, R Reset,
C Kamera, 1/2/3 Drohne, Esc Menü, H Hilfe.
