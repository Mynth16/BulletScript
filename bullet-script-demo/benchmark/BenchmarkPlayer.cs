// Copy of the fire loop in BulletScriptRunner._PhysicsProcess (advance clock, step pools, fire due
// events with lead compensation, flush), driven from a Schedule and instrumented. BulletScriptRunner
// itself is untouched. All per-tick work is allocation-free; everything is allocated in the constructor.
using System;
using System.Diagnostics;
using Godot;

namespace BulletScript.Benchmark;

public sealed class BenchmarkPlayer
{
    readonly Ev[] _events;
    readonly Color[] _tints;
    readonly BulletPool[] _pools;
    int _pc;
    double _clock;

    // Results of the last Tick(), in Stopwatch ticks.
    public long FireTs, StepTs, FlushTs;
    public int Fired => _pc;
    public int Active { get; private set; }
    public int Dropped { get; private set; }
    public int Expected => _events.Length;

    public BenchmarkPlayer(Node parent, Schedule s, int poolCapacity, float speedScale = 60f, float sizeScale = 1f)
    {
        _events = s.Events;
        _tints = new Color[_events.Length];
        for (int i = 0; i < _events.Length; i++)
        {
            uint rgb = _events[i].Rgb;
            _tints[i] = new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
        }

        Texture2D circle = null!;
        _pools = new BulletPool[s.Bullets.Length];
        for (int i = 0; i < _pools.Length; i++)
        {
            var b = s.Bullets[i];
            string path = $"res://sprites/{b.Sprite}.png";
            Texture2D tex = !string.IsNullOrEmpty(b.Sprite) && ResourceLoader.Exists(path)
                ? GD.Load<Texture2D>(path)
                : circle ??= MakeCircle();
            _pools[i] = new BulletPool(poolCapacity, tex, (float)b.Size * sizeScale, speedScale, (float)b.LifetimeMs / 1000f);
            parent.AddChild(_pools[i].Node);
        }
    }

    static Texture2D MakeCircle() => new GradientTexture2D
    {
        Width = 64,
        Height = 64,
        Fill = GradientTexture2D.FillEnum.Radial,
        FillFrom = new Vector2(0.5f, 0.5f),
        FillTo = new Vector2(1f, 0.5f),
        Gradient = new Gradient
        {
            Offsets = new[] { 0f, 0.9f, 1f },
            Colors = new[] { Colors.White, Colors.White, new Color(1, 1, 1, 0) },
        },
    };

    // One physics tick. Same order as the runner: step, fire, flush.
    public void Tick(double delta)
    {
        float dt = (float)delta;
        _clock += delta;

        long t0 = Stopwatch.GetTimestamp();
        for (int i = 0; i < _pools.Length; i++) _pools[i].Step(dt);
        long t1 = Stopwatch.GetTimestamp();

        while (_pc < _events.Length && _events[_pc].T <= _clock)
        {
            ref Ev e = ref _events[_pc];
            _pools[e.Pool].Spawn(e.X, e.Y, e.Angle, (float)(_clock - e.T), _tints[_pc],
                                 e.Speed, e.Accel, e.Limit, e.HasLimit, e.Turn);
            _pc++;
        }
        long t2 = Stopwatch.GetTimestamp();

        for (int i = 0; i < _pools.Length; i++) _pools[i].Flush();
        long t3 = Stopwatch.GetTimestamp();

        StepTs = t1 - t0;
        FireTs = t2 - t1;
        FlushTs = t3 - t2;

        int active = 0, dropped = 0;
        for (int i = 0; i < _pools.Length; i++) { active += _pools[i].Count; dropped += _pools[i].Dropped; }
        Active = active;
        Dropped = dropped;
    }

    public void Dispose()
    {
        foreach (var p in _pools) p.Dispose();
    }
}
