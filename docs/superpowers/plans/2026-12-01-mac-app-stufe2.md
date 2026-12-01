# Mac-App Stufe 2 – Fotoordner → 3D-Modell → STEP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Eine macOS-App, die einen Fotoordner mit Apples `PhotogrammetrySession` in ein 3D-Modell verwandelt, es anzeigt und über die `scan2cad`-Engine (Stufe 1) als STEP/STL/OBJ exportiert.

**Architecture:** Ein Swift-Package unter `mac/` mit drei Targets: `ScanCore` (plattformunabhängige Logik: Projekte, Fotoordner-Prüfung, Engine-Aufruf, Ablauf-Zustandsmaschine – unter Linux mit XCTest getestet), `ReconstructionKit` (nur macOS: `PhotogrammetrySession` + Umwandlung USDZ→OBJ) und `Scan2CADApp` (nur macOS: SwiftUI-Oberfläche). Die Mac-spezifischen Teile hängen nur über Protokolle aus `ScanCore` an der Logik; sie werden hier nicht kompiliert, sondern vom Auftraggeber auf dem Mac gebaut und mit einer Checkliste geprüft.

**Tech Stack:** Swift (tools-version 5.10, Sprachmodus 5), Foundation, XCTest, SwiftUI, SceneKit, RealityKit (`PhotogrammetrySession`), ModelIO; Engine `scan2cad` (Python) als Hilfsprozess.

**Spec:** `docs/superpowers/specs/2026-12-01-3d-scanner-design.md` (Abschnitt 5.2, Ausbaustufe 2). Engine-Schnittstelle: `engine/README.md`.

## Global Constraints

- macOS 14+, Apple Silicon; Package `platforms: [.macOS(.v14)]`, `// swift-tools-version: 5.10`.
- Nur Eigengebrauch: kein App Store, keine Sandbox, keine Notarisierung.
- Engine-Aufruf exakt wie `engine/README.md`: `scan2cad convert <auftrag.json>`, Ergebnis-JSON auf stdout, Exit 0/1, `scan2cad --version`. Feldnamen snake_case (`input_unit`, `max_triangles`, `engine_version`, `bbox_mm`, `removed_components`, `filled_holes`).
- Object Capture liefert Meter → Auftrag immer mit `"input_unit": "m"`; `max_triangles` Standard 50000.
- Rekonstruktions-Detailstufe Standard `.full`, wählbar `.raw` (Spec: „full“/„raw“).
- Import aus beliebigem Fotoordner (Weg für Drohnenbilder offen halten).
- Alle Texte für den Nutzer auf **Deutsch**.
- `ScanCore` importiert nur Foundation (muss unter Linux bauen und testen); macOS-Code steht in `#if os(macOS)` bzw. `#if canImport(RealityKit)`, damit `swift build`/`swift test` unter Linux funktionieren.
- Python-Laufzeit wird in dieser Stufe **nicht** in die App eingebettet: Installation über Skript in `~/Library/Application Support/Scan2CAD/venv` (Ruling: Eigengebrauch, Spec §8 lässt Paketierung offen).

## Review Focus

1. **Engine nicht installiert / falscher Pfad** – erwartet: verständliche deutsche Meldung mit Hinweis auf das Installationsskript, kein Absturz. Test in Task 2.
2. **Fotoordner ohne oder mit zu wenigen Bildern / gemischten Dateien** – 0 Bilder → Fehler, < 20 Bilder → Warnung, Nicht-Bilder werden ignoriert, Groß-/Kleinschreibung der Endung egal. Test in Task 3.
3. **Pfade mit Leerzeichen und Umlauten** (Projekt „Halterung ä“) – Auftrag und Ausgabe funktionieren. Test in Task 2 und Task 3.
4. **Rekonstruktion schlägt fehl oder wird abgebrochen** – Zustand wird `failed` mit deutscher Meldung bzw. zurück auf `ready`, kein hängender Fortschritt. Test in Task 4.
5. **Engine liefert Warnungen / ok:false / kaputtes stdout** – Warnungen werden angezeigt, Fehlermeldung der Engine erscheint unverändert, unlesbares stdout → eigene deutsche Meldung. Test in Task 2 und Task 4.

