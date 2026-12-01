#if os(macOS)
import AppKit
import ModelIO
import SceneKit
import SceneKit.ModelIO
import SwiftUI

/// 3D-Vorschau eines OBJ-Modells mit SceneKit: Maus/Trackpad dreht und zoomt, Standardlicht an.
///
/// Das Modell wird im Hintergrund geladen (große Modelle brauchen einige Sekunden) und neu
/// geladen, sobald sich `url` oder `stamp` (Änderungsdatum der Datei) ändert.
@MainActor
struct ModelPreview: View {
    let url: URL
    let stamp: Date?

    @State private var loaded: LoadedScene?
    @State private var failed = false

    private struct LoadKey: Equatable {
        let url: URL
        let stamp: Date?
    }

    var body: some View {
        ZStack {
            Color(nsColor: .underPageBackgroundColor)
            if let loaded {
                SceneView(
                    scene: loaded.scene,
                    pointOfView: loaded.camera,
                    options: [.allowsCameraControl, .autoenablesDefaultLighting])
            } else if failed {
                Text("Die Vorschau konnte nicht geladen werden.")
                    .foregroundStyle(.secondary)
            } else {
                ProgressView("Lade Vorschau …")
            }
        }
        .task(id: LoadKey(url: url, stamp: stamp)) {
            loaded = nil
            failed = false
            let source = url
            let scene = await Task.detached(priority: .userInitiated) {
                LoadedScene.load(from: source)
            }.value
            if Task.isCancelled { return }
            loaded = scene
            failed = scene == nil
        }
    }
}

/// Geladene Szene mit einer Kamera, die das ganze Modell zeigt.
/// Wird nur im Hintergrund erzeugt und danach nicht mehr verändert.
private final class LoadedScene: @unchecked Sendable {
    let scene: SCNScene
    let camera: SCNNode

    private init(scene: SCNScene, camera: SCNNode) {
        self.scene = scene
        self.camera = camera
    }

    static func load(from url: URL) -> LoadedScene? {
        let asset = MDLAsset(url: url)
        guard asset.count > 0 else { return nil }
        asset.loadTextures()
        let scene = SCNScene(mdlAsset: asset)

        // Modell in einen Container hängen und so verschieben, dass seine Mitte im Ursprung
        // liegt: Die Kamera-Steuerung dreht dann um die Mitte des Modells.
        let container = SCNNode()
        for child in scene.rootNode.childNodes {
            child.removeFromParentNode()
            container.addChildNode(child)
        }
        scene.rootNode.addChildNode(container)
        let (center, radius) = container.boundingSphere
        guard radius > 0, radius.isFinite else { return nil }
        container.position = SCNVector3(x: -center.x, y: -center.y, z: -center.z)

        let camera = SCNCamera()
        camera.fieldOfView = 40
        camera.automaticallyAdjustsZRange = true
        let cameraNode = SCNNode()
        cameraNode.camera = camera
        cameraNode.position = SCNVector3(x: 0, y: radius * 0.8, z: radius * 2.6)
        cameraNode.look(at: SCNVector3(x: 0, y: 0, z: 0))
        scene.rootNode.addChildNode(cameraNode)

        return LoadedScene(scene: scene, camera: cameraNode)
    }
}
#endif
