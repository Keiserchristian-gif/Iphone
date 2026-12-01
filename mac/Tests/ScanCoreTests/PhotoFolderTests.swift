import XCTest
@testable import ScanCore

final class PhotoFolderTests: XCTestCase {
    private func touch(_ name: String, in dir: URL) throws {
        let url = dir.appendingPathComponent(name)
        try FileManager.default.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        try Data([0]).write(to: url)
    }

    func testInspectCountsImagesCaseInsensitive() throws {
        let dir = try Fixtures.makeTempDir()
        try touch("a.JPG", in: dir)
        try touch("b.heic", in: dir)
        try touch("c.txt", in: dir)
        try touch("sub/d.jpg", in: dir)
        let check = try PhotoFolderCheck.inspect(dir)
        XCTAssertEqual(check.images.map(\.lastPathComponent), ["a.JPG", "b.heic"])
    }

    func testInspectEmptyFolderThrows() throws {
        let dir = try Fixtures.makeTempDir()
        try touch("notes.txt", in: dir)
        XCTAssertThrowsError(try PhotoFolderCheck.inspect(dir)) { error in
            XCTAssertEqual(error as? ScanCoreError, .noImages(dir.path))
        }
    }

    func testInspectWarnsBelow20() throws {
        let dir = try Fixtures.makeTempDir()
        for i in 0..<5 { try touch("img\(i).png", in: dir) }
        let check = try PhotoFolderCheck.inspect(dir)
        XCTAssertEqual(check.warnings.count, 1)
        XCTAssertTrue(check.warnings[0].contains("Nur 5 Fotos"))
    }

    func testInspectNoWarningAt20() throws {
        let dir = try Fixtures.makeTempDir()
        for i in 0..<20 { try touch(String(format: "img%02d.tiff", i), in: dir) }
        let check = try PhotoFolderCheck.inspect(dir)
        XCTAssertEqual(check.images.count, 20)
        XCTAssertTrue(check.warnings.isEmpty)
    }
}
