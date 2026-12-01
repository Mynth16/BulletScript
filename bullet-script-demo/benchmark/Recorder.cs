// Per-tick recorder with preallocated arrays (nothing is allocated while recording), summary
// statistics, and the CSV writers.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BulletScript.Benchmark;

public sealed class Recorder
{
    public readonly int Capacity;
    public int Count { get; private set; }
    public readonly double[] FireUs, StepUs, FlushUs, TotalUs, ProcMs, PhysMs;
    public readonly long[] Alloc;
    public readonly int[] Active;

    public Recorder(int capacity)
    {
        Capacity = capacity;
        FireUs = new double[capacity]; StepUs = new double[capacity]; FlushUs = new double[capacity];
        TotalUs = new double[capacity]; ProcMs = new double[capacity]; PhysMs = new double[capacity];
        Alloc = new long[capacity]; Active = new int[capacity];
    }

    public bool Full => Count >= Capacity;

    public void Add(double fireUs, double stepUs, double flushUs, long alloc, int active, double procMs, double physMs)
    {
        int i = Count++;
        FireUs[i] = fireUs; StepUs[i] = stepUs; FlushUs[i] = flushUs;
        TotalUs[i] = fireUs + stepUs + flushUs;
        Alloc[i] = alloc; Active[i] = active; ProcMs[i] = procMs; PhysMs[i] = physMs;
    }

    // ---- statistics ----
    public static double Median(double[] a, int n)
    {
        var c = new double[n]; Array.Copy(a, c, n); Array.Sort(c);
        return n % 2 == 1 ? c[n / 2] : (c[n / 2 - 1] + c[n / 2]) / 2.0;
    }

    public static double Percentile(double[] a, int n, double p)
    {
        var c = new double[n]; Array.Copy(a, c, n); Array.Sort(c);
        int idx = (int)Math.Ceiling(p * n) - 1;   // nearest rank
        return c[Math.Clamp(idx, 0, n - 1)];
    }

    // Largest median of total_us over any window of `window` consecutive ticks.
    public double MaxWindowMedianUs(int window)
    {
        if (Count < window) return Median(TotalUs, Count);
        double worst = 0;
        var buf = new double[window];
        for (int s = 0; s + window <= Count; s++)
        {
            Array.Copy(TotalUs, s, buf, 0, window);
            Array.Sort(buf);
            double m = window % 2 == 1 ? buf[window / 2] : (buf[window / 2 - 1] + buf[window / 2]) / 2.0;
            if (m > worst) worst = m;
        }
        return worst;
    }

    public long TotalAlloc() { long s = 0; for (int i = 0; i < Count; i++) s += Alloc[i]; return s; }
    public int PeakActive() { int p = 0; for (int i = 0; i < Count; i++) if (Active[i] > p) p = Active[i]; return p; }

    // ---- CSV ----
    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    public void WriteTickCsv(string path, string pattern, string treatment, int run, IEnumerable<string> headerLines)
    {
        var sb = new StringBuilder(Count * 90);
        foreach (var h in headerLines) sb.Append("# ").Append(h).Append('\n');
        sb.Append("pattern,treatment,run,tick,fire_us,step_us,flush_us,total_us,alloc_bytes,active_bullets,godot_process_ms,godot_physics_ms\n");
        for (int i = 0; i < Count; i++)
        {
            sb.Append(pattern).Append(',').Append(treatment).Append(',').Append(run).Append(',').Append(i).Append(',')
              .Append(F(FireUs[i])).Append(',').Append(F(StepUs[i])).Append(',').Append(F(FlushUs[i])).Append(',')
              .Append(F(TotalUs[i])).Append(',').Append(Alloc[i]).Append(',').Append(Active[i]).Append(',')
              .Append(F(ProcMs[i])).Append(',').Append(F(PhysMs[i])).Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, sb.ToString());
    }

    // Appends one line, writing the header first if the file is new.
    public static void AppendRow(string path, string header, string row)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        bool isNew = !File.Exists(path);
        using var w = new StreamWriter(path, append: true);
        if (isNew) w.Write(header + "\n");
        w.Write(row + "\n");
    }

    public static string Fmt(double v) => F(v);
}
