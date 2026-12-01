import Foundation
import ScanCore

/// Deutsche Zahlen- und Zeitangaben für die Oberfläche (Dezimalkomma, Tausenderpunkt).
/// Enthält keine Oberfläche und wird auch unter Linux übersetzt.
enum Formatting {
    private static let germanLocale = Locale(identifier: "de_DE")

    static func decimal(_ value: Double, fractionDigits: Int) -> String {
        let formatter = NumberFormatter()
        formatter.locale = germanLocale
        formatter.numberStyle = .decimal
        formatter.maximumFractionDigits = fractionDigits
        formatter.minimumFractionDigits = fractionDigits
        // Vorher selbst runden: Die Stellenbegrenzung des Formatters greift nicht überall.
        let factor = pow(10, Double(fractionDigits))
        let rounded = (value * factor).rounded() / factor
        return formatter.string(from: NSNumber(value: rounded)) ?? String(format: "%.\(fractionDigits)f", rounded)
    }

    static func integer(_ value: Int) -> String {
        let formatter = NumberFormatter()
        formatter.locale = germanLocale
        formatter.numberStyle = .decimal
        formatter.maximumFractionDigits = 0
        return formatter.string(from: NSNumber(value: value)) ?? String(value)
    }

    /// Maße der Bounding Box, z. B. „100,0 × 50,0 × 25,0 mm“.
    static func dimensions(_ bboxMM: [Double]) -> String {
        guard !bboxMM.isEmpty else { return "–" }
        return bboxMM.map { decimal($0, fractionDigits: 1) }.joined(separator: " × ") + " mm"
    }

    /// Fortschritt 0…1 als „42 %“.
    static func percent(_ fraction: Double) -> String {
        let clamped = fraction.isFinite ? min(max(fraction, 0), 1) : 0
        return "\(Int((clamped * 100).rounded())) %"
    }

    /// Dauer als „35 s“, „4 min 05 s“ oder „1 h 02 min“.
    static func duration(_ seconds: TimeInterval) -> String {
        let total = max(0, Int(seconds.rounded(.down)))
        let hours = total / 3600
        let minutes = (total % 3600) / 60
        let secs = total % 60
        if hours > 0 { return "\(hours) h " + twoDigits(minutes) + " min" }
        if minutes > 0 { return "\(minutes) min " + twoDigits(secs) + " s" }
        return "\(secs) s"
    }

    private static func twoDigits(_ value: Int) -> String {
        value < 10 ? "0\(value)" : "\(value)"
    }
}

extension ReconstructionDetail {
    var title: String {
        switch self {
        case .full: return "Hoch (full)"
        case .raw: return "Maximal (raw)"
        }
    }
}

extension ExportFormat {
    /// Kurze Erklärung im Export-Dialog.
    var explanation: String {
        switch self {
        case .stepMesh: return "Für Fusion 360 und andere CAD-Programme (ein Körper aus Dreiecksflächen)."
        case .stl: return "Für 3D-Druck und Slicer."
        case .obj: return "Allgemeines 3D-Format (nur Geometrie, ohne Farben)."
        }
    }

    /// Titel zu einem Formatnamen aus dem Engine-Ergebnis, z. B. „step-mesh“ → „STEP (Netz)“.
    static func title(forEngineFormat format: String) -> String {
        ExportFormat(rawValue: format)?.title ?? format.uppercased()
    }
}

/// Fehlertext für den Nutzer (bevorzugt die deutsche Beschreibung aus `ScanCoreError`).
func userMessage(_ error: Error) -> String {
    if let localized = error as? LocalizedError, let description = localized.errorDescription {
        return description
    }
    return error.localizedDescription
}
