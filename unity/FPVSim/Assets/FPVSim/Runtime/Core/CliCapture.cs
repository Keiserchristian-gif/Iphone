using System;
using System.Text;

namespace FPVSim.Core
{
    /// <summary>The serial line to a flight controller. The game uses a real port, the tests a fake one.</summary>
    public interface ISerialLink
    {
        void Write(string text);
        /// <summary>Everything that has arrived since the last call; an empty string if nothing did. Never blocks.</summary>
        string Read();
        long NowMs { get; }
        void Sleep(int ms);
    }

    /// <summary>
    /// Reads the settings of a real Betaflight flight controller over USB by typing what the Configurator's CLI
    /// tab would: "#" opens the CLI, "diff all" lists every changed setting. Nothing is written to the flight
    /// controller. Leaving the CLI with "exit" makes it restart, without saving anything, so it flies again as
    /// before.
    /// </summary>
    public static class CliCapture
    {
        public sealed class Result
        {
            public bool ok;
            public string text = "";
            public string error = "";
        }

        public static Result Run(ISerialLink link, Action<string> progress = null, int openTimeoutMs = 4000, int dumpTimeoutMs = 25000, bool leaveCli = true)
        {
            var res = new Result();
            progress?.Invoke("Verbinde …");
            link.Read();   // drop old bytes

            // the CLI is entered by a single '#'; it answers with a banner and the prompt "# "
            var buf = new StringBuilder();
            link.Write("#");
            if (!WaitFor(link, buf, openTimeoutMs, 500, b => EndsWithPrompt(b)))
            {
                // a second try: some boards need the character twice, and a half-open CLI echoes nothing
                link.Write("\n#");
                if (!WaitFor(link, buf, openTimeoutMs, 500, b => EndsWithPrompt(b)))
                {
                    res.error = "Keine Antwort vom Flight Controller. Ist es ein Betaflight-Board und läuft der Betaflight Configurator nicht gleichzeitig? " +
                                "Der Port ist immer nur für ein Programm frei.";
                    return res;
                }
            }

            progress?.Invoke("Lese Einstellungen …");
            buf.Clear();
            link.Write("diff all\n");
            bool got = WaitFor(link, buf, dumpTimeoutMs, 700, b => b.Length > 40 && EndsWithPrompt(b));
            string text = buf.ToString().Replace("\r", "");
            if (!got && text.Length < 40)
            {
                res.error = "Der Flight Controller hat keine Einstellungen geschickt.";
                return res;
            }
            if (leaveCli) { link.Write("exit\n"); link.Sleep(200); }

            res.ok = true;
            res.text = text;
            if (!got) res.error = "Die Ausgabe war nicht vollständig (Zeitüberschreitung); gelesen wurde, was ankam.";
            progress?.Invoke("Fertig.");
            return res;
        }

        /// <summary>The CLI prompt: a line that consists of "# " only, at the very end of what has arrived.</summary>
        static bool EndsWithPrompt(StringBuilder b)
        {
            int n = b.Length;
            if (n < 2 || b[n - 1] != ' ' || b[n - 2] != '#') return false;
            return n == 2 || b[n - 3] == '\n' || b[n - 3] == '\r';
        }

        /// <summary>
        /// Collects incoming text until the condition holds and nothing has arrived for quietMs (so a prompt that
        /// is only the start of a comment line is not mistaken for the end), or the timeout is over.
        /// </summary>
        static bool WaitFor(ISerialLink link, StringBuilder buf, int timeoutMs, int quietMs, Func<StringBuilder, bool> done)
        {
            long start = link.NowMs, lastData = start;
            while (link.NowMs - start < timeoutMs)
            {
                string s = link.Read();
                if (s.Length > 0) { buf.Append(s); lastData = link.NowMs; }
                else
                {
                    if (done(buf) && link.NowMs - lastData >= quietMs) return true;
                    link.Sleep(20);
                }
            }
            return done(buf);
        }
    }
}
