#if os(macOS)
import AppKit
import SwiftUI

/// Farbiger Hinweiskasten: Warnungen gelb, Fehler rot, Erfolg grün.
@MainActor
struct MessageBox: View {
    enum Kind {
        case warning, error, success
    }

    let kind: Kind
    let text: String

    init(_ kind: Kind, _ text: String) {
        self.kind = kind
        self.text = text
    }

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            icon
            Text(text)
                .foregroundStyle(kind == .error ? Color.red : Color.primary)
                .fixedSize(horizontal: false, vertical: true)
                .textSelection(.enabled)
        }
        .padding(10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(tint.opacity(0.15), in: RoundedRectangle(cornerRadius: 8))
        .overlay {
            RoundedRectangle(cornerRadius: 8)
                .strokeBorder(tint.opacity(0.7), lineWidth: 1)
        }
    }

    private var tint: Color {
        switch kind {
        case .warning: return .yellow
        case .error: return .red
        case .success: return .green
        }
    }

    @ViewBuilder
    private var icon: some View {
        switch kind {
        case .warning:
            Image(systemName: "exclamationmark.triangle.fill")
                .symbolRenderingMode(.multicolor)
        case .error:
            Image(systemName: "xmark.octagon.fill")
                .foregroundStyle(Color.red)
        case .success:
            Image(systemName: "checkmark.circle.fill")
                .foregroundStyle(Color.green)
        }
    }
}

/// Öffnet ein Finder-Fenster und markiert die Datei bzw. den Ordner.
@MainActor
func revealInFinder(_ url: URL) {
    NSWorkspace.shared.activateFileViewerSelecting([url])
}
#endif
