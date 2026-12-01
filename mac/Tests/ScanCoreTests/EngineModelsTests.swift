import XCTest
@testable import ScanCore

final class EngineModelsTests: XCTestCase {
    func testJobEncodesSnakeCase() throws {
        let job = EngineJob(input: "/a/scan.obj", outputs: [EngineOutput(format: "step-mesh", path: "/a/t.step")])
        let obj = try JSONSerialization.jsonObject(with: JSONEncoder().encode(job)) as! [String: Any]
        XCTAssertEqual(obj["input_unit"] as? String, "m")
        XCTAssertEqual(obj["max_triangles"] as? Int, 50_000)
        XCTAssertNil(obj["inputUnit"])
    }
    func testDecodesSuccessResult() throws {
        let json = #"{"ok": true, "engine_version": "0.1.0", "outputs": [{"format": "stl", "path": "/x.stl"}], "stats": {"triangles": 12, "watertight": true, "bbox_mm": [100.0, 100.0, 100.0], "removed_components": 0, "filled_holes": false}, "warnings": ["Achtung"]}"#
        let r = try JSONDecoder().decode(EngineResult.self, from: Data(json.utf8))
        XCTAssertTrue(r.ok); XCTAssertEqual(r.stats?.bboxMM, [100, 100, 100]); XCTAssertEqual(r.warnings, ["Achtung"])
    }
    func testDecodesErrorResult() throws {
        let json = #"{"ok": false, "engine_version": "0.1.0", "error": {"code": "file_not_found", "message": "Datei fehlt"}}"#
        let r = try JSONDecoder().decode(EngineResult.self, from: Data(json.utf8))
        XCTAssertEqual(r.error, EngineError(code: "file_not_found", message: "Datei fehlt"))
    }
    func testErrorTextsAreGerman() {
        XCTAssertTrue(ScanCoreError.engineNotFound.errorDescription!.contains("install-mac.sh"))
        XCTAssertEqual(ScanCoreError.engineFailed(code: "x", message: "Kaputt").errorDescription, "Kaputt")
    }
}
