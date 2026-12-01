import XCTest
@testable import ScanCore

private final class FakeReconstructor: Reconstructing {
    var events: [ReconstructionEvent]
    private(set) var cancelCalls = 0
    private(set) var lastOutput: URL?

    init(events: [ReconstructionEvent] = []) { self.events = events }

    func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent> {
        lastOutput = output
        let list = events
        return AsyncStream { continuation in
            for e in list { continuation.yield(e) }
            continuation.finish()
        }
    }

    func cancel() { cancelCalls += 1 }
}

private final class FakeEngine: EngineRunning {
    var result: EngineResult?
    var error: Error?
    private(set) var lastJob: EngineJob?
    private(set) var lastWorkDir: URL?

    func version() async throws -> String { "0.0.0" }

    func run(_ job: EngineJob, workDir: URL) async throws -> EngineResult {
        lastJob = job
        lastWorkDir = workDir
        if let error { throw error }
        return result ?? EngineResult(ok: true)
    }
}

private final class HangingReconstructor: Reconstructing {
    private(set) var cancelCalled = false
    func reconstruct(images: URL, output: URL, detail: ReconstructionDetail) -> AsyncStream<ReconstructionEvent> {
        AsyncStream { _ in }
    }
    func cancel() { cancelCalled = true }
}

private struct GenericError: LocalizedError { var errorDescription: String? { "kaputt" } }

@MainActor
final class ProjectWorkflowTests: XCTestCase {
    private func makeProject(withModel: Bool = false) throws -> (ScanProject, ProjectStore) {
        let store = ProjectStore(root: try Fixtures.makeTempDir())
        let project = try store.create(name: "Teil", sourceFolder: try Fixtures.makeTempDir(), detail: .full)
        if withModel {
            try Data("o x".utf8).write(to: store.modelURL(for: project))
        }
        return (project, store)
    }

