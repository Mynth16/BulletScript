// Entry script of benchmark.tscn. Runs ONE pattern, ONE treatment, ONE run, writes the CSVs and
// quits (exit 0 = valid run, 3 = run completed but invalid, 1 = error, 2 = bad arguments).
//
//   Godot --path bullet-script-demo res://benchmark/benchmark.tscn -- --pattern P04_spiral --treatment json --run 1 --out ../data/runtime
//   (exported build: BulletScriptBenchmark.exe -- ...; the driver script sets up override.cfg)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Godot;

namespace BulletScript.Benchmark;

public partial class BenchmarkMain : Node2D
{
    const double DegradedWindowUs = 8000.0;   // decision 3: median fire+step+flush above 8 ms ...
    const int DegradedWindowTicks = 60;       // ... or FPS below 60, for 60 consecutive frames/ticks
    const int PhysicsTps = 60;

    BenchOptions _o = null!;
    Schedule _schedule = null!;
    BenchmarkPlayer _player = null!;
    Recorder _rec = null!;
    int _expected;
    long _tick;                    // physics ticks executed so far (warm-up included)
    bool _done;
    int _fpsStreak, _maxFpsStreak; // consecutive frames below 60 FPS while recording
    string _windowInfo = "";

    public override void _Ready()
    {
        var err = BenchOptions.Parse(OS.GetCmdlineUserArgs(), out _o);
        if (err != null) { Fail(2, "bad arguments: " + err); return; }

        // Fixed conditions (also set in override.cfg by the driver; set again here so a manual run is identical).
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Engine.PhysicsTicksPerSecond = PhysicsTps;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(1280, 720));
        Position = GetViewportRect().Size / 2f;
        _windowInfo = $"{GetViewportRect().Size.X}x{GetViewportRect().Size.Y}";

