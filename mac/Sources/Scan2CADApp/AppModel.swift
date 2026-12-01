import Foundation
import Observation
import ScanCore

/// Schlüssel in `UserDefaults`.
enum DefaultsKeys {
    /// Vom Nutzer eingetragener Pfad zur Engine (leer = automatisch suchen).
    static let enginePath = "enginePath"
}

/// Ergebnis von „Engine testen“.
enum EngineCheck: Equatable {
    case found(version: String, path: String)
    case failed(String)
}

/// Zustand der ganzen App: Projektliste, Auswahl, Engine und je Projekt ein `ProjectWorkflow`.
///
/// Die Workflows bleiben erhalten, solange die App läuft. Ein Projektwechsel in der
/// Seitenleiste bricht deshalb eine laufende Berechnung nicht ab. Jeder Workflow hat seinen
/// eigenen Reconstructor, weil dessen `cancel()` alle Läufe dieses Objekts beendet.
///
/// Diese Datei enthält keine Oberfläche und wird auch unter Linux übersetzt (nur zur Prüfung).
@MainActor
@Observable
final class AppModel {
    /// Ordner aller Projekte (`~/Documents/Scan2CAD`).
    let projectsRoot: URL
    var store: ProjectStore { ProjectStore(root: projectsRoot) }
    private(set) var projects: [ScanProject] = []
    var selectedProjectName: String?
    private(set) var listError: String?
    private(set) var engineURL: URL?
    private(set) var workflows: [String: ProjectWorkflow] = [:]
    /// Beginn der laufenden Berechnung je Projektname (für die Zeitanzeige).
    private(set) var reconstructionStarts: [String: Date] = [:]
    /// Dauer der letzten erfolgreichen Berechnung je Projektname.
    private(set) var reconstructionDurations: [String: TimeInterval] = [:]

    private let makeReconstructor: @MainActor @Sendable () -> Reconstructing
    @ObservationIgnored private var reconstructionTasks: [String: Task<Void, Never>] = [:]
    @ObservationIgnored private var loaded = false

    /// `nonisolated`, damit die App das Modell als Startwert einer `@State`-Eigenschaft anlegen
    /// kann. Geladen wird erst mit `loadIfNeeded()` auf dem Main Actor.
    nonisolated init(projectsRoot: URL = ProjectStore.defaultRoot(),
                     makeReconstructor: @escaping @MainActor @Sendable () -> Reconstructing) {
        self.projectsRoot = projectsRoot
        self.makeReconstructor = makeReconstructor
    }

    func loadIfNeeded() {
        guard !loaded else { return }
        loaded = true
        relocateEngine()
        reloadProjects()
    }

    // MARK: - Projekte

    func reloadProjects() {
        do {
            projects = try store.list()
            listError = nil
        } catch {
            listError = userMessage(error)
        }
        syncWorkflows()
        if let selected = selectedProjectName, !projects.contains(where: { $0.name == selected }) {
            selectedProjectName = nil
        }
        if selectedProjectName == nil {
            selectedProjectName = projects.first?.name
        }
    }

    /// Passt die Workflows an die geladene Projektliste an. Ein Workflow wird ersetzt, wenn
    /// unter seinem Namen inzwischen ein anderes Projekt liegt (z. B. Ordner gelöscht und mit
    /// anderen Fotos neu angelegt), und entfernt, wenn das Projekt fehlt. Laufende
    /// Berechnungen oder Exporte bleiben unangetastet.
    private func syncWorkflows() {
        let current = Dictionary(projects.map { ($0.name, $0) }, uniquingKeysWith: { first, _ in first })
        for (name, workflow) in workflows {
            if let project = current[name], Self.isSameProject(project, workflow.project) { continue }
            if isBusy(workflow) { continue }
            workflows[name] = nil
            reconstructionDurations[name] = nil
        }
        for project in projects where workflows[project.name] == nil {
            workflows[project.name] = ProjectWorkflow(
                project: project, store: store, reconstructor: makeReconstructor(), engine: engineRunner)
        }
    }

    private static func isSameProject(_ a: ScanProject, _ b: ScanProject) -> Bool {
        a.created == b.created && a.sourceFolder == b.sourceFolder && a.detail == b.detail
    }

    private func isBusy(_ workflow: ProjectWorkflow) -> Bool {
        if reconstructionTasks[workflow.project.name] != nil { return true }
        switch workflow.state {
        case .reconstructing, .exporting: return true
        default: return false
        }
    }

