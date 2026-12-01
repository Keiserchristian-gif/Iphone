#if os(macOS)
import ScanCore
import SwiftUI

/// Rechte Seite: ein Projekt von der Berechnung bis zum Export.
@MainActor
struct ProjectDetailView: View {
    @Environment(AppModel.self) private var model
    let workflow: ProjectWorkflow
    @State private var showingExport = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                header
                Divider()
                stateSection
                results
                preview
            }
            .padding(24)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .navigationTitle(workflow.project.name)
        .sheet(isPresented: $showingExport) {
            ExportSheet { formats in
                model.export(workflow, formats: formats)
            }
        }
    }

    // MARK: - Kopf

    private var project: ScanProject {
        workflow.project
    }

    private var header: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(project.name)
                .font(.largeTitle.bold())
            Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 6) {
                GridRow {
                    Text("Angelegt").foregroundStyle(.secondary)
                    Text(project.created, format: .dateTime.day().month().year().hour().minute())
                }
                GridRow {
                    Text("Fotoordner").foregroundStyle(.secondary)
                    HStack {
                        Text(project.sourceFolder)
                            .lineLimit(1)
                            .truncationMode(.middle)
                            .textSelection(.enabled)
                        Button("Im Finder zeigen") {
                            revealInFinder(URL(fileURLWithPath: project.sourceFolder, isDirectory: true))
                        }
                        .buttonStyle(.link)
                    }
                }
                GridRow {
                    Text("Detailstufe").foregroundStyle(.secondary)
                    Text(project.detail.title)
                }
                GridRow {
                    Text("Projektordner").foregroundStyle(.secondary)
                    Button("Im Finder zeigen") {
                        revealInFinder(model.store.folder(for: project))
                    }
                    .buttonStyle(.link)
                }
            }
        }
    }

    // MARK: - Zustand

    @ViewBuilder
    private var stateSection: some View {
        switch workflow.state {
        case .ready:
            if modelExists {
                // Z. B. „Neu berechnen“ abgebrochen: Das bisherige Modell ist weiterhin gültig.
                reconstructedControls
            } else {
                VStack(alignment: .leading, spacing: 10) {
                    Text("Noch kein 3D-Modell berechnet.")
                        .font(.headline)
                    reconstructButton(title: "3D-Modell berechnen", prominent: true)
                    Text("Die Berechnung läuft auf diesem Mac und dauert je nach Anzahl der Fotos einige Minuten.")
                        .font(.callout)
                        .foregroundStyle(.secondary)
                }
            }

        case .reconstructing(let progress):
            VStack(alignment: .leading, spacing: 10) {
                Text("3D-Modell wird berechnet …")
                    .font(.headline)
                ProgressView(value: progress) {
                    EmptyView()
                } currentValueLabel: {
                    Text(Formatting.percent(progress))
                }
                HStack {
                    if let start = model.reconstructionStarts[project.name] {
                        TimelineView(.periodic(from: start, by: 1)) { context in
                            Text("Laufzeit: " + Formatting.duration(context.date.timeIntervalSince(start)))
                                .monospacedDigit()
                                .foregroundStyle(.secondary)
                        }
                    }
                    Spacer()
                    Button("Abbrechen") {
                        model.cancelReconstruction(workflow)
                    }
                }
                Text(verbatim: "Am Anfang kann der Fortschritt eine Weile bei 0 % stehen. Du kannst währenddessen andere Projekte ansehen.")
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }

        case .reconstructed:
            reconstructedControls

        case .exporting:
            HStack(spacing: 10) {
                ProgressView()
                    .controlSize(.small)
                Text("Exportiere … Die Engine bereitet das Netz auf und schreibt die Dateien.")
            }

        case .exported:
            VStack(alignment: .leading, spacing: 10) {
                MessageBox(.success, "Export abgeschlossen.")
                HStack {
                    exportButton(title: "Erneut exportieren…")
                    reconstructButton(title: "Neu berechnen", prominent: false)
                }
            }

        case .failed(let message):
            VStack(alignment: .leading, spacing: 10) {
                MessageBox(.error, message)
                HStack {
                    if modelExists {
                        exportButton(title: "Exportieren…")
                    }
                    reconstructButton(title: modelExists ? "Neu berechnen" : "3D-Modell berechnen",
                                      prominent: !modelExists)
                }
            }
        }
    }

    private var reconstructedControls: some View {
        VStack(alignment: .leading, spacing: 10) {
            modelReadyLabel
            HStack {
                exportButton(title: "Exportieren…")
                reconstructButton(title: "Neu berechnen", prominent: false)
            }
        }
    }

    private var modelReadyLabel: some View {
        VStack(alignment: .leading, spacing: 4) {
            Label("3D-Modell fertig", systemImage: "checkmark.circle.fill")
                .font(.headline)
                .foregroundStyle(Color.green)
            if let duration = model.reconstructionDurations[project.name] {
                Text("Berechnet in " + Formatting.duration(duration) + ".")
                    .foregroundStyle(.secondary)
            }
        }
    }

    @ViewBuilder
    private func reconstructButton(title: String, prominent: Bool) -> some View {
        let button = Button {
            model.startReconstruction(workflow)
        } label: {
            Label(title, systemImage: "cube")
        }
        .controlSize(.large)
        if prominent {
            button.buttonStyle(.borderedProminent)
        } else {
            button
        }
    }

    private func exportButton(title: String) -> some View {
        Button {
            showingExport = true
        } label: {
            Label(title, systemImage: "square.and.arrow.up")
        }
        .buttonStyle(.borderedProminent)
        .controlSize(.large)
    }

    // MARK: - Vorschau

    private var modelURL: URL {
        model.store.modelURL(for: project)
    }

    private var modelExists: Bool {
        FileManager.default.fileExists(atPath: modelURL.path)
    }

    @ViewBuilder
    private var preview: some View {
        if case .reconstructing = workflow.state {
            EmptyView()
        } else if modelExists {
            VStack(alignment: .leading, spacing: 6) {
                ModelPreview(url: modelURL, stamp: modificationDate(of: modelURL))
                    .frame(minHeight: 380, idealHeight: 460)
                    .clipShape(RoundedRectangle(cornerRadius: 10))
                Text("Vorschau: Ziehen dreht das Modell, Scrollen oder Zwei-Finger-Geste zoomt.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
    }

    // MARK: - Ergebnis

    @ViewBuilder
    private var results: some View {
        switch workflow.state {
        case .exported(let result):
            ExportResultView(title: "Exportierte Dateien", result: result)
        case .reconstructed, .ready:
            if let last = project.lastResult, lastResultIsCurrent(last) {
                ExportResultView(title: "Letzter Export", result: last)
            }
        default:
            EmptyView()
        }
    }

    /// Ein gespeicherter Export wird nur gezeigt, wenn alle Dateien noch da und nicht älter als
    /// das aktuelle 3D-Modell sind (sonst stammt er von einer früheren Berechnung).
    private func lastResultIsCurrent(_ result: EngineResult) -> Bool {
        guard let outputs = result.outputs, !outputs.isEmpty,
              let modelDate = modificationDate(of: modelURL) else { return false }
        return outputs.allSatisfy { output in
            guard let date = modificationDate(of: URL(fileURLWithPath: output.path)) else { return false }
            return date >= modelDate
        }
    }

    private func modificationDate(of url: URL) -> Date? {
        (try? FileManager.default.attributesOfItem(atPath: url.path))?[.modificationDate] as? Date
    }
}

/// Dateien, Statistik und Warnungen eines erfolgreichen Exports.
@MainActor
private struct ExportResultView: View {
    let title: String
    let result: EngineResult

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(title)
                .font(.title3.bold())

            ForEach(result.warnings ?? [], id: \.self) { warning in
                MessageBox(.warning, warning)
            }

            ForEach(result.outputs ?? [], id: \.path) { output in
                HStack {
                    Image(systemName: "doc")
                        .foregroundStyle(.secondary)
                    VStack(alignment: .leading, spacing: 2) {
                        Text(ExportFormat.title(forEngineFormat: output.format))
                            .font(.headline)
                        Text(URL(fileURLWithPath: output.path).lastPathComponent)
                            .font(.caption)
                            .foregroundStyle(.secondary)
                            .textSelection(.enabled)
                    }
                    Spacer()
                    Button("Im Finder zeigen") {
                        revealInFinder(URL(fileURLWithPath: output.path))
                    }
                }
            }

            if let stats = result.stats {
                Divider()
                Grid(alignment: .leading, horizontalSpacing: 12, verticalSpacing: 6) {
                    GridRow {
                        Text("Dreiecke").foregroundStyle(.secondary)
                        Text(Formatting.integer(stats.triangles))
                    }
                    GridRow {
                        Text("Geschlossen").foregroundStyle(.secondary)
                        Text(stats.watertight ? "ja" : "nein")
                    }
                    GridRow {
                        Text("Maße").foregroundStyle(.secondary)
                        Text(Formatting.dimensions(stats.bboxMM))
                            .textSelection(.enabled)
                    }
                    if stats.removedComponents > 0 {
                        GridRow {
                            Text("Entfernte Splitter").foregroundStyle(.secondary)
                            Text(Formatting.integer(stats.removedComponents))
                        }
                    }
                    if stats.filledHoles {
                        GridRow {
                            Text("Löcher gefüllt").foregroundStyle(.secondary)
                            Text("ja")
                        }
                    }
                }
            }

            if let version = result.engineVersion {
                Text("Engine-Version " + version)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
        }
        .padding(16)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Color.secondary.opacity(0.08), in: RoundedRectangle(cornerRadius: 10))
    }
}
#endif
