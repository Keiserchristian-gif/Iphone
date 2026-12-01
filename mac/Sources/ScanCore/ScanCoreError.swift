import Foundation

public enum ScanCoreError: LocalizedError, Equatable {
    case engineNotFound
    case engineFailed(code: String, message: String)
    case engineOutputUnreadable(String)
    case noImages(String)
    case projectExists(String)
    case ioFailed(String)

    public var errorDescription: String? {
        switch self {
        case .engineNotFound:
            return "Die scan2cad-Engine wurde nicht gefunden. Bitte führe engine/scripts/install-mac.sh aus oder trage den Pfad in den Einstellungen ein."
        case .engineFailed(_, let message):
            return message
        case .engineOutputUnreadable:
            return "Die Antwort der Engine konnte nicht gelesen werden."
        case .noImages(let path):
            return "Im Ordner \(path) wurden keine Fotos gefunden."
        case .projectExists(let name):
            return "Ein Projekt mit dem Namen „\(name)“ existiert bereits."
        case .ioFailed(let detail):
            return "Dateifehler: \(detail)"
        }
    }
}
