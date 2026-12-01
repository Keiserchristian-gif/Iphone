#if canImport(RealityKit) && os(macOS)
import Foundation
import ModelIO
import RealityKit
import ScanCore

/// Rekonstruiert aus einem Fotoordner mit Apples `PhotogrammetrySession` ein 3D-Modell
/// und speichert es als OBJ unter dem übergebenen Zielpfad.
///
/// Ablauf je Aufruf von `reconstruct`: Die Sitzung schreibt eine USDZ-Datei in einen
/// temporären Ordner, ModelIO wandelt sie dort in OBJ um (inklusive `.mtl`/Texturen) und
/// erst bei Erfolg werden die Dateien in den Ordner von `output` verschoben. Ein
/// fehlgeschlagener oder abgebrochener Lauf hinterlässt daher kein halbes oder veraltetes
/// Modell neben einem neuen.
///
/// `cancel()` bricht alle laufenden Rekonstruktionen dieses Objekts ab. Die App sollte
/// deshalb je Projekt (`ProjectWorkflow`) einen eigenen Reconstructor verwenden.
public final class PhotogrammetryReconstructor: Reconstructing, @unchecked Sendable {
    private let lock = NSLock()
    private var runs: [UUID: Run] = [:]

    public init() {}

    public func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent> {
        let run = Run()
        let (stream, continuation) = AsyncStream.makeStream(of: ReconstructionEvent.self)
        continuation.onTermination = { termination in
            // Der Verbraucher hat den Stream verlassen (Task abgebrochen oder Schleife
            // beendet): Sitzung und Verarbeitung abbrechen.
            if case .cancelled = termination {
                run.cancel()
            }
        }
        lock.withLock { runs[run.id] = run }
        let task = Task.detached(priority: .userInitiated) { [weak self] in
            let terminal = await Self.perform(
                images: images, output: output, detail: detail, run: run, continuation: continuation)
            continuation.yield(terminal)
            continuation.finish()
            self?.remove(run)
        }
        run.attach(task)
        return stream
    }

    public func cancel() {
        let active = lock.withLock { Array(runs.values) }
        for run in active {
            run.cancel()
        }
    }

    private func remove(_ run: Run) {
        lock.withLock { runs[run.id] = nil }
    }

    // MARK: - Ablauf

    /// Führt eine Rekonstruktion aus, liefert `.progress` über `continuation` und gibt das
    /// eine Abschlussereignis zurück (der Aufrufer liefert es aus und beendet den Stream).
    private static func perform(
        images: URL,
        output: URL,
        detail: ReconstructionDetail,
        run: Run,
        continuation: AsyncStream<ReconstructionEvent>.Continuation
    ) async -> ReconstructionEvent {
        guard PhotogrammetrySession.isSupported else {
            return .failed("Dieser Mac unterstützt Object Capture nicht.")
        }
        if run.isCancelled { return .cancelled }

        let fm = FileManager.default
        let workDir = fm.temporaryDirectory
            .appendingPathComponent("Scan2CAD-Rekonstruktion-\(UUID().uuidString)", isDirectory: true)
        do {
            try fm.createDirectory(at: workDir, withIntermediateDirectories: true)
        } catch {
            return .failed("Die Rekonstruktion konnte nicht vorbereitet werden: \(error.localizedDescription)")
        }
        defer { try? fm.removeItem(at: workDir) }

        var configuration = PhotogrammetrySession.Configuration()
        configuration.sampleOrdering = .unordered
        configuration.featureSensitivity = .normal

        let session: PhotogrammetrySession
        do {
            session = try PhotogrammetrySession(input: images, configuration: configuration)
        } catch {
            return .failed("Die Rekonstruktion konnte nicht gestartet werden: \(error.localizedDescription)")
        }
        guard run.attach(session) else { return .cancelled }

        let usdz = workDir.appendingPathComponent("model.usdz")
        do {
            try session.process(requests: [.modelFile(url: usdz, detail: detail.requestDetail)])
        } catch {
            if run.isCancelled { return .cancelled }
            return .failed("Die Rekonstruktion konnte nicht gestartet werden: \(error.localizedDescription)")
        }
        // Falls cancel() zwischen attach und process kam: erneut abbrechen, jetzt läuft die Sitzung.
        if run.isCancelled { session.cancel() }

        var producedModel: URL?
        var failure: String?
        var sessionCancelled = false
        do {
            outputLoop: for try await sessionOutput in session.outputs {
                switch sessionOutput {
                case .requestProgress(_, let fractionComplete):
                    continuation.yield(.progress(clampedFraction(fractionComplete)))
                case .requestComplete(_, let result):
                    if case .modelFile(let url) = result {
                        producedModel = url
                    }
                case .requestError(_, let error):
                    if failure == nil {
                        failure = "Die Rekonstruktion ist fehlgeschlagen: \(error.localizedDescription)"
                    }
                case .processingComplete:
                    break outputLoop
                case .processingCancelled:
                    sessionCancelled = true
                    break outputLoop
                case .inputComplete, .invalidSample, .skippedSample, .automaticDownsampling,
                     .requestProgressInfo, .stitchingIncomplete:
                    break
                @unknown default:
                    break
                }
            }
        } catch {
            if failure == nil {
                failure = "Die Rekonstruktion ist fehlgeschlagen: \(error.localizedDescription)"
            }
        }

        if run.isCancelled || sessionCancelled { return .cancelled }
        if let failure { return .failed(failure) }
        guard let producedModel, fm.fileExists(atPath: producedModel.path) else {
            return .failed("Die Rekonstruktion ist fehlgeschlagen: Es wurde kein 3D-Modell erzeugt.")
        }

        // USDZ → OBJ im temporären Ordner; der Dateiname entspricht schon dem Ziel, damit
        // der Verweis `mtllib …` in der OBJ-Datei nach dem Verschieben stimmt.
        let objDir = workDir.appendingPathComponent("obj", isDirectory: true)
        let objName = output.deletingPathExtension().lastPathComponent + ".obj"
        do {
            try fm.createDirectory(at: objDir, withIntermediateDirectories: true)
            try convertToOBJ(usdz: producedModel, obj: objDir.appendingPathComponent(objName))
        } catch let error as StepFailure {
            return .failed(error.message)
        } catch {
            return .failed("Das 3D-Modell konnte nicht als OBJ gespeichert werden: \(error.localizedDescription)")
        }

        if run.isCancelled { return .cancelled }

        do {
            try install(objDir: objDir, objName: objName, output: output)
        } catch {
            return .failed("Das 3D-Modell konnte nicht im Projektordner gespeichert werden: \(error.localizedDescription)")
        }
        return .finished(model: output)
    }

