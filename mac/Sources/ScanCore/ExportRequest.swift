import Foundation

public enum ExportFormat: String, CaseIterable {
    case stepMesh = "step-mesh"
    case stl
    case obj

    public var fileExtension: String {
        switch self {
        case .stepMesh: return "step"
        case .stl: return "stl"
        case .obj: return "obj"
        }
    }

    public var title: String {
        switch self {
        case .stepMesh: return "STEP (Netz)"
        case .stl: return "STL"
        case .obj: return "OBJ"
        }
    }
}

public func makeExportJob(model: URL, exportDir: URL, baseName: String, formats: [ExportFormat], maxTriangles: Int = 50_000) -> EngineJob {
    let outputs = formats.map {
        EngineOutput(format: $0.rawValue,
                     path: exportDir.appendingPathComponent("\(baseName).\($0.fileExtension)").path)
    }
    return EngineJob(input: model.path, inputUnit: "m", maxTriangles: maxTriangles, outputs: outputs)
}
