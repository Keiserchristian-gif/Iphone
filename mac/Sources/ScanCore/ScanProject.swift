import Foundation

public struct ScanProject: Codable, Equatable {
    public var name: String
    public var created: Date
    public var sourceFolder: String
    public var detail: ReconstructionDetail
    public var lastResult: EngineResult?

    public init(name: String, created: Date, sourceFolder: String, detail: ReconstructionDetail, lastResult: EngineResult? = nil) {
        self.name = name
        self.created = created
        self.sourceFolder = sourceFolder
        self.detail = detail
        self.lastResult = lastResult
    }
}

public struct ProjectStore {
    public let root: URL

    public init(root: URL) {
        self.root = root
    }

    public static func defaultRoot() -> URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Documents", isDirectory: true)
            .appendingPathComponent("Scan2CAD", isDirectory: true)
    }

    private static func normalized(_ s: String) -> String {
        s.precomposedStringWithCanonicalMapping
    }

    public func create(name: String, sourceFolder: URL, detail: ReconstructionDetail) throws -> ScanProject {
        let clean = Self.normalized(
            name.replacingOccurrences(of: "/", with: "-").replacingOccurrences(of: ":", with: "-")
                .trimmingCharacters(in: .whitespacesAndNewlines))
        guard !clean.isEmpty else { throw ScanCoreError.ioFailed("Der Projektname ist leer.") }
        let fm = FileManager.default
        do {
            try fm.createDirectory(at: root, withIntermediateDirectories: true)
            let existing = try fm.contentsOfDirectory(atPath: root.path)
            if existing.contains(where: { Self.normalized($0).caseInsensitiveCompare(clean) == .orderedSame }) {
                throw ScanCoreError.projectExists(clean)
            }
            let project = ScanProject(
                name: clean,
                created: Date(timeIntervalSince1970: Date().timeIntervalSince1970.rounded(.down)),
                sourceFolder: sourceFolder.path, detail: detail)
            try fm.createDirectory(at: folder(for: project), withIntermediateDirectories: false)
            try fm.createDirectory(at: modelURL(for: project).deletingLastPathComponent(), withIntermediateDirectories: true)
            try fm.createDirectory(at: exportDir(for: project), withIntermediateDirectories: true)
            try save(project)
            return project
        } catch let error as ScanCoreError {
            throw error
        } catch {
            throw ScanCoreError.ioFailed(error.localizedDescription)
        }
    }

    public func list() throws -> [ScanProject] {
        let fm = FileManager.default
        guard fm.fileExists(atPath: root.path) else { return [] }
        let entries: [URL]
        do {
            entries = try fm.contentsOfDirectory(at: root, includingPropertiesForKeys: nil, options: [.skipsHiddenFiles])
        } catch {
            throw ScanCoreError.ioFailed(error.localizedDescription)
        }
        let decoder = Self.decoder()
        return entries.compactMap { dir in
            guard let data = try? Data(contentsOf: dir.appendingPathComponent("project.json")) else { return nil }
            return try? decoder.decode(ScanProject.self, from: data)
        }
        .sorted { $0.created > $1.created }
    }

    public func save(_ p: ScanProject) throws {
        let encoder = JSONEncoder()
        encoder.dateEncodingStrategy = .iso8601
        encoder.outputFormatting = [.prettyPrinted, .sortedKeys]
        do {
            let data = try encoder.encode(p)
            try data.write(to: folder(for: p).appendingPathComponent("project.json"), options: .atomic)
        } catch {
            throw ScanCoreError.ioFailed(error.localizedDescription)
        }
    }

    public func folder(for p: ScanProject) -> URL {
        root.appendingPathComponent(p.name, isDirectory: true)
    }

    public func modelURL(for p: ScanProject) -> URL {
        folder(for: p).appendingPathComponent("model/model.obj")
    }

    public func exportDir(for p: ScanProject) -> URL {
        folder(for: p).appendingPathComponent("export", isDirectory: true)
    }

    private static func decoder() -> JSONDecoder {
        let d = JSONDecoder()
        d.dateDecodingStrategy = .iso8601
        return d
    }
}
