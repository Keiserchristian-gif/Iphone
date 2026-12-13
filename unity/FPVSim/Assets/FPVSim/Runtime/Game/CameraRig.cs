using UnityEngine;

namespace FPVSim.Game
{
    public enum CamMode { Fpv, Chase, LineOfSight }

    /// <summary>FPV camera fixed to the frame with uptilt, plus chase and line-of-sight views (action Kamera wechseln, key C).</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera cam;
        public QuadController quad;
        public CamMode mode = CamMode.Fpv;
        public float tiltDeg = 30f;
        public float horizontalFov = 100f;
        public Vector3 losPosition;

        Vector3 chaseVel;

        public void Attach(QuadController q)
        {
            quad = q;
            tiltDeg = q.Spec.frame.cameraTiltDeg;
            horizontalFov = q.Spec.frame.cameraFovDeg;
        }

        /// <summary>FPV, chase, line of sight (the action "Kamera wechseln").</summary>
        public void CycleMode() => mode = (CamMode)(((int)mode + 1) % 3);

        void LateUpdate()
        {
            using var _g = GcProbe.Measure("CameraRig.LateUpdate");
            if (cam == null || quad == null) return;

            var t = quad.transform;
            var s = quad.Spec.frame;
            switch (mode)
            {
                case CamMode.Fpv:
                    cam.transform.position = t.TransformPoint(new Vector3(0f, s.cameraUp, s.cameraForward));
                    cam.transform.rotation = t.rotation * Quaternion.Euler(-tiltDeg, 0f, 0f);
                    cam.nearClipPlane = 0.01f;
                    cam.fieldOfView = Camera.HorizontalToVerticalFieldOfView(horizontalFov, cam.aspect);
                    break;
                case CamMode.Chase:
                {
                    var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
                    if (fwd.sqrMagnitude < 1e-3f) fwd = Vector3.ProjectOnPlane(t.up, Vector3.up);
                    fwd.Normalize();
                    float dist = Mathf.Max(0.6f, s.size * 7f);
                    var target = t.position - fwd * dist + Vector3.up * dist * 0.35f;
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, target, ref chaseVel, 0.12f);
                    cam.transform.rotation = Quaternion.LookRotation(t.position - cam.transform.position, Vector3.up);
                    cam.nearClipPlane = 0.03f;
                    cam.fieldOfView = 60f;
                    break;
                }
                case CamMode.LineOfSight:
                    cam.transform.position = losPosition;
                    cam.transform.rotation = Quaternion.LookRotation(t.position - losPosition, Vector3.up);
                    cam.nearClipPlane = 0.03f;
                    cam.fieldOfView = Mathf.Lerp(50f, 20f, Mathf.InverseLerp(5f, 80f, Vector3.Distance(t.position, losPosition)));
                    break;
            }
        }
    }
}
