using System.Collections;
using System.IO;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Photo mode for checking the look in the real app: loads Koblenz, hides quad and OSD, puts the camera at fixed
    /// viewpoints and saves a picture of each, then quits.  App argument: -photos &lt;folder&gt; (with -quality n).
    /// </summary>
    public class PhotoTour : MonoBehaviour
    {
        public static bool Requested => Dir != null;
        static string Dir
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-photos") return args[i + 1];
                return null;
            }
        }

        struct View
        {
            public string name; public Vector3 pos, look; public float hfov; public bool agl;
            public View(string n, Vector3 p, Vector3 l, float f, bool aboveGround) { name = n; pos = p; look = l; hfov = f; agl = aboveGround; }
        }

        // x/z in Unity metres (origin near the Deutsches Eck); y is above ground/roof when agl
        static readonly View[] Views =
        {
            new View("eck_fpv",        new Vector3(-10, 1.5f, 22),   new Vector3(-60, 8, -45),    110, true),
            new View("rheinufer_fpv",  new Vector3(-38, 2.5f, -150), new Vector3(-95, 3, -420),   110, true),
            new View("eck_hoch",       new Vector3(120, 70, 120),    new Vector3(-80, 0, -80),    95,  false),
            new View("festung",        new Vector3(-120, 45, 40),    new Vector3(450, 60, -150),  100, false),
            new View("felsen_nah",     new Vector3(120, 20, -120),   new Vector3(380, 70, -170),  100, false),
            new View("altstadt",       new Vector3(-250, 35, -300),  new Vector3(-450, 10, -420), 110, false),
            new View("gasse_fpv",      new Vector3(-300, 3f, -300),  new Vector3(-420, 4, -400),  110, true),
            new View("baeume_nah",     new Vector3(-30, 6f, -230),   new Vector3(-60, 2, -150),   100, true),
            new View("denkmal_nah",    new Vector3(-44, 33, -31),    new Vector3(-55.5f, 30, -56), 90, false),
            new View("denkmal_mauer",  new Vector3(-82, 17, -47),    new Vector3(-48, 13, -92),   100, false),
        };

        public Camera cam;

        IEnumerator Start()
        {
            string dir = Dir;
            Directory.CreateDirectory(dir);
            QualitySettings.vSyncCount = 0;
            foreach (var b in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (b is Osd || b is VideoFeed || b is CameraRig || b is QuadVisual) b.enabled = false;
            var radio = FindAnyObjectByType<RadioInput>();
            if (radio != null) radio.enabled = false;
            var quad = FindAnyObjectByType<QuadController>();
            if (quad != null) { quad.Body.isKinematic = true; quad.transform.position = new Vector3(0f, -500f, 0f); }
            foreach (var r in quad != null ? quad.GetComponentsInChildren<Renderer>() : new Renderer[0]) r.enabled = false;

            yield return new WaitForSeconds(2f);   // traffic spreads out, trees and probes are ready
            foreach (var v in Views)
            {
                var pos = v.pos; var look = v.look;
                if (v.agl && Physics.Raycast(new Vector3(pos.x, 1000f, pos.z), Vector3.down, out var hit, 2000f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                { pos.y += hit.point.y; look.y += hit.point.y; }
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
                cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(v.hfov, cam.aspect);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 4000f;
                for (int k = 0; k < 20; k++) yield return null;   // shadows, LOD and auto-exposure settle
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, v.name + ".png"));
                yield return null;
                yield return null;
            }
            // the workshop's tuning pages, as the player sees them
            var sim = FindAnyObjectByType<SimManager>();
            var ws = FindAnyObjectByType<Workshop>();
            if (sim != null && ws != null)
            {
                sim.OpenWorkshop();
                string[] names = { "werkstatt_teile", "werkstatt_rates", "werkstatt_pids" };
                for (int t = 0; t < names.Length; t++)
                {
                    ws.Tab = t;
                    for (int k = 0; k < 5; k++) yield return null;
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, names[t] + ".png"));
                    yield return null; yield return null;
                }
                ws.Close();
            }
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"FPV Sim: Fotomodus fertig – {Views.Length} Bilder in {dir}");
            Application.Quit();
        }
    }
}
