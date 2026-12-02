#nullable enable
// Command-line options for the benchmark scene (the part after `--`). Godot-free.
using System;
using System.Globalization;

namespace BulletScript.Benchmark;

public sealed class BenchOptions
{
    public string Mode = "bench";                 // bench | cap
    public string Pattern = "";                   // e.g. P04_spiral (bench mode)
    public string Treatment = "";                 // bulletscript | json | csharp
    public int Run = 1;
    public int Ticks = -1;                        // recorded ticks after warm-up; default 1500 (bench) / 600 (cap)
    public int Warmup = 120;
    public int N = 0;                             // cap mode: ring size
    public string Out = "";                       // data/runtime directory
    public string Corpus = "";                    // corpus root (folder containing bulletscript/, json/, csharp/)
    public string Commit = "unknown";

    public const int DefaultBenchTicks = 1500, DefaultCapTicks = 600;

    // Returns null on success, otherwise an error message.
    public static string? Parse(string[] args, out BenchOptions o)
    {
        o = new BenchOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (!a.StartsWith("--")) return $"unexpected argument '{a}'";
            string key = a.Substring(2), val;
            int eq = key.IndexOf('=');
            if (eq >= 0) { val = key.Substring(eq + 1); key = key.Substring(0, eq); }
            else if (i + 1 < args.Length) val = args[++i];
            else return $"missing value for --{key}";

            switch (key)
            {
                case "mode": o.Mode = val; break;
                case "pattern": o.Pattern = val; break;
                case "treatment": o.Treatment = val; break;
                case "run": if (!Int(val, out o.Run)) return Bad(key, val); break;
                case "ticks": if (!Int(val, out o.Ticks)) return Bad(key, val); break;
                case "warmup": if (!Int(val, out o.Warmup)) return Bad(key, val); break;
                case "n": if (!Int(val, out o.N)) return Bad(key, val); break;
                case "out": o.Out = val; break;
                case "corpus": o.Corpus = val; break;
                case "commit": o.Commit = val; break;
                default: return $"unknown option --{key}";
            }
        }

        if (o.Mode != "bench" && o.Mode != "cap") return $"--mode must be bench or cap (got '{o.Mode}')";
        if (Array.IndexOf(Treatments.All, o.Treatment) < 0) return $"--treatment must be one of {string.Join(", ", Treatments.All)} (got '{o.Treatment}')";
        if (o.Mode == "bench" && Array.IndexOf(Treatments.PatternIds, o.Pattern) < 0)
            return $"--pattern must be one of {string.Join(", ", Treatments.PatternIds)} (got '{o.Pattern}')";
        if (o.Mode == "cap" && o.N < 1) return "--n must be >= 1 in cap mode";
        if (o.Ticks < 0) o.Ticks = o.Mode == "cap" ? DefaultCapTicks : DefaultBenchTicks;
        if (o.Ticks < 1) return "--ticks must be >= 1";
        if (o.Warmup < 0) return "--warmup must be >= 0";
        if (o.Run < 1) return "--run must be >= 1";
        if (string.IsNullOrEmpty(o.Out)) return "--out is required (the data/runtime directory)";
        return null;
    }

    static bool Int(string s, out int v) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
    static string Bad(string key, string val) => $"--{key} expects an integer (got '{val}')";
}
