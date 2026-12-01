// One source per treatment. Each turns a pattern into the same Schedule: a bullet table plus a
// time-sorted Ev array. Godot-free so the console test can link this file.
//
// LoadMs covers the work done to get from "source in memory" to "finished Schedule":
//   bulletscript: BulletScriptCompiler.CompileSource + conversion/sort
//   json:         System.Text.Json parse + id resolution + conversion/sort
//   csharp:       the P##_*.Build(PatternBuilder) call + conversion/sort
// Reading the file from disk is outside the timer. Every run is a fresh process, so the numbers
// include cold-start (JIT) cost on purpose.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using BulletScript.Compiler;
using Corpus;

namespace BulletScript.Benchmark;

public static class Sources
{
    public static Schedule Load(string corpusRoot, string patternId, string treatment) => treatment switch
    {
        Treatments.BulletScript => BsSource.Load(corpusRoot, patternId),
        Treatments.Json => JsonSource.Load(corpusRoot, patternId),
        Treatments.CSharp => CsSource.Load(patternId),
        _ => throw new ArgumentException($"unknown treatment '{treatment}'"),
    };

    // Pattern name inside each file = lowercase part of the file name: P04_spiral -> spiral.
    public static string InnerName(string patternId) => patternId.Substring(patternId.IndexOf('_') + 1);

    public static double Ms(long t0) => (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    // Same conversions as BulletScriptRunner.Load (float math, degrees -> radians).
    public static float DegToRad(float deg) => deg * (float)(Math.PI / 180.0);

    public static Ev MakeEv(double delayMs, int pool, int pt, double x, double y, double angleDeg, double speed,
                            uint rgb = 0xFFFFFF, double accel = 0, double? limit = null, double turnDegPerSec = 0)
        => new Ev
        {
            T = (float)(delayMs / 1000.0),
            Pool = pool,
            Pt = pt,
            X = (float)x,
            Y = (float)y,
            Angle = DegToRad((float)angleDeg),
            Rgb = rgb,
            Speed = (float)speed,
            Accel = (float)accel,
            Limit = (float)(limit ?? 0.0),
            HasLimit = limit.HasValue,
            Turn = DegToRad((float)turnDegPerSec),
        };

    // Stable sort by time, as in the runner.
    public static Ev[] SortEvents(List<Ev> events) => events.OrderBy(e => e.T).ToArray();
}

public static class BsSource
{
    public static Schedule Load(string corpusRoot, string patternId)
    {
        string src = File.ReadAllText(Path.Combine(corpusRoot, "bulletscript", patternId + ".bs"));
        return FromSource(src, patternId, Sources.InnerName(patternId));
    }

    // src is already in memory; only compile + conversion is timed.
    public static Schedule FromSource(string src, string patternId, string inner)
    {
        long t0 = Stopwatch.GetTimestamp();
        var prog = BulletScriptCompiler.CompileSource(src, 60.0);
        if (!prog.Patterns.TryGetValue(inner, out var list))
            throw new InvalidDataException($"pattern '{inner}' not found in {patternId}.bs");

        var poolIndex = new Dictionary<int, int>();
        var bullets = new BulletType[prog.Bullets.Count];
        for (int i = 0; i < bullets.Length; i++)
        {
            var b = prog.Bullets[i];
            poolIndex[b.Id] = i;
            bullets[i] = new BulletType { Name = b.Name, Sprite = b.Sprite ?? "", Speed = b.Speed, Size = b.Size, LifetimeMs = b.LifetimeMs };
        }
        var ptIndex = new Dictionary<int, int>();
        for (int i = 0; i < prog.SpawnPoints.Count; i++) ptIndex[prog.SpawnPoints[i].Id] = i;

        var events = new List<Ev>(list.Count);
        foreach (var ins in list)
        {
            int pi = poolIndex[ins.BulletId];
            int pt = ptIndex[ins.SpawnPointId];
            var sp = prog.SpawnPoints[pt];
            events.Add(Sources.MakeEv(ins.DelayMs, pi, pt, sp.X, sp.Y, ins.AngleDegrees, ins.Speed,
                ins.Rgb, ins.Accel, ins.SpeedLimit, ins.TurnDegreesPerSec));
        }
        var sorted = Sources.SortEvents(events);
        double ms = Sources.Ms(t0);
        return new Schedule
        {
            Pattern = patternId, Treatment = Treatments.BulletScript, LoadMs = ms,
            Bullets = bullets, PointNames = prog.SpawnPoints.Select(p => p.Name).ToArray(), Events = sorted,
        };
    }
}

public static class JsonSource
{
    public static Schedule Load(string corpusRoot, string patternId)
    {
        string text = File.ReadAllText(Path.Combine(corpusRoot, "json", patternId + ".json"));
        return Parse(text, patternId, Sources.InnerName(patternId));
    }

