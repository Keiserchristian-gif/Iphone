import XCTest
@testable import ScanCore

final class EngineRunnerTests: XCTestCase {
    private func job() -> EngineJob {
        EngineJob(input: "/a/scan.obj", outputs: [EngineOutput(format: "stl", path: "/a/t.stl")])
    }

    func testLocatorPrefersOverride() throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: "{}", exitCode: 0, in: dir)
        let loc = EngineLocator(overridePath: fake.path, appSupportDir: dir.appendingPathComponent("none"), pathEnv: nil)
        XCTAssertEqual(loc.locate()?.path, fake.path)
    }

    func testLocatorFindsAppSupportVenv() throws {
        let support = try Fixtures.makeTempDir()
        let bin = support.appendingPathComponent("venv/bin", isDirectory: true)
        try FileManager.default.createDirectory(at: bin, withIntermediateDirectories: true)
        let fake = Fixtures.makeFakeEngine(stdout: "{}", exitCode: 0, in: bin)
        let loc = EngineLocator(overridePath: nil, appSupportDir: support, pathEnv: "")
        XCTAssertEqual(loc.locate()?.path, fake.path)
    }

    func testLocatorSearchesPath() throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: "{}", exitCode: 0, in: dir)
        let loc = EngineLocator(overridePath: nil, appSupportDir: dir.appendingPathComponent("none"), pathEnv: "/nope:\(dir.path)")
        XCTAssertEqual(loc.locate()?.path, fake.path)
    }

    func testLocatorReturnsNilWhenMissing() throws {
        let dir = try Fixtures.makeTempDir()
        let loc = EngineLocator(overridePath: dir.appendingPathComponent("x").path, appSupportDir: dir, pathEnv: "/nope")
        XCTAssertNil(loc.locate())
        XCTAssertNil(EngineLocator(overridePath: nil, appSupportDir: dir, pathEnv: nil).locate())
    }

    func testDefaultAppSupportDir() {
        XCTAssertTrue(EngineLocator.defaultAppSupportDir().path.hasSuffix("Library/Application Support/Scan2CAD"))
    }

    func testRunDecodesSuccessAndWritesJobWithUmlautPath() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: Fixtures.successJSON, exitCode: 0, in: dir)
        let workDir = dir.appendingPathComponent("Halterung ä/arbeit", isDirectory: true)
        let result = try await ProcessEngineRunner(executable: fake).run(job(), workDir: workDir)
        XCTAssertTrue(result.ok)
        XCTAssertEqual(result.stats?.triangles, 12)
        let called = try String(contentsOf: dir.appendingPathComponent("called-with.txt"), encoding: .utf8)
        XCTAssertEqual(called, workDir.appendingPathComponent("job.json").path)
        let json = try String(contentsOfFile: called, encoding: .utf8)
        XCTAssertTrue(json.contains("\"input_unit\""))
        XCTAssertTrue(json.contains("\"m\""))
    }

    func testRunReturnsEngineErrorResult() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: Fixtures.errorJSON, exitCode: 1, in: dir)
        let result = try await ProcessEngineRunner(executable: fake).run(job(), workDir: dir.appendingPathComponent("w"))
        XCTAssertFalse(result.ok)
        XCTAssertEqual(result.error?.code, "file_not_found")
    }

    func testRunUnreadableStdout() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: "kein json", exitCode: 1, in: dir)
        do {
            _ = try await ProcessEngineRunner(executable: fake).run(job(), workDir: dir.appendingPathComponent("w"))
            XCTFail("Fehler erwartet")
        } catch ScanCoreError.engineOutputUnreadable(let detail) {
            XCTAssertTrue(detail.contains("Fehlertext"))
            XCTAssertLessThanOrEqual(detail.count, 500)
        }
    }

    func testRunMissingExecutable() async throws {
        let dir = try Fixtures.makeTempDir()
        do {
            _ = try await ProcessEngineRunner(executable: dir.appendingPathComponent("gibtsnicht")).run(job(), workDir: dir.appendingPathComponent("w"))
            XCTFail("Fehler erwartet")
        } catch let error as ScanCoreError {
            XCTAssertEqual(error, .engineNotFound)
        }
    }

    func testVersion() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: "{}", exitCode: 0, in: dir)
        let v = try await ProcessEngineRunner(executable: fake).version()
        XCTAssertEqual(v, "0.1.0")
    }

    func testVersionThrowsForBrokenEngine() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: "{}", exitCode: 0, in: dir, brokenVersion: true)
        do {
            _ = try await ProcessEngineRunner(executable: fake).version()
            XCTFail("Fehler erwartet")
        } catch ScanCoreError.engineOutputUnreadable(let detail) {
            XCTAssertTrue(detail.contains("Traceback"))
        }
    }

    func testLargeOutputDoesNotDeadlock() async throws {
        let dir = try Fixtures.makeTempDir()
        let fake = Fixtures.makeFakeEngine(stdout: Fixtures.successJSON, exitCode: 0, in: dir, extraStderrKB: 1024)
        let result = try await ProcessEngineRunner(executable: fake).run(job(), workDir: dir.appendingPathComponent("w"))
        XCTAssertTrue(result.ok)
    }
}