    func testInitialStateReadyWithoutModel() async throws {
        let (p, s) = try makeProject()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: nil)
        XCTAssertEqual(w.state, .ready)
    }

    func testInitialStateReconstructedWithModel() async throws {
        let (p, s) = try makeProject(withModel: true)
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: nil)
        XCTAssertEqual(w.state, .reconstructed(model: s.modelURL(for: p)))
    }

    func testReconstructionSuccess() async throws {
        let (p, s) = try makeProject()
        let model = s.modelURL(for: p)
        let rec = FakeReconstructor(events: [.progress(0.5), .finished(model: model)])
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: nil)
        await w.startReconstruction()
        XCTAssertEqual(w.state, .reconstructed(model: model))
        XCTAssertEqual(rec.lastOutput, model)
    }

    func testReconstructionFailure() async throws {
        let (p, s) = try makeProject()
        let rec = FakeReconstructor(events: [.progress(0.2), .failed("GPU zu klein")])
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: nil)
        await w.startReconstruction()
        XCTAssertEqual(w.state, .failed(message: "GPU zu klein"))
    }

    func testReconstructionCancelled() async throws {
        let (p, s) = try makeProject()
        let rec = FakeReconstructor(events: [.cancelled])
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: nil)
        await w.startReconstruction()
        XCTAssertEqual(w.state, .ready)
        w.cancel()
        XCTAssertEqual(rec.cancelCalls, 1)
    }

    func testExportSuccessStoresLastResult() async throws {
        let (p, s) = try makeProject(withModel: true)
        let engine = FakeEngine()
        let result = EngineResult(ok: true, engineVersion: "1.0", outputs: [EngineOutput(format: "stl", path: "/x.stl")])
        engine.result = result
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: engine)
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .exported(result))
        XCTAssertEqual(w.project.lastResult, result)
        XCTAssertEqual(try s.list().first?.lastResult, result)
        XCTAssertEqual(engine.lastWorkDir, s.exportDir(for: p))
        XCTAssertEqual(engine.lastJob?.outputs.first?.path, s.exportDir(for: p).appendingPathComponent("Teil.stl").path)
    }

    func testExportEngineErrorShowsMessage() async throws {
        let (p, s) = try makeProject(withModel: true)
        let engine = FakeEngine()
        engine.result = EngineResult(ok: false, error: EngineError(code: "input_missing", message: "Datei fehlt"))
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: engine)
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .failed(message: "Datei fehlt"))
    }

    func testExportWithoutEngine() async throws {
        let (p, s) = try makeProject(withModel: true)
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: nil)
        await w.export(formats: [.stl])
        guard case .failed(let message) = w.state else { return XCTFail("erwartet .failed, war \(w.state)") }
        XCTAssertTrue(message.contains("install-mac.sh"))
    }

    func testExportThrownUnreadable() async throws {
        let (p, s) = try makeProject(withModel: true)
        let engine = FakeEngine()
        engine.error = ScanCoreError.engineOutputUnreadable("boom")
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: engine)
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .failed(message: "Die Antwort der Engine konnte nicht gelesen werden."))
    }

    func testExportFromReadyIsIgnored() async throws {
        let (p, s) = try makeProject()
        let engine = FakeEngine()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: engine)
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .ready)
        XCTAssertNil(engine.lastJob)
    }

    func testExportRetryAfterInstallingEngine() async throws {
        let (p, s) = try makeProject(withModel: true)
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: nil)
        await w.export(formats: [.stl])
        guard case .failed = w.state else { return XCTFail("erwartet .failed") }
        let engine = FakeEngine()
        engine.result = EngineResult(ok: true)
        w.engine = engine
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .exported(EngineResult(ok: true)))
    }

    func testExportFromFailedWithoutModelIgnored() async throws {
        let (p, s) = try makeProject()
        let rec = FakeReconstructor(events: [.failed("x")])
        let engine = FakeEngine()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: engine)
        await w.startReconstruction()
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .failed(message: "x"))
        XCTAssertNil(engine.lastJob)
    }

    func testTaskCancellationSetsReady() async throws {
        let (p, s) = try makeProject()
        let rec = HangingReconstructor()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: nil)
        let task = Task { @MainActor in await w.startReconstruction() }
        try await Task.sleep(nanoseconds: 100_000_000)
        task.cancel()
        await task.value
        XCTAssertEqual(w.state, .ready)
        XCTAssertTrue(rec.cancelCalled)
    }

    func testReconstructionCancelledKeepsExistingModelExportable() async throws {
        let (p, s) = try makeProject(withModel: true)
        let rec = FakeReconstructor(events: [.progress(0.3), .cancelled])
        let engine = FakeEngine()
        engine.result = EngineResult(ok: true)
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: engine)
        await w.startReconstruction()
        XCTAssertEqual(w.state, .reconstructed(model: s.modelURL(for: p)))
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .exported(EngineResult(ok: true)))
        XCTAssertEqual(engine.lastJob?.input, s.modelURL(for: p).path)
    }

    func testTaskCancellationKeepsExistingModel() async throws {
        let (p, s) = try makeProject(withModel: true)
        let rec = HangingReconstructor()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: rec, engine: nil)
        let task = Task { @MainActor in await w.startReconstruction() }
        try await Task.sleep(nanoseconds: 100_000_000)
        task.cancel()
        await task.value
        XCTAssertEqual(w.state, .reconstructed(model: s.modelURL(for: p)))
        XCTAssertTrue(rec.cancelCalled)
    }

    func testExportGenericErrorMessage() async throws {
        let (p, s) = try makeProject(withModel: true)
        let engine = FakeEngine()
        engine.error = GenericError()
        let w = ProjectWorkflow(project: p, store: s, reconstructor: FakeReconstructor(), engine: engine)
        await w.export(formats: [.stl])
        XCTAssertEqual(w.state, .failed(message: "Der Export ist fehlgeschlagen: kaputt"))
    }
}