    // text is already in memory; only parse + id resolution + conversion is timed.
    public static Schedule Parse(string text, string patternId, string inner)
    {
        long t0 = Stopwatch.GetTimestamp();
        using var doc = JsonDocument.Parse(text);
        var r = doc.RootElement;

        var bulletEls = r.GetProperty("bullets").EnumerateArray().ToList();
        var bullets = new BulletType[bulletEls.Count];
        var poolIndex = new Dictionary<int, int>();
        for (int i = 0; i < bullets.Length; i++)
        {
            var b = bulletEls[i];
            poolIndex[b.GetProperty("id").GetInt32()] = i;
            bullets[i] = new BulletType
            {
                Name = b.GetProperty("name").GetString()!,
                Sprite = b.GetProperty("sprite").GetString()!,
                Speed = b.GetProperty("speed").GetDouble(),
                Size = b.GetProperty("size").GetDouble(),
                LifetimeMs = b.GetProperty("lifetimeMs").GetDouble(),
            };
        }

        var ptEls = r.GetProperty("spawnPoints").EnumerateArray().ToList();
        var ptIndex = new Dictionary<int, int>();
        var ptX = new double[ptEls.Count];
        var ptY = new double[ptEls.Count];
        var ptNames = new string[ptEls.Count];
        for (int i = 0; i < ptEls.Count; i++)
        {
            ptIndex[ptEls[i].GetProperty("id").GetInt32()] = i;
            ptX[i] = ptEls[i].GetProperty("x").GetDouble();
            ptY[i] = ptEls[i].GetProperty("y").GetDouble();
            ptNames[i] = ptEls[i].GetProperty("name").GetString()!;
        }

        if (!r.GetProperty("patterns").TryGetProperty(inner, out var evArr))
            throw new InvalidDataException($"pattern '{inner}' not found in {patternId}.json");

        var events = new List<Ev>();
        foreach (var e in evArr.EnumerateArray())
        {
            int pi = poolIndex[e.GetProperty("bulletId").GetInt32()];
            int pt = ptIndex[e.GetProperty("spawnPointId").GetInt32()];
            double speed = e.TryGetProperty("speed", out var s) ? s.GetDouble() : bullets[pi].Speed;
            events.Add(Sources.MakeEv(e.GetProperty("delayMs").GetDouble(), pi, pt, ptX[pt], ptY[pt],
                e.GetProperty("angleDegrees").GetDouble(), speed));
        }
        var sorted = Sources.SortEvents(events);
        double ms = Sources.Ms(t0);
        return new Schedule
        {
            Pattern = patternId, Treatment = Treatments.Json, LoadMs = ms,
            Bullets = bullets, PointNames = ptNames, Events = sorted,
        };
    }
}

public static class CsSource
{
    public static readonly Dictionary<string, Action<PatternBuilder>> Builders = new()
    {
        ["P01_ring"] = P01_Ring.Build, ["P02_fan"] = P02_Fan.Build,
        ["P03_speed_rings"] = P03_SpeedRings.Build, ["P04_spiral"] = P04_Spiral.Build,
        ["P05_pulses"] = P05_Pulses.Build, ["P06_growing"] = P06_Growing.Build,
        ["P07_flower"] = P07_Flower.Build, ["P08_windmill"] = P08_Windmill.Build,
        ["P09_two_phase"] = P09_TwoPhase.Build, ["P10_boss"] = P10_Boss.Build,
    };

    public static Schedule Load(string patternId)
    {
        if (!Builders.TryGetValue(patternId, out var build))
            throw new ArgumentException($"no C# builder for '{patternId}'");
        long t0 = Stopwatch.GetTimestamp();
        var b = new PatternBuilder();
        build(b);
        return FromBuilder(patternId, b, t0);
    }

    // Shared with the capacity pattern, whose builder takes parameters.
    public static Schedule FromBuilder(string patternId, PatternBuilder b, long t0)
    {
        var bullets = b.Bullets.Select(x => new BulletType
        { Name = x.Name, Sprite = x.Sprite, Speed = x.Speed, Size = x.Size, LifetimeMs = x.LifetimeMs }).ToArray();
        var events = new List<Ev>(b.Events.Count);
        foreach (var e in b.Events)
        {
            var p = b.Points[e.PointId];
            events.Add(Sources.MakeEv(e.DelayMs, e.BulletId, e.PointId, p.X, p.Y, e.AngleDeg, e.Speed));
        }
        var sorted = Sources.SortEvents(events);
        double ms = Sources.Ms(t0);
        return new Schedule
        {
            Pattern = patternId, Treatment = Treatments.CSharp, LoadMs = ms,
            Bullets = bullets, PointNames = b.Points.Select(p => p.Name).ToArray(), Events = sorted,
        };
    }
}