---

## File Structure

```
mac/
  Package.swift
  README.md                         Bauen in Xcode, Engine installieren, Test-Checkliste
  Sources/ScanCore/
    EngineModels.swift              EngineJob, EngineOutput, EngineResult (Codable)
    EngineRunner.swift              EngineLocator, ProcessEngineRunner, EngineRunning
    ScanCoreError.swift             ScanCoreError: LocalizedError (deutsch)
    PhotoFolder.swift               PhotoFolderCheck
    ScanProject.swift               ScanProject, ProjectStore
    ExportRequest.swift             ExportFormat, makeJob(...)
    Reconstruction.swift            ReconstructionDetail, ReconstructionEvent, Reconstructing
    ProjectWorkflow.swift           WorkflowState, ProjectWorkflow
  Sources/ReconstructionKit/
    PhotogrammetryReconstructor.swift   (#if canImport(RealityKit))
  Sources/Scan2CADApp/
    Scan2CADApp.swift               @main (macOS) / Linux-Stub
    Views/*.swift                   (#if os(macOS))
  Tests/ScanCoreTests/
    Fixtures.swift                  Helfer: Fake-Engine-Skript, temporäre Ordner
    EngineModelsTests.swift
    EngineRunnerTests.swift
    PhotoFolderTests.swift
    ScanProjectTests.swift
    ProjectWorkflowTests.swift
engine/scripts/install-mac.sh       venv anlegen + scan2cad installieren
```

---

### Task 1: Package-Gerüst und Engine-Datenmodelle

**Files:**
- Create: `mac/Package.swift`, `mac/Sources/ScanCore/EngineModels.swift`, `mac/Sources/ScanCore/ScanCoreError.swift`, `mac/Sources/ReconstructionKit/PhotogrammetryReconstructor.swift` (vorerst leer bis auf `#if canImport(RealityKit)` / `#endif`), `mac/Sources/Scan2CADApp/Scan2CADApp.swift` (Linux-Stub: `@main struct` die „Scan2CAD läuft nur unter macOS.“ ausgibt; macOS-Zweig in Task 6), `mac/Tests/ScanCoreTests/EngineModelsTests.swift`, `mac/.gitignore` (`.build/`, `.swiftpm/`, `*.xcodeproj/xcuserdata`)

**Interfaces:**
- Produces:
  - Targets: library `ScanCore`, library `ReconstructionKit` (depends on ScanCore), executableTarget `Scan2CADApp` (depends on both), testTarget `ScanCoreTests`.
  - `public struct EngineOutput: Codable, Equatable { public var format: String; public var path: String }`
  - `public struct EngineJob: Codable, Equatable { input: String; inputUnit: String = "m"; maxTriangles: Int = 50_000; outputs: [EngineOutput] }` – kodiert als snake_case (`input_unit`, `max_triangles`) über explizite `CodingKeys`.
  - `public struct EngineStats: Codable, Equatable { triangles: Int; watertight: Bool; bboxMM: [Double]; removedComponents: Int; filledHoles: Bool }` (Keys `bbox_mm`, `removed_components`, `filled_holes`).
  - `public struct EngineError: Codable, Equatable { code: String; message: String }`
  - `public struct EngineResult: Codable, Equatable { ok: Bool; engineVersion: String?; outputs: [EngineOutput]?; stats: EngineStats?; warnings: [String]?; error: EngineError? }` (Key `engine_version`).
  - `public enum ScanCoreError: LocalizedError, Equatable` mit Fällen `engineNotFound`, `engineFailed(code: String, message: String)`, `engineOutputUnreadable(String)`, `noImages(String)`, `projectExists(String)`, `ioFailed(String)`; `errorDescription` auf Deutsch. Texte:
    - `engineNotFound`: „Die scan2cad-Engine wurde nicht gefunden. Bitte führe engine/scripts/install-mac.sh aus oder trage den Pfad in den Einstellungen ein.“
    - `engineFailed`: die Engine-`message` unverändert.
    - `engineOutputUnreadable`: „Die Antwort der Engine konnte nicht gelesen werden.“
    - `noImages(path)`: „Im Ordner \(path) wurden keine Fotos gefunden.“
    - `projectExists(name)`: „Ein Projekt mit dem Namen „\(name)“ existiert bereits.“
    - `ioFailed(detail)`: „Dateifehler: \(detail)“

