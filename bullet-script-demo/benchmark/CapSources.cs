// The scalable capacity pattern: a ring of N bullets fired every 100 ms, 130 times (13 s, longer
// than warm-up + 600 recorded ticks), lifetime 5 s => about N x 50 bullets alive in steady state.
// Provided as a generated triple: cap.bs (VAR n), cap_n<N>.json (tools/GenCap), CapPattern.Build(b, n).
// Godot-free.
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Corpus;

namespace BulletScript.Benchmark;

public static class CapSources
{
    public const int Fires = 130;
    public const double IntervalMs = 100;
    public const string Id = "cap";

    public static Schedule Load(string corpusRoot, string treatment, int n)
    {
        string dir = Path.Combine(corpusRoot, "capacity");
        switch (treatment)
        {
            case Treatments.BulletScript:
                string tpl = File.ReadAllText(Path.Combine(dir, "cap.bs"));
                return BsSource.FromSource(WithN(tpl, n), Id, "cap");
            case Treatments.Json:
                string path = Path.Combine(dir, $"cap_n{n}.json");
                if (!File.Exists(path)) throw new FileNotFoundException($"{path} missing; run: dotnet run --project corpus/tools/GenCap -- {n}");
                return JsonSource.Parse(File.ReadAllText(path), Id, "cap");
            case Treatments.CSharp:
                long t0 = Stopwatch.GetTimestamp();
                var b = new PatternBuilder();
                Build(b, n);
                return CsSource.FromBuilder(Id, b, t0);
            default:
                throw new ArgumentException($"unknown treatment '{treatment}'");
        }
    }

    // Sets the single `VAR n = <int>;` line of cap.bs.
    public static string WithN(string template, int n)
    {
        var re = new Regex(@"VAR\s+n\s*=\s*\d+\s*;");
        if (!re.IsMatch(template)) throw new InvalidDataException("cap.bs has no 'VAR n = <int>;' line");
        return re.Replace(template, $"VAR n = {n};", 1);
    }

    public static void Build(PatternBuilder b, int n)
    {
        int orb = b.Bullet("orb", 2, 3, 5000, "orb_small");
        int center = b.Point("center", 0, 0);
        for (int k = 0; k < Fires; k++)
            for (int i = 0; i < n; i++)
                b.Spawn(orb, center, i * (360.0 / n), k * IntervalMs);
    }

    public static string JsonText(int n)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("{\n  \"bullets\": [\n    { \"id\": 0, \"name\": \"orb\", \"speed\": 2, \"size\": 3, \"sprite\": \"orb_small\", \"lifetimeMs\": 5000 }\n  ],\n");
        sb.Append("  \"spawnPoints\": [\n    { \"id\": 0, \"name\": \"center\", \"x\": 0, \"y\": 0 }\n  ],\n");
        sb.Append("  \"patterns\": {\n    \"cap\": [\n");
        bool first = true;
        for (int k = 0; k < Fires; k++)
            for (int i = 0; i < n; i++)
            {
                if (!first) sb.Append(",\n");
                first = false;
                double ang = i * (360.0 / n);
                sb.Append("      { \"bulletId\": 0, \"spawnPointId\": 0, \"angleDegrees\": ")
                  .Append(ang.ToString("0.######", inv)).Append(", \"delayMs\": ")
                  .Append((k * IntervalMs).ToString("0.######", inv)).Append(" }");
            }
        sb.Append("\n    ]\n  }\n}\n");
        return sb.ToString();
    }
}
