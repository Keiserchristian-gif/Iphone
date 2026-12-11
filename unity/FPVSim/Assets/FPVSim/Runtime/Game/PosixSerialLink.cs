using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using FPVSim.Core;

namespace FPVSim.Game
{
    /// <summary>
    /// A serial port on macOS or Linux through the C library: no plugin, no System.IO.Ports. A flight controller
    /// on USB shows up as /dev/cu.usbmodem… (macOS) or /dev/ttyACM… (Linux) and ignores the baud rate, so the
    /// port is only switched to raw mode.
    /// </summary>
    public sealed class PosixSerialLink : ISerialLink, IDisposable
    {
#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        const string Lib = "libSystem";
        const int ONonBlock = 0x0004;
#else
        const string Lib = "libc";
        const int ONonBlock = 0x0800;
#endif
        const int ORdWr = 2;
        const int TcsaNow = 0;

        [DllImport(Lib, SetLastError = true)] static extern int open(string path, int flags);
        [DllImport(Lib)] static extern int close(int fd);
        [DllImport(Lib)] static extern IntPtr read(int fd, byte[] buf, IntPtr count);
        [DllImport(Lib)] static extern IntPtr write(int fd, byte[] buf, IntPtr count);
        [DllImport(Lib)] static extern int tcgetattr(int fd, byte[] termios);
        [DllImport(Lib)] static extern int tcsetattr(int fd, int action, byte[] termios);
        [DllImport(Lib)] static extern void cfmakeraw(byte[] termios);

        readonly int fd;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly byte[] chunk = new byte[4096];

        PosixSerialLink(int fd) { this.fd = fd; }

        /// <summary>The ports that can hold a flight controller. Empty on Windows (not supported yet).</summary>
        public static string[] FindPorts()
        {
            try
            {
                if (!Directory.Exists("/dev")) return new string[0];
                var list = new System.Collections.Generic.List<string>();
                list.AddRange(Directory.GetFiles("/dev", "cu.usbmodem*"));
                list.AddRange(Directory.GetFiles("/dev", "ttyACM*"));
                list.Sort(StringComparer.Ordinal);
                return list.ToArray();
            }
            catch (Exception) { return new string[0]; }
        }

        public static PosixSerialLink Open(string path, out string error)
        {
            error = "";
            int fd = open(path, ORdWr | ONonBlock);
            if (fd < 0)
            {
                error = $"Konnte {path} nicht öffnen (Fehler {Marshal.GetLastWin32Error()}). Hängt der Betaflight Configurator noch daran?";
                return null;
            }
            var t = new byte[512];   // a termios struct is 60 to 72 bytes, the C library fills in what it needs
            if (tcgetattr(fd, t) == 0) { cfmakeraw(t); tcsetattr(fd, TcsaNow, t); }
            return new PosixSerialLink(fd);
        }

        public long NowMs => clock.ElapsedMilliseconds;
        public void Sleep(int ms) => Thread.Sleep(ms);

        public string Read()
        {
            long n = read(fd, chunk, (IntPtr)chunk.Length).ToInt64();
            return n > 0 ? Encoding.GetEncoding(28591).GetString(chunk, 0, (int)n) : "";   // Latin-1, the CLI is plain text
        }

        public void Write(string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            int done = 0, tries = 0;
            while (done < bytes.Length && tries < 200)
            {
                var part = new byte[bytes.Length - done];
                Array.Copy(bytes, done, part, 0, part.Length);
                long n = write(fd, part, (IntPtr)part.Length).ToInt64();
                if (n > 0) done += (int)n;
                else { tries++; Thread.Sleep(5); }   // the port was busy for a moment
            }
        }

        public void Dispose() { close(fd); }
    }

    /// <summary>
    /// Reads the settings of a real drone in the background so the menu never freezes. The workshop starts it,
    /// shows <see cref="Status"/>, and collects the text once with <see cref="TryTake"/>.
    /// </summary>
    public static class DroneReader
    {
        public enum State { Idle, Reading, Done, Failed }

        static readonly object gate = new object();
        static State state = State.Idle;
        static string status = "", error = "", text = "";

        public static State Current { get { lock (gate) return state; } }
        public static string Status { get { lock (gate) return state == State.Failed ? error : status; } }
        public static string[] Ports() => PosixSerialLink.FindPorts();

        public static void Start(string port)
        {
            lock (gate)
            {
                if (state == State.Reading) return;
                state = State.Reading; status = "Öffne " + port + " …"; error = ""; text = "";
            }
            var t = new Thread(() => Work(port)) { IsBackground = true, Name = "DroneReader" };
            t.Start();
        }

        static void Work(string port)
        {
            try
            {
                var link = PosixSerialLink.Open(port, out string err);
                if (link == null) { Fail(err); return; }
                using (link)
                {
                    var r = CliCapture.Run(link, s => { lock (gate) status = s; });
                    if (!r.ok) { Fail(r.error); return; }
                    lock (gate) { text = r.text; state = State.Done; status = r.error.Length > 0 ? r.error : "Fertig."; }
                }
            }
            catch (Exception e) { Fail("Fehler beim Lesen: " + e.Message); }
        }

        static void Fail(string message) { lock (gate) { state = State.Failed; error = message; } }

        /// <summary>The captured "diff all" text, once; false while nothing new is there.</summary>
        public static bool TryTake(out string captured)
        {
            lock (gate)
            {
                if (state == State.Done && text.Length > 0) { captured = text; text = ""; state = State.Idle; return true; }
            }
            captured = "";
            return false;
        }
    }
}