- [ ] **Step 1: Failing tests**

```swift
func testJobEncodesSnakeCase() throws {
    let job = EngineJob(input: "/a/scan.obj", outputs: [EngineOutput(format: "step-mesh", path: "/a/t.step")])
    let obj = try JSONSerialization.jsonObject(with: JSONEncoder().encode(job)) as! [String: Any]
    XCTAssertEqual(obj["input_unit"] as? String, "m")
    XCTAssertEqual(obj["max_triangles"] as? Int, 50_000)
    XCTAssertNil(obj["inputUnit"])
}
func testDecodesSuccessResult() throws {
    let json = #"{"ok": true, "engine_version": "0.1.0", "outputs": [{"format": "stl", "path": "/x.stl"}], "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0], "removed_components": 0, "filled_holes": false}, "warnings": ["Achtung"]}"#
    let r = try JSONDecoder().decode(EngineResult.self, from: Data(json.utf8))
    XCTAssertTrue(r.ok); XCTAssertEqual(r.stats?.bboxMM, [100, 100, 100]); XCTAssertEqual(r.warnings, ["Achtung"])
}
func testDecodesErrorResult() throws {
    let json = #"{"ok": false, "engine_version": "0.1.0", "error": {"code": "file_not_found", "message": "Datei fehlt"}}"#
    let r = try JSONDecoder().decode(EngineResult.self, from: Data(json.utf8))
    XCTAssertEqual(r.error, EngineError(code: "file_not_found", message: "Datei fehlt"))
}
func testErrorTextsAreGerman() {
    XCTAssertTrue(ScanCoreError.engineNotFound.errorDescription!.contains("install-mac.sh"))
    XCTAssertEqual(ScanCoreError.engineFailed(code: "x", message: "Kaputt").errorDescription, "Kaputt")
}
```

- [ ] **Step 2: Run** `cd mac && swift test` → FAIL (Typen fehlen).
- [ ] **Step 3: Implement** Package und Modelle.
- [ ] **Step 4: Run** `swift build && swift test` → PASS, keine Warnungen.
- [ ] **Step 5: Commit** `feat(mac): Package-Gerüst und Engine-Datenmodelle`

---

### Task 2: Engine finden und aufrufen + Installationsskript

**Files:**
- Create: `mac/Sources/ScanCore/EngineRunner.swift`, `mac/Tests/ScanCoreTests/Fixtures.swift`, `mac/Tests/ScanCoreTests/EngineRunnerTests.swift`, `engine/scripts/install-mac.sh`

**Interfaces:**
- Consumes: Modelle aus Task 1.
- Produces:
  - `public struct EngineLocator { public init(overridePath: String?, appSupportDir: URL, pathEnv: String?); public func locate() -> URL? }` – Reihenfolge: `overridePath` (wenn ausführbar) → `appSupportDir/venv/bin/scan2cad` → erstes ausführbares `scan2cad` in `pathEnv` (durch `:` getrennt). Nichts gefunden → `nil`.
  - `public static func EngineLocator.defaultAppSupportDir() -> URL` = `~/Library/Application Support/Scan2CAD`.
  - `public protocol EngineRunning { func version() async throws -> String; func run(_ job: EngineJob, workDir: URL) async throws -> EngineResult }`
  - `public struct ProcessEngineRunner: EngineRunning { public init(executable: URL) }` – schreibt den Auftrag als `job.json` in `workDir` (UTF-8), startet `executable convert <job.json>` mit `Process`, liest stdout/stderr vollständig (ohne Deadlock bei großer Ausgabe), dekodiert stdout als `EngineResult`. stdout nicht dekodierbar → `ScanCoreError.engineOutputUnreadable(stderr-Auszug, max. 500 Zeichen)`. `ok == false` wird **nicht** geworfen, sondern als Ergebnis zurückgegeben (der Ablauf entscheidet). Start nicht möglich → `engineNotFound`. `version()` ruft `--version` und liefert die getrimmte Ausgabe.
  - `Fixtures.makeFakeEngine(stdout: String, exitCode: Int32, in dir: URL) -> URL` – schreibt ein ausführbares `/bin/sh`-Skript, das `--version` mit `0.1.0` beantwortet, sonst `stdout` ausgibt, „Fehlertext“ auf stderr schreibt und mit `exitCode` endet; außerdem den Pfad des Auftrags (2. Argument) in `called-with.txt` neben sich ablegt.
  - `engine/scripts/install-mac.sh`: `SCAN2CAD_HOME` (Standard `~/Library/Application Support/Scan2CAD`), legt `$SCAN2CAD_HOME/venv` mit `python3 -m venv` an, `pip install "<repo>/engine"`, ruft am Ende `"$SCAN2CAD_HOME/venv/bin/scan2cad" --version` auf; `set -euo pipefail`; deutsche Ausgaben; idempotent.