    private static func clampedFraction(_ value: Double) -> Double {
        guard value.isFinite else { return 0 }
        return min(max(value, 0), 1)
    }

    private struct StepFailure: Error {
        let message: String
    }

    private static func convertToOBJ(usdz: URL, obj: URL) throws {
        let failed = StepFailure(message: "Das 3D-Modell konnte nicht als OBJ gespeichert werden.")
        guard MDLAsset.canExportFileExtension("obj") else { throw failed }
        let asset = MDLAsset(url: usdz)
        guard asset.count > 0 else { throw failed }
        try asset.export(to: obj)
        guard FileManager.default.fileExists(atPath: obj.path) else { throw failed }
    }

    /// Verschiebt das umgewandelte Modell in den Ordner von `output`. Das alte Modell wird
    /// zuerst entfernt und die OBJ-Datei zuletzt verschoben: Existiert `output`, ist das
    /// neue Modell vollständig.
    private static func install(objDir: URL, objName: String, output: URL) throws {
        let fm = FileManager.default
        let targetDir = output.deletingLastPathComponent()
        try fm.createDirectory(at: targetDir, withIntermediateDirectories: true)
        if fm.fileExists(atPath: output.path) {
            try fm.removeItem(at: output)
        }
        let items = try fm.contentsOfDirectory(at: objDir, includingPropertiesForKeys: nil)
        for item in items where item.lastPathComponent != objName {
            let destination = targetDir.appendingPathComponent(item.lastPathComponent)
            if fm.fileExists(atPath: destination.path) {
                try fm.removeItem(at: destination)
            }
            try fm.moveItem(at: item, to: destination)
        }
        try fm.moveItem(at: objDir.appendingPathComponent(objName), to: output)
    }
}

// MARK: - Ein Lauf

/// Hält Sitzung und Verarbeitungs-Task eines Laufs, damit `cancel()` und `onTermination`
/// beide abbrechen können, egal in welcher Reihenfolge sie eintreffen.
private final class Run: @unchecked Sendable {
    let id = UUID()
    private let lock = NSLock()
    private var cancelled = false
    private var session: PhotogrammetrySession?
    private var task: Task<Void, Never>?

    var isCancelled: Bool {
        lock.withLock { cancelled }
    }

    /// Merkt sich die Sitzung. Gibt `false` zurück, wenn der Lauf schon abgebrochen wurde.
    func attach(_ session: PhotogrammetrySession) -> Bool {
        lock.withLock { () -> Bool in
            if cancelled { return false }
            self.session = session
            return true
        }
    }

    func attach(_ task: Task<Void, Never>) {
        let alreadyCancelled = lock.withLock { () -> Bool in
            self.task = task
            return cancelled
        }
        if alreadyCancelled { task.cancel() }
    }

    func cancel() {
        let (currentSession, currentTask) = lock.withLock {
            () -> (PhotogrammetrySession?, Task<Void, Never>?) in
            cancelled = true
            return (session, task)
        }
        currentSession?.cancel()
        currentTask?.cancel()
    }
}

private extension ReconstructionDetail {
    var requestDetail: PhotogrammetrySession.Request.Detail {
        switch self {
        case .full: return .full
        case .raw: return .raw
        }
    }
}
#endif
