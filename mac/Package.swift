// swift-tools-version: 5.10
import PackageDescription

let package = Package(
    name: "Scan2CAD",
    platforms: [.macOS(.v14)],
    products: [
        .library(name: "ScanCore", targets: ["ScanCore"]),
        .library(name: "ReconstructionKit", targets: ["ReconstructionKit"]),
        .executable(name: "Scan2CADApp", targets: ["Scan2CADApp"]),
    ],
    targets: [
        .target(name: "ScanCore"),
        .target(name: "ReconstructionKit", dependencies: ["ScanCore"]),
        .executableTarget(name: "Scan2CADApp", dependencies: ["ScanCore", "ReconstructionKit"]),
        .testTarget(name: "ScanCoreTests", dependencies: ["ScanCore"]),
    ]
)