- [ ] **Step 1: Failing tests**

```swift
func testLocatorPrefersOverride() throws { /* override = Fake-Engine → locate() == override */ }
func testLocatorFindsAppSupportVenv() throws { /* appSupportDir/venv/bin/scan2cad ausführbar → gefunden */ }
func testLocatorSearchesPath() throws { /* pathEnv = "/nope:<dir>" mit scan2cad in dir → gefunden */ }
func testLocatorReturnsNilWhenMissing() { /* alles leer → nil */ }
func testRunDecodesSuccessAndWritesJobWithUmlautPath() async throws {
    // workDir "Halterung ä/arbeit", Fake-Engine gibt Erfolgs-JSON aus
    // → result.ok, und called-with.txt zeigt auf workDir/job.json, dessen JSON input_unit "m" enthält
}
func testRunReturnsEngineErrorResult() async throws { /* ok:false, exit 1 → result.error.code == "file_not_found" */ }
func testRunUnreadableStdout() async throws {
    // stdout "kein json" → throws ScanCoreError.engineOutputUnreadable mit "Fehlertext" im Detail
}
func testRunMissingExecutable() async { /* executable existiert nicht → throws .engineNotFound */ }
func testVersion() async throws { XCTAssertEqual(try await runner.version(), "0.1.0") }
func testLargeOutputDoesNotDeadlock() async throws { /* Fake-Engine gibt 1 MB auf stderr aus und gültiges JSON auf stdout → Erfolg */ }
```

(Jede Testfunktion bekommt einen eigenen Body mit den genannten Annahmen; temporäre Ordner per `FileManager.default.temporaryDirectory` + UUID.)

- [ ] **Step 2: Run** `swift test --filter EngineRunnerTests` → FAIL.
- [ ] **Step 3: Implement** `EngineLocator`, `ProcessEngineRunner` (stdout/stderr parallel lesen, z. B. `readabilityHandler` oder zwei Lesetasks, dann `waitUntilExit`), `install-mac.sh` (`chmod +x`).
- [ ] **Step 4: Run** `swift test` → PASS. Skript prüfen: `SCAN2CAD_HOME=$(mktemp -d) bash engine/scripts/install-mac.sh` → endet mit Ausgabe `0.1.0`.
- [ ] **Step 5: Commit** `feat(mac): Engine finden und aufrufen, Installationsskript`

---

### Task 3: Projekte, Fotoordner-Prüfung, Export-Auftrag

**Files:**
- Create: `mac/Sources/ScanCore/PhotoFolder.swift`, `mac/Sources/ScanCore/ScanProject.swift`, `mac/Sources/ScanCore/ExportRequest.swift`, `mac/Tests/ScanCoreTests/PhotoFolderTests.swift`, `mac/Tests/ScanCoreTests/ScanProjectTests.swift`