        try
        {
            string corpus = ResolveCorpus();
            int capacity;
            if (_o.Mode == "cap")
            {
                _schedule = CapSources.Load(corpus, _o.Treatment, _o.N);
                capacity = _o.N * 55 + 1000;          // steady state is about N x 50 alive; Dropped must stay 0
                _expected = _schedule.Events.Length;
            }
            else
            {
                _schedule = Sources.Load(corpus, _o.Pattern, _o.Treatment);
                capacity = 5000;                      // runner default
                string evCsv = Path.Combine(corpus, "events", $"{_o.Pattern}_{_o.Treatment}.csv");
                _expected = File.ReadAllLines(evCsv).Length - 1;
            }
            _player = new BenchmarkPlayer(this, _schedule, capacity);
            _rec = new Recorder(_o.Ticks);
        }
        catch (Exception e)
        {
            Fail(1, "load failed: " + e);
        }
    }

    string ResolveCorpus()
    {
        if (!string.IsNullOrEmpty(_o.Corpus)) return Path.GetFullPath(_o.Corpus);
        foreach (string start in new[] { OS.GetExecutablePath(), ProjectSettings.GlobalizePath("res://") })
        {
            var d = new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(start)) ?? start);
            for (; d != null; d = d.Parent)
            {
                string c = Path.Combine(d.FullName, "corpus");
                if (Directory.Exists(Path.Combine(c, "bulletscript"))) return c;
            }
        }
        throw new DirectoryNotFoundException("corpus folder not found; pass --corpus <path>");
    }

    public override void _Process(double delta)
    {
        if (_done || _rec == null || _tick <= _o.Warmup || delta <= 0) return;
        if (1.0 / delta < 60.0) { if (++_fpsStreak > _maxFpsStreak) _maxFpsStreak = _fpsStreak; }
        else _fpsStreak = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_done || _player == null) return;

        long a0 = GC.GetAllocatedBytesForCurrentThread();
        _player.Tick(delta);
        long a1 = GC.GetAllocatedBytesForCurrentThread();
        _tick++;

        if (_tick > _o.Warmup)
        {
            // Godot's own monitors (last completed frame); cross-check for the Stopwatch numbers.
            double proc = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000.0;
            double phys = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000.0;
            double us = 1_000_000.0 / System.Diagnostics.Stopwatch.Frequency;
            _rec.Add(_player.FireTs * us, _player.StepTs * us, _player.FlushTs * us, a1 - a0, _player.Active, proc, phys);
            if (_rec.Full) Finish();
        }
    }

    void Finish()
    {
        _done = true;
        try
        {
            int n = _rec.Count;
            double median = Recorder.Median(_rec.TotalUs, n);
            double p95 = Recorder.Percentile(_rec.TotalUs, n, 0.95);
            double max = Recorder.Percentile(_rec.TotalUs, n, 1.0);
            if (median <= 0 || max <= 0) { Fail(1, $"implausible timing (median={median} us, max={max} us); stop and investigate"); return; }

            int peak = _rec.PeakActive();
            int dropped = _player.Dropped;
            string load = Recorder.Fmt(_schedule.LoadMs);
            string name = _o.Mode == "cap" ? $"cap_n{_o.N}" : _o.Pattern;
            string tickFile = Path.Combine(_o.Out, $"{name}_{_o.Treatment}_run{_o.Run:00}.csv");
            string pat = _o.Mode == "cap" ? $"cap_n{_o.N}" : _o.Pattern;
            _rec.WriteTickCsv(tickFile, pat, _o.Treatment, _o.Run, HeaderLines());

            bool valid;
            if (_o.Mode == "cap")
            {
                double worstWindow = _rec.MaxWindowMedianUs(DegradedWindowTicks);
                bool degraded = worstWindow > DegradedWindowUs || _maxFpsStreak >= DegradedWindowTicks;
                valid = dropped == 0;
                Recorder.AppendRow(Path.Combine(_o.Out, "capacity.csv"),
                    "treatment,run,N,peak_active_bullets,median_total_us,passed,dropped,max_window_median_us,max_fps_below60_streak,load_ms",
                    $"{_o.Treatment},{_o.Run},{_o.N},{peak},{Recorder.Fmt(median)},{(!degraded && valid ? "true" : "false")}," +
                    $"{dropped},{Recorder.Fmt(worstWindow)},{_maxFpsStreak},{load}");
                GD.Print($"cap {_o.Treatment} N={_o.N} peak={peak} median={median:0.#}us worstWindow={worstWindow:0.#}us fpsStreak={_maxFpsStreak} dropped={dropped} passed={!degraded && valid}");
            }
            else
            {
                int fired = _player.Fired;
                valid = fired == _expected && dropped == 0;
                Recorder.AppendRow(Path.Combine(_o.Out, "summary.csv"),
                    "pattern,treatment,run,load_ms,events_expected,events_fired,dropped,median_total_us,p95_total_us,max_total_us,total_alloc_bytes,peak_active_bullets,valid",
                    $"{_o.Pattern},{_o.Treatment},{_o.Run},{load},{_expected},{fired},{dropped},{Recorder.Fmt(median)},{Recorder.Fmt(p95)}," +
                    $"{Recorder.Fmt(max)},{_rec.TotalAlloc()},{peak},{(valid ? "true" : "false")}");
                GD.Print($"{_o.Pattern} {_o.Treatment} run{_o.Run} load={load}ms fired={fired}/{_expected} dropped={dropped} median={median:0.#}us p95={p95:0.#}us max={max:0.#}us alloc={_rec.TotalAlloc()}B valid={valid}");
            }
            GetTree().Quit(valid ? 0 : 3);
        }
        catch (Exception e)
        {
            Fail(1, "finish failed: " + e);
        }
    }

    List<string> HeaderLines()
    {
        var inv = CultureInfo.InvariantCulture;
        var ver = Engine.GetVersionInfo();
        var mem = OS.GetMemoryInfo();
        return new List<string>
        {
            $"mode={_o.Mode} pattern={(_o.Mode == "cap" ? "cap N=" + _o.N : _o.Pattern)} treatment={_o.Treatment} run={_o.Run}",
            $"load_ms={_schedule.LoadMs.ToString("0.###", inv)} events_expected={_expected} warmup_ticks={_o.Warmup} recorded_ticks={_o.Ticks}",
            $"godot={ver["string"].AsString()} dotnet={RuntimeInformation.FrameworkDescription} os={RuntimeInformation.OSDescription.Replace(',', ';')}",
            $"cpu={OS.GetProcessorName().Replace(',', ';')} logical_cores={OS.GetProcessorCount()} ram_bytes={mem["physical"].AsInt64()} gpu={RenderingServer.GetVideoAdapterName().Replace(',', ';')}",
            $"debug_build={OS.IsDebugBuild()} editor={Engine.IsEditorHint()} vsync={DisplayServer.WindowGetVsyncMode()} max_fps={Engine.MaxFps} physics_tps={Engine.PhysicsTicksPerSecond} window={_windowInfo}",
            $"git_commit={_o.Commit} utc={DateTime.UtcNow:O}",
            "timing: Stopwatch (fire/step/flush around the player tick); alloc = GC.GetAllocatedBytesForCurrentThread delta around the player tick; godot_* = Performance monitors of the last completed frame",
        };
    }

    void Fail(int code, string msg)
    {
        _done = true;
        GD.PushError("benchmark: " + msg);
        GD.PrintErr("benchmark: " + msg);
        GetTree().Quit(code);
    }
}