    @discardableResult
    func createProject(name: String, sourceFolder: URL, detail: ReconstructionDetail) throws -> ScanProject {
        let project = try store.create(name: name, sourceFolder: sourceFolder, detail: detail)
        reloadProjects()
        selectedProjectName = project.name
        return project
    }

    func workflow(named name: String) -> ProjectWorkflow? {
        workflows[name]
    }

    // MARK: - Rekonstruktion und Export

    func startReconstruction(_ workflow: ProjectWorkflow) {
        let name = workflow.project.name
        guard reconstructionTasks[name] == nil else { return }
        switch workflow.state {
        case .reconstructing, .exporting: return
        default: break
        }
        reconstructionStarts[name] = Date()
        reconstructionDurations[name] = nil
        reconstructionTasks[name] = Task { [weak self] in
            await workflow.startReconstruction()
            guard let self else { return }
            // Nach einem Abbruch steht wieder das alte Modell bereit (`.reconstructed`); eine
            // Dauer gibt es nur, wenn dieser Lauf das Modell neu geschrieben hat.
            if case .reconstructed(let modelURL) = workflow.state,
               let start = self.reconstructionStarts[name],
               let modified = (try? FileManager.default.attributesOfItem(atPath: modelURL.path))?[.modificationDate] as? Date,
               modified >= start {
                self.reconstructionDurations[name] = Date().timeIntervalSince(start)
            }
            self.reconstructionStarts[name] = nil
            self.reconstructionTasks[name] = nil
        }
    }

    func cancelReconstruction(_ workflow: ProjectWorkflow) {
        workflow.cancel()
        // Deckt auch den Fall ab, dass der Task noch nicht losgelaufen ist.
        reconstructionTasks[workflow.project.name]?.cancel()
    }

    func export(_ workflow: ProjectWorkflow, formats: [ExportFormat]) {
        // Falls die Engine inzwischen installiert wurde, wird sie hier gefunden.
        relocateEngine()
        Task {
            await workflow.export(formats: formats)
        }
    }

    // MARK: - Engine

    private var engineRunner: EngineRunning? {
        engineURL.map { ProcessEngineRunner(executable: $0) }
    }

    /// Sucht die Engine neu (nach Änderung der Einstellungen oder Installation) und gibt sie
    /// an alle Workflows weiter.
    func relocateEngine() {
        let locator = Self.engineLocator(
            overridePath: UserDefaults.standard.string(forKey: DefaultsKeys.enginePath),
            environmentPath: ProcessInfo.processInfo.environment["PATH"],
            homeDirectory: FileManager.default.homeDirectoryForCurrentUser)
        engineURL = locator.locate()
        let runner = engineRunner
        for workflow in workflows.values {
            workflow.engine = runner
        }
    }

    func testEngine() async -> EngineCheck {
        relocateEngine()
        guard let url = engineURL else {
            return .failed(ScanCoreError.engineNotFound.errorDescription ?? "Die Engine wurde nicht gefunden.")
        }
        do {
            let version = try await ProcessEngineRunner(executable: url).version()
            return .found(version: version, path: url.path)
        } catch ScanCoreError.engineOutputUnreadable(let detail) {
            let base = ScanCoreError.engineOutputUnreadable(detail).errorDescription ?? ""
            return .failed(detail.isEmpty ? base : base + "\n" + detail)
        } catch {
            return .failed(userMessage(error))
        }
    }

    /// Ein aus Xcode gestartetes Programm hat oft nur einen kurzen `PATH`
    /// (`/usr/bin:/bin:…`). Deshalb werden die üblichen Orte für Homebrew und pip ergänzt.
    nonisolated static func engineLocator(overridePath: String?, environmentPath: String?,
                                          homeDirectory: URL) -> EngineLocator {
        let trimmed = overridePath?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        let override = trimmed.isEmpty ? nil : (trimmed as NSString).expandingTildeInPath
        let extra = ["/opt/homebrew/bin", "/usr/local/bin",
                     homeDirectory.appendingPathComponent(".local/bin").path]
        let path = ([environmentPath ?? ""] + extra).filter { !$0.isEmpty }.joined(separator: ":")
        return EngineLocator(overridePath: override,
                             appSupportDir: EngineLocator.defaultAppSupportDir(),
                             pathEnv: path)
    }
}