**Interfaces:**
- Produces:
  - `public struct PhotoFolderCheck: Equatable { public let images: [URL]; public let warnings: [String]; public static func inspect(_ folder: URL) throws -> PhotoFolderCheck }` – Bildendungen `heic, heif, jpg, jpeg, png, tif, tiff` (case-insensitiv), nur oberste Ebene, sortiert nach Dateiname; 0 Bilder → `ScanCoreError.noImages(folder.path)`; < 20 Bilder → Warnung „Nur \(n) Fotos gefunden. Für gute Ergebnisse werden mindestens 20, besser 50–100 Fotos rundum empfohlen.“
  - `public struct ScanProject: Codable, Equatable { name: String; created: Date; sourceFolder: String; detail: ReconstructionDetail; lastResult: EngineResult? }` gespeichert als `project.json` (ISO-8601-Datum).
  - Projektordner-Layout: `<root>/<name>/project.json`, `<root>/<name>/model/model.obj`, `<root>/<name>/export/`.
  - `public struct ProjectStore { public init(root: URL); public func create(name: String, sourceFolder: URL, detail: ReconstructionDetail) throws -> ScanProject; public func list() throws -> [ScanProject]; public func save(_ p: ScanProject) throws; public func folder(for p: ScanProject) -> URL; public func modelURL(for p: ScanProject) -> URL; public func exportDir(for p: ScanProject) -> URL }` – `create` legt Ordner an, doppelter Name → `projectExists`; Namen mit `/` oder `:` werden durch `-` ersetzt; `list` sortiert nach `created` absteigend, ignoriert Ordner ohne gültiges `project.json`.
  - `public static func ProjectStore.defaultRoot() -> URL` = `~/Documents/Scan2CAD`.
  - `public enum ReconstructionDetail: String, Codable, CaseIterable { case full, raw }` (in `Reconstruction.swift`, wird hier schon gebraucht – Datei in diesem Task anlegen; Task 4 ergänzt sie).
  - `public enum ExportFormat: String, CaseIterable { case stepMesh = "step-mesh", stl, obj }` mit `fileExtension` (`step`, `stl`, `obj`) und deutschem `title` („STEP (Netz)“, „STL“, „OBJ“).
  - `public func makeExportJob(model: URL, exportDir: URL, baseName: String, formats: [ExportFormat], maxTriangles: Int = 50_000) -> EngineJob` – Dateinamen `<baseName>.<ext>`, `input_unit` "m".

- [ ] **Step 1: Failing tests**

```swift
func testInspectCountsImagesCaseInsensitive()   // a.JPG, b.heic, c.txt, sub/d.jpg → 2 Bilder
func testInspectEmptyFolderThrows()             // nur notes.txt → .noImages
func testInspectWarnsBelow20()                  // 5 Bilder → 1 Warnung mit "Nur 5 Fotos"
func testInspectNoWarningAt20()                 // 20 Bilder → keine Warnung
func testCreateAndListProjectWithUmlautName()   // "Halterung ä" → Ordner + project.json, list() enthält es
func testDuplicateNameThrows()                  // .projectExists("Halterung ä")
func testSlashInNameIsReplaced()                // "A/B" → Ordner "A-B"
func testListIgnoresBrokenProjectJson()
func testSaveRoundTripsLastResult()
func testMakeExportJob() {
    let job = makeExportJob(model: URL(fileURLWithPath: "/p/model/model.obj"), exportDir: URL(fileURLWithPath: "/p/export"), baseName: "Halterung ä", formats: [.stepMesh, .stl])
    XCTAssertEqual(job.inputUnit, "m")
    XCTAssertEqual(job.outputs, [EngineOutput(format: "step-mesh", path: "/p/export/Halterung ä.step"), EngineOutput(format: "stl", path: "/p/export/Halterung ä.stl")])
}
```

- [ ] **Step 2: Run** `swift test` → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `swift test` → PASS.
- [ ] **Step 5: Commit** `feat(mac): Projekte, Fotoordner-Prüfung und Export-Auftrag`

---

### Task 4: Ablauf-Zustandsmaschine

**Files:**
- Modify: `mac/Sources/ScanCore/Reconstruction.swift`
- Create: `mac/Sources/ScanCore/ProjectWorkflow.swift`, `mac/Tests/ScanCoreTests/ProjectWorkflowTests.swift`

