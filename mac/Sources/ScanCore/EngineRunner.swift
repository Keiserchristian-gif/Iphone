import Foundation

public struct EngineLocator {
    public let overridePath: String?
    public let appSupportDir: URL
    public let pathEnv: String?

    public init(overridePath: String?, appSupportDir: URL, pathEnv: String?) {
        self.overridePath = overridePath
        self.appSupportDir = appSupportDir
        self.pathEnv = pathEnv
    }

    public static func defaultAppSupportDir() -> URL {
        FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/Application Support/Scan2CAD", isDirectory: true)
    }

    public func locate() -> URL? {
        let fm = FileManager.default
        func executable(_ path: String) -> URL? {
            var isDir: ObjCBool = false
            guard fm.fileExists(atPath: path, isDirectory: &isDir), !isDir.boolValue,
                  fm.isExecutableFile(atPath: path) else { return nil }
            return URL(fileURLWithPath: path)
        }
        if let override = overridePath, !override.isEmpty, let url = executable(override) { return url }
        if let url = executable(appSupportDir.appendingPathComponent("venv/bin/scan2cad").path) { return url }
        for dir in (pathEnv ?? "").split(separator: ":") where !dir.isEmpty {
            if let url = executable(String(dir) + "/scan2cad") { return url }
        }
        return nil
    }
}

public protocol EngineRunning {
    func version() async throws -> String
    func run(_ job: EngineJob, workDir: URL) async throws -> EngineResult
}

public struct ProcessEngineRunner: EngineRunning {
    public let executable: URL

    public init(executable: URL) {
        self.executable = executable
    }

    public func version() async throws -> String {
        let out = try await execute(arguments: ["--version"])
        let text = String(decoding: out.stdout, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        if out.status != 0 || text.isEmpty {
            throw ScanCoreError.engineOutputUnreadable(Self.excerpt(out.stderr))
        }
        return text
    }

    public func run(_ job: EngineJob, workDir: URL) async throws -> EngineResult {
        let jobURL = workDir.appendingPathComponent("job.json")
        do {
            try FileManager.default.createDirectory(at: workDir, withIntermediateDirectories: true)
            let encoder = JSONEncoder()
            encoder.outputFormatting = [.prettyPrinted, .sortedKeys, .withoutEscapingSlashes]
            try encoder.encode(job).write(to: jobURL, options: .atomic)
        } catch {
            throw ScanCoreError.ioFailed(error.localizedDescription)
        }
        let out = try await execute(arguments: ["convert", jobURL.path])
        do {
            return try JSONDecoder().decode(EngineResult.self, from: out.stdout)
        } catch {
            throw ScanCoreError.engineOutputUnreadable(Self.excerpt(out.stderr))
        }
    }

    private struct Output {
        var stdout: Data
        var stderr: Data
        var status: Int32
    }

    /// Letzte 500 Zeichen von stderr (Python-Tracebacks enden mit der eigentlichen Ursache).
    private static func excerpt(_ data: Data) -> String {
        let text = String(decoding: data, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        return String(text.suffix(500))
    }

    private func execute(arguments: [String]) async throws -> Output {
        let executable = self.executable
        return try await withCheckedThrowingContinuation { continuation in
            DispatchQueue.global(qos: .userInitiated).async {
                let process = Process()
                process.executableURL = executable
                process.arguments = arguments
                let outPipe = Pipe()
                let errPipe = Pipe()
                process.standardOutput = outPipe
                process.standardError = errPipe
                process.standardInput = FileHandle.nullDevice
                do {
                    try process.run()
                } catch {
                    continuation.resume(throwing: ScanCoreError.engineNotFound)
                    return
                }
                // Beide Pipes parallel leeren, damit die Engine bei großer Ausgabe nie blockiert.
                let group = DispatchGroup()
                let box = DataBox()
                group.enter()
                DispatchQueue.global().async {
                    box.stderr = errPipe.fileHandleForReading.readDataToEndOfFile()
                    group.leave()
                }
                let stdout = outPipe.fileHandleForReading.readDataToEndOfFile()
                group.wait()
                process.waitUntilExit()
                continuation.resume(returning: Output(stdout: stdout, stderr: box.stderr, status: process.terminationStatus))
            }
        }
    }
}

private final class DataBox: @unchecked Sendable {
    var stderr = Data()
}
