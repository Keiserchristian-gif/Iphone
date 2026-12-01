#if os(macOS)
import AppKit
import ScanCore
import SwiftUI

/// Einstellungen (Menü „Scan2CADApp“ → „Einstellungen…“ bzw. ⌘,): Pfad zur Engine und Test.
@MainActor
struct SettingsView: View {
    @Environment(AppModel.self) private var model
    @AppStorage(DefaultsKeys.enginePath) private var enginePath = ""

    @State private var testResult: EngineCheck?
    @State private var testing = false

    var body: some View {
        Form {
            Section("Engine") {
                TextField("Pfad zur Engine", text: $enginePath, prompt: Text("leer = automatisch"))
                HStack {
                    Button("Auswählen…") {
                        chooseEngine()
                    }
                    Button("Zurücksetzen") {
                        enginePath = ""
                    }
                    .disabled(enginePath.isEmpty)
                }
                Text("Suchreihenfolge: 1. der Pfad hier (falls eingetragen), 2. ~/Library/Application Support/Scan2CAD/venv/bin/scan2cad (dort installiert sie install-mac.sh), 3. die Ordner im PATH, ergänzt um /opt/homebrew/bin, /usr/local/bin und ~/.local/bin. Leer lassen = automatisch suchen.")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }

            Section("Test") {
                LabeledContent("Gefundene Engine") {
                    Text(model.engineURL?.path ?? "nicht gefunden")
                        .lineLimit(2)
                        .truncationMode(.middle)
                        .textSelection(.enabled)
                }
                HStack {
                    Button("Engine testen") {
                        runTest()
                    }
                    .disabled(testing)
                    if testing {
                        ProgressView()
                            .controlSize(.small)
                    }
                }
                switch testResult {
                case .found(let version, let path)?:
                    MessageBox(.success, "Engine gefunden – Version \(version)\n\(path)")
                case .failed(let message)?:
                    MessageBox(.error, message)
                case nil:
                    EmptyView()
                }
            }
        }
        .formStyle(.grouped)
        .frame(width: 560)
        .onChange(of: enginePath) {
            model.relocateEngine()
            testResult = nil
        }
        .task {
            model.loadIfNeeded()
        }
    }

    private func runTest() {
        testing = true
        testResult = nil
        Task {
            let result = await model.testEngine()
            testResult = result
            testing = false
        }
    }

    private func chooseEngine() {
        let panel = NSOpenPanel()
        panel.canChooseFiles = true
        panel.canChooseDirectories = false
        panel.allowsMultipleSelection = false
        panel.showsHiddenFiles = true
        panel.treatsFilePackagesAsDirectories = true
        panel.prompt = "Auswählen"
        panel.message = "Wähle das Programm „scan2cad“ (z. B. im Ordner venv/bin)."
        let venvBin = EngineLocator.defaultAppSupportDir().appendingPathComponent("venv/bin", isDirectory: true)
        if FileManager.default.fileExists(atPath: venvBin.path) {
            panel.directoryURL = venvBin
        }
        guard panel.runModal() == .OK, let url = panel.url else { return }
        enginePath = url.path
    }
}
#endif
