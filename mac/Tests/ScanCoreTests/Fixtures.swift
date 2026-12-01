import Foundation

enum Fixtures {
    static let successJSON = #"{"ok": true, "engine_version": "0.1.0", "outputs": [{"format": "stl", "path": "/x.stl"}], "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0], "removed_components": 0, "filled_holes": false}, "warnings": []}"#
    static let errorJSON = #"{"ok": false, "engine_version": "0.1.0", "error": {"code": "file_not_found", "message": "Datei fehlt"}}"#

    static func makeTempDir() throws -> URL {
        let dir = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString, isDirectory: true)
        try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        return dir
    }

    /// Schreibt ein ausführbares sh-Skript, das `--version` mit 0.1.0 beantwortet, sonst `stdout`
    /// ausgibt, "Fehlertext" (plus optional `extraStderrKB` KB Füllmaterial) auf stderr schreibt und
    /// mit `exitCode` endet. Der Auftragspfad (2. Argument) landet in called-with.txt neben dem Skript.
    static func makeFakeEngine(stdout: String, exitCode: Int32, in dir: URL, extraStderrKB: Int = 0, brokenVersion: Bool = false) -> URL {
        let url = dir.appendingPathComponent("scan2cad")
        var script = "#!/bin/sh\n"
        if brokenVersion {
            script += "if [ \"$1\" = \"--version\" ]; then echo Traceback >&2; exit 1; fi\n"
        } else {
            script += "if [ \"$1\" = \"--version\" ]; then echo 0.1.0; exit 0; fi\n"
        }
        script += "printf '%s' \"$2\" > \"$(dirname \"$0\")/called-with.txt\"\n"
        if extraStderrKB > 0 {
            script += "dd if=/dev/zero bs=1024 count=\(extraStderrKB) 2>/dev/null | tr '\\0' 'x' >&2\n"
        }
        script += "echo Fehlertext >&2\n"
        script += "cat <<'SCAN2CAD_EOF'\n\(stdout)\nSCAN2CAD_EOF\n"
        script += "exit \(exitCode)\n"
        try! script.write(to: url, atomically: true, encoding: .utf8)
        try! FileManager.default.setAttributes([.posixPermissions: 0o755], ofItemAtPath: url.path)
        return url
    }
}
