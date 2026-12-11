// The few Unity types the playground geometry uses (Vector2, Vector3, Quaternion, Mathf), with Unity's conventions:
// left-handed axes, Euler(0, a, 0) * forward = (sin a, 0, cos a), LookRotation's local z along the direction.
using System;

namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0f, 0f);
        public static Vector2 right => new Vector2(1f, 0f);
        public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public float magnitude => (float)Math.Sqrt(x * x + y * y);
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-9f ? new Vector3(x / m, y / m, z / m) : zero;
            }
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static Vector3 operator *(float s, Vector3 a) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) =>
            new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t);
        }
    }

    /// <summary>A rotation held as a 3x3 matrix (columns = where the local axes go).</summary>
    public struct Quaternion
    {
        public Vector3 cx, cy, cz;
        public static Quaternion identity => new Quaternion { cx = Vector3.right, cy = Vector3.up, cz = Vector3.forward };
        public static Quaternion Euler(float xDeg, float yDeg, float zDeg)
        {
            // only the heading is used: rotation about y, Euler(0, a, 0) * forward = (sin a, 0, cos a)
            float a = yDeg * Mathf.PI / 180f, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Quaternion { cx = new Vector3(c, 0f, -s), cy = Vector3.up, cz = new Vector3(s, 0f, c) };
        }
        public static Quaternion LookRotation(Vector3 fwd, Vector3 up)
        {
            fwd = fwd.normalized;
            var right = Vector3.Cross(up, fwd).normalized;
            var u = Vector3.Cross(fwd, right);
            return new Quaternion { cx = right, cy = u, cz = fwd };
        }
        public static Vector3 operator *(Quaternion q, Vector3 v) => q.cx * v.x + q.cy * v.y + q.cz * v.z;
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Abs(float a) => Math.Abs(a);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float a, float lo, float hi) => a < lo ? lo : a > hi ? hi : a;
        public static int Clamp(int a, int lo, int hi) => a < lo ? lo : a > hi ? hi : a;
        public static float Clamp01(float a) => Clamp(a, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public const float Deg2Rad = PI / 180f, Rad2Deg = 180f / PI;
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Floor(float a) => (float)Math.Floor(a);
        public static float Atan2(float a, float b) => (float)Math.Atan2(a, b);
        public static float Acos(float a) => (float)Math.Acos(a);
        public static float Sign(float a) => a < 0f ? -1f : 1f;
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Tan(float a) => (float)Math.Tan(a);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static int CeilToInt(float a) => (int)Math.Ceiling(a);
        public static int FloorToInt(float a) => (int)Math.Floor(a);
        public static int RoundToInt(float a) => (int)Math.Round(a);
    }
}

namespace System.Runtime.Serialization { }
