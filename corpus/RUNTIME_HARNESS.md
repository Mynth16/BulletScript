# Runtime benchmark harness

Measures per-tick execution time, GC allocation and concurrent bullets for the 10 corpus patterns under
three treatments (BulletScript, JSON, pure C#) in Godot 4 Mono. Output fills Tables 4 and 5.

> **Status of results:** this file documents the harness only. No numbers in this repo come from it
> until a real sweep has been run with the fixed conditions below. Runs made with the editor binary,
> headless, or with `debug_build=True` in the CSV header are development checks, not data.

## Decisions taken

| # | Decision | Choice | Why |
| --- | --- | --- | --- |
| 1 | How different are the executors at runtime? | **A**: all treatments share one player (`BenchmarkPlayer`) and `BulletPool`; they differ only in how the schedule is produced | uses the verified corpus files; B would mix executor quality into the result |
| 2 | Is load time part of the comparison? | **Yes**, separate `load_ms` column | under A it is the only place the treatments differ |
| 3 | Degradation rule (capacity) | median `fire+step+flush` > 8 ms over 60 consecutive ticks, **or** frame rate < 60 FPS for 60 consecutive frames | fixed before any run |

(All three are the recommended options, chosen by the user.)

> **Read this before interpreting Table 4.** Under option A the per-frame cost is almost identical for the three
> treatments **by construction**: the same player and pool run the same events. That is an honest result
> for a compile-time design, but the per-frame table cannot, by itself, show that BulletScript is *better*.
> It can only show it is **not worse**, which matches the study hypothesis.

## Layout

| Path | Role |
| --- | --- |
| `bullet-script-demo/benchmark/Schedule.cs`, `Sources.cs` | `BsSource`, `JsonSource`, `CsSource` -> one `Schedule` (bullet table + time-sorted events). Godot-free |
| `bullet-script-demo/benchmark/CapSources.cs` | capacity pattern: `cap.bs` (VAR n), generated JSON, `CapSources.Build(b, n)` |
| `bullet-script-demo/benchmark/BenchmarkPlayer.cs` | copy of the runner's fire loop (step, fire with lead compensation, flush), instrumented |
| `bullet-script-demo/benchmark/Recorder.cs` | preallocated per-tick arrays, statistics, CSV writers |
| `bullet-script-demo/benchmark/BenchmarkMain.cs`, `benchmark.tscn` | one pair, one run; writes CSVs; quits |
| `bullet-script-demo/benchmark/BenchOptions.cs` | command line parsing |
| `bullet-script-demo/export_presets.cfg` | preset `Windows Benchmark` -> `data/build/BulletScriptBenchmark.exe` |
| `corpus/tools/run_all.ps1` | driver (bench and capacity sweeps) |
| `corpus/tools/ScheduleCheck` | console test: all 30 schedules equal under the CorpusCheck rule, counts match `corpus/events` |
| `corpus/tools/GenCap`, `corpus/capacity/cap.bs` | capacity generator and template (`cap_n*.json` are generated and git-ignored) |

`BulletScriptRunner.cs`, `Bulletpool.cs`, the compiler and `corpus/{bulletscript,json,csharp}` are unchanged.
`BulletScript Demo.csproj` gained one `Compile Include` so the C# treatment can build the corpus patterns.

## How to run

Requirements: Windows, Godot 4.7.2 Mono **console** exe, the matching Mono **export templates**, .NET 8 SDK,
machine plugged in, other applications closed.

```powershell
# 0. schedules must match first (30 files + capacity pattern)
dotnet run --project corpus/tools/ScheduleCheck

# 1. full sweep: 10 runs x 30 pairs, shuffled per run, one Godot process per pair
.\corpus\tools\run_all.ps1 -Godot "C:\...\Godot_v4.7.2-stable_mono_win64_console.exe" -Runs 10

# quick trial (2 runs), reusing the export
.\corpus\tools\run_all.ps1 -Godot "..." -Runs 2 -SkipExport

# 2. capacity (Table 5): levels N = 10, 20, 40, ... per treatment, 3 runs, stops at first failing level
.\corpus\tools\run_all.ps1 -Godot "..." -Mode capacity
```

The driver builds and exports once, writes `override.cfg` next to the exe (main scene, 1280x720 window,
V-Sync off, `max_fps` 0, 60 physics ticks/s), prints the shuffle seed (default `20261201`), runs one process
per pair, and stops with a message on the first non-zero exit code. Exit codes of the benchmark process:
`0` valid, `1` error or implausible timing (zero/negative), `2` bad arguments, `3` run finished but **invalid**
(`events_fired != events_expected` or `dropped > 0`).

Single run by hand (editor binary, development only):

```powershell
Godot_..._console.exe --path bullet-script-demo res://benchmark/benchmark.tscn -- `
  --pattern P04_spiral --treatment json --run 1 --out ../data/runtime --corpus ../corpus
```

Options: `--mode bench|cap`, `--pattern`, `--treatment bulletscript|json|csharp`, `--run`, `--ticks` (default 1500,
cap 600), `--warmup` (default 120), `--n` (cap), `--out`, `--corpus`, `--commit`.

## Fixed conditions

- Exported **release** build (not editor, not debug); `debug_build` is logged in every CSV header.
- V-Sync off, `Engine.MaxFps = 0`, `Engine.PhysicsTicksPerSecond = 60`, window 1280 x 720 (set by `override.cfg` and again in code).
- One machine, plugged in (the driver refuses to start on battery), other applications closed.
- Every per-tick CSV header (`# key=value` lines, readable with `comment='#'`) records Godot, .NET, OS, CPU, cores, RAM, GPU,
  debug flag, vsync, max fps, tick rate, window size, git commit, UTC time. The driver also writes
  `data/runtime/session_<time>.json` (CPU, RAM, GPU, OS, Godot version, .NET SDKs, commit, seed, dirty flag).
- Each pair runs in its own process, so no pair warms up the next.

## What one run does

1. Load pattern + treatment, record `load_ms`.
2. Run 120 physics ticks as warm-up (not recorded). Events due in this period still fire and count in `events_fired`.
3. Record the next 1,500 ticks (capacity: 600). After the events run out, bullets keep moving and expiring.
4. Write the CSV and summary row, `Quit(exit code)`.

`load_ms` = time from source **already in memory** (file read excluded) to a finished `Schedule`: compile (BulletScript),
`System.Text.Json` parse + id resolution (JSON), `Build()` call (C#), each including conversion to events and sorting.
It includes cold-start JIT, deliberately, since each run is a fresh process.

## CSV columns

`data/runtime/<pattern>_<treatment>_run<NN>.csv`, one row per recorded physics tick:

| Column | Meaning |
| --- | --- |
| `pattern`, `treatment`, `run` | identifiers (`cap_n<N>` for capacity) |
| `tick` | index of the recorded tick, 0 = first tick after warm-up |
| `fire_us` | microseconds firing due events (`Stopwatch`) |
| `step_us` | microseconds in `pool.Step` for all pools |
| `flush_us` | microseconds in `pool.Flush` for all pools |
| `total_us` | `fire_us + step_us + flush_us` |
| `alloc_bytes` | `GC.GetAllocatedBytesForCurrentThread()` delta around the player tick (calling thread only) |
| `active_bullets` | sum of `pool.Count` after the tick |
| `godot_process_ms`, `godot_physics_ms` | Godot `Performance` monitors `TimeProcess` / `TimePhysicsProcess` (of the last completed frame, so repeated across ticks that share a frame); cross-check for the Stopwatch numbers |

`data/runtime/summary.csv`, one row per run: `pattern, treatment, run, load_ms, events_expected, events_fired, dropped,
median_total_us, p95_total_us, max_total_us, total_alloc_bytes, peak_active_bullets`, plus a final `valid` column
(`false` when `events_fired != events_expected` or `dropped > 0`; invalid rows must not be averaged). `events_expected`
is the row count of the matching `corpus/events/*.csv`. Medians, 95th percentile (nearest rank) and max are over the
recorded ticks; report all three, never only a mean. `peak_active_bullets` is over the recorded ticks.

`data/runtime/capacity.csv`, one row per level: `treatment, run, N, peak_active_bullets, median_total_us, passed`, plus
`dropped, max_window_median_us, max_fps_below60_streak, load_ms`. `passed` is false if the degradation rule fired or any
bullet was dropped (a drop also makes the process exit 3 and stops the driver). Pool capacity is `N * 55 + 1000`
per type so `Dropped` stays 0. The capacity pattern is a ring of N bullets every 100 ms (130 firings), lifetime 5 s,
so about N x 50 bullets are alive in steady state. The driver reports, per treatment, the median over 3 runs of the
largest passing `peak_active_bullets` (`capacity_summary_runs.csv` holds the per-run values).

## Allocation

The tick path (step, fire, flush) allocates nothing in a development check (`alloc_bytes` = 0 on every sampled tick).
Any non-zero value in a real run is a finding to report, not something to hide.

## Limitations

- One machine and one engine (Godot 4 Mono).
- Under option A the treatments share a player and pool, so per-frame differences are small by design; load time is where they differ.
- All 10 patterns are small (7 to 576 bullets) and most finish inside the 120-tick warm-up, so recorded ticks are mostly stepping
  and flushing, with `fire_us` near zero. Use `--warmup 0` to see the firing cost. Capacity mode is the only test that stresses the executor.
- The authors of BulletScript wrote all three treatments, so the comparison is not independent of them.
- Frame rate in the capacity rule is taken per frame (1 / frame delta) while recording; Godot's own FPS counter is smoothed over 1 s.
- Headless runs report the dummy display server (window size, V-Sync), so they are for development only.
