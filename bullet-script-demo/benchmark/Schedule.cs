// Godot-free data model shared by the three treatment sources, the benchmark player and the
// console equivalence test (corpus/tools/ScheduleCheck). Keep this file free of Godot types.
using System;

namespace BulletScript.Benchmark;

public struct BulletType
{
    public string Name;
    public string Sprite;
    public double Speed;       // speed units
    public double Size;        // radius in px before SizeScale
    public double LifetimeMs;
}

// Same fields as the private Ev struct in BulletScriptRunner, plus Pt (spawn point index) so the
// equivalence test can compare by name. T is seconds since pattern start.
public struct Ev
{
    public float T;
    public int Pool;
    public int Pt;
    public float X, Y;
    public float Angle;      // radians, Godot convention
    public uint Rgb;
    public float Speed;
    public float Accel;
    public float Limit;
    public bool HasLimit;
    public float Turn;
}

public sealed class Schedule
{
    public string Pattern = "";
    public string Treatment = "";
    public double LoadMs;                       // time to turn source text / builder into this schedule
    public BulletType[] Bullets = Array.Empty<BulletType>();
    public string[] PointNames = Array.Empty<string>();
    public Ev[] Events = Array.Empty<Ev>();     // sorted by T (stable)
}

public static class Treatments
{
    public const string BulletScript = "bulletscript";
    public const string Json = "json";
    public const string CSharp = "csharp";
    public static readonly string[] All = { BulletScript, Json, CSharp };

    public static readonly string[] PatternIds =
    {
        "P01_ring", "P02_fan", "P03_speed_rings", "P04_spiral", "P05_pulses",
        "P06_growing", "P07_flower", "P08_windmill", "P09_two_phase", "P10_boss",
    };
}
