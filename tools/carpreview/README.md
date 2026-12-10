# carpreview

Baut die Automodelle des Spiels (`unity/FPVSim/Assets/FPVSim/Runtime/Game/CarBody.cs`) ohne Unity und zeichnet sie,
um Form und Flächenrichtung zu prüfen.

```
dotnet run -c Release --project tools/carpreview -- <Ordner>
python3 tools/carpreview/render.py <Ordner> autos.png
```

Magenta im Bild heißt: Die Fläche zeigt nach innen (falsche Drehrichtung).
