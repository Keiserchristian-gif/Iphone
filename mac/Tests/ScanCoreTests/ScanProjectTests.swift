import XCTest
@testable import ScanCore

final class ScanProjectTests: XCTestCase {
    private func makeStore() throws -> (ProjectStore, URL) {
        let root = try Fixtures.makeTempDir()
        return (ProjectStore(root: root), root)
    }

    func testCreateAndListProjectWithUmlautName() throws {
        let (store, root) = try makeStore()
        let src = try Fixtures.makeTempDir()
        let p = try store.create(name: "Halterung ä", sourceFolder: src, detail: .full)
        XCTAssertEqual(p.name, "Halterung ä")
        XCTAssertTrue(FileManager.default.fileExists(atPath: store.folder(for: p).appendingPathComponent("project.json").path))
        XCTAssertTrue(FileManager.default.fileExists(atPath: store.exportDir(for: p).path))
        XCTAssertEqual(store.modelURL(for: p).path, store.folder(for: p).appendingPathComponent("model/model.obj").path)
        XCTAssertEqual(store.folder(for: p).deletingLastPathComponent().path, root.path)
        let listed = try store.list()
        XCTAssertEqual(listed, [p])
        XCTAssertEqual(listed.first?.sourceFolder, src.path)
    }

    func testDuplicateNameThrows() throws {
        let (store, _) = try makeStore()
        let src = try Fixtures.makeTempDir()
        _ = try store.create(name: "Halterung ä", sourceFolder: src, detail: .full)
        XCTAssertThrowsError(try store.create(name: "Halterung ä", sourceFolder: src, detail: .raw)) { error in
            XCTAssertEqual(error as? ScanCoreError, .projectExists("Halterung ä"))
        }
        // Dekomponierte Schreibweise (a + kombinierender Umlaut) gilt als gleicher Name.
        let decomposed = "Halterung a\u{0308}"
        XCTAssertThrowsError(try store.create(name: decomposed, sourceFolder: src, detail: .full)) { error in
            guard case .projectExists = error as? ScanCoreError else { return XCTFail("falscher Fehler \(error)") }
        }
    }

    func testSlashInNameIsReplaced() throws {
        let (store, root) = try makeStore()
        let src = try Fixtures.makeTempDir()
        let p = try store.create(name: "A/B:C", sourceFolder: src, detail: .full)
        XCTAssertEqual(p.name, "A-B-C")
        XCTAssertTrue(FileManager.default.fileExists(atPath: root.appendingPathComponent("A-B-C/project.json").path))
    }

    func testListIgnoresBrokenProjectJson() throws {
        let (store, root) = try makeStore()
        let src = try Fixtures.makeTempDir()
        let good = try store.create(name: "Gut", sourceFolder: src, detail: .full)
        let broken = root.appendingPathComponent("Kaputt", isDirectory: true)
        try FileManager.default.createDirectory(at: broken, withIntermediateDirectories: true)
        try "kein json".write(to: broken.appendingPathComponent("project.json"), atomically: true, encoding: .utf8)
        try FileManager.default.createDirectory(at: root.appendingPathComponent("Leer"), withIntermediateDirectories: true)
        XCTAssertEqual(try store.list(), [good])
    }

    func testListSortsNewestFirst() throws {
        let (store, _) = try makeStore()
        let src = try Fixtures.makeTempDir()
        var a = try store.create(name: "Alt", sourceFolder: src, detail: .full)
        var b = try store.create(name: "Neu", sourceFolder: src, detail: .full)
        a.created = Date(timeIntervalSince1970: 1_000)
        b.created = Date(timeIntervalSince1970: 2_000)
        try store.save(a)
        try store.save(b)
        XCTAssertEqual(try store.list().map(\.name), ["Neu", "Alt"])
    }

    func testSaveRoundTripsLastResult() throws {
        let (store, _) = try makeStore()
        let src = try Fixtures.makeTempDir()
        var p = try store.create(name: "Teil", sourceFolder: src, detail: .raw)
        let result = try JSONDecoder().decode(EngineResult.self, from: Data(Fixtures.successJSON.utf8))
        p.lastResult = result
        try store.save(p)
        let loaded = try XCTUnwrap(store.list().first)
        XCTAssertEqual(loaded.lastResult, result)
        XCTAssertEqual(loaded.detail, .raw)
        XCTAssertEqual(loaded, p)
    }

    func testMakeExportJob() {
        let job = makeExportJob(model: URL(fileURLWithPath: "/p/model/model.obj"), exportDir: URL(fileURLWithPath: "/p/export"), baseName: "Halterung ä", formats: [.stepMesh, .stl])
        XCTAssertEqual(job.inputUnit, "m")
        XCTAssertEqual(job.maxTriangles, 50_000)
        XCTAssertEqual(job.input, "/p/model/model.obj")
        XCTAssertEqual(job.outputs, [EngineOutput(format: "step-mesh", path: "/p/export/Halterung ä.step"), EngineOutput(format: "stl", path: "/p/export/Halterung ä.stl")])
    }

    func testExportFormatMetadata() {
        XCTAssertEqual(ExportFormat.allCases.map(\.fileExtension), ["step", "stl", "obj"])
        XCTAssertEqual(ExportFormat.allCases.map(\.title), ["STEP (Netz)", "STL", "OBJ"])
    }

    func testDefaultRoot() {
        XCTAssertTrue(ProjectStore.defaultRoot().path.hasSuffix("/Documents/Scan2CAD"))
    }
}
