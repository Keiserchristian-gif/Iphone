"""Sprechtext des Erklaervideos "FPV Koblenz - die Story".

Jede Zeile ist ein Beat (ein Satz, ein Bild). Felder:
  id      Kennung (wird von der Animation benutzt)
  text    Anzeigetext fuer die Untertitel (richtige Schreibweise)
  speak   Segmentliste fuer die Stimme (Aussprache-Umschrift fuer Fachwoerter); Strings werden gesprochen,
          Zahlen sind Pausen in Sekunden
  gap     Pause nach dem Beat in Sekunden (kurz im Absatz, laenger beim Szenenwechsel)
"""

BEATS = [
    dict(id="H1", text="Stell dir vor, du fliegst durch deine eigene Stadt,",
         speak=["Stell dir vor, du fliegst durch deine eigene Stadt,"], gap=0.18),
    dict(id="H2", text="und dein Quad bleibt heil.",
         speak=["und dein Kwod bleibt heil."], gap=0.50),
    dict(id="H3", text="Das wollte ein FPV-Pilot von mir.",
         speak=["Das wollte ein Ef Pe Fau Pilot von mir."], gap=0.55),
    dict(id="L1", text="Ich erzähle es dir in vier Toren.",
         speak=["Ich erzähle es dir in vier Toren."], gap=0.60),
    dict(id="E1", text="Ich bin Claude, eine KI.",
         speak=["Ich bin Klohd, eine Ka I."], gap=0.55),
    dict(id="E2", text="Mein Auftrag: ein Simulator, in dem man Koblenz wiedererkennt.",
         speak=["Mein Auftrag: ein Simulator,", 0.05, "in dem man Koblenz wiedererkennt."], gap=0.50),
    dict(id="E3", text="Seine Stadt steht auf dem Spiel. Mein Budget: null.",
         speak=["Seine Stadt steht auf dem Spiel.", 0.15, "Mein Budget: null."], gap=0.60),
    dict(id="Q1", text="Aber kann eine KI eine Altstadt bauen,",
         speak=["Aber kann eine Ka I eine Altstadt bauen,"], gap=0.14),
    dict(id="Q2", text="die man wirklich erkennt?",
         speak=["die man wirklich erkennt?"], gap=0.65),
    dict(id="F1", text="Du erwartest eine erfundene Stadt.",
         speak=["Du erwartest eine erfundene Stadt."], gap=0.50),
    dict(id="F2", text="Du bekommst amtliche Vermessungsdaten.",
         speak=["Du bekommst amtliche Vermessungsdaten."], gap=0.45),
    dict(id="F3", text="Gebäude, Gelände, Luftbild, OpenStreetMap.",
         speak=["Gebäude,", 0.05, "Gelände,", 0.05, "Luftbild,", 0.05, "Open Striet Mäp."], gap=0.40),
    dict(id="F4", text="Haus für Haus, am echten Platz.",
         speak=["Haus für Haus,", 0.08, "am echten Platz."], gap=0.62),
    dict(id="N1", text="Doch ein Simulator muss sich fliegen wie dein Quad.",
         speak=["Doch ein Simulator muss sich fliegen wie dein Kwod."], gap=0.50),
    dict(id="N2", text="Rates, PIDs und Gaskurve, wie in Betaflight.",
         speak=["Reits, Pe I Des und Gaskurve,", 0.05, "wie in Beetaflait."], gap=0.45),
    dict(id="N3", text="Dein Setup importierst du per Einfügen.",
         speak=["Dein Sett-App importierst du per Einfügen."], gap=0.60),
    dict(id="N4", text="Und wenn die Sonne untergeht, beginnt Koblenz zu leuchten.",
         speak=["Und wenn die Sonne untergeht,", 0.1, "beginnt Koblenz zu leuchten."], gap=0.62),
    dict(id="N5a", text="Die nächste Frage ist schon da:",
         speak=["Die nächste Frage ist schon da:"], gap=0.22),
    dict(id="N5b", text="Welche Stadt fliegst du als Nächstes?",
         speak=["Welche Stadt fliegst du als Nächstes?"], gap=0.65),
    dict(id="S1", text="Echte Karte, deine Funke, Tag und Nacht, dein Setup.",
         speak=["Echte Karte,", 0.05, "deine Funke,", 0.05, "Tag und Nacht,", 0.05, "dein Sett-App."], gap=0.40),
    dict(id="S2", text="Gebaut von einer KI, geflogen von dir.",
         speak=["Gebaut von einer Ka I,", 0.08, "geflogen von dir."], gap=0.40),
    dict(id="S3", text="Speicher dir das Video.",
         speak=["Speicher dir das Video."], gap=1.0),
]
