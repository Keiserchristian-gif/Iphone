#if os(macOS)
import ScanCore
import SwiftUI

/// Seitenleiste: alle Projekte aus `~/Documents/Scan2CAD` und „Neues Projekt…“.
@MainActor
struct ProjectListView: View {
    @Environment(AppModel.self) private var model
    @State private var showingNewProject = false

    var body: some View {
        @Bindable var model = model

        List(selection: $model.selectedProjectName) {
            ForEach(model.projects, id: \.name) { project in
                ProjectRow(project: project, workflow: model.workflow(named: project.name))
                    .tag(project.name)
            }
        }
        .overlay {
            if model.projects.isEmpty {
                ContentUnavailableView(
                    "Noch keine Projekte",
                    systemImage: "folder",
                    description: Text("Lege mit „Neues Projekt…“ ein Projekt aus einem Fotoordner an."))
            }
        }
        .safeAreaInset(edge: .bottom) {
            VStack(alignment: .leading, spacing: 8) {
                if let listError = model.listError {
                    MessageBox(.error, listError)
                }
                if model.engineURL == nil {
                    VStack(alignment: .leading, spacing: 4) {
                        MessageBox(.warning, "Die scan2cad-Engine wurde nicht gefunden. Ohne sie ist kein Export möglich.")
                        SettingsLink {
                            Text("Einstellungen öffnen")
                        }
                    }
                }
                Button {
                    showingNewProject = true
                } label: {
                    Label("Neues Projekt…", systemImage: "plus")
                        .frame(maxWidth: .infinity)
                }
                .controlSize(.large)
            }
            .padding(10)
        }
        .toolbar {
            ToolbarItem {
                Button {
                    model.reloadProjects()
                    model.relocateEngine()
                } label: {
                    Label("Aktualisieren", systemImage: "arrow.clockwise")
                }
                .help("Projektliste neu laden und Engine neu suchen")
            }
        }
        .navigationTitle("Projekte")
        .sheet(isPresented: $showingNewProject) {
            NewProjectSheet()
                .environment(model)
        }
    }
}

@MainActor
private struct ProjectRow: View {
    let project: ScanProject
    let workflow: ProjectWorkflow?

    var body: some View {
        HStack {
            VStack(alignment: .leading, spacing: 2) {
                Text(project.name)
                    .font(.headline)
                Text(project.created, format: .dateTime.day().month().year().hour().minute())
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }
            Spacer()
            status
        }
        .padding(.vertical, 2)
    }

    @ViewBuilder
    private var status: some View {
        switch workflow?.state {
        case .reconstructing, .exporting:
            ProgressView()
                .controlSize(.small)
        case .reconstructed, .exported:
            Image(systemName: "cube.fill")
                .foregroundStyle(.secondary)
                .help("3D-Modell vorhanden")
        case .failed:
            Image(systemName: "exclamationmark.triangle.fill")
                .foregroundStyle(Color.red)
                .help("Fehler")
        case .ready, .none:
            EmptyView()
        }
    }
}
#endif
