using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// State of one car, driven by <see cref="Traffic"/>. Lives on the car object so it also receives the
    /// collision message when the drone hits the car: the car then stops for a moment.
    /// </summary>
    public class TrafficCar : MonoBehaviour
    {
        public const float StopAfterHit = 3f;

        // components
        internal Transform tr;
        internal Rigidbody body;
        internal Renderer rend;
        internal MeshFilter filter;
        internal Mesh meshNear, meshFar;   // the model close to the camera and the one with fewer triangles
        internal bool farShown;
        internal Collider col;

        // path: the polyline the car is on right now (a lane, or the connector curve between two lanes)
        internal int lane;                 // current lane; while on a connector: the lane it leads to
        internal int next = -1;            // lane after the current one, -1 = leaves the map
        internal bool onConn;
        internal Vector3[] pts;
        internal float[] cum;
        internal int seg;
        internal float dist, total;
        internal readonly Vector3[] connPts = new Vector3[Traffic.ConnPoints];
        internal readonly float[] connCum = new float[Traffic.ConnPoints];

        // motion
        internal float speed;              // m/s
        internal float factor = 1f;        // personal speed factor
        internal float turnSpeed = 99f;    // speed allowed at the end of the current lane
        internal float connSpeed = 99f;    // speed allowed on the current connector
        internal float halfLen = 2.2f;
        internal Vector3 pos, fwd = Vector3.forward;
        internal Quaternion rot = Quaternion.identity;

        // flags and timers
        internal bool near;                // close to the drone: moved in FixedUpdate
        internal bool snap = true;         // teleport on the next apply (spawn, re-entry at the map edge)
        internal bool hidden;
        internal bool bus;
        internal float stop;               // > 0: standing still after the drone hit it
        internal float hold;               // > 0: waiting at the map edge for a free entry
        internal float blocked;            // time spent standing behind another car
        internal float ignoreUntil;        // deadlock breaker: ignore other cars until this time

        void OnCollisionEnter(Collision c)
        {
            // only dynamic bodies (the drone) produce contacts with a kinematic car
            stop = StopAfterHit;
        }
    }
}
