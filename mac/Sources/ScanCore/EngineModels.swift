import Foundation

public struct EngineOutput: Codable, Equatable, Sendable {
    public var format: String
    public var path: String

    public init(format: String, path: String) {
        self.format = format
        self.path = path
    }
}

public struct EngineJob: Codable, Equatable, Sendable {
    public var input: String
    public var inputUnit: String
    public var maxTriangles: Int
    public var outputs: [EngineOutput]

    public init(input: String, inputUnit: String = "m", maxTriangles: Int = 50_000, outputs: [EngineOutput]) {
        self.input = input
        self.inputUnit = inputUnit
        self.maxTriangles = maxTriangles
        self.outputs = outputs
    }

    enum CodingKeys: String, CodingKey {
        case input
        case inputUnit = "input_unit"
        case maxTriangles = "max_triangles"
        case outputs
    }
}

public struct EngineStats: Codable, Equatable, Sendable {
    public var triangles: Int
    public var watertight: Bool
    public var bboxMM: [Double]
    public var removedComponents: Int
    public var filledHoles: Bool

    public init(triangles: Int, watertight: Bool, bboxMM: [Double], removedComponents: Int, filledHoles: Bool) {
        self.triangles = triangles
        self.watertight = watertight
        self.bboxMM = bboxMM
        self.removedComponents = removedComponents
        self.filledHoles = filledHoles
    }

    enum CodingKeys: String, CodingKey {
        case triangles
        case watertight
        case bboxMM = "bbox_mm"
        case removedComponents = "removed_components"
        case filledHoles = "filled_holes"
    }
}

public struct EngineError: Codable, Equatable, Sendable {
    public var code: String
    public var message: String

    public init(code: String, message: String) {
        self.code = code
        self.message = message
    }
}

public struct EngineResult: Codable, Equatable, Sendable {
    public var ok: Bool
    public var engineVersion: String?
    public var outputs: [EngineOutput]?
    public var stats: EngineStats?
    public var warnings: [String]?
    public var error: EngineError?

    public init(ok: Bool, engineVersion: String? = nil, outputs: [EngineOutput]? = nil,
                stats: EngineStats? = nil, warnings: [String]? = nil, error: EngineError? = nil) {
        self.ok = ok
        self.engineVersion = engineVersion
        self.outputs = outputs
        self.stats = stats
        self.warnings = warnings
        self.error = error
    }

    enum CodingKeys: String, CodingKey {
        case ok
        case engineVersion = "engine_version"
        case outputs, stats, warnings, error
    }
}
