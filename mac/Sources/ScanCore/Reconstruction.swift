import Foundation

public enum ReconstructionDetail: String, Codable, CaseIterable, Sendable {
    case full, raw
}

public enum ReconstructionEvent: Equatable, Sendable {
    case progress(Double)
    case finished(model: URL)
    case failed(String)
    case cancelled
}

/// Vertrag: Der Stream liefert beliebig viele `.progress`-Ereignisse und danach genau ein
/// Abschlussereignis (`.finished`, `.failed` oder `.cancelled`) und endet dann.
/// Nach `cancel()` muss `.cancelled` geliefert werden. Implementierungen müssen die
/// zugrunde liegende Arbeit in `onTermination` des Streams abbrechen.
public protocol Reconstructing {
    /// `output` ist der Ziel-OBJ-Pfad (`ProjectStore.modelURL`).
    func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent>
    func cancel()
}
