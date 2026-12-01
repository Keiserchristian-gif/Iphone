#if os(macOS)
import AppKit
import ScanCore
import SwiftUI

/// Dialog „Neues Projekt“: Name, Fotoordner (mit Prüfung) und Detailstufe.
@MainActor
struct NewProjectSheet: View {
    @Environment(AppModel.self) private var model
    @Environment(\.dismiss) private var dismiss

    @State private var name = ""
    @State private var folder: URL?
    @State private var check: PhotoFolderCheck?
    @State private var folderError: String?
    @State private var detail: ReconstructionDetail = .full
    @State private var createError: String?

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            Text("Neues Projekt")
                .font(.title2.bold())

            Form {
                TextField("Name", text: $name, prompt: Text("z. B. Halterung"))

                LabeledContent("Fotoordner") {
                    HStack {
                        Text(folder?.path ?? "Kein Ordner gewählt")
                            .lineLimit(1)
                            .truncationMode(.middle)
                            .foregroundStyle(folder == nil ? Color.secondary : Color.primary)
                        Spacer()
                        Button("Ordner wählen…") {
                            chooseFolder()
                        }
                    }
                }

                Picker("Detailstufe", selection: $detail) {
                    ForEach(ReconstructionDetail.allCases, id: \.self) { option in
                        Text(option.title).tag(option)
                    }
                }
                .pickerStyle(.radioGroup)
            }

            Text("„Hoch“ reicht in den meisten Fällen. „Maximal“ dauert deutlich länger und erzeugt sehr große Modelle.")
                .font(.callout)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)

            if let check {
                MessageBox(.success, "\(check.images.count) Fotos gefunden.")
                ForEach(check.warnings, id: \.self) { warning in
                    MessageBox(.warning, warning)
                }
            }
            if let folderError {
                MessageBox(.error, folderError)
            }
            if let createError {
                MessageBox(.error, createError)
            }

            HStack {
                Spacer()
                Button("Abbrechen") {
                    dismiss()
                }
                .keyboardShortcut(.cancelAction)
                Button("Anlegen") {
                    create()
                }
                .keyboardShortcut(.defaultAction)
                .disabled(!canCreate)
            }
        }
        .padding(20)
        .frame(width: 540)
    }

    private var trimmedName: String {
        name.trimmingCharacters(in: .whitespacesAndNewlines)
    }

    private var canCreate: Bool {
        !trimmedName.isEmpty && folder != nil && check != nil
    }

    private func chooseFolder() {
        let panel = NSOpenPanel()
        panel.canChooseDirectories = true
        panel.canChooseFiles = false
        panel.allowsMultipleSelection = false
        panel.canCreateDirectories = false
        panel.prompt = "Auswählen"
        panel.message = "Wähle den Ordner mit den Fotos des Objekts."
        guard panel.runModal() == .OK, let url = panel.url else { return }

        folder = url
        createError = nil
        if trimmedName.isEmpty {
            name = url.lastPathComponent
        }
        do {
            check = try PhotoFolderCheck.inspect(url)
            folderError = nil
        } catch {
            check = nil
            folderError = userMessage(error)
        }
    }

    private func create() {
        guard let folder, canCreate else { return }
        do {
            try model.createProject(name: trimmedName, sourceFolder: folder, detail: detail)
            dismiss()
        } catch {
            createError = userMessage(error)
        }
    }
}
#endif
