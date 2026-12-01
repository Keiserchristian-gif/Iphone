#if os(macOS)
import AppKit
import ReconstructionKit
import ScanCore
import SwiftUI

@main
struct Scan2CADApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate
    @State private var model = AppModel(makeReconstructor: { PhotogrammetryReconstructor() })

    var body: some Scene {
        WindowGroup("Scan2CAD") {
            ContentView()
                .environment(model)
                .frame(minWidth: 900, minHeight: 600)
        }
        Settings {
            SettingsView()
                .environment(model)
        }
    }
}

/// Ein aus einem Swift-Package gestartetes Programm ist zunächst keine „richtige“ App
/// (kein Dock-Symbol, Fenster im Hintergrund). Das wird hier beim Start nachgeholt.
@MainActor
final class AppDelegate: NSObject, NSApplicationDelegate {
    func applicationWillFinishLaunching(_ notification: Notification) {
        NSApplication.shared.setActivationPolicy(.regular)
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApplication.shared.activate()
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        true
    }
}

/// Hauptfenster: links die Projektliste, rechts das gewählte Projekt.
@MainActor
struct ContentView: View {
    @Environment(AppModel.self) private var model

    var body: some View {
        NavigationSplitView {
            ProjectListView()
                .navigationSplitViewColumnWidth(min: 220, ideal: 260, max: 400)
        } detail: {
            if let name = model.selectedProjectName, let workflow = model.workflow(named: name) {
                ProjectDetailView(workflow: workflow)
                    .id(name)
            } else {
                ContentUnavailableView(
                    "Kein Projekt ausgewählt",
                    systemImage: "cube.transparent",
                    description: Text("Wähle links ein Projekt aus oder lege mit „Neues Projekt…“ ein neues an."))
            }
        }
        .task {
            model.loadIfNeeded()
        }
    }
}

#else
import Foundation

@main
struct Scan2CADApp {
    static func main() {
        print("Scan2CAD läuft nur unter macOS.")
    }
}
#endif
