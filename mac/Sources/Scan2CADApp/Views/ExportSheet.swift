#if os(macOS)
import ScanCore
import SwiftUI

/// Dialog „Exportieren“: Formate ankreuzen (Standard: nur STEP).
@MainActor
struct ExportSheet: View {
    @Environment(\.dismiss) private var dismiss
    let onExport: @MainActor ([ExportFormat]) -> Void

    @State private var selected: Set<ExportFormat> = [.stepMesh]

    var body: some View {
        VStack(alignment: .leading, spacing: 16) {
            Text("Exportieren")
                .font(.title2.bold())
            Text("Wähle die Dateiformate. Die Dateien werden im Projektordner im Unterordner „export“ gespeichert; vorhandene Dateien mit gleichem Namen werden ersetzt.")
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)

            VStack(alignment: .leading, spacing: 12) {
                ForEach(ExportFormat.allCases, id: \.self) { format in
                    Toggle(isOn: binding(for: format)) {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(format.title)
                            Text(format.explanation)
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                    .toggleStyle(.checkbox)
                }
            }

            HStack {
                Spacer()
                Button("Abbrechen") {
                    dismiss()
                }
                .keyboardShortcut(.cancelAction)
                Button("Exportieren") {
                    let formats = ExportFormat.allCases.filter { selected.contains($0) }
                    dismiss()
                    onExport(formats)
                }
                .keyboardShortcut(.defaultAction)
                .disabled(selected.isEmpty)
            }
        }
        .padding(20)
        .frame(width: 460)
    }

    private func binding(for format: ExportFormat) -> Binding<Bool> {
        Binding(
            get: { selected.contains(format) },
            set: { isOn in
                if isOn {
                    selected.insert(format)
                } else {
                    selected.remove(format)
                }
            })
    }
}
#endif
