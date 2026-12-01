import Foundation

public struct PhotoFolderCheck: Equatable {
    public let images: [URL]
    public let warnings: [String]

    static let imageExtensions: Set<String> = ["heic", "heif", "jpg", "jpeg", "png", "tif", "tiff"]

    public static func inspect(_ folder: URL) throws -> PhotoFolderCheck {
        let entries: [URL]
        do {
            entries = try FileManager.default.contentsOfDirectory(
                at: folder, includingPropertiesForKeys: [.isDirectoryKey], options: [.skipsHiddenFiles])
        } catch {
            throw ScanCoreError.ioFailed(error.localizedDescription)
        }
        let images = entries
            .filter { url in
                guard imageExtensions.contains(url.pathExtension.lowercased()) else { return false }
                let isDir = (try? url.resourceValues(forKeys: [.isDirectoryKey]).isDirectory) ?? false
                return !isDir
            }
            .sorted { $0.lastPathComponent < $1.lastPathComponent }
        guard !images.isEmpty else { throw ScanCoreError.noImages(folder.path) }
        var warnings: [String] = []
        if images.count < 20 {
            warnings.append("Nur \(images.count) Fotos gefunden. Für gute Ergebnisse werden mindestens 20, besser 50–100 Fotos rundum empfohlen.")
        }
        return PhotoFolderCheck(images: images, warnings: warnings)
    }
}
