import Foundation
import Observation

public enum WorkflowState: Equatable, Sendable {
    case ready
    case reconstructing(progress: Double)
    case reconstructed(model: URL)
    case exporting
    case exported(EngineResult)
    case failed(message: String)
}

@MainActor
@Observable
public final class ProjectWorkflow {
    public private(set) var state: WorkflowState
    public private(set) var project: ScanProject

    @ObservationIgnored private let store: ProjectStore
    @ObservationIgnored private let reconstructor: Reconstructing
    /// Kann nach der Installation der Engine nachträglich gesetzt werden.
    @ObservationIgnored public var engine: EngineRunning?

    public init(project: ScanProject, store: ProjectStore, reconstructor: Reconstructing, engine: EngineRunning?) {
        self.project = project
        self.store = store
        self.reconstructor = reconstructor
        self.engine = engine
        self.state = Self.idleState(model: store.modelURL(for: project))
    }

    /// Ruhezustand ohne laufende Arbeit: Liegt schon ein Modell vor (z. B. nach einem
    /// abgebrochenen „Neu berechnen“, das das alte Modell unangetastet lässt), ist es
    /// weiter nutzbar und exportierbar.
    private static func idleState(model: URL) -> WorkflowState {
        FileManager.default.fileExists(atPath: model.path) ? .reconstructed(model: model) : .ready
    }

    public func startReconstruction() async {
        switch state {
        case .reconstructing, .exporting: return
        default: break
        }
        state = .reconstructing(progress: 0)
        let events = reconstructor.reconstruct(
            images: URL(fileURLWithPath: project.sourceFolder, isDirectory: true),
            output: store.modelURL(for: project),
            detail: project.detail)
        var terminal = false
        for await event in events {
            switch event {
            case .progress(let value):
                state = .reconstructing(progress: value)
            case .finished(let model):
                state = .reconstructed(model: model)
                terminal = true
            case .failed(let message):
                state = .failed(message: message)
                terminal = true
            case .cancelled:
                state = Self.idleState(model: store.modelURL(for: project))
                terminal = true
            }
            if terminal { break }
        }
        if !terminal {
            if Task.isCancelled {
                reconstructor.cancel()
                state = Self.idleState(model: store.modelURL(for: project))
                return
            }
            state = .failed(message: "Die Rekonstruktion wurde unerwartet beendet.")
        }
    }

    public func cancel() {
        reconstructor.cancel()
    }

    public func export(formats: [ExportFormat]) async {
        guard !formats.isEmpty else { return }
        let model: URL
        switch state {
        case .reconstructed(let url): model = url
        case .exported: model = store.modelURL(for: project)
        case .failed:
            model = store.modelURL(for: project)
            guard FileManager.default.fileExists(atPath: model.path) else { return }
        default: return
        }
        guard let engine else {
            state = .failed(message: ScanCoreError.engineNotFound.errorDescription ?? "")
            return
        }
        state = .exporting
        let exportDir = store.exportDir(for: project)
        do {
            do {
                try FileManager.default.createDirectory(at: exportDir, withIntermediateDirectories: true)
            } catch {
                throw ScanCoreError.ioFailed(error.localizedDescription)
            }
            let job = makeExportJob(model: model, exportDir: exportDir, baseName: project.name, formats: formats)
            let result = try await engine.run(job, workDir: exportDir)
            if result.ok {
                project.lastResult = result
                try store.save(project)
                state = .exported(result)
            } else {
                state = .failed(message: result.error?.message ?? "Der Export ist fehlgeschlagen.")
            }
        } catch let error as ScanCoreError {
            state = .failed(message: error.errorDescription ?? "Der Export ist fehlgeschlagen.")
        } catch {
            state = .failed(message: "Der Export ist fehlgeschlagen: \(error.localizedDescription)")
        }
    }
}