**Interfaces:**
- Consumes: `EngineRunning`, `ProjectStore`, `makeExportJob`, `ScanCoreError`.
- Produces:
  - `public enum ReconstructionEvent: Equatable { case progress(Double), finished(model: URL), failed(String), cancelled }`
  - `public protocol Reconstructing { func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent>; func cancel() }` – `output` ist der Ziel-OBJ-Pfad (`ProjectStore.modelURL`).
  - `public enum WorkflowState: Equatable { case ready, reconstructing(progress: Double), reconstructed(model: URL), exporting, exported(EngineResult), failed(message: String) }`
  - `@MainActor @Observable public final class ProjectWorkflow` (Observation-Framework, unter Linux und macOS 14 verfügbar) mit `public private(set) var state: WorkflowState`, `init(project: ScanProject, store: ProjectStore, reconstructor: Reconstructing, engine: EngineRunning?)`, `func startReconstruction() async`, `func cancel()`, `func export(formats: [ExportFormat]) async`.
    - Startzustand: `reconstructed(model:)`, wenn `modelURL` existiert, sonst `ready`.
    - `startReconstruction`: Events → Zustände; `failed(msg)` → `.failed(message: msg)`; `cancelled` → `.ready`.
    - `export`: nur aus `reconstructed` oder `exported`; `engine == nil` → `.failed(ScanCoreError.engineNotFound.errorDescription!)`; Ergebnis `ok:false` → `.failed(error.message)`; geworfener `ScanCoreError` → `.failed(errorDescription)`; Erfolg → `.exported(result)` und `project.lastResult` gespeichert. Arbeitsordner für `job.json`: `exportDir`. Leere `formats` → keine Aktion.

- [ ] **Step 1: Failing tests** (mit `FakeReconstructor`, der eine vorgegebene Event-Liste liefert, und `FakeEngine: EngineRunning`):

```swift
func testInitialStateReadyWithoutModel()
func testInitialStateReconstructedWithModel()
func testReconstructionSuccess()        // [.progress(0.5), .finished(model)] → letzter Zustand .reconstructed(model)
func testReconstructionFailure()        // [.progress(0.2), .failed("GPU zu klein")] → .failed("GPU zu klein")
func testReconstructionCancelled()      // [.cancelled] → .ready
func testExportSuccessStoresLastResult() // → .exported(result), store.list().first?.lastResult == result
func testExportEngineErrorShowsMessage() // ok:false, message "Datei fehlt" → .failed("Datei fehlt")
func testExportWithoutEngine()          // engine nil → .failed(Text enthält "install-mac.sh")
func testExportThrownUnreadable()       // FakeEngine wirft .engineOutputUnreadable → .failed(deutscher Text)
func testExportFromReadyIsIgnored()     // Zustand bleibt .ready
```

- [ ] **Step 2: Run** `swift test --filter ProjectWorkflowTests` → FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `swift test` → PASS.
- [ ] **Step 5: Commit** `feat(mac): Ablauf von Rekonstruktion bis Export`

---

### Task 5: Rekonstruktion mit PhotogrammetrySession (nur macOS)

**Files:**
- Modify: `mac/Sources/ReconstructionKit/PhotogrammetryReconstructor.swift`

**Interfaces:**
- Consumes: `Reconstructing`, `ReconstructionEvent`, `ReconstructionDetail`.
- Produces: `public final class PhotogrammetryReconstructor: Reconstructing` (ganz in `#if canImport(RealityKit) && os(macOS)`).
  - Konfiguration: `PhotogrammetrySession.Configuration()` mit `sampleOrdering = .unordered`, `featureSensitivity = .normal`.
  - Anfrage: `.modelFile(url: <tmp>/model.usdz, detail: .full | .raw)`.
  - `session.outputs` auswerten: `.requestProgress` → `.progress(fraction)`, `.requestError` → `.failed(deutscher Text + error.localizedDescription)`, `.processingCancelled` → `.cancelled`, `.requestComplete`/`.processingComplete` → USDZ mit ModelIO in OBJ umwandeln (`MDLAsset(url:)`, `export(to: output)`), Ziel-Ordner anlegen, dann `.finished(model: output)`.
  - Session nicht unterstützt (`PhotogrammetrySession.isSupported == false`) → sofort `.failed("Dieser Mac unterstützt Object Capture nicht.")`.
  - `cancel()` → `session.cancel()`.

**Diese Task ist unter Linux nicht kompilierbar.** Prüfung: (a) `swift build` unter Linux bleibt grün (Datei ist ausgeklammert); (b) der Reviewer liest den Code gegen die RealityKit-API; (c) der Auftraggeber prüft auf dem Mac laut Checkliste (Task 6).

