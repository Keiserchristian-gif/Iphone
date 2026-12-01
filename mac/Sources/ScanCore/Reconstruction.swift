import Foundation

public enum ReconstructionDetail: String, Codable, CaseIterable {
    case full, raw
}

public enum ReconstructionEvent: Equatable {
    case progress(Double)
    case finished(model: URL)
    case failed(String)
    case cancelled
}

public protocol Reconstructing {
    /// `output` ist der Ziel-OBJ-Pfad (`ProjectStore.modelURL`).
    func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent>
    func cancel()
}