- [ ] **Step 1: Implement** wie beschrieben.
- [ ] **Step 2: Run** `swift build && swift test` → PASS (Linux).
- [ ] **Step 3: Commit** `feat(mac): Rekonstruktion mit PhotogrammetrySession`

---

### Task 6: SwiftUI-App und Mac-Anleitung

**Files:**
- Modify: `mac/Sources/Scan2CADApp/Scan2CADApp.swift`
- Create: `mac/Sources/Scan2CADApp/Views/ProjectListView.swift`, `NewProjectSheet.swift`, `ProjectDetailView.swift`, `ModelPreview.swift`, `ExportSheet.swift`, `SettingsView.swift`, `mac/README.md`

**Interfaces:**
- Consumes: alles aus `ScanCore`, `PhotogrammetryReconstructor`.
- Produces (alles in `#if os(macOS)`; der Linux-Stub bleibt):
  - `@main struct Scan2CADApp: App` – setzt `NSApplication.shared.setActivationPolicy(.regular)` und aktiviert die App (nötig beim Start aus einem Swift-Package); `WindowGroup` mit `NavigationSplitView` (links Projektliste, rechts Detail); `Settings { SettingsView() }`.
  - **Projektliste:** Projekte aus `ProjectStore.defaultRoot()`, Knopf „Neues Projekt…“.
  - **Neues Projekt:** Name, Fotoordner wählen (`NSOpenPanel`, nur Ordner), Ergebnis von `PhotoFolderCheck.inspect` anzeigen (Anzahl + Warnungen/Fehler), Detailstufe „Hoch (full)“/„Maximal (raw)“, „Anlegen“.
  - **Projektdetail:** Zustand aus `ProjectWorkflow`: „3D-Modell berechnen“ mit Fortschrittsbalken und „Abbrechen“; nach Erfolg 3D-Vorschau (`ModelPreview`: SceneKit `SceneView` lädt OBJ, Kamera-Steuerung erlaubt, Standardlicht) und „Exportieren…“; Fehlermeldungen rot; nach Export Liste der Dateien mit „Im Finder zeigen“, Statistik (Dreiecke, geschlossen ja/nein, Maße in mm) und Warnungen gelb.
  - **Export:** Häkchen für `ExportFormat.allCases` (Standard: STEP an, STL/OBJ aus), „Exportieren“.
  - **Einstellungen:** Pfad zur Engine (leer = automatisch), Knopf „Engine testen“ zeigt Version oder `engineNotFound`-Text. Override wird in `UserDefaults` unter `enginePath` gespeichert und an `EngineLocator` übergeben.
  - `mac/README.md` (deutsch): Voraussetzungen; Engine installieren (`bash engine/scripts/install-mac.sh`); `mac/Package.swift` in Xcode öffnen, Schema `Scan2CADApp`, „My Mac“, Run; **Test-Checkliste** für den Auftraggeber: (1) Engine testen zeigt 0.1.0, (2) Projekt aus Fotoordner anlegen, Warnung bei < 20 Fotos sichtbar, (3) 3D-Modell berechnen mit Fortschritt, Abbrechen funktioniert, (4) Vorschau drehbar, (5) STEP exportieren, Datei in Fusion 360 öffnen: ein Körper, richtige Größe in mm, (6) was zurückmelden (Screenshots, Fehlermeldungen, Zeit der Berechnung). Fotos-Tipps: 50–100 Fotos rundum, matt, gleichmäßiges Licht, Objekt drehen für Unterseite.

- [ ] **Step 1: Implement** Views und README.
- [ ] **Step 2: Run** `cd mac && swift build && swift test` → PASS (Linux, Stub).
- [ ] **Step 3: Commit** `feat(mac): SwiftUI-Oberfläche und Mac-Anleitung`

---

## Nächste Pläne (nicht Teil dieses Plans)

- Stufe 3: iPhone-App (geführter Scan, Übertragung an die Mac-App; Import-Eingang ist der Fotoordner aus diesem Plan).
- Stufe 4: Formerkennung + Feature-STEP. Stufe 5: interaktive Korrektur.
